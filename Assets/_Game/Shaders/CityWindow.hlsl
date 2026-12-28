// Windows from outside on Medium, High and Ultra: a room behind the glass that is only worked out per pixel (a picture of a furnished room, folded
// into a box), curtains and blinds, and glass that mirrors the sky and the street. Needs CityPbr.hlsl and CityPanes.hlsl.
#ifndef CITY_WINDOW_INCLUDED
#define CITY_WINDOW_INCLUDED

TEXTURE2D_ARRAY(_Rooms);
SAMPLER(sampler_Rooms);

// The pictures are taken by LookAssets.Rooms: a room of this size, seen from this far in front of it.
#define ROOM_WIDE 4.0
#define ROOM_HIGH 2.7
#define ROOM_DEEP 4.4
#define ROOM_EYE 4.0
// The first pictures are homes, the last ones shops and offices.
#define ROOM_HOMES 12
#define ROOM_WORK 4

float CityPick(float seed, float n)
{
    return frac(sin(seed * 91.17 + n * 47.31) * 4375.85);
}

half3 CityCloth(float pick)
{
    half3 c = half3(0.62h, 0.57h, 0.47h);
    c = pick > 0.18 ? half3(0.36h, 0.10h, 0.06h) : c;
    c = pick > 0.34 ? half3(0.12h, 0.20h, 0.20h) : c;
    c = pick > 0.50 ? half3(0.55h, 0.40h, 0.17h) : c;
    c = pick > 0.64 ? half3(0.20h, 0.24h, 0.33h) : c;
    c = pick > 0.78 ? half3(0.66h, 0.63h, 0.57h) : c;
    return c;
}

// What is seen behind a closed pane. at: 0..1 in the window, size in metres, d: the way of the eye (right, up, into the room).
half3 CityRoomBehind(float2 at, float2 size, float seed, float3 d, float away, half3 outside)
{
    bool work = size.y > 1.9;
    float room = work ? ROOM_HOMES + floor(CityPick(seed, 1.0) * ROOM_WORK) : floor(CityPick(seed, 1.0) * ROOM_HOMES);
    // In the evening about half of the homes have a lamp on, a few very late, and shops leave a light in the window.
    half lamp = work ? lerp(0.55h, 0.8h, _CityNight) : (half)step(CityPick(seed, 2.0), 0.56) * smoothstep(0.02h, 0.5h, _CityNight);
    half3 warm = lerp(half3(1.0h, 0.55h, 0.24h), half3(1.0h, 0.74h, 0.46h), (half)CityPick(seed, 3.0));

    float flip = CityPick(seed, 4.0) > 0.5 ? -1.0 : 1.0;
    d.x *= flip;
    d.z = max(d.z, 0.02);
    float wide = max(ROOM_WIDE, size.x + 0.5);
    float high = max(ROOM_HIGH, size.y + 0.7);
    float sill = min(work ? 0.45 : 0.85, high - size.y - 0.15);
    float3 p = float3((at.x - 0.5) * size.x * flip, sill + at.y * size.y, 0.0);
    // Everything in the measures of the picture.
    float3 to = float3(ROOM_WIDE / wide, ROOM_HIGH / high, 1.0);
    p *= to;
    float3 w = d * to;
    float tx = (sign(w.x) * ROOM_WIDE * 0.5 - p.x) / (abs(w.x) < 0.0001 ? 0.0001 : w.x);
    float ty = ((w.y > 0.0 ? ROOM_HIGH : 0.0) - p.y) / (abs(w.y) < 0.0001 ? 0.0001 : w.y);
    float tz = ROOM_DEEP / w.z;
    float3 q = p + w * min(max(tx, 0.0), min(max(ty, 0.0), tz));
    float shrink = ROOM_EYE / (ROOM_EYE + q.z);
    float2 uv = float2(q.x / ROOM_WIDE, (q.y - ROOM_HIGH * 0.5) / ROOM_HIGH) * shrink + 0.5;
    half3 seen = SAMPLE_TEXTURE2D_ARRAY_LOD(_Rooms, sampler_Rooms, uv, room, max(0.0, log2(away * 0.075))).rgb;
    half3 inside = seen * (outside * (0.55h - 0.35h * (half)(q.z / ROOM_DEEP)) + warm * lamp * (1.15h - 0.25h * (half)(q.z / ROOM_DEEP)));

    // Cloth hangs a hand behind the glass, so it moves a little against the frame.
    float2 c = at + d.xy * float2(flip, 1.0) / d.z * 0.07 / size;
    float kind = work ? 1.0 : CityPick(seed, 5.0);
    half shut = 0;
    half fold = 1;
    half3 cloth = CityCloth(CityPick(seed, 6.0));
    float edge = min(c.x, 1.0 - c.x);
    if (kind < 0.40)
    {
        // Curtains at both sides, some nearly shut in the evening.
        float open = kind < 0.22 ? 0.13 : 0.24;
        open = lamp > 0.5h && kind > 0.33 ? 0.42 : open;
        shut = (half)(1.0 - smoothstep(open, open + 0.012, edge));
        fold = 0.80h + 0.20h * (half)sin(c.x * size.x * 46.0 + seed * 40.0);
    }
    else if (kind < 0.55)
    {
        // Net curtains in the lower half, as in many Dutch streets.
        shut = 0.72h * (half)(1.0 - smoothstep(0.52, 0.535, c.y));
        cloth = half3(0.80h, 0.79h, 0.75h);
        fold = 0.86h + 0.14h * (half)sin(c.x * size.x * 60.0);
    }
    else if (kind < 0.70)
    {
        // Blinds, some way down.
        float down = 1.0 - (0.2 + 0.65 * CityPick(seed, 7.0));
        half slat = (half)smoothstep(0.25, 0.4, abs(frac(c.y * size.y * 22.0) - 0.5) * 2.0);
        shut = (half)smoothstep(down, down + 0.008, c.y) * lerp(0.80h, lerp(0.35h, 1.0h, slat), (half)saturate(1.6 - away / 14.0));
        cloth = half3(0.70h, 0.68h, 0.62h);
        fold = 0.75h + 0.25h * slat;
    }
    else if (kind < 0.76)
    {
        shut = 1;
        fold = 0.80h + 0.20h * (half)sin(c.x * size.x * 40.0 + seed * 40.0);
    }
    half3 hung = cloth * fold * (outside * 0.52h + warm * lamp * 0.40h);
    return lerp(inside, hung, shut);
}

// Light that glass throws back: rgb, and in a how much of what is behind it that takes away.
half4 CityGlassShine(float3 positionWS, float4 positionCS, half3 n, half3 v, half3 outside)
{
    // Panes are never quite flat.
    float2 wave = float2(sin(positionWS.y * 5.1 + positionWS.x * 2.3 + positionWS.z * 1.7), sin(positionWS.x * 3.1 + positionWS.z * 3.7)) * 0.004;
    half3 bent = normalize(n + half3(wave.x, wave.y, wave.x));
    half3 r = reflect(-v, bent);
    half nv = saturate(dot(bent, v));
    half much = 0.075h + 0.925h * pow(1.0h - nv, 5.0h);
    // In a street the glass sees the houses across first, then the sky above them.
    half3 across = outside * half3(0.30h, 0.27h, 0.24h);
    half3 seen = lerp(across, CitySky(normalize(float3(r.x, max((float)r.y, 0.02), r.z))), smoothstep(0.02h, 0.38h, r.y));
    [branch] if (_CityMirror.x > 0.5)
    {
        half4 near = CityMirrorOf(positionWS + n * 0.05, r, positionCS.xy, 0.0);
        seen = lerp(seen, near.rgb, near.a);
    }
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    half3 glint = sun.color * (min(0.05h * CityShine(bent, v, sun.direction, 0.006h), 2.0h) * sun.shadowAttenuation * saturate(dot(n, sun.direction) * 8.0h));
    half3 lamps = 0;
    #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light lamp = GetAdditionalLight(lightIndex, positionWS);
        lamps += lamp.color * (lamp.distanceAttenuation * min(0.05h * CityShine(bent, v, lamp.direction, 0.012h), 0.5h));
    LIGHT_LOOP_END
    #endif
    return half4(seen * much + glint + min(lamps, 1.5h), much);
}

// A closed pane. middle is the middle of the window in the world: the same for all its pixels, so it also picks the room.
half3 CityClosedPane(float2 at, float2 size, float3 middle, float seed, float3 positionWS, float4 positionCS, half3 n, half3 plain)
{
    half3 v = normalize(GetWorldSpaceViewDir(positionWS));
    half3 outside = SampleSH(n) + _MainLightColor.rgb * (0.25h * saturate(dot(n, _MainLightPosition.xyz)));
    float away = distance(middle, _WorldSpaceCameraPos);
    half3 behind = plain;
    [branch] if (size.x > 0.45 && size.y > 0.45 && away < _CitySee.y)
    {
        float3 right = CityRight(n);
        float3 d = float3(dot(-v, right), -v.y, dot(v, n));
        half3 room = CityRoomBehind(at, size, seed, d, away, outside);
        behind = lerp(room, plain, (half)smoothstep(0.85, 1.0, away / _CitySee.y));
    }
    half4 shine = CityGlassShine(positionWS, positionCS, n, v, outside);
    return behind * (1.0h - shine.a) + shine.rgb;
}
#endif
