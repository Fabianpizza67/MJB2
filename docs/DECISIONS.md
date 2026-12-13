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
