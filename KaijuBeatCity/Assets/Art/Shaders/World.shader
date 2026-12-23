// Everything solid in the game: the city, Womp, the army and the wreckage.
Shader "Kaiju/World"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour, smoothness in alpha", 2D) = "white" {}
        [Normal] _BumpMap("Bumps", 2D) = "bump" {}
        _GlowMap("Light", 2D) = "black" {}
        [MainColor] _Tint("Tint", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1.5)) = 1
        _Metallic("Metal", Range(0, 1)) = 0
        _BumpScale("Bump strength", Range(0, 2)) = 1
        _GlowStrength("Light strength", Float) = 0
        _Windows("Windows across and up in one sheet", Vector) = (0, 0, 0, 0)
        _Neon("Pulses with the beat", Range(0, 1)) = 0
        _Wet("Puddles", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "World.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 foot : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionWS = PlaceVertex(input.positionOS.xyz, input.foot);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.normalWS = normals.normalWS;
                output.tangentWS = half4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                uint user = unity_RendererUserValue;
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _Tint;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half puddle = Puddle(input.positionWS, input.normalWS);
                bump = normalize(lerp(bump, half3(0, 0, 1), puddle));
                half3 across = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                half3 normal = normalize(TransformTangentToWorld(bump, half3x3(input.tangentWS.xyz, across, input.normalWS)));

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normal;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.bakedGI = SampleSH(normal);
                data.shadowMask = half4(1, 1, 1, 1);
                data.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = base.rgb * lerp(1.0, 0.45, puddle);
                surface.metallic = _Metallic;
                surface.smoothness = SurfaceSmoothness(base.a, puddle);
                surface.normalTS = bump;
                surface.occlusion = 1.0;
                surface.alpha = 1.0;

                half3 glow = SAMPLE_TEXTURE2D(_GlowMap, sampler_GlowMap, input.uv).rgb * _GlowStrength;
                bool hero = (user & USER_HERO) != 0u;
                if (hero)
                {
                    // Womp carries its own light, so it stands out in every part of the city.
                    glow *= 1.0 + _KaijuMusic.x * 0.7 * _Neon;
                    half key = saturate(dot(normal, half3(-0.33, 0.58, -0.74))) * 0.95 + saturate(dot(normal, half3(-0.5, 0.45, 0.74))) * 0.7;
                    half rim = pow(1.0 - saturate(dot(normal, data.viewDirectionWS)), 2.5);
                    glow += base.rgb * half3(1.0, 0.84, 0.68) * key;
                    glow += (half3(1.0, 0.1, 0.16) * saturate(normal.x) + half3(0.03, 0.65, 0.75) * saturate(-normal.x)) * rim * 0.9;
                    glow += _KaijuRage.rgb * _KaijuRage.w * (rim * 1.6 + 0.08);
                }
                else
                {
                    glow = Lights(glow, input.uv, input.positionWS, user);
                    glow += base.rgb * StreetLamps(input.positionWS, normal);
                }
                glow += half3(1.0, 0.8, 0.5) * ((user & 255u) / 255.0) * 0.8;
                surface.emission = glow;

                half4 color = UniversalFragmentPBR(data, surface, false, true, false, false, true, false, true);
                color.rgb = Haze(color.rgb, input.positionWS);
                return half4(color.rgb * data.preExposureMultiplier, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "World.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 foot : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 position = PlaceVertex(input.positionOS.xyz, input.foot);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 light = normalize(_LightPosition - position);
                #else
                float3 light = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, TransformObjectToWorldNormal(input.normalOS), light)));
            }

            half4 Fragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "World.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 foot : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformWorldToHClip(PlaceVertex(input.positionOS.xyz, input.foot));
            }

            half Fragment(float4 position : SV_POSITION) : SV_Target
            {
                return position.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "World.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 foot : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = PlaceVertex(input.positionOS.xyz, input.foot);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half smoothness = 0.0;
                #ifdef _WRITE_SMOOTHNESS
                // Only wet ground mirrors the city. Everything else would cost time for little gain.
                smoothness = Puddle(input.positionWS, input.normalWS) * 0.93;
                #endif
                return half4(PackNormalWSToTexture(normalize(input.normalWS)), smoothness);
            }
            ENDHLSL
        }
    }
}
