// The inside of a car in one draw call. The material of every vertex is a number in uv.z (see InteriorSurface): fabric, leather, vinyl,
// suede, wood, metal, carpet ... Patterns are calculated from uv.xy (metres), so there are no textures; on Low they are left out.
// uv.w is how much a vertex glows by itself at night (button symbols), uv2.x how much of the ambient light strips reaches it.
// _Ambient is this car's own ambient light colour (set with a property block), _CarNight the shared 0 (day) .. 1 (night).
Shader "CityGame/VehicleInterior"
{
    Properties
    {
        [HDR] _Ambient ("Ambient light", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Ambient;
        CBUFFER_END
        half _CarNight;
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _CAR_DETAIL

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                half2 extra : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 uv : TEXCOORD3;
                half2 extra : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                half4 c = input.color;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                c.rgb = SRGBToLinear(c.rgb);
                #endif
                output.color = c;
                output.uv = input.uv;
                output.extra = input.extra;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(input.normalWS) * (front ? 1.0h : -1.0h);
                half3 albedo = input.color.rgb;
                half gloss = input.color.a;
                int kind = (int)(input.uv.z + 0.5);
                half sheen = 0.0h;
                half metal = 0.0h;

                #if defined(_CAR_DETAIL)
                float2 uv = input.uv.xy;
                float2 w = fwidth(uv);
                float step = max(w.x, w.y);
                if (kind == 1)
                {
                    // A weave that fades out before it could flicker.
                    half fade = saturate(1.0 - step * 420.0);
                    float2 t = uv * 420.0;
                    half weave = (half)(sin(t.x * 3.14159) * sin(t.y * 3.14159));
                    albedo *= 1.0h + (weave * 0.28h * fade) + ((half)Noise(uv * 60.0) - 0.5h) * 0.12h;
                }
                else if (kind == 2 || kind == 3)
                {
                    half fade = saturate(1.0 - step * 160.0);
                    half grain = (half)(Noise(uv * 260.0) * 0.6 + Noise(uv * 120.0) * 0.4) - 0.5h;
                    half amount = kind == 2 ? 0.34h : 0.14h;
                    albedo *= 1.0h + grain * amount * fade;
                    gloss *= 1.0h - grain * 0.5h * fade;
                }
                else if (kind == 4)
                {
                    albedo *= 0.94h + (half)Noise(uv * 34.0) * 0.16h;
                    sheen = 0.35h;
                }
                else if (kind == 5)
                {
                    float wave = Noise(float2(uv.x * 3.0, uv.y * 40.0)) * 5.0 + uv.y * 190.0 + Noise(uv * float2(9.0, 14.0)) * 3.0;
                    half ring = (half)(sin(wave) * 0.5 + 0.5);
                    albedo *= lerp(0.55h, 1.15h, ring) * (0.93h + (half)Noise(float2(uv.x * 14.0, uv.y * 700.0)) * 0.14h);
                }
                else if (kind == 6)
                {
                    half fade = saturate(1.0 - step * 90.0);
                    albedo *= 1.0h + ((half)Noise(float2(uv.x * 14.0, uv.y * 900.0)) - 0.5h) * 0.2h * fade;
                }
                else if (kind == 8)
                {
                    albedo *= 0.8h + (half)Noise(uv * 240.0) * 0.4h;
                }
                else if (kind == 0)
                {
                    half fade = saturate(1.0 - step * 160.0);
                    albedo *= 1.0h + ((half)Noise(uv * 300.0) - 0.5h) * 0.16h * fade;
                }
                #else
                if (kind == 5)
                {
                    albedo *= 0.85h;
                }
                #endif
                if (kind == 6)
                {
                    metal = 0.6h;
                }

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light sun = GetMainLight(shadowCoord);
                half3 light = SampleSH(n) * 0.9h + sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; i++)
                {
                    Light extra = GetAdditionalLight(i, input.positionWS);
                    light += extra.color * (saturate(dot(n, extra.direction)) * extra.distanceAttenuation * 0.6h);
                }
                #endif

                half3 ambient = _Ambient.rgb * (0.12h + 0.88h * _CarNight);
                half3 color = albedo * (light + ambient * (input.extra.x * 1.4h)) * (1.0h - metal * 0.45h);
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half facing = saturate(dot(n, viewDir));
                half fresnel = pow(1.0h - facing, 4.0h);
                color += albedo * light * (sheen * (1.0h - facing));
                half3 sky = GlossyEnvironmentReflection(reflect(-viewDir, n), lerp(0.85h, 0.2h, gloss), 1.0h);
                // Inside a car most of the sky is hidden: only a little of it is mirrored.
                color += sky * lerp(half3(0.03h, 0.03h, 0.03h) * (0.2h + gloss), albedo, metal) * (0.35h + fresnel * 1.2h * gloss);
                half3 h = normalize(sun.direction + viewDir);
                color += sun.color * (pow(saturate(dot(n, h)), 60.0h) * 0.4h * gloss * sun.shadowAttenuation);

                if (kind == 7)
                {
                    color = color * 0.3h + _Ambient.rgb * (0.35h + 1.6h * _CarNight);
                }
                // Symbols on buttons are painted by day and lit at night.
                color += input.color.rgb * (input.uv.w * (0.1h + 0.9h * _CarNight));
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
