// Which panes are there, for every pass of the houses: far away a pane is closed and shows a made-up room, close by the closed pane sinks into the
// ground and you look through a hole in the wall into the real room. The distances are set by InteriorStreamer.cs. On Low nothing ever sinks.
#ifndef CITY_PANES_INCLUDED
#define CITY_PANES_INCLUDED

// x: closer than this you look into real rooms (0 never), y: closer than this a closed pane shows a room (0 never).
float4 _CitySee;

// To the right for somebody who looks at a wall with this normal.
float3 CityRight(float3 n)
{
    return normalize(float3(-n.z, 0.0, n.x) + float3(0.000001, 0, 0));
}

// pane: x, y the place in the window (0..1), z, w its size in steps of 2 cm.
float3 CityPaneMiddle(float3 positionWS, float3 n, float4 pane)
{
    float2 size = pane.zw * 5.1;
    return positionWS - CityRight(n) * ((pane.x - 0.5) * size.x) - float3(0, 1, 0) * ((pane.y - 0.5) * size.y);
}

float3 CitySink(float3 positionWS, float3 n, float code, float4 pane, bool clear)
{
    int all = (int)(code + 0.5);
    int kind = all & 31;
    bool open = all >= 32;
    if (kind == 7)
    {
        // A painted door sinks where the real door is shown. The distance is also in DoorView.
        float2 away = positionWS.xz - _WorldSpaceCameraPos.xz;
        positionWS.y -= dot(away, away) < 54.0 * 54.0 ? 40.0 : 0.0;
    }
    else if (kind == 12 && open)
    {
        positionWS.y -= _CitySee.x > 0.0 ? 40.0 : 0.0;
    }
    else if (kind == 3 && open)
    {
        // All corners of a window use its middle, so that they go together.
        float3 away = CityPaneMiddle(positionWS, n, pane) - _WorldSpaceCameraPos;
        bool near = dot(away, away) < _CitySee.x * _CitySee.x;
        positionWS.y -= near != clear ? 40.0 : 0.0;
    }
    return positionWS;
}
#endif
