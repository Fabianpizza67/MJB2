# Performance measurements

Measured in the editor in Play mode (Unity 6000.3.6f1, URP) with a 1280x720 camera of 70 degrees vertical FOV at
eye height, view distance per level (Low 150 m, Medium 300 m, High 600 m), sun at 13:00 (day) and 22:00 (night).
Numbers are the editor's rendering statistics for that one camera (`UnityStats`): draw calls include shadow
map draws.

Spots:
- **Spawn**: (-7, 2.6, 7) looking east along the main street and canal.
- **Square**: (-35, 2.6, 60) looking north over the town hall square.
- **Park**: (0, 2.6, -73) looking south into the park.

## Results (after part 7)

| Level | Spot | Draw calls day / night | Triangles day / night | Shadow casters (day) |
|---|---|---|---|---|
| Low | Spawn | 89 / 104 | 274k / 208k | 20 |
| Low | Square | 53 / 34 | 240k / 113k | 25 |
| Low | Park | 37 / 28 | 88k / 46k | 10 |
| Medium | Spawn | 547 / 401 | 424k / 264k | 188 |
| Medium | Square | 471 / 97 | 406k / 57k | 381 |
| Medium | Park | 115 / 65 | 72k / 30k | 51 |
| High | Spawn | 1660 / 1176 | 1.11M / 654k | 526 |
| High | Square | 1203 / 213 | 1.12M / 110k | 1008 |
| High | Park | 210 / 137 | 116k / 57k | 74 |

Targets for Low (at most about 150 draw calls, under 300k triangles) are met at all three spots, by day and at
night. Night is cheaper on most spots because the sun's shadow pass is skipped; at spawn on Low it is a bit
higher because the lamp glow quads switch on.

Frame rate on the development machine (RTX 4070, Ryzen 7 7700X, editor, spawn): Low 770 fps, Medium 660 fps,
High 410 fps. **Not measured on the target hardware** (10th gen i3 with integrated graphics, MacBook Air M3):
those need a hand test with the in-game FPS counter.

Mesh memory of the merged scenery in Play mode: 103 MB of merged meshes plus 57 MB for the Low combined meshes.

## Before part 7 (after parts 5 and 6)

| Level | Spawn | Square | Park |
|---|---|---|---|
| Low | 300 | 161 | 130 |
| Medium | 650 | 443 | 155 |
| High | 1906 | 1422 | 296 |

## What changed in part 7

1. **Low combined meshes** (`LowCombined`, `CityVertexColorLit.shader`). On Low every scenery material is a
   plain colour, so after merging, all plain-colour meshes of a cell (same layer and shadow settings) are
   combined again into one mesh whose colour is stored in the vertices, drawn with one shared material.
   On Low only those are drawn; Medium and High draw the separate textured meshes. Switching levels in play
   flips the renderers instantly. Spawn on Low went from 271 to 89 draw calls. The combined meshes keep only
   positions, normals and colours (57 MB). The shader has Lambert lighting, main light shadows, per-pixel
   street lights, ambient and a rough sky reflection, tuned to match URP Lit on Low within a few percent.
2. **Merge grid centred on the map origin**: the spawn and the main canal used to sit on the corner of four
   160 m cells, so every material was drawn four times there.
3. **One merge group per material and cell**: small parts with shadows switched off no longer form a second
   group of the same material (a few tiny parts now cast shadows, which is invisible).
4. **Flat ground casts no shadows**: thin surfaces lying on the ground (roads, pavements, grass, water,
   paint) are merged as shadow receivers only, which shortens the shadow pass on every level.
5. **Fog per pixel** in the new shaders: merged meshes have very long triangles, and per-vertex fog smeared
   far fog over the foreground.
6. **Generated meshes are destroyed with their objects** (`OwnedMesh`): every Play session in the editor
   used to leave all merged meshes behind in memory.

## Per-frame work

- No allocations in `Update`/`LateUpdate` in the game scripts (checked with a scan of every Update method;
  the FPS counter builds its text twice a second only while it is shown).
- No `FindObjectOfType` or `GameObject.Find` in any Update method. Quality components re-apply only when the
  quality level, camera, view distance or sun position changes.

## Not optimised further (and why)

- Medium and High stay at 400-1700 draw calls in the dense spots. They use separate textured materials per
  surface, which the Low trick cannot combine, and their budget is not set in the task. With the SRP batcher
  these draws are cheap on the CPU; the hand test on the MacBook should confirm Medium there.
