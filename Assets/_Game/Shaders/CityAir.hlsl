// The air of the city: the colour of the sky in any direction, haze that has that same colour, and what a wet or shiny surface mirrors.
// All values are set by CityAtmosphere.cs. Shared by the sky, the water, the streets and the houses, so that nothing ever has another weather.
#ifndef CITY_AIR_INCLUDED
#define CITY_AIR_INCLUDED

half4 _CitySkyTop;
half4 _CitySkyHorizon;
// Direction to the sun, and in w how much of its glow is left (0 when it is far below the horizon or behind clouds).
float4 _CitySunWay;
half4 _CitySunGlow;
// x: closed clouds 0..1, y: mist 0..1, z: brightness of the clouds, w: 1 when the volumetric clouds are there.
half4 _CityClouds;

half3 CitySky(float3 d)
{
    half h = saturate((half)d.y);
    half3 color = lerp(_CitySkyHorizon.rgb, _CitySkyTop.rgb, pow(h, 0.50h));
    float s = saturate(dot(d, _CitySunWay.xyz));
    // A band of warm light low above the horizon on the side of the sun, and a wide glow around it.
    half low = exp(-h * 7.0h);
    half side = (half)(s * s);
    color += _CitySunGlow.rgb * (_CitySunWay.w * (side * low * 0.55h + (half)pow(s, 24.0) * 0.30h));
    return color;
}

// Fog in the colour of the sky behind it. fogCoord comes from ComputeFogFactor.
half3 CityHaze(half3 color, float3 positionWS, float fogCoord)
{
    #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
    half clear = ComputeFogIntensity(fogCoord);
    float3 away = positionWS - _WorldSpaceCameraPos;
    float3 d = normalize(float3(away.x, max(away.y, 0.0), away.z) + float3(0, 0.0001, 0));
    return lerp(CitySky(d), color, clear);
    #else
    return color;
    #endif
}

// ---------------------------------------------------------------- small helpers

float CityHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float2 CityNoise2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = CityHash(i);
    float b = CityHash(i + float2(1, 0));
    float c = CityHash(i + float2(0, 1));
    float d = CityHash(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y).xx;
}

#if defined(CITY_MIRROR)
// ---------------------------------------------------------------- the picture of the frame before, for reflections (CityReflections.cs)

TEXTURE2D(_CityLastPicture);
SAMPLER(sampler_CityLastPicture);
// Metres in front of the eye.
TEXTURE2D(_CityLastDepth);
SAMPLER(sampler_CityLastDepth);
float4x4 _CityLastView;
// x: how many steps, 0 for no reflections of things; y: how far in metres.
float4 _CityMirror;

// Where a place in the world was in that picture. URP draws into its own textures upside down on every graphics API that counts from the top, so the
// bottom of the view is always at 0 and nothing may be turned here. (Turning it mirrored everything around the middle of the screen: a hard line there
// on wet streets, and reflections in water that disappeared when somebody looked down.)
float3 CityLastPlace(float3 positionWS)
{
    float4 clip = mul(_CityLastView, float4(positionWS, 1.0));
    float2 uv = clip.xy / max(clip.w, 0.0001) * 0.5 + 0.5;
    return float3(uv, clip.w);
}

// What is seen in the mirrored direction, in the picture of the frame before: colour, and in a how sure it is. The sky is not in it.
half4 CityMirrorOf(float3 positionWS, float3 way, float2 pixel, float blur)
{
    [branch] if (_CityMirror.x < 1.0)
    {
        return 0;
    }
    int steps = (int)_CityMirror.x;
    float jitter = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
    float grow = pow(_CityMirror.y / 0.2, 1.0 / steps);
    float t = 0.2 * lerp(0.75, 1.0, jitter);
    float before = 0.0;
    [loop] for (int i = 0; i < steps; i++)
    {
        float3 there = CityLastPlace(positionWS + way * t);
        if (there.z <= 0.05 || any(there.xy < 0.0) || any(there.xy > 1.0))
        {
            return 0;
        }
        float behind = there.z - SAMPLE_TEXTURE2D_LOD(_CityLastDepth, sampler_CityLastDepth, there.xy, 0).r;
        if (behind > 0.0 && behind < 0.3 + (t - before) * 1.3)
        {
            float a = before;
            float b = t;
            for (int k = 0; k < 5; k++)
            {
                float m = (a + b) * 0.5;
                float3 c = CityLastPlace(positionWS + way * m);
                if (c.z - SAMPLE_TEXTURE2D_LOD(_CityLastDepth, sampler_CityLastDepth, c.xy, 0).r > 0.0)
                {
                    b = m;
                }
                else
                {
                    a = m;
                }
            }
            float2 at = CityLastPlace(positionWS + way * b).xy;
            float2 edge = saturate(min(at, 1.0 - at) * 9.0);
            half3 seen = SAMPLE_TEXTURE2D_LOD(_CityLastPicture, sampler_CityLastPicture, at, blur).rgb;
            return half4(min(seen, 8.0h), edge.x * edge.y * saturate(2.0 - 2.0 * b / _CityMirror.y));
        }
        before = t;
        t *= grow;
    }
    return 0;
}
#endif

#endif
