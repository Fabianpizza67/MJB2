// The glass of a window you can really look through: only what it mirrors, and a breath of grey. Drawn from the second part of the meshes of
// CityMesh, close by only; far away the closed pane of CityIsland is there instead.
Shader "CityGame/Pane"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "CityPbr.hlsl"
            #include "CityPanes.hlsl"
            #include "CityWindow.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 pane : TEXCOORD1;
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
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = CitySink(TransformObjectToWorld(input.positionOS.xyz), output.normalWS, input.uv.x, input.pane, true);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(input.normalWS) * (front ? 1.0h : -1.0h);
                half3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 outside = SampleSH(n);
                half4 shine = CityGlassShine(input.positionWS, input.positionCS, n, v, outside);
                // From inside the room behind you is mirrored, not the sky.
                shine.rgb *= front ? 1.0h : 0.35h;
                half3 color = CityHaze(shine.rgb, input.positionWS, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                return half4(color, saturate(shine.a + 0.04h));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
