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

## Characters (code-built bodies)

- **One mesh, one material per person.** Each look is one flat-shaded, vertex-coloured mesh of about 720
  triangles (body, head, hair and facial hair merged). There are no textures and no bones. Identical looks share one
  mesh: the cache is reference counted and drops the mesh when nobody uses it. Height is the transform scale,
  so it never makes a new mesh. All people share `CharacterWorld.mat` (shader `CityGame/Character`, SRP batcher compatible).
- **Cost per person**: one draw call, plus one shadow draw on levels with sun shadows. The own body is
  shadows-only (it is not drawn for the first-person camera). Headless servers build no meshes at all.
- **Network**: 17 bytes of look per player for everyone (packed body, outfit, uniform, made), plus 1 byte for
  "card in hand". Names and card details go to the owner only, and a shown card goes only to the one viewer.
- **Studio** (creator and ID portraits): its own camera on layer 30, 1000 m below the city, without shadows or
  post-processing. While the creator is open the world cameras are off, so the creator costs less than the street.
  A portrait is rendered once into a small render texture when the card is shown, never per frame.

### Measured (rough, editor, 2026-12-15)

Host in Play mode, quality Low, 2766x913 game view (wider than 21:9), 32 characters with random looks
standing in view at the arrival spot:

| | fps | batches / draw calls | triangles |
|---|---|---|---|
| street only | 664 | 115 | 210 k |
| + 32 characters | 673 | 148 | 233 k |

So 32 people add about 33 draw calls and 23 k triangles. That is far below what the street itself costs, and it
fits the 45 fps budget on the weakest target if the street already does. The development PC is much faster than the
10th-gen i3 laptop and the MacBook Air, so the fps column says nothing about them. Those two still need a hand test
with many players.

## Character animation (procedural rig)

- **How it is drawn**: every body is now a `SkinnedMeshRenderer` with 11 bones and one bone per vertex (`SkinQuality.Bone1`),
  still one mesh and one draw call per person, with fixed bounds (no per-frame bounds work). Bones are posed by code each frame
  (`CharacterAnimSystem`, one `LateUpdate` for everyone); there is no Animator, no clips and no blend trees.
- **Distance levels** (metres, per preset, 3 m hysteresis): Low 15 / 40, Medium 25 / 60, High 30 / 80. Near: every frame, all
  details. Medium: 15 updates a second, staggered over characters, without breathing, sway and hip turn. Far: renderer off and no
  animation work; only the networked state is kept. Fades take 0.4 s with 6 shared dithered materials (SRP batcher stays on).
- **Allocations**: none in steady state. Poses, layers and buffers are made once per character; `CharacterAnimSystem` reports the
  bytes it allocated each frame (`LastAllocatedBytes`) and the tests require 0.

### Measured (editor, 2026-12-15, `City/Run Animation Play Test`)

Host in Play mode, quality Low, 32 stand-ins with random looks doing a mix of everything (walk, sprint, jump, sit, emote, hold,
turn, look) all within 10 m, so all of them at the near level: the worst case. Averages over 400 frames, two runs:

| | fps | batches | triangles | animation CPU | GC per frame |
|---|---|---|---|---|---|
| street only (own player) | 620 - 646 | 118 | 220 k | - | - |
| + 32 animated characters | 474 - 524 | 146 | 242 k | 0.16 - 0.18 ms | 0 B |

The animation itself costs about 5 microseconds per character per frame on the development PC. A 10th-gen i3 is perhaps 3 to 4
times slower per core, so about 0.7 ms for 32 people at near, and much less in a real crowd where most are medium or far. The
fps drop includes the skinning, which Unity does on the GPU where it can. The weak laptop and the MacBook Air are still untested.

### Network cost of the animation

Payload bytes, without the transport and NGO message headers, which did not change:

| What | Before | Now | Per second |
|---|---|---|---|
| State of another player (server to each client) | 20 B | 24 B | moving: 30 x 24 = 720 B/s (was 600), at rest about 24 B/s |
| Movement message (client to server) | | +1 B (look pitch) | about +30 B/s while moving |
| Seat and emote (network variables) | | 2 B + 1 B | only on change (sitting down, standing up, one emote) |

So the animation adds about 120 B/s per moving player for each other player who sees them, and about 4 B/s for a player at rest.
One case uses more: a player standing still but looking up or down by 2 degrees or more now counts as moving, so their state
goes at the moving rate while they look around (at most 720 B/s, as for walking). With 32 players all moving, each client
receives 31 x 720 = about 22 KB/s of states, up from about 18.6 KB/s.

## Cars (vehicles step 1)

### Per car (car step 4, 2026-12-19; wheels included, interior not)
| Model | High, within 28 m | Simple | Far |
|---|---|---|---|
| Zeppa Uno | 6544 | 2036 | 764 |
| Orvik E | 6272 | 1966 | 748 |
| Lindro Familia | 6870 | 2066 | 768 |
| Lindro Sedan | 6962 | 2060 | 752 |
| Corvane EQ | 6670 | 1950 | 738 |
| Astrel Terra | 6934 | 2128 | 792 |
| Velcore Fulmine | 6960 | 2118 | 764 |
| Police car | 7140 | 2162 | 870 |
| Corvane Halden (new) | 6990 | 2086 | 770 |

Only quality High uses the High body. Low, Medium and High change to Far at 32, 60 and 90 m. Draw calls per car with the lights off: 15 High, 11 Simple, 2 Far.
Before this step a car had 1380 to 1460 triangles at every distance. Lamp groups swap a shared material; undamaged cars share one mesh per model and paint,
dents give that one car its own copy. Beyond 160 m (96 m at Low) a car casts no shadow.

### 12 cars driving, Low (`City/Run Vehicle Play Test`, editor host, 2026-12-17)
- 1.7 ms per frame for the whole frame in the editor on the development PC (not the target laptop), 69 batches,
  about 13 500 triangles in view, **0 bytes allocated per frame** on the main thread while 12 cars drive and 4 make sound.
- Simulation: one car step is four raycasts plus the tyre model; the server runs every driven car, clients only their own
  (prediction) and play the others back.
- Sounds (car step 4): the nearest 6 / 4 / 3 cars (High / Medium / Low) have all their sounds, the next 8 / 6 / 3 one plain loop, the rest
  none; at most 3 sirens. All clips (about 2.1 million samples) are made once in code: about 75 ms on 6 cores of the test computer, 320 ms on one, ready 0.3 s
  after the first car. Measured in the editor with nine cars, engines and horns on: **0.023 / 0.020 / 0.015 ms per frame** on the main thread
  on High / Medium / Low and 0.4 / 0.4 / 0.3 % load on the audio thread, no garbage. The test computer is fast; a weak PC was not measured.
- Mirrors (own car only, off by default at Low): one 256x96 render texture drawn every second frame, no shadows, no
  post-processing, no small details.
- Not measured on the target i3 laptop or the MacBook Air (no access while unattended).

### Network cost
| Message | Size (payload) | Rate |
|---|---|---|
| Driver to server: commands (`VehicleBatch`) | 5 + 7 per command (6 before protocol 7); with the two previous messages repeated about 45 bytes | 30/s, unreliable |
| Server to driver: true state (`VehicleOwnerState`) | 83 bytes | 30/s while driving |
| Server to everybody else (`VehicleOtherState`) | 28 bytes | 30/s while the car moves, about 1/s at rest |
| Seats, lamps, lock, status (network variables) | 2-24 bytes | only when they change |

So a driver sends about 1.3 KB/s and receives about 2.5 KB/s for the own car; every other moving car costs a watcher
about 0.85 KB/s (plus NGO headers). Twelve moving cars nearby: about 10 KB/s per player.

## Test pad lamps at night (2026-12-17)

48 code-built lamps light the car test pad: 36 along the outside of the oval (every 32 m on the straights, every 22.5 degrees in the
curves), 6 floodlight masts on the edges of the car lot, 2 under the pump canopy, one at the charger and 3 at the garage.

| Part | Cost |
|---|---|
| Poles and arms | inside the pad's one existing mesh (no extra draw call) |
| Lamp heads | 1 mesh, 1 draw call, about 580 triangles, emissive (follows the city's lamp factor) |
| Light on the ground | 1 mesh of 48 soft additive quads (96 triangles), 1 draw call, only drawn at night or in a storm |
| Real lights | none added: the heads join the city's lamp list, so its pool of 4 (Low), 8 (Medium) or 16 (High) shadowless point lights moves here |

`City/Run Vehicle Play Test` now measures at night (23:00): Low, editor host, 12 cars driving on the pad: 1.88 ms per frame,
0 bytes allocated per frame, 62 batches, about 12 400 triangles (the day measurement before was 1.76 ms, 69 batches, 13 500
triangles from a slightly different view; the lamps fit in the same budget).

## Steering wheel and handling rework (18 December 2026)

`City/Run Vehicle Play Test` (Low, night, editor host, 12 cars driving on the pad) after the new tyre model, wheel input and force
feedback: 1.69 ms per frame, 0 bytes allocated per frame, 49 batches, about 9 300 triangles (1.88 ms before). The camera view decides
the batches and triangles, so only the first two numbers say something about this change. The extra sums for the telemetry overlay
and the force feedback are only done for the own car, and only when the overlay is open or a wheel is in use. Force feedback runs on
its own thread, at most 125 updates a second, and only sends what changed. Not measured on a weak laptop.

## The new island and rooms (22 December 2026)

### Cells and distances

| What | Size or distance |
|---|---|
| Cell of the island | 40 x 40 m, 59 cells, one mesh and one mesh with all texts per cell |
| Island cells come in | view distance + 10 m: 160 m on Low, 310 m on Medium, 420 m (the most) on High |
| Island cells go | 30 m further than that, so nothing flickers at the edge |
| Old city objects | switched off and on with the same distances |
| Public rooms / apartments / apartment stairs | made at 24 / 9 / 14 m, gone 6 m further; the server makes them 6 m earlier |
| Parked cars sent to a player | from 350 m, until 420 m |
| Work per frame while loading | one mesh or three texts; the sums run on two worker threads |

The whole island is about 107 000 vertices and 52 000 triangles.

### Measured (`City/Run Island Performance Test`, editor host, development PC, Game tab, nothing else running)

| Place | Low: draw calls / triangles / frame | High: draw calls / triangles / frame |
|---|---|---|
| Old city, spawn (to compare) | 113 / 288 723 / 6.6 ms | 1725 / 1 052 780 / 9.1 ms |
| Canal street on the island | 54 / 198 988 / 6.7 ms | 539 / 300 063 / 7.5 ms |
| Back street on the island | 58 / 207 139 / 5.8 ms | 460 / 257 219 / 7.4 ms |
| In the cafe | 64 / 232 145 / 5.8 ms | 911 / 689 609 / 7.8 ms |
| In an apartment | 69 / 201 036 / 6.2 ms | 896 / 716 814 / 7.4 ms |
| In the town hall | 65 / 209 175 / 6.6 ms | 1046 / 714 986 / 7.7 ms |

Batches are the same as draw calls (within 5). Driving at 80 km/h from the old city to the island on Low: middle frame 5.4 ms, 99 % under
13.0 ms, longest 20.0 ms over 3129 frames. Far in the west 12 of the 59 cells of the island are loaded, on the island 30; there 1183 of the 1801
old city objects are off.

The city sounds use at most eight sources and look around five times a second. The two pieces of music and the other sounds are calculated on
another thread when they are first needed: about 100 seconds of sound, at most 9 MB. Their cost was not measured on its own; the frame times above
include them.

These are editor numbers from a fast PC. The frame times include the editor itself and say nothing certain about a weak laptop. **Not
measured on the target laptop.**

## The big island (build 7, 22 December 2026)

### Measured (`City/Run Island Performance Test`, editor host, development PC with a Ryzen 7 7700X)

**The High numbers in this table are wrong, see "Measured again" below:** the graphics card was still slow after standing idle and other programs used it.

Taken when the ground, roads and buildings of the big part were there, **before** the new rooms, the people behind the counters and the ships.

| Place | Low: draw calls | High: draw calls / frame |
|---|---|---|
| Old city, spawn | 126 (384 000 triangles) | 2006 / 16.1 ms |
| Canal in the new town | 54 | 187 to 1022 / 6.4 to 10.9 ms (all new places) |
| Shopping street | 54 | |
| Large junction | 60 | |
| Ferry quay | 50 | |
| Police station and offices | 59 | |
| Farmland | 41 | |
| In the cafe, an apartment, the town hall | - | 17.1, 17.8, 19.3 ms |

On Low every place took 5 to 6 ms a frame. Driving over the island at 100 km/h on Low: middle frame 4.9 ms, 99 % under 11.9 ms, longest 24.1 ms over 7234 frames.

New rooms are made on a worker thread in 2 to 90 ms. Triangles: row house from 8 600, police station and prison 33 000, supermarket 116 000 (87 000 on Low).
The frame time inside the new rooms was not measured again.

### The server

`-onlineparts Load`: a server in the editor and 10 real client programs, each at another house over the whole island. No limit on the frame rate.

| | One server frame | Memory (editor included) |
|---|---|---|
| Nobody online | 0.46 ms | 466 MB + 825 MB managed |
| 10 players standing, all over the island | 0.62 ms | 547 MB + 810 MB managed |
| 10 players moving at 6 m/s | 0.66 ms | 549 MB + 843 MB managed |

So about 0.02 ms and 8 MB for every player who is somewhere else. **32 players were not measured**: this PC has not enough free memory for 32 client programs. In a
straight line it would be about 1.1 ms a frame.

These are editor numbers from a fast PC. **Not measured on a laptop with an i3 or on the VM.**

### Measured again, with a warm graphics card (build 6 and build 7, 22 December 2026)

The old city on High seemed to have gone from 9 to 16 ms. It had not. With nothing changed, the same view went from 17.0 to 8.7 ms in about twenty seconds: the main thread was waiting for the graphics card, which was slow after standing
idle and busy with other programs. The test now waits until the frames are steady, always takes one o'clock in dry weather, and gives the time of the processor and the card separately. Build 6 was measured with the same test,
one minute before. Same PC (Ryzen 7 7700X, RTX 4070), editor host, middle frame:

| Place | Build 6 | Build 7 | Draw calls in build 7 |
|---|---|---|---|
| Old city spawn, High (start and end of the test) | 6.5 and 6.6 ms | 6.7 and 6.2 ms | 1864 |
| Old city spawn, Medium | 5.7 ms | 5.3 ms | 566 |
| Old city spawn, Low | 4.8 and 4.7 ms | 4.3 and 4.3 ms | 135 |
| Canal street, High | 6.3 ms | 6.0 ms | 721 |
| In the cafe, High | 6.5 ms | 6.3 ms | 948 |
| In an apartment, High | 6.3 ms | 6.0 ms | 946 |
| In the town hall, High | 6.6 ms | 6.1 ms | 1114 |
| In a new home, High / Medium / Low | - | 5.5 / 4.3 / 4.0 ms | 950 / 285 / 94 |
| The street of that home, High / Medium / Low | - | 5.4 / 4.3 / 4.2 ms | 627 / 235 / 84 |
| Shopping street, High / Low | - | 5.3 / 4.0 ms | 746 / 86 |
| Large junction, High / Low | - | 5.1 / 4.0 ms | 903 / 84 |
| Ferry quay, High / Low | - | 5.0 / 3.9 ms | 581 / 64 |
| Harbour with the big cargo ship, High / Medium / Low | - | 4.8 / 4.1 / 3.8 ms | 261 / 128 / 54 |

Rooms come and go as they should: none are drawn at the old city spawn and at the ferry, three in a street of homes, eight between the shops. The harbour and the new rooms cost less than the places next to them, so nothing was made simpler.

`-profilespot` with this test shows what the main thread does at the old city spawn, and what the picture costs without shadows, water and every material. About 4 ms of every frame here is the editor. **Not measured on a laptop.**

## Shops of players, stations and the car dealer (build 8, 22 December 2026)

`City/Run Island Performance Test` with `ISLAND_SPOTS=new` in the environment measures only these places. Same PC as above (Ryzen 7 7700X, RTX 4070), editor host, warm graphics card, one o'clock, dry. The middle frame:

| Place | Low | High | Draw calls, Low / High |
|---|---|---|---|
| Old city spawn (start and end of the test) | 5.4 and 5.3 ms | 7.6 and 7.6 ms | 137 / 1861 |
| In a rented shop with four full shelves and a till | 5.0 ms | 7.0 ms | 89 / 915 |
| On the pavement in front of it | 5.0 ms | 7.0 ms | 108 / 944 |
| Petrol station Havenweg | 4.9 ms | 6.0 ms | 68 / 609 |
| In the car dealer, with the cars | 5.1 ms | 6.0 ms | 95 / 635 |

So the new places cost less than the old city. The main thread itself has 1.1 to 1.3 ms of work on Low there, the graphics card 0.2 to 0.3 ms.

The whole test was also run once more. Driving over the island at 100 km/h on Low: middle 5.2 ms, 99 % under 11.3 ms, longest 23.6 ms (build 7: 4.9, 11.9 and 24.1). All places were about 1 ms slower than in the table of build 7, also
places where nothing changed. Build 7 was not measured again next to it, so it is not known whether that is the PC at that moment or the game. The number of draw calls is the same.

There were no customers in the shop and one player. **Not measured on a laptop, on a Mac or in a build.**

## New trees, flowers, hedges and menus (2026-12-23)

Same measurement before and after (`IslandPerf -notravel`, editor, Ryzen 7700X with RTX 4070, middle frame in ms; two runs after). Not measured on the i3 laptop or the MacBook.

| Level, place | Before | After, run 1 | After, run 2 |
|---|---|---|---|
| Low, spawn | 6.6 | 5.8 | 5.5 |
| Low, park | 6.4 | 5.7 | 5.4 |
| Low, new town street | 6.3 | 5.2 | 5.2 |
| Low, harbour (hardly any trees) | 6.0 | 5.1 | 5.0 |
| Medium, spawn | 7.7 | 6.9 | 6.4 |
| Medium, park | 7.4 | 6.4 | 6.3 |
| High, spawn | 9.0 | 9.3 | 7.8 |
| High, park | 8.5 | 8.4 | 7.1 |
| High, canal street | 8.7 | 8.7 | 7.6 |

The harbour has hardly any trees and became faster too, so most of the difference is how busy the computer was. What can be said: the new trees do not cost measurable time. Draw calls on Low went up by about 15 everywhere, also without trees: that is the new HUD. Triangles: Low spawn 285k before and 286k after, Low park 117k and 124k, High spawn 1.11M and 1.02M.

## Coast, boats and racetrack (build 10, 23 December 2026)

`City/Run Island Performance Test` with `ISLAND_SPOTS=coast`. Editor host, Ryzen 7 7700X with RTX 4070, one player, dry. The middle frame in ms, with draw calls:

| Place | Low | Medium | High |
|---|---|---|---|
| Old city spawn (start and end of the test) | 7.6 and 7.6 (154) | 8.5 and 9.1 (586) | 10.2 and 10.0 (1625) |
| Harbour | 6.8 (78) | 8.0 (174) | 8.9 (320) |
| Marina | 6.8 (67) | 8.2 (154) | 9.0 (371) |
| Beach in the west | 6.4 (53) | 7.8 (73) | 8.6 (117) |
| Beach in the south | 6.6 (58) | 7.5 (90) | 8.5 (167), in a storm 8.9 |
| Racetrack, start straight | 7.4 (66) | 7.5 (111) | 8.7 (201) |
| Race stand | 7.3 (69) | 7.7 (122) | 8.5 (218) |
| Drag strip | 7.4 (80) | 7.8 (166) | 8.7 (345) |

Low, along the whole coast at 145 km/h: middle 5.9 ms, 99 % under 13.6 ms, longest 19.7 ms over 7241 frames. So loading does not make it hitch here.

Every new place is lighter than the old city spawn, on every level. Of a Low frame about 2 ms is work of the main thread and 0.2 ms the graphics card; most of the rest is the editor.
**Not measured on a laptop with a 13th generation i3 and its own graphics, on the MacBook or in a build,** and not with more than one boat on the water.

## Bikes and buses (build 13, 23 December 2026)

`City/Run Island Performance Test` with `ISLAND_SPOTS=rides`: at the market square, everything in view and counted. Editor host, Ryzen 7 7700X with RTX 4070, one player, dry. The middle frame in ms, with draw calls and triangles:

| In view | Low | Medium | High |
|---|---|---|---|
| Nothing | 4.3 (111, 93k) | 4.7 (286, 146k) | 5.4 (731, 308k) |
| 25 bikes | 4.4 (148, 114k) | 4.7 (363, 194k) | 5.5 (837, 355k) |
| 25 bikes and 4 buses | 4.4 (176, 121k) | 4.8 (409, 208k) | 5.6 (896, 377k) |
| Nothing, again | 4.5 (111, 93k) | 4.6 (302, 164k) | 5.8 (756, 330k) |

So the difference is smaller than the noise. 176 draw calls on Low is a bit over the aim of 150, but only with all buses and all rental bikes of the island in one view.
Low, along the bus line at 90 km/h (twice the speed of a bus) with everything driving: middle 4.7 ms, 99 % under 11.0 ms, longest 19.6 ms over 13521 frames.
A parked bike does nothing per frame: its script is switched off until somebody touches it. The inside of a bus is only drawn within 45 m.
**Not measured on a laptop with a 10th or 13th generation i3 and its own graphics, or on the MacBook,** and not with many players on buses.

## Living town (build 14, 24 December 2026)

A real test client (development build, 1920 x 1080, no frame limit) on a real test server on the same PC: Ryzen 7 7700X with RTX 4070. On the wide quay at (245, 18.8), looking along it.
"Empty" is the same picture with the town set to 0 and cleared.

| | Middle | 99 % under | Draw calls | Triangles |
|---|---|---|---|---|
| High, 76 people, 25 vehicles | 1.84 ms | 4.65 ms | 1101 | 657k |
| High, empty | 1.53 ms | 3.08 ms | 1007 | 605k |
| Low, 75 people, 22 vehicles | 1.17 ms | 2.53 ms | 243 | 324k |
| Low, empty | 0.98 ms | 2.36 ms | 186 | 238k |

With eight clients on this one PC, High: middle 3.6 ms, 99 % under 27 ms and one frame of 922 ms, while the other seven were running and had just been moved there. The PC was shared, so this says little about one player.

| Server | Town per frame | Whole server | Sent for the town |
|---|---|---|---|
| 1 player | 0.3 to 0.5 ms | 6 to 7 % of one core | 2.4 to 3.0 KB/s |
| 6 to 8 players together | 1.0 ms | 9 % of one core | 12.8 KB/s in total, about 2 KB/s each |

**Not measured on an i3 laptop with built-in graphics or on a MacBook Air M3.** The town adds about a fifth to a frame here; on a slow PC the 60 fps on High still has to be tried.

## Companies (build 15, 25 December 2026)

A real test client (development build, 1024 x 720, no frame limit, at noon, 14 seconds per view) on a real test server on the same PC: Ryzen 7 7700X with RTX 4070.
"Empty" is the same picture before anybody rented something. "Full" is the polder with all 15 fields in use, and the market with all 7 stalls rented, filled and with somebody behind them.

| | Middle | 99 % under | Draw calls | Triangles |
|---|---|---|---|---|
| Low, polder, empty | 0.72 ms | 1.27 ms | 102 | 99k |
| Low, polder, full | 0.74 ms | 1.30 ms | 104 | 115k |
| Low, market, empty | 0.85 ms | 1.42 ms | 142 | 98k |
| Low, market, full | 0.89 ms | 1.41 ms | 158 | 135k |
| High, polder, empty | 0.97 ms | 3.05 ms | 260 | 84k |
| High, polder, full | 1.00 ms | 3.04 ms | 267 | 100k |
| High, market, empty | 1.21 ms | 2.93 ms | 511 | 277k |
| High, market, full | 1.22 ms | 2.83 ms | 476 | 303k |

In all these pictures 52 to 77 town people and 11 to 21 cars were near; they move, so the numbers of two pictures differ a bit by themselves. The full market is just above the aim of 150 draw calls on Low.
The longest frame (up to 265 ms, once) is made by the measurement itself: it switches V-Sync off when it starts, and Windows waits for the last picture.

**Not measured on an i3 laptop with built-in graphics or on a MacBook Air M3,** and not on Medium.

## Homes (build 16, 25 December 2026)

A real test client (development build, 1024 x 720, no frame limit, noon) on a real test server on the same PC: Ryzen 7 7700X with RTX 4070, 6 to 7 seconds per view. "Full" is a detached house with 60 pieces of furniture, the most that is allowed.

| | Middle | 99 % under | Draw calls | Triangles |
|---|---|---|---|---|
| Low, inside, empty | 1.39 ms | 2.99 ms | 114 | 231k |
| Low, inside, full | 1.05 ms | 3.02 ms | 119 | 236k |
| Low, in front, empty | 1.38 ms | 2.99 ms | 125 | 178k |
| Low, in front, full | 1.37 ms | 2.80 ms | 131 | 183k |
| High, inside, empty | 2.36 ms | 3.83 ms | 847 | 560k |
| High, inside, full | 2.48 ms | 4.37 ms | 874 | 585k |
| High, in front, empty | 1.89 ms | 3.97 ms | 918 | 564k |
| High, in front, full | 2.47 ms | 4.15 ms | 928 | 598k |

People and cars of the town move, so two numbers differ a bit by themselves. All furniture of one home is one mesh with the shared material, made on another thread when somebody comes within 45 metres; that took about 14 ms there for the full house and nothing on the main thread.

**Not measured on an i3 laptop with built-in graphics or on a MacBook Air M3.** 847 draw calls on High is for the whole street; on such a laptop use Low or Medium.

## Vehicles one can walk in (build 18, 25 December 2026)

A real test client (development build, 1280 x 720, no frame limit, noon) on a real test server on the same PC: Ryzen 7 7700X with RTX 4070, 2 to 4 seconds per view.

| | Middle | 99 % under | Draw calls | Triangles |
|---|---|---|---|---|
| Low, Lindenkade, no bus | 0.75 ms | 1.61 ms | 148 | 255k |
| Low, the bus beside one | 0.76 ms | 1.53 ms | 170 | 256k |
| Low, in the bus | 0.74 ms | 1.51 ms | 146 | 255k |
| High, Lindenkade, no bus | 1.23 ms | 2.57 ms | 1158 | 659k |
| High, the bus beside one | 1.30 ms | 2.36 ms | 1241 | 696k |
| High, in the bus | 1.19 ms | 2.18 ms | 1180 | 667k |
| Low, on the deck of a moving yacht at sea | 1.38 ms | 3.03 ms | 37 | 17k |
| High, on the deck of a moving yacht at sea | 1.80 ms | 3.42 ms | 52 | 33k |
| High, in the motorboat in the marina | 2.21 ms | 3.91 ms | 240 | 112k |
| High, in the rowing boat in the marina | 2.56 ms | 4.39 ms | 167 | 75k |

**Not measured on an i3 laptop with built-in graphics or on a MacBook Air M3,** and not on Medium. The street on High has more draw calls than the one in the table of build 16, also without a bus; it is another street.

## The busy street on Low (build 19, 25 December 2026)

Build 18 and build 19 with the same test client steps on the same PC, 1920 x 1080, no frame limit, 4 seconds per view, 74 to 87 people, 10 to 21 cars and 3 to 12 bikes around. The graphics are the ones **built into the processor** of this PC (AMD Radeon with 2 units), which come closest to a laptop.

| Low, built-in graphics | Build 18: middle / 99 % under | Draw calls, triangles | Build 19: middle / 99 % under | Draw calls, triangles |
|---|---|---|---|---|
| Quay, noon | 4.49 / 5.96 ms | 143, 272k | 3.21 / 4.47 ms | 152, 153k |
| Spawn street, noon | 4.64 / 8.17 ms | 204, 310k | 3.36 / 4.30 ms | 244, 217k |
| Square, noon | 4.22 / 4.63 ms | 123, 297k | 2.60 / 3.72 ms | 126, 147k |
| Quay, 22:00 and rain | 6.48 / 7.99 ms | 103, 156k | 6.21 / 7.48 ms | 118, 103k |
| Spawn street, 22:00 and rain | 5.27 / 10.78 ms | 205, 226k | 3.92 / 4.84 ms | 226, 181k |

What the processor needs is about the same as before: with the RTX 4070 and only 4 threads the middle is 1.0 to 1.1 ms in both builds. There are a few more draw calls because the blocks of the city are cut in tiles; that saves more triangles than it costs.

High with the RTX 4070 did not change: 1.40 to 1.76 ms before, 1.52 to 1.88 ms after, with other people and cars on the picture, and the pictures of the two builds are the same.

What Low has now: a simpler light calculation for the city, a dark spot under people and cars of the town instead of a shadow of their own, tiles of 64 instead of 160 metres, seats and drivers only within 13 metres, and people that nobody sees move only now and then. When the graphics card needs more than 15 ms per frame the game lowers the resolution by itself, in steps down to 60 %; menus stay sharp and it can be switched off in the settings.

**Not measured on a real i3 laptop.** From these numbers such a laptop should need roughly 7 to 15 ms per frame (45 frames per second is 22 ms). That is an estimate.

## Build 20 (new graphics): only Ultra on one PC is known

On 28 December 2026 the owner ran the frame rate test on a PC with an RTX 4070 at 3440 x 1440: on Ultra the slowest 1% was 163 to 227 frames per second. The goal was at least 120. Nothing was measured on other levels of build 20 or on weaker computers. The numbers above are of older builds and do not hold for Medium, High and Ultra any more: those draw much more now (clouds, reflections, rooms behind windows, grass, rounded people).

**To measure it:**

1. In Unity: `City > Build > Frame rate test (Windows)`. It goes to `Builds/Frame-Test`.
2. Close other games and run `tools\frame-test.cmd`. It fills the screen for about 8 minutes and then shows a table. One level only: `tools\frame-test.cmd -level Ultra`.
3. Look at "slowest 1% fps" on Ultra: at least 120, better 200. On Low, on the weakest laptop: at least 45.

The places, hours, weather and the way it looks around are the same every time. How many people walk by differs a little between runs, so small differences mean nothing.

**What Low draws** did not get any of the new effects. Its rounder bike wheels do not count: such details are not drawn on Low.

## Dressed people on Low (build 31, 31 December 2026)

Build 30 and build 31 with the frame rate test, one after the other on the same PC (Ryzen 7 7700X), 1280 x 720 in a window, 15 seconds for each place. The graphics are the ones **built into the processor** (AMD Radeon with 2 units), which come closest to a laptop. For this both builds had a temporary change: 300% townspeople instead of 100%, up to 450 around one player, much more than the game ever has.

| Low, built-in graphics | People around | Build 30: average / slowest 1% fps | Build 31: average / slowest 1% fps |
|---|---|---|---|
| Downtown, day | 290 | 369 / 206 | 364 / 233 |
| Downtown, rain | 400 | 278 / 178 | 264 / 148 |
| Downtown, night | 280 | 270 / 140 | 284 / 148 |
| Downtown, night and rain | 270 | 292 / 130 | 339 / 142 |
| Square, day | 340 | 270 / 148 | 273 / 151 |

With the normal number of people both builds do 495 to 635 on average there, and 970 to 1230 with the RTX 4070. The differences go both ways and are not bigger than between two runs of the same build: the new clothes cost nothing that can be measured. A dressed person is still one mesh and one draw call.

**Not measured:** a real i3 laptop, a MacBook Air M3, Medium, High and Ultra, and a clothing shop full of racks (about 13,800 corners with three full racks).

## A full home on Low (build 32, 1 January 2027)

One villa with 61 pieces of furniture (among them a disco ball, lamps, and a giant television that shows a camera), with a real server and one client. 1280 x 720 in a window, no frame limit, 6 seconds per view. The
graphics are the ones **built into the processor** of this PC (Ryzen 7 7700X, AMD Radeon with 2 units). 74 to 84 people and about 20 cars were around outside.

| Low, built-in graphics | Middle | 99% under | Draw calls | Triangles |
|---|---|---|---|---|
| Full, to the television with the camera | 3.8 ms | 6.2 ms | 172 | 165k |
| Full, same view, television off | 4.4 ms | 5.7 ms | 133 | 85k |
| Full, over the sofa | 3.3 ms | 5.9 ms | 141 | 117k |
| Full, along the kitchen | 3.8 ms | 5.2 ms | 96 | 48k |
| Full, bedroom | 4.5 ms | 6.1 ms | 206 | 185k |
| Empty home, same four directions | 2.6 to 5.4 ms | 4.2 to 6.5 ms | 119 to 195 | 68k to 163k |

45 frames per second is 22 ms. Full and empty differ less than two views of the same home do; the spots were not exactly the same, because furniture stood in the way. The camera draws 5 pictures a second on Low. A view of the television off is not cheaper
than with it on, so what it costs is below what this can measure; one picture of a camera was measured apart at about 0.45 ms.

**Not measured:** a real i3 laptop, a MacBook Air M3, Medium and Ultra, and many players in one full home.

## Television of players on Low (build 33, 1 January 2027)

One window of 1280x720 on Low, on the built-in graphics of the PC where the game is made, in a furnished home, looking at a very large television. 8 seconds for each row.

| Television | Middle frame | 95% under | Longest | Draw calls |
|---|---|---|---|---|
| nothing on | 4.00 ms | 5.44 ms | 16.9 ms | 97 |
| live show from the same home | 4.02 ms | 5.50 ms | 8.4 ms | 102 |
| web video of 640x360 | 4.03 ms | 5.18 ms | 8.4 ms | 109 |
| stopped by an admin | 4.00 ms | 5.21 ms | 7.0 ms | 99 |

So on Low television costs less than can be measured here. One moving picture runs at a time, 192 wide and 5 times a second; a video is decoded by the system. **Not measured: a 10th generation i3 and a MacBook Air.** This PC is much faster.

What the server sends, worked out with the real streams: a show with four people who walk, a car and one voice without a pause is 7.3 KB a second for one viewer and 73.1 KB a second for ten. In the game with two people it was 4.9 KB a second. Eleven windows of the game had one show on at the same time. Nothing is sent when nobody is near a television with that channel.

## Many crates in a street on Low (build 34, 2 January 2027)

One window of 1280x720 on Low, on the built-in graphics of the PC where the game is made (AMD Radeon in a Ryzen 7 7700X), with the town around it: 76 people, 20 cars and 6 bikes.

| View | Middle frame | 95% under | 99% under | Longest | Draw calls | Triangles |
|---|---|---|---|---|---|---|
| 400 crates in piles of three in front of the player | 2.57 ms | 4.05 ms | 4.94 ms | 5.8 ms | 208 | 214k |

45 frames per second is 22 ms. All crates in a square of 16 metres are one shape, far ones are plain boxes, only the 24 closest can be pointed at, and a client hears only of crates within about 150 metres. **Not measured: a 10th generation i3 laptop and a MacBook Air M3.** The processor of this PC is much faster.
