// Rain on all windows of a car, drawn over its glass. The mesh gives the place on the pane in metres (from its middle) and the number of the pane.
// Three things together: drops that sit and grow, drops that run and leave a trail of beads, and a thin film in between. The car counts how far the
// running drops went (VehicleVisual.Rain.cs), so nothing jumps when it speeds up; the faster it goes, the more the wind takes over from the weight: up
// the windscreen and backwards along the sides. Where a wiper passed everything starts again: the time since the last pass is worked out from the
// movement of the wipers, so nothing has to be remembered in a texture.
// _RAIN_DROPS off (Low): only the film. _CAR_GLOSS (High and Ultra): a drop shows the picture of the frame before, upside down like a real one.
Shader "CityGame/VehicleRain"
{
    Properties
    {
        _Film ("Wet film", Range(0, 0.4)) = 0.1
        _Rain ("Wet, rain clock, seconds without rain, wind", Vector) = (0, 0, 0, 0)
        _Run ("Metres down, up, sideways; own number", Vector) = (0, 0, 0, 0)
        _Wiper ("Seconds into this wipe, one way, between two, since they lie", Vector) = (0, 0.6, 1000, 1000)
        _WiperShape ("Two pivots, length, height of the glass", Vector) = (0, 0, 0, 0)
        _PaneA ("Whole: windscreen, rear, front left, rear left", Vector) = (1, 1, 1, 1)
        _PaneB ("Whole: front right, rear right", Vector) = (1, 1, 0, 0)
        _Down ("Open: front left, rear left, front right, rear right", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _RAIN_DROPS
            #pragma multi_compile_fragment _ _CAR_GLOSS
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(_CAR_GLOSS) && defined(_RAIN_DROPS)
            #define CITY_MIRROR
            #endif
            #include "CityAir.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Film;
                float4 _Rain;
                float4 _Run;
                float4 _Wiper;
                float4 _WiperShape;
                float4 _PaneA;
                float4 _PaneB;
                float4 _Down;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 pane : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 pane : TEXCOORD0;
                half3 light : TEXCOORD1;
                float eye : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.pane = input.pane.xyz;
                int number = (int)(input.pane.z + 0.5);
                if (number > 1 && input.pane.y < 0.0)
                {
                    // A window that slides down takes its drops along: what is at the lower edge now was higher up on the glass.
                    output.pane.y = lerp(input.pane.y, -input.pane.y, _Down[number - 2]);
                }
                output.light = SampleSH(half3(0, 1, 0)) + GetMainLight().color * 0.15h;
                output.eye = output.positionCS.w;
                return output;
            }

            // ---------------------------------------------------------------- wipers

            float Passed(float u)
            {
                // The arm moves like a cosine: when was it last at this part of its way, up or down?
                float way = acos(clamp(1.0 - 2.0 * u, -1.0, 1.0)) / PI * _Wiper.y;
                float up = _Wiper.x - way;
                float down = _Wiper.x - (2.0 * _Wiper.y - way);
                up += up < 0.0 ? _Wiper.z : 0.0;
                down += down < 0.0 ? _Wiper.z : 0.0;
                return min(up, down) + _Wiper.w;
            }

            // Seconds since a wiper wiped this place of the windscreen; large where no wiper comes. at: metres from the middle, and from below.
            float SinceWiped(float2 at)
            {
                float since = 1000.0;
                for (int i = 0; i < 2; i++)
                {
                    float2 d = at - float2(i == 0 ? _WiperShape.x : _WiperShape.y, 0.015);
                    float r = length(d);
                    float degrees = atan2(d.x, max(d.y, 1e-4)) * 57.29578;
                    if (r < _WiperShape.z && r > _WiperShape.z * 0.14 && degrees > 4.0 && degrees < 88.0)
                    {
                        since = min(since, Passed(saturate((86.0 - degrees) / 82.0)));
                    }
                }
                return since;
            }

            #if defined(_RAIN_DROPS)
            // ---------------------------------------------------------------- drops: xy the slope of the water, z how much water is here

            float4 Hash(float2 p)
            {
                float4 q = frac(p.xyxy * float4(0.1031, 0.1030, 0.0973, 0.1099));
                q += dot(q, q.wzxy + 33.33);
                return frac((q.xxyz + q.yzzw) * q.zywx);
            }

            half3 Bead(float2 from, float size, float pixel)
            {
                float d = length(from) / max(size, 1e-5);
                half body = (half)smoothstep(1.0, 1.0 - clamp(pixel * 1.6 / max(size, 1e-5), 0.12, 0.9), d);
                // Smaller than a pixel: it only leaves a little of itself.
                body *= (half)saturate(size / pixel);
                return half3((half2)(from / max(size, 1e-5)) * body, body);
            }

            // One layer of drops that sit still. Each has a place of its own, grows, gets too heavy and goes, and comes back somewhere else.
            half3 Sitting(float2 at, float perMetre, float seconds, float largest, float many, float since, float pixel, float own)
            {
                float2 cell = floor(at * perMetre);
                float4 h = Hash(cell + own);
                float life = seconds * (0.7 + 0.8 * h.w);
                float turn = _Rain.y / life + h.z;
                float4 g = Hash(cell + own + 19.0 * floor(turn));
                float age = frac(turn) * life;
                // Wiped away: a new one comes within a while, but never without new rain.
                float fresh = since - _Rain.z - g.w * seconds * 0.35;
                age = min(age, fresh);
                float there = step(0.0, age) * step(g.z, many);
                float grown = saturate(age / life);
                float size = largest * (0.45 + 0.55 * g.x) * (0.30 + 0.70 * sqrt(grown)) * smoothstep(1.0, 0.94, grown) * there;
                // Drying: the small ones go first, the rest get smaller.
                size *= saturate(_Rain.x * 1.8 - g.y * 0.8);
                float2 local = (frac(at * perMetre) - 0.5) / perMetre;
                float room = max(0.0, 0.5 / perMetre - largest);
                float2 from = local - (g.xy - 0.5) * 2.0 * room;
                // Not quite round: a little heavier below.
                from.x *= 1.0 + 0.35 * (from.y / max(size, 1e-5)) * (h.x - 0.2);
                return Bead(from, size, pixel);
            }

            // Drops that run. way.y counts along the way they go, way.x across it; the slope of the water counts backwards along it. The fourth number is how clean the glass is wiped behind them.
            half4 Running(float2 way, float gone, float many, float since, float speed, float pixel, float own)
            {
                const float Lane = 0.044;
                const float Apart = 0.62;
                float lane = floor(way.x / Lane);
                float4 h = Hash(float2(lane, own + 3.0));
                // They stick and slip: now slow, then a jerk.
                float going = gone * (0.6 + 0.9 * h.x) + h.y * 5.0;
                going += 0.10 * sin(going * 9.0 + h.z * 6.0);
                float behind = (going - way.y) / Apart;
                float number = floor(behind);
                behind = frac(behind) * Apart;
                float4 g = Hash(float2(lane + 57.0 * own, number));
                float there = step(g.x, many) * saturate(_Rain.x * 2.0 - g.y);
                // The way over the glass is never straight, but it stays the same.
                float bend = 0.0028 * sin(way.y * 21.0 + g.z * 6.3) + 0.0012 * sin(way.y * 67.0 + g.w * 6.3);
                float across = way.x - (lane + 0.5) * Lane - (g.w - 0.5) * 0.012 - bend;
                float size = (0.0040 + 0.0030 * g.z) * there;
                // The head is longer than wide; behind it the water gets thin. Where a wiper came after the drop there is no trail.
                float2 head = float2(across, (behind - size * 1.3) * (behind < size * 1.3 ? 0.9 : 0.55));
                half3 water = Bead(head, size, pixel) * (half)saturate(since * 6.0);
                half left = (half)(there * step(behind / max(speed, 0.02), since) * smoothstep(Apart, Apart * 0.25, behind) * step(size * 1.3, behind));
                float bead = floor(way.y * 70.0);
                float4 b = Hash(float2(bead, lane + own));
                float2 at = float2(across - (b.x - 0.5) * size * 0.7, (0.5 - frac(way.y * 70.0)) / 70.0);
                half3 drop = Bead(at, size * (0.22 + 0.38 * b.y) * step(b.z, 0.62), pixel) * left;
                water = drop.z > water.z ? drop : water;
                half clean = left * (half)smoothstep(size * 1.05, size * 0.45, abs(across));
                return half4(water, clean);
            }

            half3 Over(half3 below, half3 above)
            {
                return above.z > below.z ? above : below;
            }
            #endif

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                int number = (int)(input.pane.z + 0.5);
                float2 at = input.pane.xy;
                float whole = number < 4 ? _PaneA[number] : _PaneB[number - 4];
                clip(whole - 0.35);
                float since = 1000.0;
                if (number == 0)
                {
                    since = SinceWiped(float2(at.x, at.y + _WiperShape.w * 0.5));
                }
                half wet = (half)_Rain.x;
                // Behind the wiper the film comes back quickly while it rains, and not at all when it does not.
                half again = (half)saturate((since - _Rain.z) * 0.8);
                half alpha = _Film * wet * again;
                half3 color = input.light * 0.7h;

                #if defined(_RAIN_DROPS)
                // With real drops the film between them can be thinner.
                alpha *= 0.6h;
                float pixel = max(length(ddx(at)), length(ddy(at))) + 1e-5;
                float own = _Run.w + number * 11.0;
                float wind = _Rain.w;
                // In front the wind blows small drops away before they grow.
                float full = (0.55 + 0.35 * wet) * (number == 0 ? 1.0 - 0.45 * wind : number == 1 ? 0.8 : 1.0);
                float quick = number == 0 ? 1.0 - 0.5 * wind : 1.0;
                half3 water = Sitting(at, 50.0, 17.0 * quick, 0.0068, full * 0.62, since, pixel, own);
                water = Over(water, Sitting(at + 1.7, 100.0, 11.0 * quick, 0.0034, full * 0.8, since, pixel, own + 5.0));
                [branch] if (pixel < 0.0022)
                {
                    half3 fine = Sitting(at + 3.1, 230.0, 6.0, 0.0014, full, since, pixel, own + 9.0);
                    water = Over(water, fine * 0.8h);
                }

                // Which way the running drops go on this pane.
                float2 way;
                float gone;
                float speed;
                float many;
                // The way they go, on the pane.
                float2 to;
                if (number == 0)
                {
                    bool rises = wind > 0.45;
                    // Up the glass they also spread to the sides.
                    way = rises ? float2(at.x / (1.0 + 0.6 * max(0.0, at.y + _WiperShape.w * 0.5)), at.y) : float2(at.x, -at.y);
                    to = float2(0.0, rises ? 1.0 : -1.0);
                    gone = rises ? _Run.y : _Run.x;
                    speed = rises ? 0.05 + 0.55 * wind : 0.11;
                    many = rises ? saturate((wind - 0.45) * 2.5) * 0.75 : saturate((0.45 - wind) * 3.0) * 0.5;
                }
                else if (number == 1)
                {
                    way = float2(at.x, -at.y);
                    to = float2(0.0, -1.0);
                    gone = _Run.x;
                    speed = 0.11;
                    many = 0.35;
                }
                else
                {
                    // Along the sides: from straight down to nearly straight back. Seen from outside, back is to the left on the left side.
                    float turn = wind * 1.32;
                    float back = number < 4 ? -1.0 : 1.0;
                    to = float2(back * sin(turn), -cos(turn));
                    way = float2(dot(at, float2(-to.y, to.x)), dot(at, to));
                    gone = _Run.z;
                    speed = 0.1 + 0.7 * wind;
                    many = 0.45 + 0.2 * wind;
                }
                half4 run = Running(way, gone, many * saturate(_Rain.x * 1.2), since, speed, pixel, own + 2.0);
                // Back from "along the way" to the pane, for the slope of the water.
                float2 beside = number < 2 ? float2(1.0, 0.0) : float2(-to.y, to.x);
                half2 slope = (half2)(beside * run.x - to * run.y);
                water *= 1.0h - run.w;
                alpha *= 1.0h - 0.6h * run.w;
                water = Over(water, half3(slope, run.z));

                half body = water.z;
                // A drop is a lens that shows the world upside down: the bright sky below, the dark street above.
                half low = saturate(0.5h - water.y * 0.62h);
                half3 lens = lerp(input.light * 0.09h, CitySky(float3(0, 0.25, 1)) * 0.95h, low * low);
                half strong = lerp(0.40h, 0.72h, low);
                #if defined(CITY_MIRROR)
                [branch] if (_CityMirror.x > 0.5 && body > 0.02h)
                {
                    float2 there = GetNormalizedScreenSpaceUV(input.positionCS);
                    // Across the pane is to the right for who is inside, and to the left from outside.
                    float side = dot(ddx(at), float2(1, 0)) >= 0.0 ? 1.0 : -1.0;
                    float near = saturate(0.8 / max(input.eye, 0.3));
                    float2 bent = float2(-water.x * side * _ScreenParams.y / _ScreenParams.x, -water.y) * (0.10 + 0.20 * near);
                    #if UNITY_UV_STARTS_AT_TOP
                    bent.y = -bent.y;
                    #endif
                    there = clamp(there + bent, 0.01, 0.99);
                    // The inside of the car is in that picture too; a drop does not show that.
                    half outside = (half)saturate((SAMPLE_TEXTURE2D_LOD(_CityLastDepth, sampler_CityLastDepth, there, 0).r - input.eye - 0.6) * 2.0);
                    half3 seen = SAMPLE_TEXTURE2D_LOD(_CityLastPicture, sampler_CityLastPicture, there, 1.0).rgb;
                    lens = lerp(lens, min(seen, 6.0h) * (0.55h + 0.6h * low), 0.8h * outside);
                    strong = lerp(strong, 0.9h, outside);
                }
                #endif
                // A dark edge, and a small light from above on the side where the sky is.
                half edge = saturate(dot(water.xy, water.xy));
                lens *= 1.0h - 0.45h * edge * edge;
                half2 to0 = water.xy - half2(-0.30h, 0.42h);
                lens += CitySky(float3(0, 0.8, 0.6)) * (0.8h * saturate(1.0h - dot(to0, to0) * 14.0h) * step(0.5h, body));
                color = lerp(color, lens, saturate(body * 2.0h));
                alpha = max(alpha, body * strong);
                #endif
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
