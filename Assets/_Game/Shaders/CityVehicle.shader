// Car body shader: colour from the vertex colour (sRGB) so a whole car body is one mesh and one draw call.
// Vertex alpha is the gloss (1 = car paint with a sharp sky reflection and a sun highlight, 0 = matte plastic and
// rubber). _Emission makes the same shader work for lamps: the "on" lamp material only differs in that value.
// Lambert lighting with the main light (and its shadows), additional lights, SH ambient and fog.
Shader "CityGame/Vehicle"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        [HDR] _Emission ("Emission", Color) = (0, 0, 0, 0)
        // How wet this car is when that is something else than the street: after standing indoors. Below 0 it is as wet as the street.
        _OwnWet ("Own wetness", Float) = -1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half4 _Emission;
            half _OwnWet;
        CBUFFER_END
        float4 _CarGlow; // y = night (0..1), set by CarBeams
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma target 3.5
            #pragma multi_compile_fragment _ _CAR_GLOSS
            #pragma multi_compile_fog

            #if defined(_CAR_GLOSS)
            #include "CityPbr.hlsl"
            #else
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #endif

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
                output.color = half4(c.rgb * _Tint.rgb, c.a);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                #if defined(_CAR_GLOSS)
                // High and Ultra: paint under clear lacquer. It mirrors the sky, the street and the houses that are in the picture, by day and by night.
                CitySurface s = (CitySurface)0;
                s.albedo = input.color.rgb * lerp(1.0h, 0.80h, saturate(dot(input.color.rgb, half3(0.3h, 0.6h, 0.1h))));
                s.normal = n;
                s.smooth = lerp(0.28h, 0.93h, input.color.a);
                s.occlusion = 1.0h;
                s.emission = _Emission.rgb;
                s.mirror = input.color.a > 0.7h ? 0.85h : 0.0h;
                // Drops that stand on the paint.
                half wet = _OwnWet < 0.0h ? _CityWetness : _OwnWet;
                [branch] if (wet > 0.05h && n.y > 0.2h && distance(input.positionWS, _WorldSpaceCameraPos) < 12.0)
                {
                    // Along the car, so they do not swim over it when it drives.
                    float2 on = TransformWorldToObject(input.positionWS).xz;
                    half2 bead = half2((half)CityNoise2(on * 95.0).x, (half)CityNoise2(on * 95.0 + 41.0).x) - 0.5h;
                    s.normal = normalize(n + half3(bead.x, 0.0h, bead.y) * (0.16h * wet));
                }
                half3 paint = CityLit(s, input.positionWS, input.positionCS);
                return half4(CityHaze(paint, input.positionWS, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z)), 1.0h);
                #else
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

                half gloss = input.color.a;
                half3 color = input.color.rgb * light * 0.96h;
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fresnel = pow(1.0h - saturate(dot(n, viewDir)), 4.0h);
                // Paint gets the sky along its edges and a small sun highlight; plastic and rubber stay matte.
                // Low and Medium: the light of the sky along the edges, without reading a reflection picture.
                color += SampleSH(half3(0.0h, 1.0h, 0.0h)) * ((0.02h + 0.4h * gloss) * fresnel);
                half3 h = normalize(sun.direction + viewDir);
                color += sun.color * (pow(saturate(dot(n, h)), 90.0h) * 0.6h * gloss * sun.shadowAttenuation);
                color += _Emission.rgb;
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
