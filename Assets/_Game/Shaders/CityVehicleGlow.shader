// The soft glow round car lamps and the light of head lamps on the road where a car has no real light. Only adds light, writes no depth.
// The texture coordinates come from CarGlowMeshes: xy = place in the glow, z = radius of a glow that faces the viewer (0 = lies flat on
// the road), w = metres it is pulled towards the viewer. _CarGlow: x = strength round the lamps, y = strength on the road (night).
Shader "CityGame/VehicleGlow"
{
    Properties
    {
        _Strength ("Strength", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
            CBUFFER_END
            float4 _CarGlow;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 place : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 place : TEXCOORD0;
                half3 color : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 at = TransformObjectToWorld(input.positionOS.xyz);
                float3 toEye = _WorldSpaceCameraPos - at;
                float far = max(length(toEye), 0.01);
                toEye /= far;
                half strength = _CarGlow.y * 0.55h;
                if (input.place.z > 0.0)
                {
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;
                    at += (right * input.place.x + up * input.place.y) * input.place.z;
                    // Seen from the side a lamp glows less, from behind not at all.
                    strength = _CarGlow.x * smoothstep(-0.05, 0.7, dot(TransformObjectToWorldNormal(input.normalOS), toEye));
                }
                at += toEye * min(input.place.w, far * 0.4);
                output.positionCS = TransformWorldToHClip(at);
                output.place = input.place.xyz;
                half3 colour = input.color.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                colour = SRGBToLinear(colour);
                #endif
                output.color = colour * (strength * _Strength * ComputeFogIntensity(ComputeFogFactor(output.positionCS.z)));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half glow;
                if (input.place.z > 0.0)
                {
                    half inside = saturate(1.0h - length(input.place.xy));
                    glow = inside * inside * inside;
                }
                else
                {
                    half side = saturate(1.0h - input.place.x * input.place.x);
                    half away = 1.0h - input.place.y;
                    glow = side * side * smoothstep(0.0h, 0.16h, input.place.y) * away * away;
                }
                return half4(input.color * glow, 0.0h);
            }
            ENDHLSL
        }
    }
}
