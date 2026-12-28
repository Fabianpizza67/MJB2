// Paints volumetric clouds into a round picture of the whole sky. CloudDome.cs draws a small strip per frame, so the cost is always the same.
// Result: r light of the sun, g light of the sky, b how far away, a how much of the sky is covered.
Shader "Hidden/CityGame/Clouds"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Cloud shapes", 3D) = "" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE3D(_Noise);
            SAMPLER(sampler_Noise);
            // x cover 0..1, y steps, z steps to the sun, w density
            float4 _CloudShape;
            float4 _CloudSun;
            float4 _CloudBlown;

            #define LOW 1100.0
            #define HIGH 2300.0

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings o;
                float2 p = float2((id << 1) & 2, id & 2);
                o.positionCS = float4(p * 2.0 - 1.0, 0.0, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                p.y = 1.0 - p.y;
                #endif
                o.uv = p;
                return o;
            }

            float Density(float3 p, bool fine)
            {
                float high = saturate((p.y - LOW) / (HIGH - LOW));
                float3 q = p;
                q.xz += _CloudBlown.xy;
                // Where the clouds are, and how tall each may grow.
                float2 where = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, float3(q.xz / 21000.0, 0.37).xzy, 0).rg;
                float many = lerp(0.36, 0.95, _CloudShape.x);
                float field = saturate((where.r * 0.75 + where.g * 0.25 - (1.0 - many)) / 0.36);
                float top = lerp(0.30, 1.0, saturate(field * 0.9 + _CloudShape.x * 0.4));
                float form = smoothstep(0.0, 0.10, high) * smoothstep(top, top * 0.45, high);
                float base = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, q / 3900.0, 0).r;
                float d = saturate(base * 0.95 - (1.0 - field * form) * 0.72);
                [branch] if (fine && d > 0.0)
                {
                    float small = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, q / 820.0 + float3(0.0, _CloudBlown.z, 0.0), 0).g;
                    d = saturate(d - (1.0 - small) * 0.17);
                }
                return d * _CloudShape.w;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r = dot(p, p);
                float3 d = float3(2.0 * p.x, 1.0 - r, 2.0 * p.y) / (1.0 + r);
                if (d.y < 0.012)
                {
                    return float4(0, 0, 1, 0);
                }
                float from = LOW / d.y;
                float to = HIGH / d.y;
                // Looking along the layer the way through it is very long: only its first part matters.
                to = min(to, from + 9000.0);
                int steps = (int)_CloudShape.y;
                float size = (to - from) / steps;
                float jitter = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));
                float t = from + size * jitter;
                float3 sun = normalize(float3(_CloudSun.x, max(_CloudSun.y, 0.22), _CloudSun.z));
                float through = 1.0;
                float lit = 0.0;
                float ambient = 0.0;
                float far = 0.0;
                float phase = 0.55 + 0.9 * pow(saturate(dot(d, sun)), 5.0);
                for (int i = 0; i < steps && through > 0.02; i++)
                {
                    float3 at = d * t;
                    float dense = Density(at, true);
                    if (dense > 0.001)
                    {
                        float shade = 0.0;
                        float hop = 60.0;
                        float3 s = at;
                        for (int k = 0; k < (int)_CloudShape.z; k++)
                        {
                            s += sun * hop;
                            shade += Density(s, false) * hop;
                            hop *= 1.7;
                        }
                        float beer = exp(-shade * 0.010) * 0.85 + exp(-shade * 0.0022) * 0.15;
                        float powder = 1.0 - exp(-dense * 60.0) * 0.45;
                        float high = saturate((at.y - LOW) / (HIGH - LOW));
                        float take = 1.0 - exp(-dense * size * 0.018);
                        lit += through * take * beer * powder * phase;
                        ambient += through * take * lerp(0.42, 1.0, high);
                        far += through * take * saturate((t - 2500.0) / 22000.0);
                        through *= 1.0 - take;
                    }
                    t += size;
                }
                // Times how much is covered: so a clear spot counts for nothing where two pictures or two pixels are mixed. The sky divides it out.
                return float4(saturate(lit), saturate(ambient), saturate(far), 1.0 - through);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
