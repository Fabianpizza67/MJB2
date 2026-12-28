// The windows of the old city on Medium, High and Ultra: a made-up room behind every one, see CityWindow.hlsl. MeshMerger writes for every corner
// its place in the window and the size of the window; a size below zero is the town hall, where you look into the real room.
Shader "CityGame/Window"
{
    Properties
    {
        [NoScaleOffset] _Rooms ("Rooms behind windows", 2DArray) = "" {}
        _BaseColor ("Glass", Color) = (0.06, 0.08, 0.09, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
        CBUFFER_END
        #include "CityPanes.hlsl"

        float3 PaneMiddle(float3 positionWS, float3 n, float4 pane)
        {
            return positionWS - CityRight(n) * ((pane.x - 0.5) * abs(pane.z)) - float3(0, 1, 0) * ((pane.y - 0.5) * pane.w);
        }

        float3 Sunk(float3 positionWS, float3 n, float4 pane)
        {
            float3 away = PaneMiddle(positionWS, n, pane) - _WorldSpaceCameraPos;
            positionWS.y -= pane.z < 0.0 && dot(away, away) < _CitySee.x * _CitySee.x ? 60.0 : 0.0;
            return positionWS;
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "CityPbr.hlsl"
            #include "CityWindow.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 pane : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 pane : TEXCOORD2;
                nointerpolation float3 middle : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 at = TransformObjectToWorld(input.positionOS.xyz);
                output.middle = PaneMiddle(at, output.normalWS, input.pane);
                output.positionWS = Sunk(at, output.normalWS, input.pane);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.pane = input.pane;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                float seed = CityHash(floor(input.middle.xz * 3.0 + 0.5)) + floor(input.middle.y * 2.0 + 0.5) * 0.173;
                half lit = step((half)CityPick(seed, 2.0), 0.56h) * _CityNight;
                half3 flatGlass = _BaseColor.rgb * 0.5h * SampleSH(n) + half3(1.0h, 0.66h, 0.33h) * (lit * (0.35h + 0.3h * (half)CityPick(seed, 9.0)));
                half3 color = CityClosedPane(input.pane.xy, abs(input.pane.zw), input.middle, seed, input.positionWS, input.positionCS, n, flatGlass);
                return half4(CityHaze(color, input.positionWS, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z)), 1.0h);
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

            float4 DepthVert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float4 pane : TEXCOORD1) : SV_POSITION
            {
                return TransformWorldToHClip(Sunk(TransformObjectToWorld(positionOS.xyz), TransformObjectToWorldNormal(normalOS), pane));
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
