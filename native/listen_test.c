/*
 * Proves the listening code without Unity.
 *
 *   listen_test tone <hz> <seconds>
 *       Plays a quiet tone. Run it as a separate program: it stands in for
 *       Spotify.
 *   listen_test listen <mode> <seconds> <own_hz> <other_hz>
 *       Plays its own tone at own_hz while listening, then prints how loud both
 *       tones were in what it heard. Mode 0 hears everything except itself,
 *       mode 1 hears everything.
 *   listen_test others
 *       Plays its own tone, quieter than the others, and says whether another
 *       program is playing.
 *
 * Only two loudness numbers are printed. No sound is stored.
 */
#include "kaiju_listen.c"

#include <math.h>
#include <stdio.h>
#include <stdlib.h>

#define TONE_LEVEL 0.05f
#define TWO_PI     6.283185307179586

typedef struct {
    double phase;
    double step;
    float level;
} Tone;

static void on_tone(ma_device* device, void* output, const void* input, ma_uint32 frames)
{
    Tone* tone = (Tone*)device->pUserData;
    float* out = (float*)output;
    ma_uint32 i;
    (void)input;

    for (i = 0; i < frames; i++) {
        float s = tone->level * (float)sin(tone->phase);
        out[i * 2] = s;
        out[i * 2 + 1] = s;
        tone->phase = fmod(tone->phase + tone->step, TWO_PI);
    }
}

static int start_tone(ma_device* device, Tone* tone, double hz, float level)
{
    ma_device_config config = ma_device_config_init(ma_device_type_playback);
    config.playback.format = ma_format_f32;
    config.playback.channels = 2;
    config.sampleRate = KL_SAMPLE_RATE;
    config.dataCallback = on_tone;
    config.pUserData = tone;
    tone->phase = 0.0;
    tone->level = level;
    tone->step = TWO_PI * hz / KL_SAMPLE_RATE;
    if (ma_device_init(NULL, &config, device) != MA_SUCCESS) {
        return 0;
    }
    return ma_device_start(device) == MA_SUCCESS;
}

int main(int argc, char** argv)
{
    ma_device player;
    Tone tone;

    if (argc == 4 && strcmp(argv[1], "tone") == 0) {
        if (!start_tone(&player, &tone, atof(argv[2]), TONE_LEVEL)) {
            printf("could not play the tone\n");
            return 2;
        }
        Sleep((DWORD)(atof(argv[3]) * 1000.0));
        ma_device_uninit(&player);
        return 0;
    }

    if (argc == 2 && strcmp(argv[1], "others") == 0) {
        int others;
        if (!start_tone(&player, &tone, 700.0, TONE_LEVEL * 0.4f)) {
            printf("could not play the tone\n");
            return 2;
        }
        Sleep(300);
        others = kl_others_playing();
        ma_device_uninit(&player);
        printf("another program is playing: %s\n", others ? "yes" : "no");
        return 0;
    }

    if (argc == 6 && strcmp(argv[1], "listen") == 0) {
        static float block[4800];
        double hz[2];
        double re[2] = { 0, 0 }, im[2] = { 0, 0 };
        long long n = 0;
        long long want = (long long)(atof(argv[3]) * KL_SAMPLE_RATE);
        ULONGLONG deadline;
        int error, got, i, k;

        hz[0] = atof(argv[4]);
        hz[1] = atof(argv[5]);
        printf("windows build %d, mode %s\n", kl_windows_build(), argv[2]);
        if (!start_tone(&player, &tone, hz[0], TONE_LEVEL)) {
            printf("could not play the tone\n");
            return 2;
        }
        error = kl_start(atoi(argv[2]));
        if (error != 0) {
            printf("kl_start failed: 0x%08X\n", (unsigned)error);
            return 3;
        }
        Sleep(500);
        while (kl_read(block, 4800) > 0) {
        }
        deadline = GetTickCount64() + (ULONGLONG)(atof(argv[3]) * 1000.0) + 3000;
        while (n < want && GetTickCount64() < deadline) {
            got = kl_read(block, 4800);
            for (i = 0; i < got; i++, n++) {
                for (k = 0; k < 2; k++) {
                    double a = TWO_PI * hz[k] * (double)n / KL_SAMPLE_RATE;
                    re[k] += block[i] * cos(a);
                    im[k] += block[i] * sin(a);
                }
            }
            Sleep(10);
        }
        printf("heard %lld samples, still running: %d\n", n, kl_is_running());
        for (k = 0; k < 2; k++) {
            double level = n > 0 ? 2.0 * sqrt(re[k] * re[k] + im[k] * im[k]) / (double)n : 0.0;
            printf("%s tone %.0f Hz: %.6f (%.1f%% of the level played)\n",
                   k == 0 ? "own  " : "other", hz[k], level, 100.0 * level / TONE_LEVEL);
        }
        kl_stop();
        ma_device_uninit(&player);
        return 0;
    }

    printf("usage: listen_test tone <hz> <seconds>\n"
           "       listen_test listen <mode> <seconds> <own_hz> <other_hz>\n");
    return 1;
}
