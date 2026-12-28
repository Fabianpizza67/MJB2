// Procedural sky driven by SkyController and CityAtmosphere (day / dusk / night / rain colours, sun direction).
// Simple (_SKY_SIMPLE, Low): only the gradient. Full: gradient, sun disc and glow, moon opposite the sun, stars, and clouds: a tiling noise
// texture on Medium, on High and Ultra the volumetric clouds that CloudDome.cs paints a little of every frame.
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
        _SunSize ("Sun size", Range(0.995, 0.99999)) = 0.99992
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
            #include "CityAir.hlsl"

            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);
            // The clouds of a moment ago and of now: how brightly the sun shines on them, how much sky light, how far, how much is covered.
            TEXTURE2D(_CityCloudsA);
            TEXTURE2D(_CityCloudsB);
            SAMPLER(sampler_CityCloudsB);
            // x: from A to B, y and z: how far the wind took A and B since (in cloud heights), w unused.
            float4 _CityCloudsMix;
            float4 _CityCloudsWind;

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

            // The place on the painted dome of a direction, after the wind blew for a while.
            float2 DomePlace(float3 d, float blown)
            {
                float2 flat = d.xz / max(d.y, 0.02) + _CityCloudsWind.xy * blown;
                float3 way = normalize(float3(flat.x, 1.0, flat.y));
                return way.xz / (1.0 + way.y) * 0.5 + 0.5;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                half h = d.y;

                #if defined(_SKY_SIMPLE)
                half3 color = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(h), 0.55h));
                color = h < 0 ? lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-h * 6.0h)) : color;
                return half4(color, 1.0h);
                #else

                half3 color = CitySky(float3(d.x, max(d.y, 0.0), d.z));
                color = h < 0 ? lerp(color, _GroundColor.rgb, saturate(-h * 6.0h)) : color;
                half open = 1.0h - _CityClouds.x;
                float3 sunDir = normalize(_SunDirection.xyz);
                float s = dot(d, sunDir);
                half above = saturate(h * 20.0h + 0.3h);
                half3 behind = 0;

                // Stars: one random star per cell of a direction grid, only at night and above the horizon.
                float3 cell = floor(d * 220.0);
                float star = Hash3(cell);
                float3 centre = (cell + 0.5) / 220.0;
                float spot = saturate(1.0 - length(d - normalize(centre)) * 900.0);
                behind += step(0.9955, star) * spot * (star - 0.9955) * 260.0 * _Night * _Night * saturate(h * 4.0h);

                // Moon, opposite the sun, with its dark seas and a small halo.
                float m = dot(d, -sunDir);
                half moonDisc = smoothstep(0.99980, 0.99983, m);
                half seas = 0.72h + 0.28h * smoothstep(0.35h, 0.65h, (half)CityNoise2(d.xy * 140.0 + d.z * 90.0).x);
                behind += (_MoonColor.rgb * (seas * 1.5h) * moonDisc + _MoonColor.rgb * ((half)pow(saturate(m), 900.0) * 0.10h + (half)pow(saturate(m), 60.0) * 0.015h)) * _Night * above;

                // Sun disc (its glow is in CitySky).
                half sunUp = saturate(sunDir.y * 8.0h + 0.4h);
                // So bright that its edge drowns in its own light, as for a real eye.
                half disc = smoothstep(_SunSize - 0.00006, _SunSize + 0.00005, s);
                half corona = (half)(pow(saturate(s), 9000.0) * 1.6 + pow(saturate(s), 1200.0) * 0.55 + pow(saturate(s), 160.0) * 0.18);
                behind += _SunColor.rgb * ((disc * 14.0h + corona) * above * sunUp);
                behind *= open;

                [branch] if (_CityClouds.w > 0.5h && h > 0.0h)
                {
                    half4 a = SAMPLE_TEXTURE2D(_CityCloudsA, sampler_CityCloudsB, DomePlace(d, _CityCloudsMix.y));
                    half4 b = SAMPLE_TEXTURE2D(_CityCloudsB, sampler_CityCloudsB, DomePlace(d, _CityCloudsMix.z));
                    half4 cloud = lerp(a, b, (half)_CityCloudsMix.x);
                    cloud.rgb = saturate(cloud.rgb / max(cloud.a, 0.004h));
                    // Lit by the sun through the cloud, with a bright edge when one looks towards it.
                    half edge = (half)pow(saturate(s), 10.0) * (1.0h - cloud.a) * 1.4h;
                    half3 lit = _CloudColor.rgb * (cloud.r * (1.0h + edge)) + color * (cloud.g * 0.75h) + _CitySkyTop.rgb * (cloud.g * 0.25h);
                    half cover = cloud.a * saturate(h * 9.0h);
                    // Far clouds lie in the haze.
                    lit = lerp(lit, color, cloud.b * 0.85h);
                    // A thin cloud in front of the sun glows itself.
                    lit += _SunColor.rgb * ((half)(pow(saturate(s), 700.0) * 0.8 + pow(saturate(s), 60.0) * 0.12) * (1.0h - cloud.a * 0.8h) * sunUp * open);
                    color = lerp(color + behind, lit, cover);
                }
                else if (_CloudAmount > 0.001h && h > 0.0h)
                {
                    float2 uv = d.xz / (d.y + 0.12) * 0.35 + _CloudSpeed.xy * _Time.y;
                    half n = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv).r;
                    half wide = lerp(_CloudCover, 1.0h, _CityClouds.x);
                    half cover = smoothstep(1.0h - wide, 1.35h - wide, n) * saturate(h * 6.0h) * _CloudAmount;
                    half3 lit = _CloudColor.rgb * (0.75h + 0.25h * (half)pow(saturate(s), 4.0)) * lerp(1.0h, 0.8h, _CityClouds.x);
                    color = lerp(color + behind, lit, cover);
                }
                else
                {
                    color += behind;
                }
                return half4(color, 1.0h);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
