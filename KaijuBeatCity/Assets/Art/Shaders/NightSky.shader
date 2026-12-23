// Midnight blue, a few stars, and a moon that turns out to be a record.
Shader "Kaiju/Night Sky"
{
    Properties
    {
        _Top("Top", Color) = (0.016, 0.027, 0.059, 1)
        _Middle("Middle", Color) = (0.059, 0.122, 0.235, 1)
        _Horizon("Horizon", Color) = (0.184, 0.337, 0.494, 1)
        _Moon("Moon", Color) = (0.95, 0.93, 0.9, 1)
        _Label("Moon label", Color) = (0.93, 0.6, 0.42, 1)
        _MoonAt("Moon direction and size", Vector) = (-0.1, 0.19, 1, 0.073)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "World.hlsl"

            half4 _Top, _Middle, _Horizon, _Moon, _Label;
            float4 _MoonAt;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 view : TEXCOORD0;
            };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.view = positionOS.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 view = normalize(input.view);
                float up = saturate(view.y);
                half3 color = lerp(_Horizon.rgb, _Middle.rgb, saturate(up / 0.2));
                color = lerp(color, _Top.rgb, saturate((up - 0.2) / 0.42));
                color = lerp(color, _KaijuHaze.rgb, smoothstep(0.03, -0.06, view.y));

                float2 sky = float2(atan2(view.x, view.z) * 42.0, view.y * 60.0);
                float2 cell = floor(sky);
                float2 star = frac(sky) - 0.5 - (float2(Hash(cell), Hash(cell + 41.0)) - 0.5) * 0.7;
                float bright = Hash(cell + 87.0);
                float dot2 = dot(star, star);
                color += step(0.86, bright) * smoothstep(0.006 * bright, 0.0, dot2) * smoothstep(0.12, 0.4, up) * (0.5 + 0.5 * sin(_KaijuClock * 2.0 + bright * 400.0) * 0.4);

                float3 moon = normalize(_MoonAt.xyz);
                float3 right = normalize(cross(float3(0, 1, 0), moon));
                float2 disc = float2(dot(view, right), dot(view, cross(moon, right))) / _MoonAt.w;
                float away = length(disc);
                float edge = fwidth(away) * 1.2;
                if (away < 1.4 && dot(view, moon) > 0.0)
                {
                    float angle = atan2(disc.y, disc.x) + _KaijuClock * 0.6;
                    float groove = 0.0;
                    for (int i = 0; i < 6; i++)
                    {
                        groove += smoothstep(edge + 0.006, 0.0, abs(away - (0.5 + i * 0.086)));
                    }
                    half3 record = _Moon.rgb * (1.0 - 0.2 * groove) * (1.0 + 0.16 * pow(abs(cos(angle)), 24.0));
                    float label = smoothstep(edge, -edge, away - 0.3);
                    record = lerp(record, _Label.rgb * (0.94 + 0.06 * cos(angle)), label);
                    record *= 1.0 - 0.7 * smoothstep(edge, -edge, away - 0.03);
                    color += _Moon.rgb * 0.1 * smoothstep(1.4, 1.0, away);
                    color = lerp(color, record, smoothstep(edge, -edge, away - 1.0));
                }
                color = lerp(color, color * (1.0 - _KaijuRage.w * 0.45) + _KaijuRage.rgb * 0.12, _KaijuRage.w);
                return half4(color * GetPreExposureMultiplier(), 1.0);
            }
            ENDHLSL
        }
    }
}
