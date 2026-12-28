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
    float d = nh * nh * (r2 - 1.0) + 1.00001;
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
