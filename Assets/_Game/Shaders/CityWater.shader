// Canal water for Medium and High (Low uses a flat colour material).
// Medium: one scrolling normal layer, fake sky reflection (gradient from the sky controller) and a sun glint.
// High (_WATER_HIGH): a second normal layer, darker and slightly see-through edges from the scene depth.
Shader "CityGame/Water"
{
    Properties
    {
        _Color ("Water colour", Color) = (0.06, 0.16, 0.16, 1)
        _NormalMap ("Normal map", 2D) = "bump" {}
        _Scale1 ("Layer 1 scale (per metre)", Float) = 0.18
        _Scale2 ("Layer 2 scale (per metre)", Float) = 0.07
        _Speed1 ("Layer 1 flow", Vector) = (0.020, 0.012, 0, 0)
        _Speed2 ("Layer 2 flow", Vector) = (-0.011, 0.017, 0, 0)
        _Bump ("Wave strength", Range(0, 1)) = 0.35
        _Reflect ("Sky reflection", Range(0, 1)) = 0.8
        _Glint ("Sun glint", Range(0, 4)) = 1.5
        _Alpha ("Open water opacity", Range(0, 1)) = 0.88
        _EdgeDistance ("Edge distance (m)", Float) = 1.2
        _EdgeDark ("Edge darkening", Range(0, 1)) = 0.45
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _WATER_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(_WATER_HIGH)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _NormalMap_ST;
                float _Scale1;
                float _Scale2;
                float4 _Speed1;
                float4 _Speed2;
                half _Bump;
                half _Reflect;
                half _Glint;
                half _Alpha;
                float _EdgeDistance;
                half _EdgeDark;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
            CBUFFER_END

            // Set by SkyController, so the reflection follows the sky and the fog.
            half4 _CitySkyTop;
            half4 _CitySkyHorizon;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.screenPos = ComputeScreenPos(p.positionCS);
                return output;
            }

            half3 SampleWave(float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 xz = input.positionWS.xz;
                half3 n = SampleWave(xz * _Scale1 + _Speed1.xy * t);
                #if defined(_WATER_HIGH)
                half3 n2 = SampleWave(xz * _Scale2 + _Speed2.xy * t);
                n = half3(n.xy + n2.xy, n.z * n2.z);
                #endif
                half3 normalWS = normalize(half3(n.x * _Bump, 1.0h, n.y * _Bump));

                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                half nv = saturate(dot(normalWS, viewDir));
                half fresnel = 0.03h + 0.6h * pow(1.0h - nv, 5.0h);

                float3 r = reflect(-viewDir, normalWS);
                // Reflections on canal water are dim: the far quay and houses block most of the bright horizon.
                half3 sky = lerp(_CitySkyHorizon.rgb, _CitySkyTop.rgb, saturate(r.y * 1.5h)) * 0.55h;

                Light sun = GetMainLight();
                half3 ambient = SampleSH(half3(0, 1, 0));
                half3 body = _Color.rgb * (ambient + sun.color * saturate(sun.direction.y) * 0.35h);
                half3 color = lerp(body, sky, saturate(fresnel * _Reflect + 0.05h));
                half glint = pow(saturate(dot(r, sun.direction)), 300.0h) * _Glint;
                color += sun.color * glint;

                half alpha = 1.0h;
                #if defined(_WATER_HIGH)
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float surfaceDepth = input.screenPos.w;
                half edge = saturate((sceneDepth - surfaceDepth) / _EdgeDistance);
                color *= lerp(1.0h - _EdgeDark, 1.0h, edge);
                alpha = lerp(_Alpha * 0.8h, _Alpha, edge);
                alpha = saturate(alpha + fresnel * 0.3h);
                #endif

                // Fog per pixel: canal surfaces are long quads, per-vertex fog would smear.
                color = MixFog(color, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
