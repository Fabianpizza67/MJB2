// Low-quality scenery shader: the colour comes from the vertex colour (sRGB), so every plain-colour material
// of a merge cell can be drawn in one call. Lambert lighting with the main light (and its shadows),
// per-pixel additional lights (street lights), ambient from the spherical harmonics, and fog.
Shader "CityGame/VertexColorLit"
{
    Properties
    {
        [HideInInspector] _Tint ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
        CBUFFER_END
        // Set by WetSurfaces (0 dry .. 1 soaked); a global, so the SRP batcher is not affected.
        half _CityWetness;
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
            // Low: the sums that hardly change over a surface are done per corner. See QualityMaterials.
            #pragma multi_compile _ _CITY_LIGHT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CityLight.hlsl"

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
                #if defined(_CITY_LIGHT)
                half3 ambient : TEXCOORD3;
                float depth : TEXCOORD4;
                #endif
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
                // Vertex alpha marks roads and pavements: they darken slightly with the global wetness.
                half wet = c.a * _CityWetness;
                output.color = half4(c.rgb * _Tint.rgb * (1.0h - 0.14h * wet), 1.0h);
                #if defined(_CITY_LIGHT)
                output.ambient = CityAmbient(output.normalWS);
                output.depth = output.positionCS.w;
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(_CITY_LIGHT)
                return half4(CityFog(input.color.rgb * CityLight(input.positionWS, input.normalWS, input.ambient, input.depth) + max(input.ambient * CITY_HAZE, CITY_NIGHT), input.depth), 1.0h);
                #else
                half3 n = normalize(input.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light sun = GetMainLight(shadowCoord);
                half3 light = SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation);

                #if defined(_ADDITIONAL_LIGHTS)
                // High draws with Forward+, where a pixel finds its lights by its place on the screen.
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light extra = GetAdditionalLight(lightIndex, input.positionWS);
                    light += extra.color * (saturate(dot(n, extra.direction)) * extra.distanceAttenuation);
                LIGHT_LOOP_END
                #endif

                // 0.96: the diffuse part URP Lit keeps for a non-metal surface.
                half3 color = input.color.rgb * light * 0.96h;
                // Rough sky reflection as URP Lit adds it for a matte non-metal (stronger at grazing angles).
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fresnel = pow(1.0h - saturate(dot(n, viewDir)), 4.0h);
                color += GlossyEnvironmentReflection(reflect(-viewDir, n), 0.9h, 1.0h) * (0.04h + 0.1h * fresnel);
                // Fog per pixel: merged meshes have very long triangles, so per-vertex fog would smear far fog
                // into the foreground.
                color = MixFog(color, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                return half4(color, 1.0h);
                #endif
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

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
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
