// The streamed neighbourhood and every interior: one material, colours from the vertices, one draw call per cell.
// uv.x says what a surface is (see SurfaceKind in CityMesh.cs), uv.y is its light (interiors) or a random number (windows).
// Interiors carry their lamp light in the vertices, so a bright room costs no real lights.
Shader "CityGame/Island"
{
    Properties
    {
        [HideInInspector] _Tint ("Tint", Color) = (1, 1, 1, 1)
        // The textures of the rooms: colour around the middle grey in rgb, height in a. Made by City/Make Room Textures.
        [NoScaleOffset] _Skins ("Room textures", 2DArray) = "" {}
        // The textures of the outsides, made in the same way, and pictures of furnished rooms for behind the windows. Made by City/Make Look Assets.
        [NoScaleOffset] _Walls ("Wall textures", 2DArray) = "" {}
        [NoScaleOffset] _Rooms ("Rooms behind windows", 2DArray) = "" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
        CBUFFER_END
        // Globals set by IslandLighting: how much detail (0 Low, 1 Medium, 2 High, 3 Ultra), and the tired lamps of the apartments.
        half _CityLines;
        half _CityFlicker;
        #include "CityPanes.hlsl"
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
            #pragma target 3.5
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            // Low: the sums that hardly change over a surface are done per corner. See QualityMaterials.
            #pragma multi_compile _ _CITY_LIGHT

            #if defined(_CITY_LIGHT)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CityLight.hlsl"
            half _CityWetness;
            half _CityNight;
            #else
            #include "CityPbr.hlsl"
            #include "CityWindow.hlsl"
            TEXTURE2D_ARRAY(_Walls);
            SAMPLER(sampler_Walls);
            #endif

            TEXTURE2D_ARRAY(_Skins);
            SAMPLER(sampler_Skins);

            // How many times a texture repeats per metre, in the order of RoomSkin.
            static const float SkinScale[24] = { 0.5, 0.78, 1.78, 1.66, 1.11, 2.0, 1.11, 1.25, 1.66, 0.45, 1.1, 1.4, 4.0, 0.42, 0.78, 1.0, 0.4, 0.9, 1.5, 1.6, 0.6, 1.0, 0.83, 0.9 };
            static const half SkinGloss[24] = { 0.0h, 0.25h, 0.4h, 0.8h, 0.5h, 0.0h, 0.0h, 0.0h, 0.05h, 0.05h, 0.15h, 0.7h, 0.0h, 0.0h, 0.05h, 0.5h, 1.0h, 0.45h, 0.7h, 0.35h, 0.55h, 0.1h, 0.0h, 0.12h };

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 pane : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float2 uv : TEXCOORD3;
                #if defined(_CITY_LIGHT)
                half3 ambient : TEXCOORD4;
                float depth : TEXCOORD5;
                #else
                float4 pane : TEXCOORD4;
                float3 placeOS : TEXCOORD5;
                half3 normalOS : TEXCOORD6;
                nointerpolation float3 middle : TEXCOORD7;
                #endif
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if !defined(_CITY_LIGHT)
                output.pane = input.pane;
                output.placeOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                output.middle = CityPaneMiddle(output.positionWS, output.normalWS, input.pane);
                #endif
                output.positionWS = CitySink(output.positionWS, output.normalWS, input.uv.x, input.pane, false);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                half4 c = input.color;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                c.rgb = SRGBToLinear(c.rgb);
                #endif
                // 10, 11 and 12 are rooms: always dry.
                int kind = (int)(input.uv.x + 0.5) & 31;
                half open = kind >= 10 && kind < 13 ? 0.0h : 1.0h;
                output.color = half4(c.rgb * _Tint.rgb * (1.0h - 0.14h * c.a * _CityWetness * open), c.a);
                output.uv = input.uv;
                #if defined(_CITY_LIGHT)
                output.ambient = CityAmbient(output.normalWS);
                output.depth = output.positionCS.w;
                #endif
                return output;
            }

            #if !defined(_CITY_LIGHT)
            // Wall textures by kind: which one, how often per metre, how deep its bumps are and how smooth it is.
            // 0 brick, 1 roof tiles, 2 planks, 3 plaster and paint, 4 rough ground.
            static const float WallScale[5] = { 0.72, 0.6, 0.8, 0.4, 0.4 };
            static const half WallBump[5] = { 1.5h, 2.2h, 1.2h, 0.25h, 1.2h };
            static const half WallSmooth[5] = { 0.12h, 0.30h, 0.28h, 0.30h, 0.10h };

            half3 Outside(Varyings input, int kind, half3 n, half3 base)
            {
                float away = distance(input.positionWS, _WorldSpaceCameraPos);
                CitySurface s = (CitySurface)0;
                s.albedo = base;
                s.normal = n;
                s.smooth = 0.30h;
                s.occlusion = 1.0h;
                half flat0 = saturate(n.y * 6.0h - 5.0h);
                half wet = _CityWetness * saturate(n.y * 0.7h + 0.45h);
                if (kind == 8)
                {
                    half3 bump = half3(0, 0, 1);
                    CityGrass(input.positionWS.xz, away, 0.85h, 0.8h, s.albedo, bump, s.occlusion);
                    s.smooth = 0.06h;
                    s.normal = normalize(n + half3(bump.x, 0.0h, bump.y));
                    wet *= 0.4h;
                }
                else if (kind == 13)
                {
                    // The coast: sand and grass meet in a ragged line, and the sand is dark and smooth where the sea reaches it.
                    float2 at = input.positionWS.xz;
                    half rag = (half)(CityNoise2(at * 0.21).x * 0.45 + CityNoise2(at * 0.83 + 4.0).x * 0.35 + CityNoise2(at * 3.7 + 9.0).x * 0.20);
                    half sandy = smoothstep(0.40h, 0.56h, (half)input.uv.y * 1.7h + (rag - 0.5h) * 0.85h);
                    half4 wall = SAMPLE_TEXTURE2D_ARRAY(_Walls, sampler_Walls, at * WallScale[4], 4);
                    half drift = (half)CityNoise2(at * 0.06 + 40.0).x;
                    half3 sand = half3(0.47h, 0.385h, 0.255h) * lerp(1.0h, wall.rgb * 2.0h, 0.5h * (half)saturate(1.4 - away / 30.0)) * (0.80h + 0.34h * drift);
                    // Little ridges that the wind makes, across a slowly turning way.
                    float ridge = at.x * 7.3 + at.y * 3.1 + CityNoise2(at * 0.45).x * 9.0;
                    half near = (half)saturate(1.4 - away / 22.0);
                    half3 rippled = normalize(n + half3(0.92h, 0.0h, 0.39h) * ((half)cos(ridge) * 0.16h * near * (0.4h + 0.6h * drift)) + half3(wall.a - 0.5h, 0.0h, 0.5h - wall.a) * (0.35h * near));
                    // The sea stands at 0.4 m below the streets (MapLayout.WaterLevel).
                    half soaked = 1.0h - (half)smoothstep(0.05, 0.38, input.positionWS.y + 0.4 - (rag - 0.5) * 0.25);
                    sand *= lerp(1.0h, 0.50h, soaked);
                    half3 green = base;
                    half3 bump = half3(0, 0, 1);
                    CityGrass(at, away, 0.85h, 0.8h, green, bump, s.occlusion);
                    s.albedo = lerp(green, sand, sandy);
                    s.occlusion = lerp(s.occlusion, 1.0h, sandy);
                    s.normal = normalize(lerp(n + half3(bump.x, 0.0h, bump.y), rippled, sandy));
                    s.smooth = lerp(0.06h, 0.12h + 0.62h * soaked, sandy);
                    s.mirror = soaked * sandy * 0.6h;
                    wet *= 0.4h;
                }
                else if (kind == 14)
                {
                    CityLeaves(input.positionWS, away, s.albedo, s.normal, s.occlusion);
                    s.smooth = 0.30h;
                    wet *= 0.5h;
                }
                else if (kind != 4 && kind != 6)
                {
                    int layer = kind == 1 ? 0 : kind == 2 ? 1 : kind == 5 ? 2 : kind == 9 ? 4 : 3;
                    // Laid over the thing itself, so that it stays in place on something that moves.
                    float3 own = normalize((float3)input.normalOS);
                    bool lies = abs(own.y) > 0.96;
                    float3 along = lies ? float3(1, 0, 0) : normalize(cross(float3(0, 1, 0), own));
                    float3 up = lies ? float3(0, 0, 1) : cross(own, along);
                    float2 uv = float2(dot(input.placeOS, along), dot(input.placeOS, up)) * WallScale[layer];
                    uv = layer == 2 ? uv.yx : uv;
                    float2 dx = ddx(uv);
                    float2 dy = ddy(uv);
                    half4 wall = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Walls, sampler_Walls, uv, layer, dx, dy);
                    half strong = layer == 3 ? 0.6h : 1.0h;
                    s.albedo *= lerp(1.0h, wall.rgb * 2.0h, strong);
                    s.smooth = WallSmooth[layer] * (0.7h + 0.6h * wall.a);
                    [branch] if (_CityLines > 1.5h && away < 60.0)
                    {
                        // The slope of the texture from two more looks beside it.
                        const float step = 1.0 / 512.0;
                        half ha = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Walls, sampler_Walls, uv + float2(step, 0), layer, dx, dy).a;
                        half hb = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Walls, sampler_Walls, uv + float2(0, step), layer, dx, dy).a;
                        half2 slope = half2(wall.a - ha, wall.a - hb) * (WallBump[layer] * (half)saturate(1.5 - away / 40.0));
                        slope = layer == 2 ? slope.yx : slope;
                        s.normal = normalize(n + (half3)TransformObjectToWorldDir(along) * slope.x + (half3)TransformObjectToWorldDir(up) * slope.y);
                        // Weather: streaks under edges and large spots, a bit darker near the ground.
                        half spots = (half)(CityNoise2(float2(uv.x * 0.9, uv.y * 0.22) + 3.0).x * 0.6 + CityNoise2(uv * 0.31).x * 0.4);
                        s.albedo *= 1.0h + (layer == 3 ? 0.10h : 0.22h) * (spots - 0.5h);
                    }
                }
                [branch] if (wet > 0.02h)
                {
                    s.albedo *= 1.0h - 0.38h * wet;
                    s.smooth = lerp(s.smooth, 0.72h, wet * 0.8h);
                    s.mirror = flat0 * wet;
                    [branch] if (flat0 > 0.5h && kind == 9)
                    {
                        half puddle = (half)CityPuddle(input.positionWS.xz, _CityWetness) * 0.8h;
                        s.smooth = lerp(s.smooth, 0.95h, puddle);
                        s.normal = normalize(lerp(s.normal, half3(0, 1, 0), puddle));
                    }
                }
                if (kind == 4)
                {
                    s.emission = half3(1.0h, 0.74h, 0.42h) * (0.12h + 3.4h * _CityNight);
                }
                else if (kind == 6)
                {
                    s.emission = base * (0.35h + 0.45h * _CityNight);
                }
                return CityLit(s, input.positionWS, input.positionCS);
            }
            #endif

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 base = input.color.rgb;
                int code = (int)(input.uv.x + 0.5h);
                int kind = code & 31;
                int skin = code >> 5;
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half facing = saturate(dot(n, viewDir));
                #if defined(_CITY_LIGHT)
                half fog = ComputeFogFactor(input.positionCS.z * input.depth);
                #else
                half fog = ComputeFogFactor(TransformWorldToHClip(input.positionWS).z);
                #endif

                // Interiors: lamp light from the vertices, no sun. 10 a room, 11 a room with a tired lamp, 12 a window seen from inside.
                if (kind >= 10 && kind < 13)
                {
                    if (kind == 12)
                    {
                        half3 outside = lerp(half3(0.80h, 0.92h, 1.0h), half3(0.03h, 0.05h, 0.10h), _CityNight);
                        return half4(MixFog(base * outside, fog), 1.0h);
                    }
                    half level = input.uv.y * (kind == 11 ? _CityFlicker : 1.0h);
                    half shine = 0;
                    if (skin > 0)
                    {
                        // Laid over the surface from the place in the world, so no mesh needs texture coordinates.
                        float3 way = abs(n.y) > 0.9h ? float3(1, 0, 0) : normalize(cross(float3(0, 1, 0), n));
                        float2 place = float2(dot(input.positionWS, way), abs(n.y) > 0.9h ? input.positionWS.z : input.positionWS.y) * SkinScale[skin - 1];
                        float2 dx = ddx(place);
                        float2 dy = ddy(place);
                        half4 detail = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Skins, sampler_Skins, place, skin - 1, dx, dy);
                        base *= detail.rgb * 2.0h;
                        shine = SkinGloss[skin - 1] * detail.a;
                        if (_CityLines > 0.5h)
                        {
                            // Medium and High: a second look a little higher up tells which side of a groove the lamp light catches.
                            half above = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Skins, sampler_Skins, place + float2(0.004, 0.006), skin - 1, dx, dy).a;
                            level *= 1.0h + clamp((detail.a - above) * 0.9h, -0.25h, 0.25h);
                        }
                    }
                    // Lamp light is warm; what is far from a lamp gets the cooler light of the windows.
                    half3 room = base * level * lerp(half3(0.94h, 0.93h, 0.95h), half3(1.10h, 0.95h, 0.76h), saturate(level * 1.5h - 0.25h));
                    // A soft sheen at a flat angle: lamps in a polished floor.
                    #if defined(_SCREEN_SPACE_OCCLUSION)
                    room *= GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS)).indirectAmbientOcclusion;
                    #endif
                    room += shine * level * 0.10h * pow(1.0h - facing, 3.0h) * half3(1.0h, 0.9h, 0.75h);
                    #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint roomLights = GetAdditionalLightsCount();
                    half3 extraRoom = 0;
                    half3 glint = 0;
                    LIGHT_LOOP_BEGIN(roomLights)
                        Light lamp = GetAdditionalLight(lightIndex, input.positionWS);
                        extraRoom += lamp.color * (saturate(dot(n, lamp.direction)) * lamp.distanceAttenuation);
                        half3 between = normalize(lamp.direction + viewDir);
                        glint += lamp.color * (pow(saturate(dot(n, between)), 40.0h) * lamp.distanceAttenuation);
                    LIGHT_LOOP_END
                    room += base * min(extraRoom, 0.5h) * 0.35h + min(glint, 1.0h) * shine * 0.22h;
                    #endif
                    return half4(MixFog(room, fog), 1.0h);
                }

                #if defined(_CITY_LIGHT)
                half3 emission = 0;
                half gloss = 0;
                if (kind == 3)
                {
                    // A window: dark glass by day, and in about half of them a warm light at night.
                    half lit = step((half)input.uv.y, 0.55h) * _CityNight;
                    emission = half3(1.0h, 0.72h, 0.38h) * lit * (0.55h + 0.5h * frac((half)input.uv.y * 7.0h));
                    gloss = 0.35h;
                }
                else if (kind == 4)
                {
                    emission = half3(1.0h, 0.82h, 0.55h) * (0.15h + 2.2h * _CityNight);
                }
                else if (kind == 6)
                {
                    // Lit signs and screens: the same by day and night.
                    emission = base * 0.55h;
                }
                half3 plain = base * CityLight(input.positionWS, n, input.ambient, input.depth);
                plain += max(input.ambient * CITY_HAZE, CITY_NIGHT) + max(input.ambient, CITY_NIGHT * 5.0h) * gloss * (0.6h + 0.4h * (1.0h - facing));
                return half4(CityFog(plain + emission, input.depth), 1.0h);
                #else
                half3 color;
                [branch] if (kind == 3)
                {
                    half glow = step((half)input.uv.y, 0.55h) * _CityNight;
                    half3 flatGlass = base * 0.35h * SampleSH(n) + half3(1.0h, 0.60h, 0.27h) * (glow * (input.pane.z > 0.0 ? 0.40h + 0.35h * frac((half)input.uv.y * 7.0h) : 0.16h));
                    float seed = input.uv.y + CityHash(floor(input.middle.xz * 3.0 + 0.5)) + floor(input.middle.y * 2.0 + 0.5) * 0.173;
                    color = CityClosedPane(input.pane.xy, input.pane.zw * 5.1, input.middle, seed, input.positionWS, input.positionCS, n, flatGlass);
                }
                else
                {
                    color = Outside(input, kind, n, base);
                }
                return half4(CityHaze(color, input.positionWS, fog), 1.0h);
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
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

            float4 DepthVert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0, float4 pane : TEXCOORD1) : SV_POSITION
            {
                return TransformWorldToHClip(CitySink(TransformObjectToWorld(positionOS.xyz), TransformObjectToWorldNormal(normalOS), uv.x, pane, false));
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
