// Trees, drawn instanced by TreeField. The mesh holds light and dark for leaves (vertex alpha 1) and the colour of wood (alpha 0); the
// season gives the colour and the amount of leaves. Every tree differs a little by its place. Wind moves the crown.
Shader "CityGame/Tree"
{
    Properties
    {
        _LeafA ("Leaf colour A (sRGB)", Vector) = (0.33, 0.45, 0.19, 1)
        _LeafB ("Leaf colour B (sRGB)", Vector) = (0.38, 0.52, 0.22, 1)
        _Fullness ("Leaves on the tree", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _LeafA;
            float4 _LeafB;
            float _Fullness;
        CBUFFER_END
        // Set by TreeField: x and z the way of the wind times its strength in metres, w the time.
        float4 _CityTreeWind;
        TEXTURE2D(_CityLeafNoise);
        SAMPLER(sampler_CityLeafNoise);

        struct TreeInput
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float4 anchor : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float TreeHash(float2 p)
        {
            return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
        }

        // World position of a corner, with the leaves that have fallen and the wind.
        float3 TreePosition(TreeInput input)
        {
            float3 at = input.positionOS.xyz;
            float2 place = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23);
            float own = TreeHash(place);
            float between = saturate(_Fullness * (1.0 - _Fullness) * 6.0);
            float full = _Fullness + (own - 0.5) * 0.35 * between;
            float there = saturate((full * 1.2 - input.anchor.w) * 5.0);
            at = lerp(input.anchor.xyz, at, input.color.a > 0.5 ? there : 1.0);
            float3 world = TransformObjectToWorld(at);
            float up = saturate(at.y / 8.0);
            float t = _CityTreeWind.w;
            float phase = own * 6.28 + dot(place, float2(0.05, 0.03));
            float sway = 0.55 + sin(t * 1.1 + phase) * 0.6 + sin(t * 2.7 + phase * 1.7) * 0.25;
            float strength = length(_CityTreeWind.xz);
            world.xz += _CityTreeWind.xz * (sway * up * up);
            float flutter = sin(t * 5.3 + dot(at, float3(4.1, 2.3, 3.7)) + phase);
            world += float3(0.3, 0.6, -0.3) * (flutter * strength * 0.22 * input.color.a * up);
            return world;
        }

        // Bites small pieces out of a bunch, most at its rim, so that you see leaves with dark between them and not a smooth ball.
        void TreeCut(half noise, half facing, half leaf)
        {
            #if defined(_CUT_LEAVES)
            clip(leaf > 0.5h ? noise - 0.27h - 0.45h * saturate(1.0h - facing * 2.2h) : 1.0h);
            #endif
        }

        half TreeNoise(float3 at, half3 n)
        {
            // Laid on from the side it is seen from, so that the spots are not stretched.
            half3 a = abs(n);
            float2 uv = a.y > a.x && a.y > a.z ? at.xz : a.x > a.z ? at.zy : at.xy;
            return SAMPLE_TEXTURE2D(_CityLeafNoise, sampler_CityLeafNoise, uv * 0.42).r;
        }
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
            #pragma multi_compile_local _ _CUT_LEAVES
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
            };

            Varyings Vert(TreeInput input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TreePosition(input);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                float2 place = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23);
                half own = TreeHash(place + 3.7);
                half mixed = saturate(own * 0.7h + frac(input.anchor.w * 7.3) * 0.5h - 0.1h);
                half3 leaf = lerp(_LeafA.rgb, _LeafB.rgb, mixed) * (0.92h + 0.16h * frac(own * 9.1h));
                half3 c = input.color.a > 0.5h ? leaf * input.color.rgb * (1.0h / 0.6h) : input.color.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                c = SRGBToLinear(c);
                #endif
                output.color = half4(c, input.color.a);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half noise = TreeNoise(input.positionOS, n);
                half leaf = input.color.a;
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                TreeCut(noise, saturate(dot(n, viewDir)), leaf);
                half3 base = input.color.rgb * lerp(0.8h + 0.4h * noise, 0.42h + 1.1h * noise, leaf);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                // Leaves let some light through: softer from the side, a little glow against the sun.
                half facing = dot(n, sun.direction);
                half lit = lerp(saturate(facing), saturate(facing * 0.75h + 0.25h), leaf);
                half through = leaf * 0.35h * pow(saturate(dot(-viewDir, sun.direction)), 4.0h);
                half3 light = SampleSH(n) + sun.color * ((lit + through) * sun.shadowAttenuation);

                #if defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light extra = GetAdditionalLight(lightIndex, input.positionWS);
                    light += extra.color * (saturate(dot(n, extra.direction) * 0.8h + 0.2h) * extra.distanceAttenuation);
                LIGHT_LOOP_END
                #endif

                half3 color = MixFog(base * light, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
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
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 ShadowVert(TreeInput input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TreePosition(input);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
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
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _CUT_LEAVES

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 positionOS : TEXCOORD2;
            };

            DepthVaryings DepthVert(TreeInput input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TreePosition(input);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = float4(input.positionOS.xyz, input.color.a);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                TreeCut(TreeNoise(input.positionOS.xyz, input.normalWS), saturate(dot(normalize(input.normalWS), viewDir)), input.positionOS.w);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
