// Car glass: a see-through tint with a sky reflection that grows at grazing angles. One transparent pass, no
// shadows, no depth write. _Crack (0..1) makes broken glass milky and less see-through without a texture.
Shader "CityGame/VehicleGlass"
{
    Properties
    {
        _Tint ("Tint (alpha = opacity)", Color) = (0.12, 0.16, 0.18, 0.45)
        _Crack ("Broken", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Crack;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(input.normalWS) * (front ? 1.0h : -1.0h);
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fresnel = pow(1.0h - saturate(dot(n, viewDir)), 3.0h);
                half3 reflection = GlossyEnvironmentReflection(reflect(-viewDir, n), lerp(0.08h, 0.7h, _Crack), 1.0h);
                Light sun = GetMainLight();
                half3 milk = (SampleSH(n) + sun.color * 0.3h) * 0.55h;
                half3 color = lerp(_Tint.rgb, milk, _Crack * 0.8h) + reflection * (0.12h + 0.6h * fresnel);
                half alpha = saturate(lerp(_Tint.a, 0.85h, _Crack) + fresnel * 0.35h);
                color = MixFog(color, ComputeFogFactor(input.positionCS.z));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
