// What lies on the water: foam of wakes (_Mode 0), drops of splashes (1) and the streaks of lamps (2). Drawn over the water, colours already
// multiplied by alpha, so one blend mode does for foam and for light.
Shader "CityGame/WaterFoam"
{
    Properties
    {
        _NormalMap ("Waves", 2D) = "bump" {}
        _Mode ("0 wake, 1 drop, 2 lamp", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "Foam"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -3, -3

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _NormalMap_ST;
                float _Mode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : TEXCOORD2;
                half3 light : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.color = input.color;
                Light sun = GetMainLight();
                output.light = SampleSH(half3(0, 1, 0)) + sun.color * saturate(sun.direction.y);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half across = abs(input.uv.x * 2.0h - 1.0h);
                half alpha;
                half3 color;
                if (_Mode < 0.5)
                {
                    // The two arms of the wake and the churned water between them, broken up more the older it is.
                    half rough = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.positionWS.xz * 0.45 + _Time.y * 0.015).x;
                    half fine = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.positionWS.zx * 1.3).y;
                    half foam = saturate((rough * 0.55h + fine * 0.45h - 0.5h) * 3.4h + 0.5h);
                    half arms = saturate(1.0h - abs(across - 0.84h + (rough - 0.5h) * 0.35h) / 0.15h);
                    half middle = saturate(1.0h - across * 1.7h) * input.color.a;
                    half broken = smoothstep(0.72h - 0.5h * input.color.a, 0.95h - 0.35h * input.color.a, foam);
                    alpha = saturate(arms * 0.85h + middle * 0.8h) * broken * input.color.a;
                    color = input.light * 0.85h;
                }
                else if (_Mode < 1.5)
                {
                    half2 d = input.uv * 2.0h - 1.0h;
                    alpha = saturate(1.0h - dot(d, d)) * input.color.a * 0.75h;
                    color = input.light * 0.95h;
                }
                else
                {
                    // Broken by the small waves, softest at the ends.
                    half wave = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.positionWS.xz * 0.35 + _Time.y * float2(0.03, 0.021)).x;
                    half ends = saturate(input.uv.y * (1.0h - input.uv.y) * 4.0h);
                    half fine2 = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.positionWS.xz * 1.3 - _Time.y * float2(0.05, 0.03)).y;
                    half shift = (wave - 0.5h) * 2.2h + (fine2 - 0.5h) * 1.4h;
                    half line_ = saturate(1.0h - abs(input.uv.x * 2.0h - 1.0h + shift));
                    half glow = line_ * line_ * ends * smoothstep(0.42h, 0.66h, wave * 0.5h + fine2 * 0.5h) * input.color.a;
                    half3 shine = MixFogColor(input.color.rgb * glow * 0.2h, half3(0, 0, 0), ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                    return half4(shine, 0.0h);
                }
                color = MixFog(color, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
