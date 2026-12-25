// Low only: the soft dark spot under people and cars of the town, instead of a real shadow. All of them in one call.
Shader "CityGame/Blob"
{
    Properties
    {
        [HideInInspector] _Tint ("Tint", Color) = (0, 0, 0, 0.4)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 place : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.place = input.positionOS.xz * 2.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // A square with round corners for a car; so small for a person that it does not matter.
                half2 p = input.place * input.place;
                half edge = dot(p, p);
                return half4(_Tint.rgb, _Tint.a * saturate((1.0h - edge) * 1.8h));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
