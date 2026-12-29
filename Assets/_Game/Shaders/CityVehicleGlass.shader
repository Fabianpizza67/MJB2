// Car glass: a see-through tint with a sky reflection that grows at grazing angles. One transparent pass, no shadows, no depth write.
// _BROKEN (only on cars with damaged windows): every pane has its own condition in _PaneA and _PaneB (1 whole, below 1 cracks, 0 smashed). Cracks run out
// from one point; the pieces between them fall out one after another, and a smashed pane only keeps some teeth along its frame. What fell out is
// really gone: nothing is drawn there. The mesh gives the place on the pane in metres (from its middle), its number, and the distance to its four edges.
Shader "CityGame/VehicleGlass"
{
    Properties
    {
        _Tint ("Tint (alpha = opacity)", Color) = (0.12, 0.16, 0.18, 0.45)
        [Toggle(_BROKEN)] _Crack ("Broken", Float) = 0
        _PaneA ("Windscreen, rear, front left, rear left", Vector) = (1, 1, 1, 1)
        _PaneB ("Front right, rear right, seed", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _PaneA;
            float4 _PaneB;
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
            #pragma shader_feature_local _BROKEN
            #pragma multi_compile_fragment _ _CAR_GLOSS
            #pragma target 3.5

            #if defined(_CAR_GLOSS)
            #include "CityPbr.hlsl"
            #else
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #if defined(_BROKEN)
                float4 pane : TEXCOORD0;
                float4 edges : TEXCOORD1;
                #endif
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                #if defined(_BROKEN)
                float3 pane : TEXCOORD2;
                float4 edges : TEXCOORD3;
                #endif
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_BROKEN)
                output.pane = input.pane.xyz;
                output.edges = input.edges;
                #endif
                return output;
            }

            #if defined(_BROKEN)
            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030) + 0.37);
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x * 7.13);
            }

            // How much of a crack line is here (0..1). Takes away the pixel where the glass is gone.
            half Broken(float3 pane, float4 edges)
            {
                int number = (int)(pane.z + 0.5);
                float pixel = max(fwidth(pane.x), fwidth(pane.y)) + 0.00005;
                float whole = number < 4 ? _PaneA[number] : _PaneB[number - 4];
                if (whole > 0.995)
                {
                    return 0.0h;
                }
                float seed = _PaneB.z * 17.0 + number * 7.0;
                float2 from = (float2(Hash(float2(seed, 1.0)), Hash(float2(seed, 2.0))) - 0.5) * float2(0.36, 0.14);
                float2 p = pane.xy - from;
                float r = max(length(p), 0.0005);

                // Lines from the middle outwards, not quite straight and not evenly spread.
                const float Spokes = 13.0;
                float turn = atan2(p.y, p.x) / 6.2831853 * Spokes + Spokes;
                turn += 0.22 * sin(turn * 2.4 + seed) + 0.05 * sin(r * 17.0 + seed) * saturate(r * 4.0);
                float spoke = floor(turn);
                float at = frac(turn);
                float side = min(at, 1.0 - at);
                float line0 = side / Spokes * 6.2831853 * r;
                float nearest = fmod(at < 0.5 ? spoke : spoke + 1.0, Spokes);

                // Rings in between: every piece has its own, a little closer or farther than the one beside it.
                float cell = fmod(spoke, Spokes);
                float ring = sqrt(r * 26.0) + 0.55 * Hash(float2(cell, seed)) + (at - 0.5) * 0.5 * (Hash(float2(cell, seed + 3.0)) - 0.5);
                float band = floor(ring);
                float gap = frac(ring);
                float line1 = min(gap, 1.0 - gap) * 2.0 * sqrt(r / 26.0);
                float edgeRing = gap < 0.5 ? band : band + 1.0;

                float gone = 1.0 - whole;
                float edge = min(min(edges.x, edges.y), min(edges.z, edges.w));
                if (whole < 0.005)
                {
                    // Only teeth along the frame.
                    float along = min(edges.x, edges.z) < min(edges.y, edges.w) ? pane.y : pane.x;
                    float tooth = (along + 3.0) / 0.075;
                    float n = floor(tooth);
                    float tall = Hash(float2(n, seed + 5.0));
                    float tip = 0.25 + 0.5 * Hash(float2(n, seed + 6.0));
                    float f = frac(tooth);
                    float shape = f < tip ? f / tip : (1.0 - f) / (1.0 - tip);
                    float left = 0.008 + 0.085 * tall * tall * shape - edge;
                    clip(left);
                    return saturate(1.0 - left / max(0.0025, pixel));
                }
                // The pieces around the middle fall out first.
                float open = max(0.0, 0.62 - whole) * 0.62;
                float middle = pow(band + 0.5, 2.0) / 26.0;
                bool out0 = open > 0.0 && middle < open * (0.55 + 0.9 * Hash(float2(cell + band * 13.0, seed + 9.0))) && edge > 0.004;
                clip(out0 ? -1.0 : 1.0);

                float reach = gone * (0.35 + 1.5 * Hash(float2(nearest, seed + 4.0)));
                float wide = max(0.0011, pixel * 0.55);
                float strong = min(1.0, 0.0011 / (pixel * 0.55) + 0.25);
                half spokes = r < reach ? 1.0 - smoothstep(wide * 0.5, wide * 1.5, line0) : 0.0;
                half rings = Hash(float2(cell + edgeRing * 5.0, seed + 8.0)) < gone * 1.25 - r * 0.6 ? 1.0 - smoothstep(wide * 0.5, wide * 1.5, line1) : 0.0;
                // Crushed white where it was hit.
                half crushed = saturate(1.0 - r / (0.02 + 0.03 * gone)) * 0.6h;
                return saturate(max(max(spokes, rings * 0.8h) * strong, crushed));
            }
            #endif

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(input.normalWS) * (front ? 1.0h : -1.0h);
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fresnel = pow(1.0h - saturate(dot(n, viewDir)), 3.0h);
                #if defined(_CAR_GLOSS)
                // High and Ultra: clear tinted glass that mirrors the sky and what is around, most of all at a flat angle.
                half3 way = reflect(-viewDir, n);
                half3 seen = lerp(CitySky(float3(way.x, abs(way.y), way.z)), unity_AmbientGround.rgb * 0.5h, saturate(0.3h - way.y * 2.0h) * 0.7h);
                half4 near = CityMirrorOf(input.positionWS + n * 0.02, way, input.positionCS.xy, 0.4);
                seen = lerp(seen, near.rgb, near.a * 0.85h);
                half mirror = 0.05h + 0.75h * pow(1.0h - saturate(dot(n, viewDir)), 4.0h);
                // Dark windows of a garage really cover what is behind them.
                half cover = _Tint.a * (0.75h + 0.25h * saturate(_Tint.a * 2.0h - 1.0h));
                half alpha = saturate(cover + mirror);
                half3 color = (_Tint.rgb * SampleSH(half3(0.0h, 1.0h, 0.0h)) * cover + seen * mirror) / max(alpha, 0.01h);
                #else
                half3 reflection = GlossyEnvironmentReflection(reflect(-viewDir, n), 0.08h, 1.0h);
                half3 color = _Tint.rgb + reflection * (0.12h + 0.6h * fresnel);
                half alpha = saturate(_Tint.a + fresnel * 0.35h);
                #endif
                #if defined(_BROKEN)
                half crack = Broken(input.pane, input.edges);
                half3 bright = (SampleSH(n) + GetMainLight().color * 0.35h) * 0.75h;
                color = lerp(color, bright, crack);
                alpha = lerp(alpha, 0.9h, crack);
                #endif
                color = MixFog(color, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
