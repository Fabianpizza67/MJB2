// The textured surfaces of streets, squares, grass and the old city on High and Ultra: asphalt, bike lanes, cobbles, paving, brick, tiles, wood.
// StreetLooks.cs makes run-time copies of the ordinary materials with this shader. Rain makes them dark and shiny, with puddles that mirror the
// houses, the cars and the lamps, and rings of drops.
Shader "CityGame/Street"
{
    Properties
    {
        _BaseMap ("Colour", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Bumps", 2D) = "bump" {}
        _BumpScale ("Bump strength", Float) = 1
        _DetailAlbedoMap ("Large spots", 2D) = "linearGrey" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.1
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Wet ("Gets wet", Range(0, 1)) = 0
        _Puddles ("Puddles", Range(0, 1)) = 0
        _Grass ("Grass (2: leaves)", Range(0, 2)) = 0
        _Spots ("Wear and dirt", Range(0, 1)) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _DetailAlbedoMap_ST;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half _Wet;
            half _Puddles;
            half _Grass;
            half _Spots;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "CityPbr.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_DetailAlbedoMap);
            SAMPLER(sampler_DetailAlbedoMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(input.normalWS) * (front ? 1.0h : -1.0h);
                half flat0 = saturate(n.y * 6.0h - 5.0h);
                float2 at = input.positionWS.xz;
                half3 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half large = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, input.uv * _DetailAlbedoMap_ST.xy).r * 2.0h;

                CitySurface s = (CitySurface)0;
                s.albedo = _BaseColor.rgb * texel * large;
                s.smooth = _Smoothness;
                s.metal = _Metallic;
                s.occlusion = 1.0h;

                float away = distance(input.positionWS, _WorldSpaceCameraPos);
                half close = (half)saturate(1.4 - away / 45.0);

                // Wear: large soft spots of lighter and darker, old repairs and tyre marks, in the place in the world so that nothing repeats.
                [branch] if (_Spots > 0.01h)
                {
                    half wide = (half)(CityNoise2(at * 0.11 + 4.0).x * 0.6 + CityNoise2(at * 0.43 + 9.0).x * 0.4);
                    half fine = (half)CityNoise2(at * 2.7).x;
                    s.albedo *= 1.0h + _Spots * ((wide - 0.5h) * 0.42h + (fine - 0.5h) * 0.10h);
                    // Small stones that catch the light close by.
                    half stone = (half)CityHash(floor(at * 140.0));
                    s.albedo *= 1.0h + _Spots * flat0 * close * saturate(1.0h - (half)away / 9.0h) * (stone - 0.5h) * 0.5h;
                }

                // 2 says leaves: hedges and shrubs.
                bool leaves = _Grass > 1.5h;
                [branch] if (_Grass > 0.01h && !leaves)
                {
                    CityGrass(at, away, _Grass, texel.g, s.albedo, bump, s.occlusion);
                }

                half wet = _CityWetness * _Wet;
                half puddle = 0;
                [branch] if (wet > 0.01h)
                {
                    // Water fills the small holes first; what sticks out dries sooner.
                    half film = saturate(wet * 1.25h);
                    s.albedo *= lerp(1.0h, 0.50h, film);
                    s.smooth = lerp(s.smooth, 0.62h, film * (0.55h + 0.45h * flat0));
                    bump.xy *= lerp(1.0h, 0.55h, film);
                    s.mirror = flat0 * film;
                    [branch] if (_Puddles > 0.01h && flat0 > 0.5h)
                    {
                        puddle = (half)CityPuddle(at, wet) * flat0 * _Puddles;
                        s.albedo *= lerp(1.0h, 0.72h, puddle);
                        s.smooth = lerp(s.smooth, 0.965h, puddle);
                        bump.xy *= 1.0h - puddle * 0.97h;
                    }
                    [branch] if (_CityRain > 0.02h && flat0 > 0.5h && away < 16.0)
                    {
                        half2 drops = (half2)CityRipples(at, _Time.y) * (_CityRain * (half)saturate(1.6 - away / 10.0));
                        bump.xy += drops * lerp(0.05h, 0.16h, puddle);
                    }
                }

                // Rings and puddles lie in the world, the rest along the texture; on flat ground both are the same to the eye.
                s.normal = CityNormalFrom(normalize(bump), n, input.positionWS, input.uv);
                [branch] if (leaves)
                {
                    CityLeaves(input.positionWS, away, s.albedo, s.normal, s.occlusion);
                    s.mirror = 0;
                }
                half3 color = CityLit(s, input.positionWS, input.positionCS);
                color = CityHaze(color, input.positionWS, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 way = normalize(_LightPosition - positionWS);
                #else
                float3 way = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, way)));
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(DepthAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
