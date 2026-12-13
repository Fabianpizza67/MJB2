// Procedural sky driven by SkyController (day / dusk / night colours, sun direction).
// Simple (_SKY_SIMPLE, Low): only the gradient. Full: gradient, sun disc and glow, moon opposite the sun,
// stars at night and, when _CloudAmount > 0, scrolling clouds from a tiling noise texture.
// The horizon colour equals the fog colour, so far geometry fades straight into the sky.
Shader "CityGame/Sky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.30, 0.50, 0.80, 1)
        _HorizonColor ("Horizon", Color) = (0.70, 0.77, 0.85, 1)
        _GroundColor ("Below horizon", Color) = (0.45, 0.48, 0.52, 1)
        _SunDirection ("Direction to the sun", Vector) = (0, 0.5, 0.86, 0)
        _SunColor ("Sun", Color) = (1, 0.95, 0.85, 1)
        _SunSize ("Sun size", Range(0.995, 0.99995)) = 0.9996
        _MoonColor ("Moon", Color) = (0.75, 0.78, 0.85, 1)
        _Night ("Night amount", Range(0, 1)) = 0
        _CloudTex ("Cloud noise", 2D) = "black" {}
        _CloudAmount ("Cloud amount", Range(0, 1)) = 0.6
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.5
        _CloudColor ("Lit cloud", Color) = (1, 1, 1, 1)
        _CloudSpeed ("Cloud drift", Vector) = (0.004, 0.0015, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _SKY_SIMPLE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                float4 _SunDirection;
                half4 _SunColor;
                float _SunSize;
                half4 _MoonColor;
                half _Night;
                float4 _CloudTex_ST;
                half _CloudAmount;
                half _CloudCover;
                half4 _CloudColor;
                float4 _CloudSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                half h = d.y;
                half3 color = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(h), 0.55h));
                color = h < 0 ? lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-h * 6.0h)) : color;

                #if !defined(_SKY_SIMPLE)
                float3 sunDir = normalize(_SunDirection.xyz);
                float s = dot(d, sunDir);
                half above = saturate(h * 20.0h + 0.3h);

                // Stars: one random star per cell of a direction grid, only at night and above the horizon.
                float3 cell = floor(d * 180.0);
                float star = Hash3(cell);
                float3 centre = (cell + 0.5) / 180.0;
                float spot = saturate(1.0 - length(d - normalize(centre)) * 700.0);
                color += step(0.994, star) * spot * (star - 0.994) * 300.0 * _Night * _Night * saturate(h * 5.0h);

                // Moon, opposite the sun.
                float m = dot(d, -sunDir);
                half moonDisc = smoothstep(0.99955, 0.99975, m);
                color = lerp(color, _MoonColor.rgb, moonDisc * _Night * above);
                color += _MoonColor.rgb * pow(saturate(m), 400.0) * 0.15h * _Night;

                // Sun disc and glow (fades out when the sun is under the horizon).
                half sunUp = saturate(sunDir.y * 8.0h + 0.4h);
                half disc = smoothstep(_SunSize, _SunSize + 0.00015, s);
                half glow = pow(saturate(s), 48.0h) * 0.35h + pow(saturate(s), 6.0h) * 0.12h;
                color += _SunColor.rgb * (disc * 6.0h * above + glow) * sunUp;

                // Clouds on a flat layer above the city.
                if (_CloudAmount > 0.001h && h > 0.0h)
                {
                    float2 uv = d.xz / (d.y + 0.12) * 0.35 + _CloudSpeed.xy * _Time.y;
                    half n = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv).r;
                    half cover = smoothstep(1.0h - _CloudCover, 1.0h - _CloudCover + 0.35h, n) * saturate(h * 6.0h) * _CloudAmount;
                    half3 lit = _CloudColor.rgb * (0.75h + 0.25h * pow(saturate(s), 4.0h));
                    color = lerp(color, lit, cover);
                }
                #endif

                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
