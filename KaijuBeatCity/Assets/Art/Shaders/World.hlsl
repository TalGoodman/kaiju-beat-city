#ifndef KAIJU_WORLD_INCLUDED
#define KAIJU_WORLD_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

// Same numbers as Look.cs, which packs one value per object.
#define USER_STILL (1u << 24)
#define USER_HERO (1u << 25)

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _Tint;
float4 _Windows;
half _Smoothness;
half _Metallic;
half _BumpScale;
half _GlowStrength;
half _Neon;
half _Wet;
CBUFFER_END

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_GlowMap); SAMPLER(sampler_GlowMap);

// Set by Look.cs every frame.
#define WAVES 6
float4 _KaijuWaves[WAVES];  // Centre x, centre z, radius, height.
float4 _KaijuMusic;         // Beat pulse, bass, high sounds, how much lights may flicker.
float4 _KaijuHaze;          // Colour, distance.
float4 _KaijuRage;          // Colour, amount.
float _KaijuClock;

// One block of the city, with its lamps at the corners of the pavement.
static const float2 Block = float2(9.0, 13.0);
static const float3 Lamp = float3(3.75, 2.5, 4.1);

float Hash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
}

// Everything that stands on the street jumps as a shockwave rolls under it.
float Hop(float2 foot)
{
    float height = 0.0;
    for (int i = 0; i < WAVES; i++)
    {
        float away = abs(distance(foot, _KaijuWaves[i].xy) - _KaijuWaves[i].z);
        height += _KaijuWaves[i].w * smoothstep(3.5, 0.0, away);
    }
    return height;
}

float3 PlaceVertex(float3 positionOS, float2 foot)
{
    float3 position = TransformObjectToWorld(positionOS);
    if ((unity_RendererUserValue & USER_STILL) == 0u && foot.x < 9000.0)
    {
        position.y += Hop(TransformObjectToWorld(float3(foot.x, 0.0, foot.y)).xz);
    }
    return position;
}

// Puddles: dark, smooth patches that mirror the lights.
half Puddle(float3 position, half3 normal)
{
    float shape = Noise(position.xz * 0.35) * 0.65 + Noise(position.xz * 1.1 + 7.0) * 0.35;
    return _Wet * smoothstep(0.42, 0.62, shape) * smoothstep(0.8, 0.98, normal.y);
}

half SurfaceSmoothness(half mapped, half puddle)
{
    return lerp(mapped * _Smoothness, 0.93, puddle);
}

half3 StreetLamps(float3 position, half3 normal)
{
    if (position.y > 9.0)
    {
        return 0.0;
    }
    float2 cell = round(position.xz / Block);
    float2 local = position.xz - cell * Block;
    float2 side = float2(local.x < 0.0 ? -1.0 : 1.0, local.y < 0.0 ? -1.0 : 1.0);
    float3 at = float3(abs(local.x), position.y, abs(local.y));
    half3 facing = half3(normal.x * side.x, normal.y, normal.z * side.y);
    half light = 0.0;
    for (int i = 0; i < 4; i++)
    {
        // This block's lamp, and those of the next blocks across the streets.
        float3 lamp = float3((i & 1) ? Block.x - Lamp.x : Lamp.x, Lamp.y, (i & 2) ? Block.y - Lamp.z : Lamp.z);
        float3 to = lamp - at;
        float square = dot(to, to);
        float fade = saturate(1.0 - square / 60.0);
        light += (saturate(dot(facing, to) * rsqrt(square + 0.01)) * 0.85 + 0.1) * fade * fade / (0.9 + square * 0.55);
    }
    half3 warm = half3(1.0, 0.47, 0.13) * light * 4.2;

    // Shop windows spill colour over the pavement.
    float hue = Hash(cell + 3.0);
    half3 tint = hue < 0.4 ? half3(1.0, 0.55, 0.22) : hue < 0.7 ? half3(0.12, 0.75, 0.85) : half3(1.0, 0.14, 0.22);
    float2 beyond = max(at.xz - float2(3.4, 3.7), 0.0);
    half spill = saturate(normal.y) * smoothstep(3.0, 0.0, length(beyond)) * smoothstep(1.2, 0.0, position.y) * step(0.001, dot(beyond, beyond));
    return warm + tint * spill * 0.35;
}

// In rage mode the sky and everything far away turn red together, so the skyline keeps its background.
half3 RageSky(half3 color)
{
    return lerp(color, color * 0.55 + _KaijuRage.rgb * 0.1, _KaijuRage.w);
}

half3 Haze(half3 color, float3 position)
{
    float away = distance(position, GetCameraPositionWS());
    float amount = saturate(pow(max(away / _KaijuHaze.w, 0.0001), 1.15) * 0.92);
    return lerp(color, RageSky(_KaijuHaze.rgb), amount);
}

// Windows and signs, moved by the music.
half3 Lights(half3 glow, float2 uv, float3 position, uint user)
{
    float2 home = GetObjectToWorldMatrix()._m03_m23;
    float seed = Hash(floor(home * 0.5) + 11.0);
    float broken = ((user >> 8) & 255u) / 255.0;
    half beat = _KaijuMusic.x, high = _KaijuMusic.z, flicker = _KaijuMusic.w;
    // Going out and on again takes two ticks, so no light blinks more than 3 times a second.
    float tick = floor(_KaijuClock * 5.0);
    if (_Windows.x > 0.0)
    {
        float2 window = floor(uv * _Windows.xy) + floor(seed * 97.0);
        float own = Hash(window);
        // High sounds: some windows blink.
        float blink = step(Hash(window + tick * 0.73), high * 0.4) * flicker;
        // Bass: tall buildings fill up with light like the bars of a music player.
        float bar = saturate((_KaijuMusic.y * (0.6 + 0.7 * seed) - position.y / 36.0) * 7.0);
        glow *= (1.0 + bar * 0.55 * (0.4 + 0.6 * beat)) * lerp(1.0, own < 0.5 ? 2.1 : 0.2, blink);
        glow *= step(broken, own * 0.98 + 0.02);
    }
    else if (_Neon > 0.0)
    {
        float buzz = step(Hash(float2(seed * 91.0, tick)), high * 0.45) * flicker;
        glow *= (0.8 + 0.55 * beat) * lerp(1.0, 0.3, buzz) * (1.0 - broken);
    }
    return glow;
}

#endif
