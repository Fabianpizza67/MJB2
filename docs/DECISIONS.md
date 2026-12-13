# Decisions

## Decisions made while unattended

### General
- Work happens on branch `feature/furniture-daynight-settings` (not directly on `main`); merge when happy.
- Self-tests live in the editor menu **City/Run Self-Tests** (`Scripts/Core/Editor`). They call the game code
  directly instead of using Unity Test Framework assemblies, because test asmdefs cannot reference the
  default `Assembly-CSharp` where the game scripts live.

### Part 1 - Street furniture (City/Build Furniture)
- Streetlights stand on the **house-side sidewalks** (Z = ±18.35), not the quay side: the quay sidewalk is
  split by the crossing road and the arched bridge lands on it. X = -75 to 75 every 25 m: 7 per road, 14 total.
- Each light: 6 m pole, 1.6 m arm over the bike lane, emissive lamp box, and an additive **glow sphere**
  (URP Unlit, transparent, additive, no shadows). No `Light` components at all.
- Lamp and glow materials are created **off** (emission black, glow black, glow renderers disabled);
  DayNightCycle switches them at runtime on material copies so the assets never change in play mode.
- Benches face the canal on the quay sidewalks (8 per side), placed between trees and away from both bridges.
- Bike racks: 2 x 5 inverted-U hoops on the north sidewalk either side of the supermarket door, running
  across the sidewalk so at least 1.9 m stays free.
- 20 trees: 10 per quay sidewalk, trunk collider only; crowns (2 or 3 spheres, fixed random seed so a rebuild
  gives the same trees) have no colliders.
- Traffic signs (no text other than "30", no real logos): 2 x speed 30 at the street ends, 2 x priority road
  diamonds, 2 x no-entry discs at the feet of the bike bridge.
- Bollards every 4 m along both quay edges, skipping both bridges and the tops of the quay steps.
- GPU instancing is enabled on every shared material. Note: URP's SRP Batcher takes priority over
  instancing for these Lit materials; both are on, Unity picks the cheaper path.
- Everything is marked static for batching (TextMeshPro objects excluded).

### Part 2 - Day and night (DayNightCycle)
- Amsterdam time is computed by hand (UTC+1, UTC+2 between the last Sundays of March and October at
  01:00 UTC) in `SunMath.cs` instead of `TimeZoneInfo`, so Windows, macOS and Linux dedicated servers
  behave the same without relying on installed time zone data.
- The server writes the time of day (hours) to a `NetworkVariable<float>` every 5 s and right after a skip;
  clients advance it locally between updates. No per-frame network traffic.
- Displayed time glides towards the target at 6 game-hours per second, so F5 jumps and late joins never
  make the lighting pop.
- Sun path (rough December): sunrise 08:00, sunset 17:00, highest 20 degrees at 12:30, rising in the
  south-east (125) and setting in the south-west (235). Day and night are stretched separately.
- At night the sun stays on the same path below the horizon with intensity 0 and its shadows switched
  off (saves the shadow pass). No moonlight; the night look comes from a dark blue flat ambient colour.
- Ambient lighting switches to Flat colour at runtime (night, twilight, day colours blended by sun height).
- Streetlights fade in below +3 degrees sun height and are fully on below -3 degrees.
- Runtime copies of the lamp and glow materials are swapped onto all lamps once at start, so all lamps
  still share one material and the assets never change in play mode.
- The lamp material keeps a tiny non-black emission colour in the asset: URP removes the `_EMISSION`
  keyword from materials with pure black emission, which could strip the emissive variant from builds.
- F5 (new `System/DebugSkipTime` action) adds 3 hours. Clients ask the server with an RPC; the server only
  obeys when it is itself a development build or the editor, so release servers ignore it.
- Before connecting (start menu) the cycle runs on the local clock so the menu shows the right light.
- The cycle lives on a scene object `DayNight` (in-scene NetworkObject + DayNightCycle).
