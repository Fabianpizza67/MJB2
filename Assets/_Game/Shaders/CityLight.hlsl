// The cheap light of the Low level, for weak built-in graphics: ambient per corner, the shadow only where there is one, no reflections.
#ifndef CITY_LIGHT_INCLUDED
#define CITY_LIGHT_INCLUDED

// The shadows of Low end at 20 metres (URP_Low).
#define CITY_SHADOW_METRES 21.0
// What a matte surface mirrors of the sky.
#define CITY_HAZE 0.05h
// At night the sky that is mirrored never gets quite black, so that one can still find the way.
#define CITY_NIGHT half3(0.016h, 0.019h, 0.026h)

half3 CityAmbient(half3 normalWS)
{
    return SampleSH(normalize(normalWS));
}

half3 CityLight(float3 positionWS, half3 normalWS, half3 ambient, float depth)
{
    half3 n = normalize(normalWS);
    half facing = saturate(dot(n, _MainLightPosition.xyz));
    half shadow = 1.0h;
    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    [branch] if (depth < CITY_SHADOW_METRES)
    {
        shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(positionWS));
    }
    #endif
    half3 light = ambient + _MainLightColor.rgb * (facing * shadow);
    #if defined(_ADDITIONAL_LIGHTS) && !defined(_CLUSTER_LIGHT_LOOP)
    uint count = GetAdditionalLightsCount();
    for (uint i = 0u; i < count; i++)
    {
        Light lamp = GetAdditionalLight(i, positionWS);
        light += lamp.color * (saturate(dot(n, lamp.direction)) * lamp.distanceAttenuation);
    }
    #endif
    return light * 0.96h;
}

half3 CityFog(half3 colour, float depth)
{
    #if defined(FOG_LINEAR)
    return lerp(unity_FogColor.rgb, colour, (half)saturate(depth * unity_FogParams.z + unity_FogParams.w));
    #else
    return colour;
    #endif
}

#endif
