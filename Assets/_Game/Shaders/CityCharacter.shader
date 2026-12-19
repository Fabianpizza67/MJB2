// Characters: the colour comes from the vertex colour (sRGB), so a whole person is one mesh and one draw call and
// every character shares this material. Lambert lighting with the sun (and its shadows), street lights, ambient
// and fog, like the city. With _Studio = 1 it uses a fixed key and fill light instead and ignores shadows and fog,
// for the character creator and the ID card portraits (they look the same at any time of day).
Shader "CityGame/Character"
{
    Properties
    {
        [HideInInspector] _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Studio ("Studio light (0 or 1)", Range(0, 1)) = 0
        [HideInInspector] _Fade ("Fade (1 = fully drawn)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Studio;
            half _Fade;
        CBUFFER_END

        // Fading people in and out at the edge of the view: a fixed screen pattern drops pixels, no transparency needed.
        void FadeClip(float4 positionCS)
        {
            if (_Fade < 0.999h)
            {
                uint2 p = uint2(positionCS.xy) & 3u;
                const float pattern[16] = { 0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0 };
                clip(_Fade - (pattern[p.y * 4u + p.x] + 0.5) / 16.0);
            }
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                half4 c = input.color;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                c.rgb = SRGBToLinear(c.rgb);
                #endif
                output.color = half4(c.rgb * _Tint.rgb, 1.0h);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                FadeClip(input.positionCS);
                half3 n = normalize(input.normalWS);
                if (_Studio > 0.5h)
                {
                    // Key light from the upper front left, a soft fill from the right, a little light from below.
                    half3 key = normalize(half3(-0.45h, 0.65h, 0.62h));
                    half3 fill = normalize(half3(0.7h, 0.2h, 0.5h));
                    half light = 0.36h + 0.62h * saturate(dot(n, key)) + 0.22h * saturate(dot(n, fill)) + 0.08h * saturate(-n.y);
                    return half4(input.color.rgb * light, 1.0h);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light sun = GetMainLight(shadowCoord);
                half3 lit = SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation);

                #if defined(_ADDITIONAL_LIGHTS)
                // High draws with Forward+, where a pixel finds its lights by its place on the screen.
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light extra = GetAdditionalLight(lightIndex, input.positionWS);
                    lit += extra.color * (saturate(dot(n, extra.direction)) * extra.distanceAttenuation);
                LIGHT_LOOP_END
                #endif

                // A little extra light so faces stay readable at night and with the sun behind them.
                lit += half3(0.07h, 0.07h, 0.08h);
                half3 color = input.color.rgb * lit * 0.96h;
                color = MixFog(color, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 ShadowFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                FadeClip(positionCS);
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

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                FadeClip(positionCS);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
