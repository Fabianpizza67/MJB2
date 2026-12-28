// Canal water for Medium and High (Low uses a flat colour material).
// Medium: one scrolling normal layer, fake sky reflection (gradient from the sky controller) and a sun glint.
// High (_WATER_HIGH): a second normal layer, darker and slightly see-through edges and foam along them from the scene depth.
// The open sea (_SEA, all levels): real waves (the same sum as World/Coast/SeaWaves.cs) and a line of foam that runs up the beach. Its meshes
// say in uv how deep the water is and how free the waves are. Low (_WATER_LOW) keeps the waves and the foam on the beach, with a single texture.
Shader "CityGame/Water"
{
    Properties
    {
        _Color ("Water colour", Color) = (0.06, 0.16, 0.16, 1)
        _NormalMap ("Normal map", 2D) = "bump" {}
        _Scale1 ("Layer 1 scale (per metre)", Float) = 0.18
        _Scale2 ("Layer 2 scale (per metre)", Float) = 0.07
        _Speed1 ("Layer 1 flow", Vector) = (0.020, 0.012, 0, 0)
        _Speed2 ("Layer 2 flow", Vector) = (-0.011, 0.017, 0, 0)
        _Bump ("Wave strength", Range(0, 1)) = 0.35
        _Reflect ("Sky reflection", Range(0, 1)) = 0.8
        _Glint ("Sun glint", Range(0, 4)) = 1.5
        _Alpha ("Open water opacity", Range(0, 1)) = 0.88
        _EdgeDistance ("Edge distance (m)", Float) = 1.2
        _EdgeDark ("Edge darkening", Range(0, 1)) = 0.45
        _Foam ("Foam", Range(0, 1)) = 0.0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _WATER_HIGH _WATER_LOW
            #pragma shader_feature_local _SEA

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(_WATER_LOW)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // Set by SkyController, so the reflection follows the sky and the fog.
            half4 _CitySkyTop;
            half4 _CitySkyHorizon;
            #else
            #include "CityPbr.hlsl"
            #endif
            #if defined(_WATER_HIGH)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _NormalMap_ST;
                float _Scale1;
                float _Scale2;
                float4 _Speed1;
                float4 _Speed2;
                half _Bump;
                half _Reflect;
                half _Glint;
                half _Alpha;
                float _EdgeDistance;
                half _EdgeDark;
                half _Foam;
                float _Cull;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
            CBUFFER_END

            // Set by SeaWaves: the clock of the server and the height of the waves in metres.
            float _CitySeaTime;
            float _CitySeaHeight;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float4 sea : TEXCOORD2; // depth, height of the wave, slope x, slope z
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // The three waves: direction, length in metres, share of the height. The same numbers are in SeaWaves.cs.
            float3 Wave(float2 xz, float4 part)
            {
                float k = 6.2831853 / part.z;
                float speed = round(sqrt(9.81 * k) * 1000.0 / 6.2831853) * 6.2831853 / 1000.0;
                float phase = k * dot(part.xy, xz) + speed * _CitySeaTime;
                return float3(sin(phase), cos(phase) * k * part.xy) * part.w;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.sea = 0;
                #if defined(_SEA)
                float2 at = TransformObjectToWorld(input.positionOS.xyz).xz;
                float3 wave = Wave(at, float4(0.80, 0.60, 38.0, 0.55)) + Wave(at, float4(-0.35, 0.94, 23.0, 0.30)) + Wave(at, float4(0.96, -0.28, 14.0, 0.15));
                wave *= _CitySeaHeight * saturate(input.uv.x / 3.0) * input.uv.y;
                input.positionOS.y += wave.x;
                output.sea = float4(input.uv.x, wave);
                #endif
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.screenPos = ComputeScreenPos(p.positionCS);
                return output;
            }

            half3 SampleWave(float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv));
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float t = _Time.y;
                float2 xz = input.positionWS.xz;
                half3 ambient = SampleSH(half3(0, 1, 0));
                Light sun = GetMainLight();
                half3 day = ambient + sun.color * saturate(sun.direction.y);

                #if defined(_WATER_LOW)
                // One look at the texture: the waves, the sky at a low angle, the light sand and the foam.
                half3 flat3 = normalize(half3(-input.sea.z, 1.0h, -input.sea.w));
                half small = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, xz * 0.12 + _Speed1.xy * t).x;
                half3 eyeWay = normalize(_WorldSpaceCameraPos - input.positionWS);
                half low = 1.0h - saturate(abs(dot(flat3, eyeWay)));
                half3 plain = _Color.rgb * (ambient + sun.color * saturate(sun.direction.y) * 0.45h) * (0.8h + 0.4h * small);
                plain = lerp(plain, _CitySkyHorizon.rgb * 0.75h, low * low * low * 0.6h);
                half sand = saturate(1.0h - input.sea.x / 2.5h);
                plain = lerp(plain, half3(0.26h, 0.44h, 0.38h) * day, sand * 0.6h);
                half line0 = saturate(1.0h - abs(input.sea.x - 0.15h) / 0.25h) + saturate((input.sea.y - _CitySeaHeight * 0.6h) * 2.0h) * saturate(_CitySeaHeight * 2.5h - 0.3h);
                plain = lerp(plain, day * 0.8h, saturate(line0) * smoothstep(0.42h, 0.6h, small));
                return half4(MixFog(plain, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z)), 1.0h);
                #else

                // Rain and storm make all water choppy, the canals too.
                half choppy = saturate((_CitySeaHeight - 0.1h) * 1.8h);
                half3 n = SampleWave(xz * _Scale1 + _Speed1.xy * t);
                #if defined(_WATER_HIGH)
                half3 n2 = SampleWave(xz * _Scale2 + _Speed2.xy * t);
                n = half3(n.xy + n2.xy, n.z * n2.z);
                // Wrinkles close by, gone where they would only glitter.
                half close = saturate(1.0h - input.screenPos.w / 28.0h);
                n.xy += SampleWave(xz * _Scale1 * 4.3 - _Speed1.yx * t * 2.6).xy * (0.55h * close);
                #endif
                half bump = _Bump * (1.0h + 1.1h * choppy);
                // Gusts: smooth and wrinkled patches that drift over the water, and calmer to the eye far away.
                half gust = (half)CityNoise2(xz * 0.021 + t * float2(0.05, 0.03)).x * 0.65h + (half)CityNoise2(xz * 0.09 - t * float2(0.06, 0.02)).x * 0.35h;
                bump *= (0.45h + 1.1h * gust) * (half)lerp(1.0, 0.45, saturate(input.screenPos.w / 260.0));
                #if defined(_WATER_HIGH)
                [branch] if (_CityRain > 0.02h && input.screenPos.w < 22.0)
                {
                    n.xy += (half2)CityRipples(xz, t) * (_CityRain * 0.7h * (half)saturate(1.5 - input.screenPos.w / 15.0));
                }
                #endif
                #if !defined(_SEA)
                bump *= 1.5h;
                #endif
                half3 normalWS = normalize(half3(n.x * bump - input.sea.z, 1.0h, n.y * bump - input.sea.w));
                normalWS = front ? normalWS : -normalWS;

                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                half nv = saturate(dot(normalWS, viewDir));
                half fresnel = 0.04h + 0.80h * pow(1.0h - nv, 5.0h);

                float3 r = reflect(-viewDir, normalWS);
                r.y = abs(r.y);
                half3 sky = CitySky(normalize(r + float3(0, 0.02, 0)));
                #if defined(_SEA)
                sky *= 0.88h;
                #else
                // The canal mirrors its quays and houses: brick and shade below, sky above, with an uneven edge like a row of gables.
                half gable = 0.26h + 0.10h * sin(xz.x * 0.55) * sin(xz.x * 0.21 + 1.3) + 0.06h * sin(xz.y * 0.6);
                half open = smoothstep(gable - 0.12h, gable + 0.12h, abs(r.y) + n.x * 0.08h);
                sky = lerp(half3(0.115h, 0.105h, 0.095h) * day, sky * 0.85h, open);
                #endif
                #if defined(_WATER_HIGH)
                // The quays, houses, boats and trees that are on the screen are really mirrored.
                [branch] if (_CityMirror.x > 0.5 && front)
                {
                    half4 near = CityMirrorOf(input.positionWS + float3(0, 0.03, 0), normalize(r), input.positionCS.xy, 0.7);
                    sky = lerp(sky, near.rgb, near.a);
                }
                #endif
                half3 body = _Color.rgb * (ambient + sun.color * saturate(sun.direction.y) * 0.35h);
                half3 color = lerp(body, sky, saturate(fresnel * _Reflect + 0.05h));
                // The sun: a hard sparkle and a wide path of light.
                half toSun = saturate(dot(r, sun.direction));
                half glint = pow(toSun, 420.0h) * _Glint * 1.6h + pow(toSun, 34.0h) * 0.09h * _Glint;
                color += sun.color * glint * (1.0h - 0.9h * _CityClouds.x);

                half alpha = 1.0h;
                #if defined(_WATER_HIGH)
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float surfaceDepth = input.screenPos.w;
                half edge = saturate((sceneDepth - surfaceDepth) / _EdgeDistance);
                color *= lerp(1.0h - _EdgeDark, 1.0h, edge);
                alpha = lerp(_Alpha * 0.8h, _Alpha, edge);
                alpha = saturate(alpha + fresnel * 0.3h);
                #endif

                #if defined(_SEA)
                // The sea is greener over the sand, and foam comes and goes along the water line and on the tops of high waves.
                half shallow = saturate(1.0h - input.sea.x / 3.5h);
                half thinness = exp(-max(input.sea.x, 0.0h) * 1.1h);
                color = lerp(color, half3(0.17h, 0.42h, 0.38h) * day * 0.85h, shallow * (1.0h - thinness * 0.6h) * 0.6h);
                // Light that the waves throw on the sand.
                half net = 1.0h - abs(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, xz * 0.42 + float2(t * 0.03, -t * 0.021)).x + SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, xz * 0.37 - float2(t * 0.026, t * 0.03)).y - 1.0h) * 5.0h;
                color += sun.color * (saturate(net) * saturate(net) * shallow * saturate(input.sea.x * 2.0h) * saturate(sun.direction.y) * 0.16h);
                half rough = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, xz * 0.31 + n.xy * 0.05).x;
                half run = 0.30h + 0.22h * sin(t * 0.9 + xz.x * 0.05 + xz.y * 0.07);
                // The edge of a wave that runs up the sand: a thin bright line, and lace that it leaves behind.
                half lace = (half)(CityNoise2(xz * 2.6 + n.xy * 0.4).x * 0.55 + CityNoise2(xz * 7.1 - t * 0.05).x * 0.45);
                half lap = input.sea.x - run * 0.5h - (lace - 0.5h) * 0.16h;
                half shore = (saturate(1.0h - abs(lap) / 0.05h) * 0.9h + saturate(1.0h - abs(lap - 0.10h) / 0.16h) * smoothstep(0.50h, 0.66h, lace) * 0.8h) * step(-0.3, input.sea.x);
                half fringe = shore * 1.4h;
                half crest = saturate((input.sea.y - _CitySeaHeight * 0.55h) * 2.2h) * saturate(_CitySeaHeight * 2.5h - 0.3h);
                // Streaks that a storm draws along the wind, and more white the higher the sea.
                half streak = smoothstep(0.60h, 0.72h, SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, float2(dot(xz, float2(0.94, 0.34)) * 0.03, dot(xz, float2(-0.34, 0.94)) * 0.22)).y) * choppy * choppy * 0.55h;
                half foam = saturate(fringe * _Foam + (crest * (1.0h + choppy)) * _Foam * smoothstep(0.38h, 0.62h, rough) + streak * _Foam * smoothstep(0.3h, 0.6h, rough) * saturate(input.sea.x));
                color = lerp(color, (ambient + sun.color * saturate(sun.direction.y)) * 0.8h, foam);
                alpha = saturate(max(lerp(alpha, 0.22h + fresnel, thinness * step(0.5h, 1.0h - _ZWrite)), foam));
                #elif defined(_WATER_HIGH)
                // A thin broken line of foam where the canal touches a wall or a boat.
                half thin = saturate(1.0h - (sceneDepth - surfaceDepth) / 0.25h) * smoothstep(0.45h, 0.6h, SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, xz * 0.5).x);
                color = lerp(color, (ambient + sun.color * saturate(sun.direction.y)) * 0.6h, thin * _Foam);
                #endif

                // Fog per pixel: canal surfaces are long quads, per-vertex fog would smear.
                color = CityHaze(color, input.positionWS, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                return half4(color, alpha);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
