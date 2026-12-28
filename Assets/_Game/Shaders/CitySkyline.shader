// The far city across the water, on Medium and up: storeys and windows on plain blocks, some of them lit at night, and the haze in between.
Shader "CityGame/Skyline"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.5, 0.53, 0.58, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "CityPbr.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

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
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                float along = abs(n.x) > 0.5h ? input.positionWS.z : input.positionWS.x;
                // Colours change from house to house: brick, sand and grey.
                float part = CityHash(float2(floor(along / 11.0), floor(input.positionWS.z / 14.0)));
                half3 wall = lerp(lerp(half3(0.30h, 0.17h, 0.12h), half3(0.46h, 0.39h, 0.30h), (half)saturate(part * 2.0)), half3(0.34h, 0.35h, 0.37h), (half)saturate(part * 2.0 - 1.0));
                float2 at = float2(along / 2.7, input.positionWS.y / 3.1);
                float2 cell = floor(at);
                float2 f = frac(at);
                float2 wide = max(fwidth(at), 0.001);
                float2 hole = smoothstep(0.24 - wide, 0.24 + wide, f) * (1.0 - smoothstep(0.76 - wide, 0.76 + wide, f));
                // Too small to see: the average instead of a flicker.
                half pane = (half)lerp(hole.x * hole.y, 0.27, saturate(max(wide.x, wide.y) * 1.6 - 0.5)) * step(abs(n.y), 0.5h);
                Light sun = GetMainLight();
                half3 light = SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * (1.0h - 0.8h * _CityClouds.x));
                half3 color = lerp(wall, half3(0.05h, 0.06h, 0.07h), pane * 0.85h) * light;
                color += pane * 0.25h * CitySky(normalize(reflect(input.positionWS - _WorldSpaceCameraPos, n) + float3(0, 20, 0))) * (1.0h - _CityNight);
                half lit = step(CityHash(cell + floor(input.positionWS.z / 14.0) * 3.7), 0.30) * _CityNight;
                color += half3(1.0h, 0.62h, 0.30h) * (pane * lit * 0.8h);
                color = CityHaze(color, input.positionWS, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                // It is kilometres away, whatever the map says.
                float3 d = input.positionWS - _WorldSpaceCameraPos;
                color = lerp(color, CitySky(normalize(float3(d.x, 0.02, d.z))), 0.45h * (1.0h - 0.6h * _CityNight));
                return half4(color, 1.0h);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
