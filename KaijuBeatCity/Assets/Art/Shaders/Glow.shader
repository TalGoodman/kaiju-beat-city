// Light that has no surface: shockwaves, laser breath, shots and sparks.
Shader "Kaiju/Glow"
{
    Properties
    {
        [HDR] _Tint("Tint", Color) = (1, 1, 1, 1)
        _MainTex("Shape", 2D) = "white" {}
        _Core("White core", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _MainTex_ST;
            half _Core;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Tint;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).r;
                half3 color = input.color.rgb * input.color.a * shape;
                color += _Core * pow(shape, 6.0) * input.color.a * 1.5;
                return half4(color * GetPreExposureMultiplier(), 0.0);
            }
            ENDHLSL
        }
    }
}
