// A flat picture in a room: a poster, a rug, or the screen of a television. The light of the room is in the vertex colour, as in CityIsland.shader: r is how much
// lamp light falls on it, g is how much it shines by itself. What is see-through in the picture shows the paper.
Shader "CityGame/Picture"
{
    Properties
    {
        [MainTexture] _MainTex ("Picture", 2D) = "grey" {}
        _Paper ("Paper", Color) = (0.94, 0.93, 0.9, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Paper;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            // Lies on a wall or a floor: always just in front of it.
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma target 3.5

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvFog : TEXCOORD0;
                half2 light : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uvFog = float3(input.uv, ComputeFogFactor(output.positionCS.z));
                output.light = input.color.rg;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 dot4 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uvFog.xy);
                half3 base = lerp(_Paper.rgb, dot4.rgb, dot4.a);
                half level = input.light.r;
                half3 room = base * level * lerp(half3(0.94h, 0.93h, 0.95h), half3(1.10h, 0.95h, 0.76h), saturate(level * 1.5h - 0.25h));
                half3 color = lerp(room, dot4.rgb * 0.95h, input.light.g);
                return half4(MixFog(color, input.uvFog.z), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
