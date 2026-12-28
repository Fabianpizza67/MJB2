// Blades of grass that stand up from the lawns and meadows close to the player, on High and Ultra. The ground is drawn a number of times (one
// instanced call), each time a little higher, and only where a blade reaches that height. Drawn by GrassField.cs.
Shader "CityGame/Lawn"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "CityPbr.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // x layers, y how far it grows, z height in metres.
            float4 _CityLawn;
            // 1 for the coast, where uv.y says how much sand there is.
            float _CityShore;
            // Set by TreeField: x and z the way of the wind times its strength in metres, w the time.
            float4 _CityTreeWind;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 at : TEXCOORD1; // the place on the ground, and in w how high this layer is (0..1)
                float sand : TEXCOORD3;
                half3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float high = 1.0;
                #if defined(UNITY_INSTANCING_ENABLED)
                high = (unity_InstanceID + 1.0) / max(_CityLawn.x, 1.0);
                #endif
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.at = float4(world, high);
                output.sand = input.uv.y * _CityShore;
                world.y += high * _CityLawn.z;
                output.positionWS = world;
                output.positionCS = TransformWorldToHClip(world);
                // Only on ground, not on the sides of it.
                output.positionCS = output.normalWS.y > 0.6h ? output.positionCS : float4(2, 2, 2, 1);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float away = distance(input.positionWS, _WorldSpaceCameraPos);
                float near = 1.0 - away / _CityLawn.y;
                clip(near);
                // Is the ground under this blade seen by the eye, or does a road, a floor or a kerb lie on it?
                float4 under = TransformWorldToHClip(input.at.xyz);
                float2 screen = under.xy / under.w * float2(0.5, 0.5 * _ProjectionParams.x) + 0.5;
                float before = under.w - LinearEyeDepth(SampleSceneDepth(saturate(screen)), _ZBufferParams);
                // Is the ground just outside the picture, then nobody can tell what lies on it: no blade there. Only the tips along the edge go.
                clip(all(screen == saturate(screen)) ? 1.0 : -1.0);
                clip(0.012 + away * 0.0015 - before);
                float2 place = input.at.xz;
                float high = input.at.w;
                // The wind goes over the field in waves and bends the tips.
                float2 way = _CityTreeWind.xz;
                float gust = sin(dot(place, float2(0.9, 0.6)) - _CityTreeWind.w * 2.1) * 0.6 + sin(dot(place, float2(-0.4, 1.7)) + _CityTreeWind.w * 3.3) * 0.4;
                float2 lean = (way * (0.7 + 0.5 * gust) * 0.35 + (CityNoise2(place * 2.3).xy - 0.5) * 0.05) * high * high;
                float2 at = place - lean;
                // Long and short patches.
                float patch = 0.45 + 0.75 * CityNoise2(at * 1.1 + 4.0).x * (0.6 + 0.8 * CityNoise2(at * 0.21).x);
                patch *= 1.0 - (float)smoothstep(0.30, 0.46, input.sand * 1.7 + (CityNoise2(place * 0.21).x * 0.45 + CityNoise2(place * 0.83 + 4.0).x * 0.35 + CityNoise2(place * 3.7 + 9.0).x * 0.20 - 0.5) * 0.85);
                // Turned and bent, so that nobody sees rows.
                float2 p = float2(dot(at, float2(0.839, 0.545)), dot(at, float2(-0.545, 0.839))) * 62.0 + (CityNoise2(place * 1.9).xy - 0.5) * 9.0;
                // Far away blades that are smaller than a pixel become thicker ones, a mix of both in between.
                float small = max(max(abs(ddx(p.x)), abs(ddy(p.x))), max(abs(ddx(p.y)), abs(ddy(p.y))));
                p *= exp2(-floor(max(0.0, log2(max(small, 0.001) * 1.6)) + CityHash(input.positionCS.xy)));
                float2 cell = floor(p);
                float own = CityHash(cell);
                float tall = patch * (0.45 + 0.65 * own) * saturate(near * 2.5);
                float left = 1.0 - high / max(tall, 0.001);
                clip(left);
                float2 from = frac(p) - 0.5 - (float2(CityHash(cell + 7.7), own) - 0.5) * 0.5;
                // Wider when it is so far away that a blade is less than a pixel.
                float r = (0.10 + 0.36 * left) * (1.0 + away * 0.05);
                clip(r - length(from));

                half3 colour = CityGrassColour(place);
                CitySurface s = (CitySurface)0;
                s.albedo = colour * (half)(lerp(0.62, 1.55, high) * (0.8 + 0.4 * own)) * half3(1.0h + 0.25h * (half)high, 1.0h, 0.9h);
                s.normal = normalize(input.normalWS + half3((half)from.x, 0.0h, (half)from.y) * 0.9h);
                s.smooth = 0.12h + 0.25h * _CityWetness;
                s.occlusion = (half)lerp(0.55, 1.0, high);
                half3 lit = CityLit(s, input.positionWS, input.positionCS);
                return half4(CityHaze(lit, input.positionWS, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z)), 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
