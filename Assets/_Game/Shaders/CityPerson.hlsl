// What people are made of on Medium, High and Ultra: skin, eyes that blink and look around, lips, hair and cloth with folds. The meshes of
// FineBody say in uv.w what a place is (2 cloth, 3 skin, 4 hair, 5 eye, 6 leather, 7 lips; the part behind the comma is how many folds), and in
// uv.xyz where it is on the body at rest, so that the folds stay on the clothes when somebody moves.
#ifndef CITY_PERSON_INCLUDED
#define CITY_PERSON_INCLUDED

// Tilts the light a little as if the surface had the height h (in metres). Works without tangents.
half3 CityBumped(float3 positionWS, half3 n, float h)
{
    float3 px = ddx(positionWS);
    float3 py = ddy(positionWS);
    float3 r1 = cross(py, n);
    float3 r2 = cross(n, px);
    float d = dot(px, r1);
    float3 slope = sign(d) * (ddx(h) * r1 + ddy(h) * r2);
    float3 bent = max(abs(d), 1e-12) * n - slope;
    return (half3)normalize(lerp(n, normalize(bent), 0.85));
}

// Folds of cloth: a few long soft ones that cross each other, and small ones where the cloth is pushed together.
float CityFolds(float3 p, float much)
{
    float bend = sin(p.y * 17.0 + p.x * 9.0) * 0.7 + sin(p.z * 23.0 - p.y * 7.0) * 0.6;
    float a = sin(p.y * 58.0 + p.x * 21.0 + p.z * 17.0 + bend * 1.6);
    float b = sin(p.y * 41.0 - p.x * 35.0 + p.z * 27.0 - bend * 2.1);
    float c = sin(p.y * 97.0 + p.x * 53.0 - p.z * 61.0 + bend * 2.7);
    // Round at the top, so that no fold is a scratch.
    a = 1.09 - sqrt(a * a + 0.16);
    b = 1.09 - sqrt(b * b + 0.16);
    return (a * a * 0.0036 + b * b * 0.0030 + c * 0.00030 * much) * much;
}

// One eye. at: -1..1 over the sheet. Gives the colour, how smooth it is, and drops what is not eye.
half3 CityEye(float2 at, float packed, half3 lid, float seed, float side, out half smooth)
{
    float number = floor(packed + 0.5);
    half3 iris = SRGBToLinear(half3(floor(number / 1024.0), floor(fmod(number, 1024.0) / 32.0), fmod(number, 32.0)) / 31.0);
    float u2 = at.x * at.x;
    float top = 0.43 * pow(saturate(1.0 - u2), 0.60) + 0.05 * at.x * side;
    float bottom = -0.36 * pow(saturate(1.0 - u2), 0.80);
    clip(min(top + 0.20 - at.y, at.y - bottom + 0.06));
    clip(1.0 - u2);
    // Blinking: every few seconds, quickly down and a bit slower up, now and then twice.
    float beat = 2.6 + 2.8 * seed;
    float time = _Time.y + seed * 61.0;
    float turn = floor(time / beat);
    float in0 = time - turn * beat;
    float twice = step(0.78, frac(sin(turn * 12.9898 + seed * 78.2) * 43758.5));
    float shut = smoothstep(0.0, 0.055, in0) * (1.0 - smoothstep(0.075, 0.20, in0));
    shut = max(shut, twice * smoothstep(0.28, 0.335, in0) * (1.0 - smoothstep(0.355, 0.48, in0)));
    float open = lerp(top, bottom + 0.04, shut);
    float wide = max(fwidth(at.y), 0.02);
    float upper = smoothstep(open - wide, open + wide, at.y);
    float lower = smoothstep(bottom + wide, bottom - wide, at.y);
    // Small movements of the eye, each a moment long.
    float look = floor(time * 0.8);
    float2 gaze = (float2(frac(sin(look * 7.13 + seed * 9.0) * 971.3), frac(sin(look * 3.71 + seed * 5.0) * 613.7)) - 0.5) * float2(0.20, 0.07);
    float2 from = float2(at.x * 1.06, at.y - 0.04) - gaze;
    float r = length(from);
    float edge = max(fwidth(r), 0.02);
    half3 white = half3(0.60h, 0.565h, 0.54h) * (half)(1.0 - 0.42 * u2) * (half)saturate(1.0 - 0.9 * smoothstep(open - 0.34, open, at.y) * 0.75);
    half ring = (half)smoothstep(0.37 + edge, 0.37 - edge, r);
    half rays = 0.75h + 0.5h * (half)frac(sin(floor(atan2(from.y, from.x) * 9.0) * 91.7) * 437.5);
    half3 coloured = iris * lerp(1.5h, 0.55h, (half)smoothstep(0.12, 0.37, r)) * rays * (half)(1.0 - 0.55 * smoothstep(open - 0.30, open, at.y));
    half3 ball = lerp(white, coloured, ring);
    ball = lerp(ball, half3(0.004h, 0.004h, 0.005h), (half)smoothstep(0.155 + edge, 0.155 - edge, r));
    // The window or lamp that is always mirrored in an eye.
    ball += (half)smoothstep(0.075 + edge, 0.075 - edge, length(from - float2(0.12, 0.17))) * 0.75h;
    half3 skin = lid * (half)(1.0 - 0.35 * smoothstep(0.13, 0.0, abs(at.y - top - 0.10)) * (1.0 - shut));
    half3 lash = half3(0.022h, 0.017h, 0.014h);
    half3 above = lerp(lash, skin, (half)smoothstep(0.075, 0.13, at.y - open));
    half3 below = lerp(lid * 0.55h, lid, (half)smoothstep(0.0, 0.06, bottom - at.y));
    half3 color = lerp(ball, above, (half)upper);
    color = lerp(color, below, (half)(lower * (1.0 - upper)));
    smooth = lerp(0.88h, 0.35h, (half)saturate(upper + lower));
    return color;
}

// Two lips with a dark line between them.
half3 CityLips(float2 at, half3 colour, out half smooth)
{
    float a = abs(at.x);
    float corner = pow(saturate(1.0 - a * a), 0.55);
    float middle = -0.10 + 0.10 * a * a;
    float top = middle + corner * (0.44 + 0.10 * exp(-pow((a - 0.20) / 0.16, 2.0)) - 0.07 * exp(-pow(a / 0.09, 2.0)));
    float bottom = middle - corner * 0.56;
    float soft = max(fwidth(at.y), 0.03);
    clip(min(top - at.y, at.y - bottom) + soft * 0.4);
    half dark = (half)smoothstep(0.075 + soft, 0.0, abs(at.y - middle)) * (half)(0.55 + 0.45 * corner);
    smooth = 0.52h;
    half edge = (half)smoothstep(0.0, 0.16, min(top - at.y, at.y - bottom));
    return colour * (0.82h + 0.22h * edge) * (at.y > middle ? 0.86h : 1.06h) * (1.0h - 0.78h * dark);
}

struct CityPersonLook
{
    half3 albedo;
    half3 normal;
    half smooth;
    half skin;
    half hair;
};

CityPersonLook CityPersonAt(float4 stuff, float packed, half4 color, float3 positionWS, half3 n)
{
    CityPersonLook o;
    o.albedo = color.rgb;
    o.normal = n;
    o.smooth = 0.25h;
    o.skin = 0;
    o.hair = 0;
    int kind = (int)floor(stuff.w + 0.001);
    if (kind < 2)
    {
        return o;
    }
    if (kind == 3 || kind == 5 || kind == 7)
    {
        // The palette is made for flat colours. Real skin sends back less light, the lightest most of all; else it burns out in the sun.
        color.rgb *= lerp(0.98h, 0.60h, saturate(dot(color.rgb, half3(0.3h, 0.6h, 0.1h)) * 1.15h));
        o.albedo = color.rgb;
    }
    float3 p = stuff.xyz;
    [branch] if (kind == 2)
    {
        float much = frac(stuff.w + 0.001);
        // White cloth is never as white as paper in the sun: else its folds are gone.
        o.albedo *= lerp(1.0h, 0.68h, saturate(dot(color.rgb, half3(0.3h, 0.6h, 0.1h)) * 1.1h));
        float away = distance(positionWS, _WorldSpaceCameraPos);
        float h = CityFolds(p, much);
        // The threads, only from very close by.
        float near = saturate(1.6 - away / 1.6);
        h += near * 0.00012 * sin(p.y * 1500.0) * sin((p.x + p.z) * 1500.0);
        o.normal = CityBumped(positionWS, n, h);
        o.albedo *= (half)(0.86 + h * 75.0);
        o.smooth = 0.14h;
    }
    else if (kind == 3)
    {
        o.skin = 1.0h;
        o.smooth = 0.40h;
        float fine = sin(p.x * 410.0 + sin(p.y * 330.0) * 2.0) * sin(p.y * 460.0 + sin(p.z * 370.0) * 2.0);
        o.albedo *= (half)(1.0 + 0.010 * fine);
    }
    else if (kind == 4)
    {
        // Strands that run down and back.
        float around = atan2(p.x, p.z + 0.03);
        float strand = sin(around * 74.0 + p.y * 60.0) * 0.5 + sin(around * 163.0 - p.y * 95.0) * 0.35 + sin(around * 31.0 + p.y * 24.0) * 0.4;
        o.normal = CityBumped(positionWS, n, strand * 0.00055);
        o.albedo *= (half)(0.88 + 0.20 * strand);
        o.smooth = 0.42h;
        o.hair = 1.0h;
    }
    else if (kind == 5)
    {
        float side = sign(frac(stuff.w) - 0.25);
        o.albedo = CityEye(p.xy, packed, color.rgb, color.a, side, o.smooth);
        o.skin = 0.3h;
    }
    else if (kind == 6)
    {
        o.smooth = 0.48h;
    }
    else
    {
        o.albedo = CityLips(p.xy, color.rgb, o.smooth);
        o.skin = 0.8h;
    }
    return o;
}

#endif
