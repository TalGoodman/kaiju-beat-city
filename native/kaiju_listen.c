/*
 * kaiju_listen: hears what the computer is playing, except this game.
 *
 * Two ways of listening:
 *   KL_MODE_EXCLUDE_SELF  Windows "process loopback", excluding the process this
 *                         DLL is loaded into. Needs Windows 11 in practice.
 *   KL_MODE_EVERYTHING    Plain loopback through miniaudio, for older Windows.
 *
 * Why process loopback does not go through miniaudio: version 0.11.26 opens the
 * virtual device with IMMDeviceEnumerator::GetDevice, which Windows build 26300
 * rejects as an invalid argument. ActivateAudioInterfaceAsync is the route
 * Microsoft documents, so it is called directly here.
 *
 * PRIVACY: captured sound lives only in the ring buffer below (under 3 seconds).
 * It is wiped as it is read and again on kl_stop(). It is never written to
 * disk, logged or sent anywhere.
 *
 * THREADS: the audio thread only writes into the ring buffer and never calls
 * out of this file. Every exported function must be called from one thread
 * (Unity's main thread).
 */
#define COBJMACROS
#include <initguid.h>
#include <windows.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <avrt.h>

#include <stdatomic.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#define MINIAUDIO_IMPLEMENTATION
#define MA_ENABLE_ONLY_SPECIFIC_BACKENDS
#define MA_ENABLE_WASAPI
#define MA_NO_DECODING
#define MA_NO_ENCODING
#define MA_NO_GENERATION
#define MA_NO_RESOURCE_MANAGER
#define MA_NO_NODE_GRAPH
#define MA_NO_ENGINE
#include "third_party/miniaudio.h"

#define KL_API __declspec(dllexport)

#define KL_SAMPLE_RATE 48000
#define KL_CHANNELS    2
#define KL_RING_FRAMES 131072u /* 2.73 s. Must be a power of two. */
#define KL_RING_MASK   (KL_RING_FRAMES - 1u)
#define KL_SAFETY      8192u   /* Keeps the reader clear of the writer. */

/* Listening modes. Keep in step with SystemAudioListener.cs. */
#define KL_MODE_EXCLUDE_SELF 0
#define KL_MODE_EVERYTHING   1

/* ---- Ring buffer: one writer (audio thread), one reader (main thread) ---- */

static float            g_ring[KL_RING_FRAMES];
static _Atomic uint64_t g_written;
static uint64_t         g_read;

/* A NULL input means that many frames of silence. */
static void kl_push(const float* stereo, uint32_t frames)
{
    uint64_t w = atomic_load_explicit(&g_written, memory_order_relaxed);
    uint32_t i;

    for (i = 0; i < frames; i++) {
        g_ring[(w + i) & KL_RING_MASK] =
            stereo ? 0.5f * (stereo[i * KL_CHANNELS] + stereo[i * KL_CHANNELS + 1]) : 0.0f;
    }
    atomic_store_explicit(&g_written, w + frames, memory_order_release);
}

/* ---- Mode 0: everything except this process ---- */

/*
 * From audioclientactivationparams.h, which Zig's Windows headers do not
 * include. Documented at
 * https://learn.microsoft.com/windows/win32/api/audioclientactivationparams/
 */
#ifndef VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK
#define VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK L"VAD\\Process_Loopback"
typedef enum PROCESS_LOOPBACK_MODE {
    PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE = 0,
    PROCESS_LOOPBACK_MODE_EXCLUDE_TARGET_PROCESS_TREE = 1
} PROCESS_LOOPBACK_MODE;
typedef struct AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS {
    DWORD                 TargetProcessId;
    PROCESS_LOOPBACK_MODE ProcessLoopbackMode;
} AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS;
typedef enum AUDIOCLIENT_ACTIVATION_TYPE {
    AUDIOCLIENT_ACTIVATION_TYPE_DEFAULT = 0,
    AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK = 1
} AUDIOCLIENT_ACTIVATION_TYPE;
typedef struct AUDIOCLIENT_ACTIVATION_PARAMS {
    AUDIOCLIENT_ACTIVATION_TYPE         ActivationType;
    AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS ProcessLoopbackParams;
} AUDIOCLIENT_ACTIVATION_PARAMS;
#endif

typedef struct {
    IActivateAudioInterfaceCompletionHandler iface;
    LONG   refs;
    HANDLE done;
} ActivateHandler;

static HRESULT STDMETHODCALLTYPE handler_query(IActivateAudioInterfaceCompletionHandler* self, REFIID iid, void** out)
{
    /* IAgileObject matters: Windows calls back from a thread of its own. */
    if (IsEqualIID(iid, &IID_IUnknown) || IsEqualIID(iid, &IID_IAgileObject) ||
        IsEqualIID(iid, &IID_IActivateAudioInterfaceCompletionHandler)) {
        *out = self;
        InterlockedIncrement(&((ActivateHandler*)self)->refs);
        return S_OK;
    }
    *out = NULL;
    return E_NOINTERFACE;
}

static ULONG STDMETHODCALLTYPE handler_addref(IActivateAudioInterfaceCompletionHandler* self)
{
    return (ULONG)InterlockedIncrement(&((ActivateHandler*)self)->refs);
}

static ULONG STDMETHODCALLTYPE handler_release(IActivateAudioInterfaceCompletionHandler* self)
{
    ActivateHandler* handler = (ActivateHandler*)self;
    LONG refs = InterlockedDecrement(&handler->refs);
    if (refs == 0) {
        CloseHandle(handler->done);
        free(handler);
    }
    return (ULONG)refs;
}

static HRESULT STDMETHODCALLTYPE handler_completed(IActivateAudioInterfaceCompletionHandler* self,
                                                   IActivateAudioInterfaceAsyncOperation* operation)
{
    (void)operation;
    SetEvent(((ActivateHandler*)self)->done);
    return S_OK;
}

static IActivateAudioInterfaceCompletionHandlerVtbl g_handler_vtbl = {
    handler_query, handler_addref, handler_release, handler_completed
};

static HANDLE      g_thread;
static HANDLE      g_stop_event;
static HANDLE      g_started_event;
static _Atomic int g_capturing;
static HRESULT     g_start_result;

static HRESULT activate_excluding_self(IAudioClient** out)
{
    AUDIOCLIENT_ACTIVATION_PARAMS params;
    PROPVARIANT prop;
    IActivateAudioInterfaceAsyncOperation* operation = NULL;
    IUnknown* unknown = NULL;
    HRESULT hr, activated = E_FAIL;
    ActivateHandler* handler = (ActivateHandler*)calloc(1, sizeof(*handler));

    if (handler == NULL) {
        return E_OUTOFMEMORY;
    }
    handler->iface.lpVtbl = &g_handler_vtbl;
    handler->refs = 1;
    handler->done = CreateEventW(NULL, TRUE, FALSE, NULL);

    memset(&params, 0, sizeof(params));
    params.ActivationType = AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK;
    params.ProcessLoopbackParams.TargetProcessId = GetCurrentProcessId();
    params.ProcessLoopbackParams.ProcessLoopbackMode = PROCESS_LOOPBACK_MODE_EXCLUDE_TARGET_PROCESS_TREE;
    memset(&prop, 0, sizeof(prop));
    prop.vt = VT_BLOB;
    prop.blob.cbSize = sizeof(params);
    prop.blob.pBlobData = (BYTE*)&params;

    hr = ActivateAudioInterfaceAsync(VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK, &IID_IAudioClient, &prop,
                                     &handler->iface, &operation);
    if (SUCCEEDED(hr)) {
        hr = WaitForSingleObject(handler->done, 3000) == WAIT_OBJECT_0
                 ? IActivateAudioInterfaceAsyncOperation_GetActivateResult(operation, &activated, &unknown)
                 : HRESULT_FROM_WIN32(ERROR_TIMEOUT);
    }
    if (SUCCEEDED(hr)) {
        hr = activated;
    }
    if (SUCCEEDED(hr)) {
        hr = IUnknown_QueryInterface(unknown, &IID_IAudioClient, (void**)out);
    }
    if (unknown) {
        IUnknown_Release(unknown);
    }
    if (operation) {
        IActivateAudioInterfaceAsyncOperation_Release(operation);
    }
    handler_release(&handler->iface);
    return hr;
}

static DWORD WINAPI capture_thread(void* unused)
{
    IAudioClient* client = NULL;
    IAudioCaptureClient* capture = NULL;
    HANDLE ready = CreateEventW(NULL, FALSE, FALSE, NULL);
    HANDLE waits[2];
    HANDLE boost = NULL;
    DWORD boost_index = 0;
    WAVEFORMATEX format;
    HRESULT hr;
    (void)unused;

    CoInitializeEx(NULL, COINIT_MULTITHREADED);

    memset(&format, 0, sizeof(format));
    format.wFormatTag = WAVE_FORMAT_IEEE_FLOAT;
    format.nChannels = KL_CHANNELS;
    format.nSamplesPerSec = KL_SAMPLE_RATE;
    format.wBitsPerSample = 32;
    format.nBlockAlign = KL_CHANNELS * sizeof(float);
    format.nAvgBytesPerSec = KL_SAMPLE_RATE * format.nBlockAlign;

    hr = activate_excluding_self(&client);
    if (SUCCEEDED(hr)) {
        hr = IAudioClient_Initialize(client, AUDCLNT_SHAREMODE_SHARED,
                                     AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK |
                                         AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
                                     1000000 /* 100 ms */, 0, &format, NULL);
    }
    if (SUCCEEDED(hr)) {
        hr = IAudioClient_SetEventHandle(client, ready);
    }
    if (SUCCEEDED(hr)) {
        hr = IAudioClient_GetService(client, &IID_IAudioCaptureClient, (void**)&capture);
    }
    if (SUCCEEDED(hr)) {
        hr = IAudioClient_Start(client);
    }

    g_start_result = hr;
    atomic_store(&g_capturing, SUCCEEDED(hr));
    SetEvent(g_started_event);

    if (SUCCEEDED(hr)) {
        boost = AvSetMmThreadCharacteristicsW(L"Audio", &boost_index);
        waits[0] = g_stop_event;
        waits[1] = ready;
        while (SUCCEEDED(hr) && WaitForMultipleObjects(2, waits, FALSE, 1000) != WAIT_OBJECT_0) {
            UINT32 packet = 0;
            while (SUCCEEDED(hr = IAudioCaptureClient_GetNextPacketSize(capture, &packet)) && packet > 0) {
                BYTE* data = NULL;
                UINT32 frames = 0;
                DWORD flags = 0;
                hr = IAudioCaptureClient_GetBuffer(capture, &data, &frames, &flags, NULL, NULL);
                if (FAILED(hr)) {
                    break;
                }
                kl_push((flags & AUDCLNT_BUFFERFLAGS_SILENT) ? NULL : (const float*)data, frames);
                hr = IAudioCaptureClient_ReleaseBuffer(capture, frames);
                if (FAILED(hr)) {
                    break;
                }
            }
        }
        IAudioClient_Stop(client);
        if (boost) {
            AvRevertMmThreadCharacteristics(boost);
        }
    }

    /* Reached after kl_stop(), or when Windows ended the stream. */
    atomic_store(&g_capturing, 0);
    if (capture) {
        IAudioCaptureClient_Release(capture);
    }
    if (client) {
        IAudioClient_Release(client);
    }
    CloseHandle(ready);
    CoUninitialize();
    return 0;
}

static int start_excluding_self(void)
{
    g_stop_event = CreateEventW(NULL, TRUE, FALSE, NULL);
    g_started_event = CreateEventW(NULL, TRUE, FALSE, NULL);
    g_start_result = E_FAIL;
    g_thread = CreateThread(NULL, 0, capture_thread, NULL, 0, NULL);
    if (g_thread == NULL) {
        return (int)HRESULT_FROM_WIN32(GetLastError());
    }
    if (WaitForSingleObject(g_started_event, 5000) != WAIT_OBJECT_0) {
        return (int)HRESULT_FROM_WIN32(ERROR_TIMEOUT);
    }
    return SUCCEEDED(g_start_result) ? 0 : (int)g_start_result;
}

static void stop_excluding_self(void)
{
    if (g_thread) {
        SetEvent(g_stop_event);
        WaitForSingleObject(g_thread, INFINITE);
        CloseHandle(g_thread);
        g_thread = NULL;
    }
    if (g_stop_event) {
        CloseHandle(g_stop_event);
        g_stop_event = NULL;
    }
    if (g_started_event) {
        CloseHandle(g_started_event);
        g_started_event = NULL;
    }
}

/* ---- Mode 1: everything, through miniaudio ---- */

static ma_context g_context;
static ma_device  g_device;
static int        g_device_ready;

static void on_miniaudio(ma_device* device, void* output, const void* input, ma_uint32 frames)
{
    (void)device;
    (void)output;
    if (input) {
        kl_push((const float*)input, frames);
    }
}

static int start_everything(void)
{
    ma_backend backend = ma_backend_wasapi;
    ma_device_config config;
    ma_result result = ma_context_init(&backend, 1, NULL, &g_context);

    if (result != MA_SUCCESS) {
        return result;
    }
    config = ma_device_config_init(ma_device_type_loopback);
    config.capture.format = ma_format_f32;
    config.capture.channels = KL_CHANNELS;
    config.sampleRate = KL_SAMPLE_RATE;
    config.periodSizeInMilliseconds = 10;
    config.dataCallback = on_miniaudio;
    result = ma_device_init(&g_context, &config, &g_device);
    if (result != MA_SUCCESS) {
        ma_context_uninit(&g_context);
        return result;
    }
    g_device_ready = 1;
    return ma_device_start(&g_device);
}

static void stop_everything(void)
{
    if (g_device_ready) {
        ma_device_uninit(&g_device);
        ma_context_uninit(&g_context);
        g_device_ready = 0;
    }
}

/* ---- Exports ---- */

KL_API void kl_stop(void)
{
    stop_excluding_self();
    stop_everything();
    /* No audio thread is left, so the whole buffer can be wiped safely. */
    memset(g_ring, 0, sizeof(g_ring));
    atomic_store(&g_written, 0);
    g_read = 0;
}

/* Returns 0 on success, otherwise an HRESULT (mode 0) or miniaudio code (mode 1). */
KL_API int kl_start(int mode)
{
    int error;

    kl_stop();
    error = mode == KL_MODE_EXCLUDE_SELF ? start_excluding_self() : start_everything();
    if (error != 0) {
        kl_stop();
    }
    return error;
}

/* Copies new mono samples into out and wipes them here. Returns how many. */
KL_API int kl_read(float* out, int max_frames)
{
    uint64_t w = atomic_load_explicit(&g_written, memory_order_acquire);
    uint64_t available = w - g_read;
    int i;

    if (out == NULL || max_frames <= 0) {
        return 0;
    }
    if (available > KL_RING_FRAMES - KL_SAFETY) {
        /* The game stalled. Drop the oldest sound and carry on near live. */
        g_read = w - KL_RING_FRAMES / 2u;
        available = w - g_read;
    }
    if (available < (uint64_t)max_frames) {
        max_frames = (int)available;
    }
    for (i = 0; i < max_frames; i++) {
        uint32_t slot = (uint32_t)((g_read + (uint64_t)i) & KL_RING_MASK);
        out[i] = g_ring[slot];
        g_ring[slot] = 0.0f;
    }
    g_read += (uint64_t)max_frames;
    return max_frames;
}

/* 1 while the capture is alive. 0 means the caller should start it again. */
KL_API int kl_is_running(void)
{
    return atomic_load(&g_capturing) ||
           (g_device_ready && ma_device_get_state(&g_device) == ma_device_state_started);
}

KL_API int kl_sample_rate(void)
{
    return KL_SAMPLE_RATE;
}

/* The real Windows build number. GetVersionEx can report an older one. */
KL_API int kl_windows_build(void)
{
    typedef LONG(WINAPI * RtlGetVersionFn)(OSVERSIONINFOW*);
    HMODULE ntdll = GetModuleHandleW(L"ntdll.dll");
    RtlGetVersionFn get_version = ntdll ? (RtlGetVersionFn)(void*)GetProcAddress(ntdll, "RtlGetVersion") : NULL;
    OSVERSIONINFOW info;

    memset(&info, 0, sizeof(info));
    info.dwOSVersionInfoSize = sizeof(info);
    if (get_version == NULL || get_version(&info) != 0) {
        return 0;
    }
    return (int)info.dwBuildNumber;
}
