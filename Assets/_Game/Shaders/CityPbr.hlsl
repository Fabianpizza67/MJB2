// The light on a real material for Medium, High and Ultra: sun with soft shadows, sky light, lamps, ambient occlusion, a shine that depends on how
// smooth the surface is, and mirrors of the sky and of the things around. Used by the streets and the houses. Low has CityLight.hlsl.
#ifndef CITY_PBR_INCLUDED
#define CITY_PBR_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#define CITY_MIRROR
#include "CityAir.hlsl"

half _CityWetness;
// 0 dry .. 1 pouring (CityAtmosphere).
half _CityRain;
// 0 day .. 1 night (IslandLighting).
half _CityNight;

struct CitySurface
{
    half3 albedo;
    half3 normal;
    half smooth;
    half metal;
    half occlusion;
    half3 emission;
    // 1 where the surface may mirror the things around it (water, glass, wet ground); 0 saves the search.
    half mirror;
};

half CityShine(half3 n, half3 v, half3 l, half rough)
{
    half3 h = SafeNormalize(l + v);
    float nh = saturate(dot(n, h));
    half lh = saturate(dot(l, h));
    half r2 = rough * rough;
    float d = nh * nh * (r2 - 1.0) + 1.0000001;
    return (half)min(r2 / (d * d * max(0.1h, lh * lh) * (rough * 4.0h + 2.0h)), 60.0);
}

// Ripples of drops: the slope of the water at a place. Two layers of cells that each get a ring now and then.
float2 CityRipples(float2 p, float time)
{
    float2 slope = 0;
    for (int i = 0; i < 2; i++)
    {
        float2 q = p * (i == 0 ? 3.1 : 4.7) + i * 17.3;
        float2 cell = floor(q);
        float own = CityHash(cell + i * 31.0);
        float t = frac(time * (0.9 + own * 0.5) + own * 7.0);
        float2 centre = 0.3 + 0.4 * float2(CityHash(cell + 3.1), CityHash(cell + 9.7));
        float2 away = frac(q) - centre;
        float r = length(away) + 0.0001;
        float ring = (r - t * 0.42) * 34.0;
        float wave = sin(ring) * exp(-ring * ring * 0.10) * (1.0 - t) * step(own, 0.75);
        slope += away / r * wave;
    }
    return slope;
}

// Puddles: 1 in the middle of one. They lie at the same places every time and grow with the rain.
float CityPuddle(float2 p, half wet)
{
    float n = CityNoise2(p * 0.23).x * 0.62 + CityNoise2(p * 0.71 + 7.3).x * 0.28 + CityNoise2(p * 2.3 + 3.1).x * 0.10;
    float from = lerp(1.02, 0.585, wet);
    return smoothstep(from, from + 0.035, n);
}

// Lush, dry and mossy patches.
half3 CityGrassColour(float2 at)
{
    half wide = (half)(CityNoise2(at * 0.035).x * 0.55 + CityNoise2(at * 0.15 + 5.0).x * 0.30 + CityNoise2(at * 0.9 + 2.0).x * 0.15);
    half dry = smoothstep(0.52h, 0.78h, (half)(CityNoise2(at * 0.07 + 31.0).x * 0.7 + CityNoise2(at * 0.6 + 11.0).x * 0.3));
    half3 lush = half3(0.080h, 0.130h, 0.034h);
    half3 pale = half3(0.170h, 0.165h, 0.066h);
    half3 moss = half3(0.060h, 0.088h, 0.034h);
    return lerp(lerp(moss, lush, smoothstep(0.3h, 0.62h, wide)), pale, dry * 0.65h);
}

// Fields of grass with blades close by. Changes the colour, the bumps and the shade between the blades.
void CityGrass(float2 at, float away, half much, half fine, inout half3 albedo, inout half3 bump, inout half occlusion)
{
    half3 grass = CityGrassColour(at);
    float2 lean = at + float2(sin(at.y * 3.1), cos(at.x * 2.7)) * 0.05;
    half blade = (half)(CityNoise2(float2(lean.x * 38.0, lean.y * 13.0)).x * 0.5 + CityNoise2(float2(lean.x * 17.0 + 7.0, lean.y * 41.0)).x * 0.5);
    half tufts = (half)CityNoise2(at * 5.3 + 1.7).x;
    half fade = (half)saturate(1.5 - away / 26.0);
    half shade = lerp(1.0h, 0.50h + 0.95h * blade * (0.65h + 0.7h * tufts), fade);
    albedo = lerp(albedo, grass * shade * (fine * 0.35h + 0.75h), much);
    bump.xy += (half2(blade, tufts) - 0.5h) * (0.7h * fade * much);
    occlusion = lerp(1.0h, 0.6h + 0.4h * blade, fade * much);
}

// The outside of a hedge or a bush: many small leaves, each with its own colour and its own way of catching the light, and dark holes between them.
void CityLeaves(float3 positionWS, float away, inout half3 albedo, inout half3 n, inout half occlusion)
{
    float3 side = abs(n);
    float2 at = side.y > 0.6 ? positionWS.xz : side.x > side.z ? positionWS.zy + 3.7 : positionWS.xy + 9.1;
    half clumps = (half)(CityNoise2(at * 1.7).x * 0.6 + CityNoise2(at * 5.1 + 3.0).x * 0.4);
    half near = (half)saturate(1.5 - away / 16.0);
    half best = 0;
    half3 tilt = 0;
    half own = 0.5h;
    [branch] if (near > 0.01h)
    {
        float2 q = at * 19.0;
        float2 cell = floor(q);
        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                float2 c = cell + float2(x, y);
                float2 r = float2(CityHash(c), CityHash(c + 17.3));
                float2 d = q - c - 0.15 - 0.7 * r;
                float a = r.x * 40.0;
                d = float2(d.x * cos(a) - d.y * sin(a), d.x * sin(a) + d.y * cos(a));
                half leaf = (half)saturate(1.15 - length(d * float2(1.0, 1.9)) * 1.25) * (0.55h + 0.45h * (half)r.y);
                if (leaf > best)
                {
                    best = leaf;
                    own = (half)r.y;
                    tilt = half3(r.x - 0.5h, r.y - 0.35h, frac(r.x * 7.7) - 0.5h);
                }
            }
        }
    }
    half shade = lerp(0.78h, 0.30h + 1.15h * saturate(best * 1.9h), near);
    albedo *= shade * (0.70h + 0.60h * clumps) * lerp(1.0h, 0.75h + 0.5h * own, near);
    albedo.r *= 1.0h + 0.35h * (clumps - 0.3h);
    half3 round0 = half3((half2)CityNoise2(at * 2.3 + 5.0).xy - 0.5h, 0.0h);
    n = normalize(n + tilt * (1.1h * near) + round0.xzy * 0.7h);
    occlusion = lerp(0.85h, saturate(0.35h + best * 1.4h), near);
}

half3 CityLit(CitySurface s, float3 positionWS, float4 positionCS)
{
    half3 v = normalize(GetWorldSpaceViewDir(positionWS));
    half3 n = s.normal;
    half nv = saturate(abs(dot(n, v)) + 0.0001h);
    half rough = max((1.0h - s.smooth) * (1.0h - s.smooth), 0.004h);
    half3 f0 = lerp(half3(0.04h, 0.04h, 0.04h), s.albedo, s.metal);
    half3 diffuse = s.albedo * (0.96h * (1.0h - s.metal));

    float2 screen = GetNormalizedScreenSpaceUV(positionCS);
    half sunAo = 1.0h;
    half skyAo = s.occlusion;
    #if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screen);
    sunAo = ao.directAmbientOcclusion;
    skyAo = min(skyAo, ao.indirectAmbientOcclusion);
    #endif

    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    half nl = saturate(dot(n, sun.direction));
    half3 radiance = sun.color * (nl * sun.shadowAttenuation * sunAo);
    half3 color = diffuse * (SampleSH(n) * skyAo) + radiance * (diffuse + f0 * CityShine(n, v, sun.direction, rough));

    #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screen;
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light lamp = GetAdditionalLight(lightIndex, positionWS);
        half3 lit = lamp.color * (saturate(dot(n, lamp.direction)) * lamp.distanceAttenuation * lamp.shadowAttenuation);
        color += lit * (diffuse + f0 * CityShine(n, v, lamp.direction, rough));
        // What the street throws back, so that the side away from a lamp is never pitch black.
        color += lamp.color * diffuse * (lamp.distanceAttenuation * 0.07h * skyAo);
    LIGHT_LOOP_END
    #endif

    // What it mirrors. A rough surface shows a dim average, a smooth one a picture.
    half3 r = reflect(-v, n);
    half perceptual = 1.0h - s.smooth;
    half3 fresnel = f0 + (max(half3(s.smooth, s.smooth, s.smooth), f0) - f0) * pow(1.0h - nv, 5.0h);
    half reduce = 1.0h / (rough * rough + 1.0h);
    float3 up = normalize(float3(r.x, max(r.y, 0.0) + perceptual * 0.35, r.z));
    half3 seen = CitySky(up);
    // Below the horizon there is ground, and close to walls less sky.
    half ground = saturate(0.5h - r.y * 2.0h);
    seen = lerp(seen, unity_AmbientGround.rgb * 0.5h, ground * 0.7h) * skyAo;
    #if defined(CITY_MIRROR)
    [branch] if (s.mirror > 0.02h && s.smooth > 0.35h)
    {
        half4 near = CityMirrorOf(positionWS + n * 0.02, r, positionCS.xy, perceptual * 5.0);
        seen = lerp(seen, near.rgb, near.a * s.mirror);
    }
    #endif
    color += seen * fresnel * reduce;
    return color + s.emission;
}

// Two directions on a surface without tangents in the mesh, from how a texture lies on the screen.
half3 CityNormalFrom(half3 bump, half3 n, float3 positionWS, float2 uv)
{
    float3 px = ddx(positionWS);
    float3 py = ddy(positionWS);
    float2 ux = ddx(uv);
    float2 uy = ddy(uv);
    float3 a = cross(py, n);
    float3 b = cross(n, px);
    float3 t = a * ux.x + b * uy.x;
    float3 w = a * ux.y + b * uy.y;
    float longest = max(dot(t, t), dot(w, w));
    if (longest < 1e-14)
    {
        return n;
    }
    float scale = 1.0 / sqrt(longest);
    return (half3)normalize(t * (scale * bump.x) + w * (scale * bump.y) + n * bump.z);
}
#endif
