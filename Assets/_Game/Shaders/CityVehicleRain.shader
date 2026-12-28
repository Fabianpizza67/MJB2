// Rain on the inside view of a windscreen, for the car the player sits in only. The texture coordinates are metres on the glass. Drops
// appear one by one in a fixed pattern, and where a wiper passed they start again: the time since the last pass is worked out from the
// movement of the wipers, so nothing has to be remembered in a texture. Without _RAIN_DROPS (Low) it is only a thin wet film.
Shader "CityGame/VehicleRain"
{
    Properties
    {
        _Film ("Wet film", Range(0, 0.4)) = 0.1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }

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
            #pragma multi_compile_fragment _ _RAIN_DROPS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CityAir.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Film;
            CBUFFER_END
            float _RainOnGlass;
            float4 _Wiper;      // seconds into this wipe, seconds for one way, seconds between two wipes, seconds since the wipers lay down
            float4 _WiperShape; // x of the two pivots, length, height of the glass

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 light : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.light = SampleSH(half3(0, 1, 0)) + GetMainLight().color * 0.15h;
                return output;
            }

            float Passed(float u)
            {
                // The arm moves like a cosine: when was it last at this part of its way, up or down?
                float way = acos(clamp(1.0 - 2.0 * u, -1.0, 1.0)) / PI * _Wiper.y;
                float up = _Wiper.x - way;
                float down = _Wiper.x - (2.0 * _Wiper.y - way);
                up += up < 0.0 ? _Wiper.z : 0.0;
                down += down < 0.0 ? _Wiper.z : 0.0;
                return min(up, down) + _Wiper.w;
            }

            // Seconds since a wiper wiped this place; large where no wiper comes.
            float SinceWiped(float2 at)
            {
                float since = 1000.0;
                for (int i = 0; i < 2; i++)
                {
                    float2 d = at - float2(i == 0 ? _WiperShape.x : _WiperShape.y, 0.015);
                    float r = length(d);
                    float degrees = atan2(d.x, max(d.y, 1e-4)) * 57.29578;
                    if (r < _WiperShape.z && r > _WiperShape.z * 0.14 && degrees > 4.0 && degrees < 88.0)
                    {
                        since = min(since, Passed(saturate((86.0 - degrees) / 82.0)));
                    }
                }
                return since;
            }

            float3 Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yxz + 33.33);
                return frac((q.xxy + q.yzz) * q.zyx);
            }

            // One layer of drops: x how much of a drop is here, y how lit it is (dark rim above, light below).
            half2 Drops(float2 at, float perMetre, float since, float refill)
            {
                float2 cell = floor(at * perMetre);
                float3 h = Hash(cell);
                float2 local = frac(at * perMetre) - 0.5 - (h.xy - 0.5) * 0.5;
                float there = saturate((since / refill - h.z) * 6.0) * step(h.x, 0.35 + 0.6 * _RainOnGlass);
                float size = (0.12 + 0.2 * h.y) * there;
                float d = length(local);
                half body = smoothstep(size, size * 0.75, d) * step(0.01, there);
                return half2(body, body * saturate(0.5 - local.y / max(size, 0.001) * 0.6));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float since = SinceWiped(input.uv);
                half wet = _RainOnGlass * saturate(since * 0.8);
                half alpha = _Film * wet;
                half3 color = input.light * 0.7h;
                #if defined(_RAIN_DROPS)
                    half2 big = Drops(input.uv, 34.0, since, 5.0);
                    half2 small = Drops(input.uv + 3.7, 85.0, since, 2.5);
                    // A few drops run down.
                    float lane = floor(input.uv.x * 16.0);
                    float3 h = Hash(float2(lane, 7.0));
                    float run = frac(input.uv.y * 0.9 + _Time.y * (0.05 + 0.12 * h.x) + h.y);
                    float wobble = sin(input.uv.y * 40.0 + h.z * 6.0) * 0.004;
                    half trail = smoothstep(0.0045, 0.002, abs(frac(input.uv.x * 16.0) / 16.0 - 0.031 + wobble)) * smoothstep(0.75, 1.0, run) * step(0.55, h.z) * saturate(since * 0.3);
                    half body = max(max(big.x, small.x * 0.7h), trail);
                    half lit = max(max(big.y, small.y * 0.7h), trail * 0.5h);
                    // A drop is a lens that shows the world upside down: the bright sky below, the dark street above.
                    half3 lens = lerp(input.light * 0.10h, CitySky(float3(0, 0.25, 1)) * 0.95h, saturate(lit * 1.7h));
                    color = lerp(color, lens, saturate(body * 2.0h));
                    alpha = max(alpha * 0.5h, body * lerp(0.42h, 0.72h, saturate(lit * 1.5h)) * saturate(_RainOnGlass * 1.5));
                #endif
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
