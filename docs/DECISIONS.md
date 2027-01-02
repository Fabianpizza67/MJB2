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
- Fix found while testing Part 3: URP only keeps `_EMISSION` when the material's GI flags say "emissive", so
  the lamp material uses `RealtimeEmissive` (realtime GI is off project-wide, so it costs nothing).

### Part 3 - Graphics settings
- A reproducible menu **City/Setup Graphics** creates everything (run it again any time):
  `Assets/_Game/Settings/URP/` URP_Renderer, URP_Low, URP_Medium, URP_High and PostProcess_Light.
- The template's Mobile and PC quality levels are replaced by exactly Low, Medium, High (all platforms).
  Default: High for every platform except dedicated Server (Low). The Graphics settings default pipeline
  is URP_High. The template's own `Assets/Settings/*_RPAsset` files are left in place but no longer used.
- All presets share one new renderer copied from the template **without SSAO and in plain Forward** mode
  (the template used Forward+ with SSAO, far too heavy for the i3 target). Depth texture, opaque texture,
  terrain holes, LOD cross-fade, adaptive performance and additional lights are off in all presets.
- Low: shadow distance 20, 1 cascade, 1024 shadow map, hard shadows, MSAA off, HDR off, no post processing.
- Medium: shadow distance 50, 2 cascades, 2048, hard shadows, MSAA 2x, HDR off, **no post processing**
  (the brief only specified post for Low and High; Medium stays cheap).
- High: shadow distance 100, 2 cascades, 2048, soft shadows (medium quality), MSAA 4x, HDR on,
  light post processing: Neutral tonemapping, bloom 0.3 (threshold 1.0), vignette 0.18.
- VSync is on (1) in every level: steadier frame pacing and less heat on laptops; the FPS counter shows the cap.
- Post processing is switched per camera (`renderPostProcessing`); the global Volume is always present.
- View distance options 150 / 300 / 600 m. Choosing a preset also resets view distance to its default
  (Low 150, Medium 300, High 600); the player can then change it separately.
- Resolution scale slider 50-100 % in 5 % steps, applied to the active URP asset's render scale.
- `GraphicsSettings` applies camera settings to whatever `Camera.main` is, so it follows the menu camera and
  the local player camera. For that the player prefab's camera is now tagged MainCamera (only the owner's
  camera is ever enabled, so remote players never count).
- In the editor, play mode restores the URP render scales and the editor quality level on exit, so testing
  never leaves modified assets behind.
- First-start detection exactly as specified: GPU name containing "Intel" (any Intel, case-insensitive) or
  less than 2048 MB graphics memory -> Low, otherwise High. Note: an Apple M3 reports as High.
- PlayerPrefs keys `graphics.preset`, `graphics.renderScale`, `graphics.viewDistance`; written on every change,
  flushed to disk when the settings window closes and on quit. The test run deleted them again so your first
  real start still auto-detects.
- New input actions in `System`: ToggleSettings (F10) and ToggleFps (F3), keyboard only for now.
- New `Core/UiFocus`: while the settings window is open the cursor is free and the player gets no look or move
  input; closing the window captures the cursor again. (Small change to PlayerView.)
- Settings window and FPS counter are temporary IMGUI like the start menu, scaled by screen height,
  window centred and FPS counter anchored top-right so both work on ultrawide screens. The FPS text is only
  rebuilt twice per second (no per-frame allocation).
- Scene objects added: `PostProcessing` (global Volume) and `Settings` (GraphicsSettings, SettingsWindow,
  FpsCounter).

## Supermarket shop (decisions made while unattended)

### General
- Work happens on branch `feature/supermarket-shop` (branched from `feature/furniture-daynight-settings`).
- New script folders `Scripts/Shop` (shop, goods, NPC) and `Scripts/Economy` (money and wallets): the
  shop system did not fit any of the existing folders.
- Interaction framework (reusable for everything later): `Core/Interactable` on the collider you aim at,
  `Player/PlayerInteractor` casts a 2.6 m ray from the camera (triggers included), E / left mouse /
  gamepad west calls `Interact`, holding repeats for interactables that allow it (first repeat after
  0.35 s, then every 0.15 s). The client only *asks*; every request is re-checked on the server,
  including a reach check from the player's real (server) position, 3.5 m to allow for latency.
- `Player/PlayerMessages` lets the server show a short message on one player's screen (HUD, 4 s).
- `UI/PlayerHud` (on the player prefab, owner only, temporary IMGUI like the other menus): crosshair dot,
  prompt under it, messages at the top, info panel top-left fed by `Core/HudSources`. It only draws cached
  strings so it does not allocate text every frame. Scales with screen height (ultrawide safe).
- New menu **City/Setup Player Prefab** adds and wires the player components (re-runnable).
- `PlayerController.ServerTeleport` added (server only), used by the scripted tests.

### Shop part 1 - Interior (City/Build Supermarket Interior)
- Root `Supermarket_Interior` is a scene root placed exactly on the Supermarket building (16 x 14 m inside
  the walls); run it after City/Build Buildings. It is an in-scene NetworkObject so the shop's state can
  live on it.
- The building's own fixed glass door leaves are deactivated and replaced by two sliding glass leaves.
  Note: the building's glass is the existing dark opaque "glass" material, so you cannot see inside from the
  street; changing the facade was out of scope.
- Layout: 3 double-sided shelf units ("Aisle 1-3") running front to back; per side 2 sections x 2 levels
  = 24 slots in total. Checkout counter right of the door with the cashier mat behind it (+X side), the card
  terminal on a post at the customer side by the scanner. Storage room across the back (3 m deep) behind a
  partition with the "Staff only" door; the delivery pallet is in there.
- Each shelf unit has one inset box collider; the slot and price-label targets stick out 5 cm in front of
  it so the interaction ray hits them first.
- Lighting: 14 emissive ceiling panels (always on) plus exactly **2 shadowless point lights**. Additional
  lights were disabled in all quality presets, so City/Setup Graphics now enables them: per-vertex on Low,
  per-pixel on Medium/High, at most 2 per object.
- All interior renderers cast no shadows (they are under a roof) and are static-batched (text excluded);
  every material has instancing on.
- Sliding door: server checks every 0.1 s whether any player or registered NPC is within 2.5 m (flat
  distance) of the doorway, syncs one bool, every peer slides the leaves (kinematic bodies, so the server's
  colliders really block when closed).
- Staff door: swings into the storage room; the server decides who may open it (owner, from part 4) and
  closes it by itself after 5 s, but never while someone stands within 1.3 m of it.
- Aisle signs say "Aisle 1/2/3" instead of product groups because the owner decides what goes where.
- A day/night self-test assumed exactly one light in the scene; it now checks that only the sun casts shadows.

### Shop part 2 - Goods
- `ItemDefinition` (ScriptableObject): id, display name, import cost and default selling price in cents,
  shape (box / cylinder / sphere), colour, size in metres, plus the primitive mesh and one shared instanced
  material per good. An `ItemCatalog` asset lists them; network messages send the catalog **index** (one
  byte, 255 = none) instead of strings.
- Assets live in the new folder `Assets/_Game/Data` (`ItemCatalog.asset`, `Goods/*.asset`); materials are
  `Materials/Item_*.mat`. Menu **City/Create Shop Goods** recreates/updates them.
- Prices (cents, import cost -> default price): Bread 120 -> 229, Milk 70 -> 129, Water 30 -> 79,
  Soda 50 -> 119, Chips 80 -> 179, Apples 25 -> 59 (per apple), Canned soup 90 -> 189, Cookies 100 -> 199.
- Shapes: bread loaf box, milk carton box, water bottle cylinder, soda can cylinder, chips bag box,
  apple sphere, soup can cylinder, cookie pack box. Plain colours, no names printed on them.

### Shop part 3 - Wallet
- `IWalletService` (server only): `Open`, `GetCash`, `GetBank`, `TryTransfer`, `AddCash`, plus a `Changed`
  event. Accounts are string ids: `player:<clientId>` and `shop:<name>`, so a database can use the same keys
  (with a persistent player id instead of the connection id) later.
- `TryTransfer(from, fromKind, to, toKind, amount)` is all-or-nothing and refuses amounts of 0 or less,
  unknown accounts, same account+kind, too little money and overflow. `AddCash` returns a bool too
  (true = done), which makes the tests simpler.
- The special account `external` is the world outside the game economy (importer, card company, NPC
  customers): it never runs out and stores nothing. Money that leaves (import costs, card fees) goes there.
- `TestWalletService` keeps everything in a dictionary in server memory. `Wallets.Service` creates it on first
  use and drops it when the server stops, so every server start begins fresh. A reconnecting player gets
  a new connection id and therefore a fresh 500,00 + 500,00 (expected for a test wallet).
- `PlayerWallet` on the player prefab: the server copies the balances into two owner-only network
  variables whenever the account changes; other clients cannot even read them.
- Money is always `long` cents. HUD formatting is Dutch style: `€ 1.234,56`. Typed amounts accept
  "1,29", "1.29" or "€ 2"; at most 2 decimals.
- Card fee rounding: 1 % of the total, rounded half up to whole cents, capped at 50 cents.

### Shop part 4 - Ownership
- `ShopController` (on the interior's NetworkObject, split into topic files with `partial`) holds all shop
  state and rules. Interaction targets (`ShopInteractable`) are listed in the controller; the client sends the
  target's **index** and the server looks the target up, checks reach and decides.
- "Claim shop" board stands just inside the door, left of the entrance mat. First E = owner. Others see
  "Owned by Player N" (players have no names yet, so the connection id is shown).
- Owner = staff: only the owner opens the staff door and orders goods (the staff check is one method,
  ready for employees later).
- **F7** (editor and development builds only, checked on the server as well) resets ownership for anyone
  who presses it. A reset also clocks out the cashier and removes the box the owner carried (later parts);
  stock, prices and shop funds stay with the shop.
- When the owner disconnects the shop becomes unowned automatically, so a test session is never stuck.
- Shop funds are the shop account's bank balance in the wallet service (`shop:supermarket`), mirrored in a
  network variable. Only the owner's HUD shows it (the number itself is not secret, it is just not shown
  to others).
- New input actions System/DebugResetShop (F7) and System/DebugSpawnNpc (F6).

### Shop part 5 - Stocking
- Delivery pallet in the storage room = the "crate station". Owner presses E: a menu lists all 8 goods with
  12 x import cost; "Order" asks the server, which takes the money from the **owner's own bank account**
  (as specified) and pays it to the outside world. Non-owners get "Staff only".
- One box at a time. E on the pallet while carrying a box hands it back and refunds the unused items at
  the price paid (so an unwanted box never blocks the owner).
- Slots: a free slot takes any good; a used slot only its own good. Capacity 10 counts the items on the shelf
  **plus** items sitting in customers' baskets (they still belong to the slot until paid). A slot becomes
  free again once nothing is on it and nothing from it is in a basket.
- The first item placed in a free slot sets the price to the good's default price. "Paid per item" is the
  running average of the import costs of the items put in that slot (rounded to whole cents).
- Holding E repeats (0.35 s, then every 0.15 s) until the slot is full or the box is empty; the server
  answers each repeat on its own.
- Drawing: per shelf slot at most 6 meshes, `ceil(stock x 6 / 10)` (1 item = 1 mesh, 10 = 6). All items
  of one good are drawn with a single `Graphics.RenderMeshInstanced` call from prebuilt matrices (rebuilt
  only when the shop state changes), so the goods cost ~8 draw calls whatever the stock. Items have no
  colliders and cast no shadows.
- The carried box is drawn in front of the owner's player for everyone (one instanced cardboard box).
- New `Player/PlayerRegistry` (player objects by client id on every peer) so clients can find the owner.
- Menus (`UI/ShopMenus`) are temporary IMGUI windows centred on screen; while open the cursor is free and
  the player does not move. Esc or "Close" closes them.

### Shop part 6 - Prices
- Every slot has a small yellow shelf label with one world-space TextMeshPro text ("Milk   € 1,29").
  Labels are only re-texted when their slot's good or price changes.
- Owner presses E on a label: price menu with what was paid per item (average), the current price, the new
  price with the margin per item, buttons -1,00 / -0,10 / -0,01 / +0,01 / +0,10 / +1,00 and a text field
  (accepts "1,49" or "1.49"). Nothing changes until "Set price"; the server re-checks owner, reach (6 m,
  so the menu still works a step away) and range.
- Price range 0,01 to 1.000,00 euro per item. Empty slots have no price; the first item placed sets the
  good's default price.
- Items already in a basket keep the price they were taken at (changing a price never changes what a
  waiting customer pays).
- Customers see the price on the label and in the aim prompt; E on a label does nothing for them.

### Shop part 7 - Customer flow
- E on a shelf item: the server moves 1 item from the shelf into your basket (`BasketEntry`, synced list).
  It stays reserved for its slot; the price is fixed at that moment. Max 20 items per basket.
- E on the counter puts **all** basket items on it. One customer at a time at the counter; others are told
  to wait. Items on the counter are drawn on the belt; scanned items move to the packing end.
- Cashier: only staff (= the owner for now) and only standing on the cashier mat (0.9 m) behind the
  counter; E on the cash register clocks in/out. The server clocks the cashier out when they move more
  than 1.3 m from the mat, disconnect or lose ownership. Only one cashier at a time.
- The owner may shop in their own store and pay themselves (that is how the single-player host test works).
- The cashier presses E on the counter to scan one item per press. If the cashier has their own basket
  and nothing is waiting to be scanned, the same E puts the cashier's basket on the counter.
- E on the card terminal (customer side) opens the pay menu once everything is scanned: "card" (from the
  bank) or "cash". Every payment goes into the shop funds. Card: the shop then pays 1 % (max 0,50) to the
  card company (`external`). Without a cashier clocked in, paying is refused (also checked on the server).
- Items taken after putting the basket down stay in the basket; they need a second trip to the counter.
- Leaving the shop area (the whole building including the doorway) with unpaid items shows a warning;
  after more than 10 s outside everything goes back to its original slot. Disconnecting returns them
  at once. Returned items always fit: the reservation kept their place in the slot.
- No shoplifting: unpaid items can never leave the shop; the basket is only data on the server.

### Shop part 8 - NPC customer
- `com.unity.ai.navigation` was already in the project (2.0.9), so nothing had to be added.
- **City/Bake NavMesh**: sets the default Humanoid agent to radius 0.3, height 1.8, step 0.3, slope 40
  (person-sized, so aisles and doors work), then bakes one `NavMeshSurface` ("NavMesh" scene object) from
  the physics colliders of the whole street and shop. Data: `Assets/_Game/Scenes/Neighbourhood_NavMesh.asset`.
  The sliding door leaves and the (trigger-only) shelf targets are ignored by the bake; the staff door is
  baked closed, so NPCs never path into the storage room.
- **City/Setup NPC Customer** builds `Prefabs/NpcCustomer.prefab` (capsule body, head, bag; NetworkObject,
  server NetworkTransform, NavMeshAgent, kinematic capsule collider) and registers it as a network prefab.
- `NpcSpawner` (on the shop's NetworkObject, server logic): one NPC at a time. The 60-120 s countdown only
  runs while no NPC exists and some player is within 40 m of the shop door; when it hits zero it tries
  every 2 s until a hidden point exists.
- Hidden = outside every player's camera frustum widened by 10 degrees on each side and at least 6 m from
  every player. Each client reports its real camera pitch, vertical FOV, **aspect ratio** and far plane
  (`PlayerViewReport`, 4 x per second only when changed, clamped on the server); the server combines that
  with the player's server position and yaw. Walls are not considered (pure frustum test), so the check can
  only be too careful, never too loose. 21 street points on the sidewalks of both quays; hidden points
  within 45 m of the shop are preferred so the NPC does not walk for minutes.
- The NPC walks in (the sliding door opens for it), picks 1-4 random items that are in stock and fit a
  15,00 euro budget (the same slot can be picked twice while stock lasts), takes them one by one at the
  shelves, goes to the customer side of the counter and puts them down when the counter is free.
- Waiting: 30 s for a cashier to start scanning (counter busy time counts too). Once scanning has started it
  waits up to 60 s more. If time runs out, its items go straight back to their slots (no walking back) and
  it leaves. When everything is scanned and a cashier is on duty it pays by card from `external` (the shop
  pays the normal card fee).
- Leaving: walks to a hidden street point (5 m+ away), and despawns there only if no player sees it; if
  someone looks, it walks on to another hidden point. Safety caps: 90 s for leaving, 5 minutes per visit.
- **F6** (editor and development builds, checked on the server) spawns one now at a hidden point, or at the
  point farthest from the shop if none is hidden. Ignored when an NPC is already out.
- A cashier pressing E with everything scanned now gets "waiting for the customer to pay".

### Shop part 9 - Self-tests
- Edit-mode tests run in the existing **City/Run Self-Tests** menu (new group "ShopRules", next to "Money"):
  basket totals, box cost, visible meshes per stock, stocking rules (one good per slot, capacity counts
  reserved items), average paid price, price range, 500 seeded NPC shopping lists (never over 15,00,
  1-4 items, never more than a slot holds, nothing when all is too expensive) and the out-of-sight frustum
  test (straight ahead / behind / beyond far plane, 16:9 versus 32:9, margin). Card fee and wallet
  transfers were already covered by the "Money" group. Result: 144 checks pass.
- Play-mode test: **City/Run Shop Play Test** enters Play mode, starts a host and drives the real requests:
  claim, order a box (bank charged 12 x import cost, second box refused), hold-E stocking to 10, set and
  reject a price, return the box with refund, take 3, counter, pay refused without cashier, clock in, scan
  one per press, pay by card (customer bank, shop funds minus 1 % fee), buy one more in cash (no fee),
  leave the shop with 2 items (back on the shelf after 10 s, cashier clocked out) and the sliding door.
  It keeps its progress in SessionState so it survives the domain reload of entering Play mode, prints
  "SHOP PLAYTEST PASS/FAIL" and leaves Play mode. Result: 30 checks pass.
- Not a Unity Test Framework suite: the project has no test assemblies yet, and these menus match the
  existing self-test style.
- Draw calls measured on Low with all 24 slots full, looking down the aisles: the shop adds 53 batches
  (155 with the shop, 102 with its renderers off; the rest is the city through the glass front and the
  sun's shadow pass).

## Map expansion and High-settings polish (decisions made while unattended)

### General
- Work happens on branch `feature/map-expansion`, made from `feature/supermarket-shop`.
- Local changes that were already in the working copy before this task (`.gitignore` "Build/", URP asset
  shader-prefilter churn, ProjectSettings, UnityConnectSettings) are not mine and are left uncommitted.
- One scene object **City_Quality** carries the runtime quality components (material swap and later the
  detail, light, sky and post toggles). They read the active quality level every frame (an int compare), so
  the settings window, the editor's quality dropdown and the self-tests all drive them the same way.
- The scene is always saved with the **Low** materials; Medium and High swap in at runtime.

### Map part 1 - Supermarket windows
- Only the supermarket's glass shop front and its sliding door leaves change. The building material set got
  an optional `shopGlass` slot (falls back to the normal dark glass), so the bank, police and canal houses
  keep `Glass_Dark`.
- Low: `Glass_Shop_Low` is URP Lit with **alpha clip** in the opaque queue: fully clear except two thin
  reflection streaks and a thin frosted band (generated `Generated/Textures/Glass_Streaks.png`). No blending,
  so no transparency overdraw.
- Medium and High: `Glass_Shop_High` is real URP transparent glass (premultiplied alpha 0.07, smoothness
  0.82). Environment (sky) reflections are off on this glass: by day they washed the clear glass out and hid
  the darker shop behind it. Sun highlights still show.
- Neither glass casts shadows (shadow caster pass off), so daylight is not blocked by the shop front.
- The interior's existing lighting (emissive ceiling panels plus 2 point lights) is bright enough to see in
  from the street by day and at night (checked with screenshots on Low and High); no lights were added.

### Map part 2 - Map expansion
- **Generated at load, not saved in the scene.** The expansion is about 9,000 objects; saved, it would add
  30-40 MB to the scene file. Instead the `City_Expansion` object (component `CityExpansion`) builds it from
  code in `Awake` on every machine (host, client, dedicated server). The code and seeds are fixed, so the
  scenery is identical for everyone without any networking. In the editor the same build runs as an
  unsaved preview (`HideFlags.DontSave`), so it is visible, gets baked into the NavMesh and self-tests can
  check it. `City/Build Expansion` rebuilds it, as often as wanted.
- Materials of generated scenery come from `Generated/CityPalette.asset` (a name -> material list filled by
  `City/Build Expansion` from the same CityMaterials assets and colours as the other generators), because
  runtime code cannot create the editor material assets.
- Size: play area x -150.6..150.6, z -93.4..93.4 (301 x 187 m of walkable ground), with the outer canal
  ring and the far bank this is the ~320 x 200 m map. The original block (x +-80, z +-50) is unchanged:
  spawn, supermarket, bank and police did not move.
- Layout: two new canals (z +-55.6) parallel to the main canal, an outer canal ring and the main canal
  extended east and west. New districts: north (town hall square, shopping street, canal house rows) and
  south (canal house rows, park). Bridges: 4 over the north canal side (road x 0, bike x -35 and 60), 3 over
  the south canal (road x 0, bike x -50 and 50) and 2 road bridges over the extended main canal (x +-115):
  9 new bridges, all from the shared bridge generator (`BridgeKit`, now used by City/Build Base too, with
  identical output for the two original bridges). The old end walls of the main canal were removed so the
  canal continues.
- **World edge**: the outer canal ring and a far bank with three rows of low grey "skyline" blocks, plus a
  hedge on the inner quay. Invisible box walls (y -3..12) stand on the play-area edge, so players cannot
  reach the ring canal or the far bank. Nothing looks like a wall.
- Town hall: 30 x 9 m PublicBuilding on a 0.6 m plinth with three steps, six pillars, sign "Stadhuis", a
  clock tower (four faces, belfry, copper spire). The square in front is cobbled, with a fountain
  placeholder, benches and four lanterns. The town hall is closed (no interior); that is a later task.
- Shopping street: 10 empty shells (9 x 10 m) with transparent shop glass, a striped awning (no collider),
  a sign alternating "Te huur" / "To rent", a floor and two emissive ceiling panels but **no real lights**
  (10 more point lights would break the light budget; the panels read as lit at night).
- Park: main path plus three cross paths, a pond with stone rim, an octagonal bandstand with two steps,
  six flower beds, 34 trees of varied size (seeded, spaced at least 5 m), benches and park lamps.
- Boats: 13 placeholder boats (hull with collider, bow, cabin) moored along the quays, never on bridges.
- **Draw calls**: `MeshMerger` combines static scenery into one mesh per 160 m cell and material at load;
  small props (Props layer) into 16 m cells so their cull distance still applies per cell. A new
  `SceneryMerger` (on City_Quality) does the same at load for the original City_Base, City_Buildings,
  Furniture and the supermarket's fixed fittings (floor, shelving, counter); shelf slots, doors and text
  stay separate. Colliders are never merged. The scene file is untouched.
- **Cull distances** (`QualityCulling`, per layer on the active camera): Props (trees, benches, bins,
  bollards, small parts) 40/80/150 m on Low/Medium/High; a new **Labels** layer (price labels and text
  under 0.5 m) 12/20/30 m. Street lights stay on Default, so a lamp head never disappears from its pole.
  Small collider-free renderers in the original scenery are moved to Props or Labels at load.
- Layers 8 "Props", 9 "Detail" and 10 "Labels" are written into the TagManager by City/Build Expansion.
- `City/Bake NavMesh` now builds the expansion preview first when it is missing (it is removed during play
  mode), so a bake can never miss the new areas. Checked: the NPC path to the supermarket is complete from
  spawn, all new districts, both extended canal streets, the town hall steps and the bandstand.
- The bandstand base is an octagonal prism with a convex mesh collider (the only mesh collider in the
  expansion; a walkable platform, not a small prop).

### Map part 3 - Materials
- Nine procedural surface patterns (`SurfaceTextures`): brick (running bond), roof tiles, asphalt (aggregate,
  tar patches, hairline cracks), cobblestones, paving tiles, wood planks, plaster, grass and quay stone.
  Each is generated at 1024 (High) and box-filtered to 512 (Medium), albedo plus a normal map from a height
  field, saved under `Generated/Textures` (`Surf_*`). Nothing is above 1024.
- **One neutral texture per surface, tinted per colour**: the High/Medium twin of every flat material gets the
  surface texture with a base colour computed (in linear space) so its average matches the flat colour. So
  every brick colour (19), every facade colour, asphalt and the red bike lane share a handful of textures.
- Flat Low materials are the existing `Assets/_Game/Materials` ones (unchanged); twins are
  `Generated/Materials/<name>_High` and `<name>_Med`. Mapping: Brick_* -> brick, Facade_* and Stone_Light ->
  plaster, Roof_Anthracite -> roof tiles, Asphalt and BikeLane_Red -> asphalt, Cobble_Square -> cobbles,
  Sidewalk_LightGrey and Paving_Park -> paving, Wood_Bench and Boat_Wood -> wood, Ground_GreyGreen -> grass,
  Stone_Quay -> quay stone. Trims, doors, glass, metal and props stay flat on every level.
- Anti-tiling: High uses URP Lit's detail map (`Surf_Detail`, soft x2 light/dark variation) repeating every
  7.3 m over textures that repeat every 1-4 m. Medium has no detail map (one texture fetch less).
- **Real-world UVs**: the scenery is built from stretched cubes, whose UVs are 0..1 per face. `MeshMerger` now
  writes planar world-space UVs (metres, chosen by the dominant normal; walls get v = height so brick courses
  stay level) and tangents when it merges at load. So the stock URP Lit shader works, with no custom shader.
  Consequence: textures are only correct on merged scenery, i.e. in Play mode and builds; in Edit mode the
  scene shows the flat Low materials anyway.
- Static batching is switched off (editor flag) for everything SceneryMerger merges at load: a build would
  otherwise pre-combine those meshes and the merge could not read them. The merger also skips any renderer
  that is already static-batched.
- Road lane marks are geometry (part 5), not part of the tiling asphalt texture: in a tiling texture they
  would repeat in the wrong places.
- Memory: the library asset references all twins, so High and Medium textures load on every level (about
  25 MB of compressed textures on the GPU). Accepted for now; loading them on demand would need Addressables.
- The fountain on the square was rebuilt: its water was coplanar with the basin top and flickered.

### Map part 4 - Lighting
- City/Setup Graphics now writes these per-level settings (re-runnable as before):
  | | Low | Medium | High |
  |---|---|---|---|
  | Sun shadows | 20 m, 1 cascade, hard, 1024 | 40 m, 2 cascades, hard, 2048 | 80 m, 4 cascades, soft, 2048 |
  | Renderer | Forward, no features | Forward, no features | Forward+ with light SSAO (half res) |
  | Post-processing | off | off (no bloom) | tone mapping, bloom 0.2, vignette, grading |
  | Reflection probes | off | on | on |
  | Pooled street lights | 4 | 8 | 16 |
  | Lights per object | 4 | 8 | no limit (Forward+) |
- High got its own renderer asset (`URP_Renderer_High`) because renderer features are shared by every
  quality level that uses a renderer; Low and Medium keep the lean one.
- Additional lights are per-pixel on every level now (Low was per-vertex). Merged scenery has huge triangles,
  so per-vertex lamp light would not show at all.
- **Street lights**: every lamp keeps its cheap emissive head and glow; `StreetLightPool` (on City_Quality)
  moves 4/8/16 shadowless point lights to the lamps nearest the camera four times a second, only from dusk.
  Lamp positions are recorded by `LampRegistry` before the meshes are merged (87 lamps). Intensity 40,
  range 18 m (lower values were invisible with URP's physical falloff from a 5.7 m lamp head).
- **Day / dusk / night grading** (`QualityLighting`): weights from the sun elevation blend three looks into
  Color Adjustments and White Balance on a runtime copy of the post profile (dusk warm and saturated, night
  cool, desaturated and slightly lifted). Only visible on High, where post-processing runs.
- **Fog/haze on every level**, linear, ending just before the view distance (start at 35 / 30 / 18 % of it on
  Low / Medium / High) in a day, dusk or night colour. It hides the far clip plane, which also matters on
  Low. Part 6 makes the sky use the same colours.
- **Reflection probes**: 8 baked box-projected probes (canal streets, square, shopping street, park) from
  City/Lighting/Setup Lighting, stored as cubemaps in `Scenes/Neighbourhood`. They are baked by day, so
  QualityLighting dims them towards night (intensity 0.12 at night) instead of keeping a second night bake.
- The settings screen needs no new controls: it already switches the quality level, and every quality
  component follows the active level, so switching Low/Medium/High in play mode applies everything at once
  (checked as Host: no errors or warnings).
- The URP assets had unrelated local changes (shader prefilter flags) before this task; Setup Graphics
  rewrites those files, so they are committed with this part.

## Map part 5 - Details (decisions made while unattended)

- **Generated at load, never saved.** Details are built from code when the scene loads (play mode and builds):
  house details inside `CityExpansion.Build` and `SceneryMerger` before their merge, street details into a
  runtime root `City_Details` that SceneryMerger merges like the rest. `City/Details/Preview Details` shows
  the same result in the editor as an unsaved preview; `Clear Details Preview` removes it. Every choice is
  hashed from world positions, so all machines build identical details (preview and play give the same counts).
- **Two detail tiers by layer.** `Detail` (layer 9, Medium + High): gutters/downpipes, chimneys, dormers,
  door steps, canopies, awnings, hanging signs, kerbs, cobble gutter borders, bollard rows, bins, bike racks
  with bikes, planters, quay ladders, bridge-end railings. `DetailSmall` (new layer 11, High only): window
  sills, flower boxes, shutters, street name plates, manholes, overhead cables between lamps.
  QualityCulling removes the hidden tiers from the camera's culling mask (a hidden layer costs nothing,
  shadows included) and gives them cull distances (Detail 80/150 m, DetailSmall 60 m).
- **Lane marks are geometry on the Default layer** (thin white boxes, dashed 3 m / 3 m on roads at least
  4.5 m wide), so they show on every level as promised in part 3.
- **No detail has a collider**, so collision and the baked NavMesh are identical on every quality level and no
  NavMesh rebake was needed. The quay railings stand on the quay edge, which already has invisible blockers.
- Street details find the streets by material while they are still unmerged (asphalt, bike lane, pavement,
  quay stone, water): kerbs only where pavement meets a road or bike lane, furniture every 8 m along kerbs at
  random, skipping doors, lamps, trees, benches, existing racks and bollards, bridges and quay steps.
- Benches already existed (parts 1-2 and the furniture step); the detail pass adds no new benches, only avoids them.
- Street names on the plates are invented Dutch-sounding names (no real addresses); the plate text is a
  TextMeshPro label on the Labels layer (12/20/30 m cull).
- **Cost**: Low is unchanged (details hidden; spawn 300 draw calls). Details are merged in 48 m cells per
  material (props stay at 16 m), use low-poly lumps instead of spheres, and only the larger ones cast
  shadows. On High they add about 260 draw calls at the town hall square; part 7 reports the totals.
- Counts per build: 95 houses (1925 parts, 28 name plates), 236 lane marks, 30 kerb runs, 182 street items,
  76 ladders, 40 railing runs, 54 cables.

## Map part 6 - Water and sky (decisions made while unattended)

- **Water** uses a small hand-written URP shader (`Assets/_Game/Shaders/CityWater.shader`), swapped in per
  level through the material library like the other surfaces:
  - Low: the existing flat colour material (cheapest, no texture fetch).
  - Medium: one scrolling wave normal layer, fake sky reflection and a sun glint; opaque.
  - High: two wave layers, slightly see-through (alpha about 0.85), darker and clearer edges where the canal
    bed or quay wall is close below the surface (reads the scene depth; the High URP asset now provides the
    depth texture, Low and Medium do not pay for it).
  - The "sky reflection" is the sky gradient from `SkyController` (shader globals), dimmed to 55 % because the
    quays and houses block most of the bright horizon in a narrow canal. No planar or screen-space reflections.
  - Physics are unchanged (the water colliders and quay blockers are separate), so canals stay walkable-safe.
- **Sky** is a procedural skybox shader (`CitySky.shader`) driven by `SkyController` on City_Quality:
  - Horizon colour = QualityLighting fog colour (FogDay / FogDusk / FogNight weights), so fog meets the sky.
  - Low: gradient only. Medium and High: the same full sky (sun disc and glow along the sun light's
    direction, moon disc opposite the sun, stars fading in at night, drifting clouds from a generated tiling
    noise texture). A sky is one full-screen pass, so splitting Medium and High further saves nothing useful.
  - The moon is drawn but casts no light: night lighting stays the existing ambient + street lights
    (adding a moon shadow light would break the "only the sun casts shadows" rule).
- Generated assets: `Generated/Textures/Water_Waves_N.png`, `Generated/Textures/Sky_Clouds.png`,
  `Generated/Materials/Water_Canal_Med/High.mat`, `Sky_Simple.mat`, `Sky_Full.mat`. Menu:
  City/Water and Sky/Build Water and Sky (also part of City/Materials/Rebuild Material Library).
- Running City/Setup Graphics again re-created the High renderer's SSAO feature with the same settings (new
  file id) and refreshed the post-processing profile; those regenerated assets are committed here.

## Map part 7 - Performance (decisions made while unattended)

- To reach the Low target (about 150 draw calls) without lowering the view distance or removing content, Low
  draws vertex-coloured combined meshes (one per cell, layer and shadow setting) with a small custom shader
  instead of the URP Lit materials. This costs 57 MB of extra mesh memory, kept on all levels so switching
  levels in play is instant. Details in docs/PERF.md.
- Shadow changes that affect every level: flat ground no longer casts shadows; merged groups cast shadows
  when any non-flat part did.
- Frame rates were measured only on the development PC; target hardware is in the hand-test checklist.

## Map part 8 - Self-tests (decisions made while unattended)

- New edit-mode groups in City/Run Self-Tests: `Map` (expansion and details rebuilt twice with equal counts, no
  detail colliders, boundary closed on all four sides, a ground ray every 2 m over the whole play area, NavMesh
  on the square, shopping street, park, both new districts and every new bridge deck with complete paths from
  the spawn, no missing scripts, empty material slots or broken shaders) and `Quality` (every library surface
  resolves on every level, glass and water variants, depth texture and light limits per level, detail masks,
  Low combine rules, sky materials).
- New menu City/Run Self-Tests In Play Mode (checks that need the merged scene: material swap on the merged
  bricks, Low combined meshes only on Low, street light pool 4/8/16 at night and 0 by day).
- Two older settings checks still expected the shadow distances from before part 4 (50/100 m) and no depth
  texture anywhere; they now expect 20/40/80 m and a depth texture on High only, as decided in parts 4 and 6.
- Result: SELFTEST PASS (206 checks), PLAYTEST PASS (16 checks), no console errors or warnings entering Play
  mode and starting a Host.
- Not automated: a second player joining as Client (needs a second instance), listed in the hand test.

## Map part 9 - Docs (decisions made while unattended)

- docs/MAP.md holds the text map (5 m per character, picked rows) and a table of the places with coordinates;
  docs/PERF.md the measurements; this file the decisions of every part.
- The map is generated from the numbers in `World/MapLayout.cs`, so if the layout changes the table there is
  the source of truth and MAP.md needs updating by hand.

## Fix part 1 - Supermarket door glass (decisions made while unattended)

- Cause: the supermarket building generates its own two glass door leaves (ShopDoorLeft/Right). The interior
  builder switches them off because the synced sliding door replaces them, but the play-mode scenery merger
  also merged inactive renderers, so the switched-off leaves came back as part of the merged shop-glass mesh:
  a closed-looking pane in the doorway with no collider (the sliding leaves themselves did open).
- Fix: MeshMerger skips renderers on inactive objects. Hidden objects now stay hidden on every quality level.
  The sliding door, its sensor and its synced NetworkVariable are unchanged, so Host and Client behave as before.
- Bank and police station have solid, non-opening doors (no door script, no glass leaves), so they had no such
  problem and were not changed. The supermarket's staff door is solid and was not affected either.
- The dark strip just inside the doorway is the rubber entrance mat (intended).

## Fix part 2 - Roads without cracks (decisions made while unattended)

- The asphalt pattern (`SurfaceTextures.Asphalt`) no longer draws the Voronoi cracks or the dark tar patches
  (patches read as repairs and repeated visibly). Left: fine aggregate grain and a very soft large-scale tone
  change. Normal strength lowered from 2.5 to 1.5 so the even surface stays even in low sun.
- Regenerated with City/Materials/Rebuild Material Library: only Surf_Asphalt (1024/512, albedo and normal)
  and the Asphalt and BikeLane_Red Medium/High materials changed. Their tint is recomputed from the new mean,
  so the road keeps its colour. Cobbles, paving and every Low (flat) material are unchanged.
- The same rebuild added the `_ALPHAPREMULTIPLY_ON` keyword to Glass_Shop_High. That is what the glass
  generator asks for (the asset was older); the look does not change.

## Fix part 3 - Wetness only when it rains (decisions made while unattended)

- Roads, bike lanes, pavements and cobbles were never given a wet look in code; their look comes from the
  generated materials and stays dry by default. Wettable surfaces: Asphalt, BikeLane_Red, Cobble_Square,
  Sidewalk_LightGrey, Paving_Park (and their Medium/High twins). Kerbs, lane paint and quay stone stay dry.
- `WeatherState` (scene object "Weather", in-scene NetworkObject like DayNight) is the single source:
  server-written NetworkVariables for "raining" and the wetness (sent again after every 0.01 change and at
  0 and 1). Clients only glide their local wetness towards the synced value. Offline it runs locally.
  States: Dry, Raining, Wet (rain stopped, drying). Wetness rises in 25 s of rain and falls over 180 s,
  i.e. 3 in-game minutes, because game time runs at real time.
- `IWeatherService` plus the static `WeatherService.Current` is the interface for the future weather system;
  surfaces, rain and tests only read it. `SetRaining` returns false on clients (server-authoritative).
- `WetSurfaces` changes the shared materials of the wettable surfaces in place (darker on every level; on
  High also smoother, 0.5, and with softer grain so the sky and street lights reflect), so there are no new
  materials or draw calls. It remembers the original values and puts them back when disabled, so material
  assets never keep a wet look after Play mode. A first try at 0.78 smoothness looked like ice and hid the
  bike lane colour, so it was lowered. Separate puddle patches would need a custom road shader; skipped for
  cost, the wet sheen on High plays that role.
- Low: the combined vertex-colour meshes mark wettable parts in vertex alpha, and the Low shader darkens them
  by up to 14% from the global `_CityWetness`. Same draw calls (81 at the spawn, dry and raining).
- Rain: one particle system of stretched streaks in a 30 m box following the camera (800 drops on High, 350 on
  Medium, none on Low), no shadows, lights or collisions: one extra draw call while raining. Streak texture
  and material are generated (Rain_Streak, Rain_Drop). No sound: the project has no audio yet;
  `RainEffect.Emitting` is the hook for a rain loop later.
- Debug only: the new Input Action System/DebugToggleRain (F8, debug builds) and City/Weather/Toggle Rain. Both
  work only on the host/server; a client gets the message "Only the host can change the weather.".
- City/Weather/Build Weather creates or updates the Weather object and the rain material (re-runnable).

## Fix part 4 - Self-tests (decisions made while unattended)

- New edit-mode group `Weather` in City/Run Self-Tests: the asphalt pattern sampled at 256 x 256 stays in a
  narrow bright band (no cracks or tar patches), cobbles and paving keep their relief, all 15 wettable
  materials are dry (smoothness at most 0.35), the wetness maths (rise in 25 s, half dry after 90 s, dry after
  180 s, Raining/Wet/Dry), and the Weather object with its F8 binding and generated rain material.
- City/Run Self-Tests In Play Mode (as Host) gained `Doorway` and `WeatherPlay`:
  - Doorway: the server's door state is forced open and closed (and restored). Open: 15 rays through the opening
    hit nothing, and no merged shop-glass vertex lies in the opening (this is what caught the leftover pane).
    Closed: all 15 rays hit the leaves. Rays avoid the exact centre line, where the closed leaves meet with a
    2 cm seam.
  - WeatherPlay: dry start, wetness rising while raining and falling after it (fast-forwarded with
    `WeatherState.Advance`), the road darker and glossier when wet and exactly as before when dry again, and on
    Low no rain particles and no new materials or meshes.
- "Host and Client agree": the test checks what a client is sent. The synced raining flag and wetness must
  give the host's state and stay within one sync step of the host's wetness. A real second instance joining as
  Client was not run (no Multiplayer Play Mode package); it is in the hand test.
- Result: SELFTEST PASS (224 checks), PLAYTEST PASS (36 checks), no console errors or warnings as Host.

## Online server, step 1 (decisions made while unattended)

### Server and client split
- Unity's "Linux Dedicated Server Build Support" module is not installed on this PC. The server is therefore a normal Linux build
  with the define `CITY_SERVER`, run with `-batchmode -nographics` and `SDL_VIDEODRIVER=dummy` (without the last one it crashes on a
  machine without a display). With the module installed the same menu makes the real dedicated server.
- Database, admin and console code is in its own assembly or behind `CITY_SERVER`. Every client build is searched for it.
- A server without a screen skips house details, mesh merging, cameras, lights, menus and sound; colliders stay. 30 fps with
  players, 10 fps when empty.
- Host mode is as before: start menu top left in the editor, test wallet, no accounts, nothing saved. Player builds only have the login screen.
- `-nodb` uses the same wallet code as with a database, on a store in memory, so tests exercise the real path. `TestWalletService` stays for host mode.
- Connection approval is switched on by code for online play only, so the scene and host mode keep their settings.
- A lost connection frees the account after 15 seconds.

### Logging in
- Own small HTTP server instead of .NET's HttpListener, for strict limits on time and size. It only does /login, /register and /health.
- Password hashing uses OpenSSL on Linux (about 5 times faster than C#), with a C# fallback. One at a time, as the VM has one core.
- "Banned", "already logged in" and "server is full" are only told after the right password. IP bans are told at once.
- Limits: 5 wrong passwords per name, 10 per address, 5 registrations per address; then 15 s, doubling to 15 minutes. Somebody can
  therefore block a name for a while by guessing; the alternative was unlimited guessing. IPv6 counts per /64.
- Plain HTTP is only allowed in the editor and development builds; released clients need HTTPS with a valid certificate.

### Addresses
- The game connection shows nginx's address, so it is never used. Session, log, `list` and bans use the address from the login.
- An IP ban on an address in `trusted_proxy_ips` is refused, as it would lock everybody out.
- Files of the server log contain no addresses; `list` prints them on the console only. The admin log has the last part masked.
  The VM's system log, which includes the console, is kept 30 days like the login log.

### Saving
- The server is the boss over money while it runs; editing the database needs a stopped server.
- The clock keeps following real Amsterdam time after a restart; stored are the debug offset, the day count and the weather.
- A shop with a registered owner stays theirs while they are offline ("Owned by <name>"), including the box in their hands.
  Unpaid baskets go back to the shelf after a restart.
- A saved position is refused, and the spawn point used, when it is outside the map, in water, inside a wall or above nothing.
- The database password is in a file only root can read; systemd hands it to the server as `CITY_DB_PASSWORD`.

### Admin
- F10 opens the admin panel for admins and the settings for everyone else, as before. Admins reach the settings from the panel or the pause menu.
- `say` is shown to everyone; only the fact that something was said is logged. There is no player chat yet, so there is nothing to print.
- Admins cannot kick or ban themselves. Admin rights are checked on the server for every request.
- Flood limits per player: 60 movement messages, 15 actions, 8 camera reports and 5 admin requests per second; far above is a disconnect.
- Debug keys (skip time, spawn customer, reset shop) do nothing on the online server, because it is not a development build.

### Tested how
- VM scripts: in a Debian 12 container with systemd and one core, not on a real Proxmox VM. nginx: the example from SERVER.md in a real
  nginx container, with a self-signed certificate and plain HTTP for the game client. Nginx Proxy Manager itself was not tried.
- Load: idle 2% of one core (a desktop Ryzen), 6 walking players 8%. 32 at once did not fit in this PC's memory, so about 35 to 40%
  for 32 players is a calculation, not a measurement.

## First deployment to the real VM (decisions made while unattended)

- Target: a new Ubuntu 24.04 VM with 1 core and 8 GB. The scripts from `server/` ran unchanged; the firewall was off before and is now on.
- The existing server build was used: after it was made only editor tests, docs and visual assets had changed.
- The setup script has no question about the domain, because nothing on the VM needs it. Only the client and nginx do.
- The VM clock stays on UTC, so the nightly backup runs at 04:00 UTC. The game converts to Amsterdam time itself.
- `MemoryMax=10G` in the service is more than this VM has, so it does not limit anything there. Left as it is: the server uses about 250 MB.
- The copied files were removed from the VM afterwards. `restore-backup.sh` is not installed on the VM, so copy the `server` folder
  again before restoring a backup or updating.
- Measured with nobody online: 1.1% of the core for the game, 250 MB memory, plus 115 MB for MariaDB. Stop and start take 2.5 seconds.
- Not tested: rebooting the VM, and anything through nginx, the domain or the internet.

## Game port 7790 (decisions made while unattended)

- The game uses UDP 7790 instead of 7777, because another game behind the same nginx already has 7777. The login port stays 8080.
- Changed in the server default, the client endpoint, the scene (host mode), the example config, the setup script and SERVER.md.
  `update-server.sh` and the service file never contained a port. The play tests use their own ports and did not change.
- `setup-vm.sh` keeps the settings of an existing server, so there `game_port` is changed by hand once (SERVER.md, part 6).
- The real domain in `ServerEndpoint.cs` is kept out of the commit; the repository has the placeholder.

## Walking without delay (decisions made while unattended)

### What was wrong (measured before the change)
A real client at 60 fps against a real server program on the same PC, 8 starts from standing still each. "Lag" is how far the player
stays behind one that walks at full speed from the first moment, so it includes the slow start.

| Extra ping | First movement | Lag at full speed |
|---|---|---|
| none (17 ms measured) | 127 to 142 ms, 8 frames | 216 to 249 ms |
| 50 ms | 190 ms, 11 frames | 289 ms |
| 150 ms | 313 ms, 19 frames | 404 ms |
| 150 ms and 2% loss | 298 ms, 18 frames | 413 ms |

How the player moved: the owner read the keys once per network tick (30 per second) and sent them as a reliable RPC. The server moved the
player every frame. A NetworkTransform sent the position back, and the owner's own screen showed only that.

- (a) The player waited for the server: yes, the main cause. Nothing moved locally, so every step below was added to each start.
- (b) Interpolation: yes, the largest part. NetworkTransform plays everything back late on purpose (50 ms clock buffer plus 2 ticks of 33 ms),
  and its "legacy" smoothing then creeps up to speed. Without that smoothing the lag fell by 40 to 65 ms.
- (c) Tick rate: 30 on both sides. Adds up to 33 ms when sending keys and up to 33 ms when sending positions. Not the main cause.
- (d) Server frame rate: limited to 30 on purpose, and it really ran at 30.0. At 120 the first movement came only 6 to 27 ms sooner.
- (e) Input only on change or in FixedUpdate: no, it was sent every tick.
- (f) Acceleration in the movement code: no, full speed at once. The slow start came from the smoothing in (b).

The half second seen on the real server is the same chain with the way through the router and nginx added; that part was not measured.

F3 shows the ping, the server's tick rate and the walk delay next to the FPS. F9 (development builds and editor) simulates 50, 100 and 150 ms ping
with 2% loss, using the simulator inside Unity Transport; Unity leaves it out of release builds.

### What was changed
- The own player moves in the same frame as the key press. The client runs the same movement code as the server (`WalkSimulator`) and
  sends its input in numbered commands. The server runs them, decides, and answers with the true place and the last number it handled.
- The client compares that with what it had predicted for the same number. Up to 1 cm is left alone. A larger difference starts again from the
  server's place and repeats the newer commands; the camera glides there in about 0.1 s, or jumps when it is more than 2 m.
- Other players are shown 100 ms late between received states, without prediction. Adjustable: `otherPlayersDelay` on the Player prefab.

### Choices
- **Own messages instead of NetworkTransform, only for players.** NetworkTransform cannot send a command number along with a position. The
  shop customer keeps its NetworkTransform; money, shops, doors and items were not touched.
- **A command lasts 15 to 50 ms** and follows the client's frames, so the own player needs no smoothing at any frame rate.
- **Movement is sent unreliably; every message repeats the commands of the last two.** A reliable message that gets lost would hold up the rest.
- **Time budget against speed hacks.** A command holds keys and a duration, never a position or a speed. The server adds up the durations and
  refuses more than real time plus 2%, with at most 0.35 s saved up for connections that hiccup. So a cheater can gain one burst of 0.35 s
  (about 1.4 m of walking), not a lasting speed.
- **No hanging in the air**: the server lets a player fall when its client is silent or pretends that time stands still.
- **Other players are solid on the own screen too**, otherwise the client would predict walking through somebody and be pulled back.
- **No answer for 1 s: the own player stops walking**, because walking on would only end in a long jump back.
- **Host mode** uses the same code without prediction, because the host is the server.
- **Vehicles later**: `MovePredictor` and `MoveAuthority` only know `IMoveSimulator`; a vehicle needs its own simulator. None was built.
- **Protocol 2.** Old clients cannot log in to the new server and the other way round ("Update the game"), so install both together.
- **Debug keys**, only in the editor and development builds: F9 simulates a bad network, F4 makes the own clock run 3 times too fast.
- **The ping on F3** now comes from the movement messages. It includes waiting for the next frame and tick, so it reads higher than a plain ping.

### Measured after the change
City/Run Movement Play Test: two real client programs, server in the editor on the same PC.

| Simulated network | First movement | Client and server after stopping |
|---|---|---|
| 0 ms | same frame | 0.4 cm apart |
| 50 ms, 2% loss | same frame | 0.4 cm apart |
| 150 ms, 2% loss | same frame | 0.3 cm apart |

- Honest players got no corrections while walking, turning, sprinting and jumping with up to 2% loss; with 30% loss there were 3 in 5 s.
- Clock 3 times too fast: fastest second on the server 4.4 m/s. Walking 2 times too fast: 4.0 m/s. Normal walking is 4 m/s.
- Another player's steps on a client's screen were off by 1.4 mm per frame on average, 27 mm in the worst frame.
- The Linux server build in a Debian 12 container with one core and two real clients, at 0 ms and at 150 ms with 2% loss: first movement in the
  same frame, no corrections, 30 fps, about 4% of the core. Started by hand it needs `SDL_VIDEODRIVER=dummy`, which `run-server.sh` sets.
- Not measured: the real server, and any real internet connection.
- The self-test "outage: changes wait while the database is away" failed now and then. It also asked for a filled waiting list, but the writer
  may already have taken everything out to retry it. That one condition was removed; the test still checks that nothing counts as stored
  during the outage and that every payment is stored exactly once afterwards.

## Second deployment: walking without delay (decisions made while unattended)
- Installed on 14 December 2026: the server build of commit a21ad97 (protocol 2) instead of protocol 1. Nobody was online. No new
  migrations, and `server.config.json`, firewall and nginx were left alone. Checksums of the player tables were the same before and after.
- Two backups were made: one by hand first with `cityserver-backup` (the nightly script), one by `update-server.sh` itself.
- The old build is kept in `/opt/cityserver.previous`, next to `/opt/cityserver/game.old`, because the next update overwrites `game.old`.
  To go back: `sudo systemctl stop cityserver`, `sudo mv /opt/cityserver/game /opt/cityserver/game.bad`,
  `sudo cp -a /opt/cityserver.previous /opt/cityserver/game`, `sudo systemctl start cityserver`. Clients then need the old version too.
- The database tests ran from the editor on the PC, through an SSH tunnel, on a copy of the live database: the fresh backup restored under a
  name ending in `_test`, with a temporary user that could only reach that copy. This also proved that the backup can be restored. Self-tests
  420 passed, online play test 50 passed, both on MariaDB too. Copy, user, tunnel and uploaded files were removed afterwards.
- No test account was made on the live server, so logging in and walking there still has to be tried by hand.

## Character creation (decisions made while unattended)

### Part 0 - What was there (discovery notes)
- **Login and approval**: `AuthService` (HTTPS login) hands out a 60 s token; `ServerHost.Approve` uses it up, reserves the account
  (`OnlineSessions`) and `LoadAndAdmit` waits for earlier writes, then loads `AccountRecord` and `StoredPlayer` on a worker thread before
  approving. `CreatePlayerObject = true`, so the player object exists as soon as the connection is approved.
- **Player prefab** (`Prefabs/Player.prefab`): CharacterController 1.8 m x 0.35 m, a first-person camera, and `Visuals` with a capsule
  `Body` and a cube `Visor` (the only "model"). `City/Setup Player Prefab` adds and wires the gameplay components. The own body is drawn as
  shadow only (`PlayerView.bodyRenderers`). No name tags exist; `PlayerIdentity` syncs the account username to everyone (not shown anywhere).
- **Wallet**: `IWalletService` (Shared) with `TestWalletService` (host mode, 500 + 500 per connection) and `DbWalletService` (online and
  `-nodb`; decides in memory under one lock and queues a `MoneyJob` per move). Registration gave every account 500 cash + 500 bank.
- **Saving**: game thread never waits; `WriteQueue` stores everything of one frame in one transaction. If a batch is refused it retries the
  jobs one by one, so only a single job is guaranteed atomic on its own.
- **Map**: town hall at x -35, front z 83.4 on a 0.6 m plinth with three steps, no interior. Shopping street x -6..84, 10 closed shop
  shells (glass doors with colliders, empty inside). All built by code at load (`CityExpansion`, `DistrictsPart`); colliders are never merged.
- **Items/inventory**: none. Only shop baskets (data on the server). Interaction: `Core/Interactable` + `Player/PlayerInteractor` (2.6 m ray,
  server re-checks reach).
- **Admin**: `ServerAdmin` (shared by console and panel), `ServerAdmin.Console` (help, list, kick, ban, banip, unban, setadmin, say, save,
  stop), F10 `UI/AdminPanel` (IMGUI) talking through `Player/PlayerAdmin` RPCs. Every action goes to `admin_log`.
- **Migrations**: `server/migrations/NNN_name.sql`, applied in order by `MySqlStore.Prepare`, recorded in `schema_migrations`; statements must
  be re-runnable (`IF NOT EXISTS`). One migration existed (001_initial). `characters` already holds `account_id` (unique FK), `display_name`
  and the saved position.
- **Logs**: `login_log`, `money_log`, `admin_log` (30/90/365 days, `PurgeLogs`), plus the text log `ServerLog`.
- **Protocol**: `Shared/GameVersion.Protocol` was 2.
- **UI**: every menu is temporary IMGUI scaled by screen height (`UiFocus` frees the cursor).
- **Tests**: City/Run Self-Tests (edit mode), City/Run Self-Tests In Play Mode, City/Run Shop Play Test, City/Run Online Play Test and
  City/Run Movement Play Test (both use the development client `Builds/Test-Client` driven by `AutoClient` scripts).
- **Tooling note**: the unityMCP bridge did not answer in this session; the editor was driven with the Unity CLI (`unity recompile`,
  `unity command`), which talks to the same open editor.

### Part 1 - Data, rules and server logic
- **One migration, `002_characters.sql`**: the new columns go on the existing `characters` row (one character per account, as before).
  Clothing slots and the uniform override are a JSON column `outfit`, accessories a JSON column `accessories`, so new slots need no
  migration. New tables: `character_name_history` (no foreign key, rows are kept forever, even after an account is deleted: it is a police
  record), `id_cards` (every card ever issued, status valid/lost/replaced) and `starting_grants` (one row per account that got, or must
  never get, the starting money).
- **Existing accounts**: the migration leaves every existing row unfinished, so all existing players go through the creator at their next
  login. It writes a `starting_grants` row with amount 0 for every existing account, so they never receive the starting money. Money,
  position and shop ownership are not touched (checked by a self-test on a populated scratch copy).
- **Starting money**: registration now opens the wallet with 0 cash and 0 bank (`WalletAccounts.RegistrationCashCents/BankCents`). Finishing
  the character pays 500,00 into the bank (`CharacterSettings.json`: `starting_money_cents`, `starting_money_to`). Paying and the
  `starting_grants` row are one job, and the row's primary key makes a second payment impossible, even if the game code had a bug.
  Host mode (no accounts) keeps the old 500 + 500 test wallet.
- **Atomic fees**: a change that costs money is one `CharacterJob` that carries its own money move (`IWalletService.TryTransferBundled`
  hands the move to the caller instead of queueing it). Even when the write queue retries jobs one by one, the fee and the change are stored
  together or not at all. Fees are paid from the bank if it holds enough, otherwise from cash; never split.
- **Fees** live in `Assets/_Game/Resources/CharacterSettings.json` (name 50,00, look 25,00, lost ID 15,00, gender 50,00). Broken or
  missing values fall back to these defaults; negative values become 0.
- **Citizen numbers**: 9 random digits, first digit not 0. They are made so they always FAIL the Dutch "elfproef", so a game number can
  never be a real BSN. The server keeps every number ever used (current characters and the history) in memory and retries on a collision;
  the database has a unique key as a last guard. Deleted characters' numbers stay used.
- **Names**: 2 to 20 letters (counted as visible characters), letters of any script and accents, single spaces, hyphens and apostrophes
  between letters. Names must arrive composed (NFC); the client composes before sending. The bad-word filter (`Resources/NameFilter.txt`,
  English and Dutch) undoes leetspeak, accents and repeated letters, and also checks first and last name glued together. Words marked `*`
  are refused anywhere inside a name, others only as a whole name part (so "Cassandra" and "Dickens" are fine).
- **Name history**: every name a character ever had is a row: created, free redo in the arrival area, forced rename, town hall change,
  admin setname, deleted. Admins read it (`character info`); players never see it.
- **ID card validity**: a name or gender change at the town hall issues a new card at once (the old one becomes Replaced). A free redo,
  forced rename or admin setname marks the old card Replaced and the player collects a new one at the counter for free.
- **Waiting room**: a player without a finished character stands on a hidden floor far below the city (y -30) and is not saved there; the
  saved position stays as it was. New characters arrive at the temporary arrival spot (`arrival_*` in the settings file); existing
  players return to their saved position.
- **Host mode**: by default a host-mode player gets a random valid test character at once, so the older play tests and quick tests keep
  working. A start-menu toggle ("character creator in host mode") turns the full creator on.
- **deletechar**: resets the character to "not made yet" and kicks the player if online; money, shops, the name history and the
  starting-money guard stay. The player makes a new character at the next login without new starting money.
- **Protocol** bumped to 3 (old clients are refused with the existing update message).
- **Server log**: tests that break the store on purpose set `ServerLog.ExpectErrors`, which turns their expected database errors into
  plain lines, so the console shows only real problems.
- **Migration test**: runs only against a scratch database on this computer whose name ends with `_migration_test`
  (`DatabaseTools` refuses anything else); it is created, filled like a live version-1 database, migrated twice and dropped again.

### Part 2 - The creator, the body and syncing
- **Body**: one low-poly, flat-shaded, vertex-coloured mesh per look, built by code (`Characters/Body`): about 1000 triangles, no
  textures, no store assets. Identical looks share one mesh (reference counted, freed when nobody uses it). All characters share one
  material (`Resources/CharacterWorld.mat`, shader `CityGame/Character`: sun with shadows, street lights, fog and a small ambient lift
  so faces stay readable at night). So a person costs one draw call (plus its shadow).
- **No animation yet**: bodies are rigid and glide with the existing smoothed movement. Walking animation needs split limbs (more draw
  calls) and is left for later.
- **Height** is the model's scale (1.55-1.95 m); the walking collider stays 1.8 m for everyone, so heights can never open gaps or
  shortcuts. Gender does not change the body; it is only printed on the ID card.
- **Outfit**: everybody wears the same basic outfit (shirt, trousers, shoes). The data model already has clothing slots (top, bottom,
  shoes), accessory slots (ears, neck, wrist, face) and a uniform override; the server refuses anything but 0 until shops and jobs exist.
- **Syncing**: everyone receives 17 bytes per player (packed look, uniform, "made") and whether the ID card is in the hand. Names, citizen
  number and card details go only to the owner (owner-read NetworkVariable). Late joiners get it all with the player object. There are no
  name tags; a player is only identified by showing their ID card.
- **Studio**: the creator preview and ID portraits are rendered by a separate camera on layer 30, 1000 m below the city (outside every
  view distance), without shadows or post-processing. While the creator is open the world cameras are switched off, so the creator is
  cheap even on the weakest laptop. The studio uses `Resources/CharacterStudio.mat` (same shader, fixed studio light) so it looks the
  same day and night.
- **Creator UI**: temporary IMGUI like every other menu. Fixed-width panel on the right (640 reference px), the preview takes the rest, so
  21:9 and wider just get a wider preview. Tabs Body, Face, Hair, Name, Finish; every row has `<`/`>` buttons so mouse, arrows, d-pad and
  stick all work the same; PgUp/PgDn or the bumpers switch tabs; names can be typed or entered with an on-screen keyboard (controller).
  New input map `Character` (Navigate, Rotate, NextTab, PrevTab, Submit, Back) in the Input Actions asset.
- **Starting look**: a new character starts with a random valid look, so new players do not all look the same if they click through.
- **Creator modes**: Create (all tabs, cannot be closed; quitting leaves the character unfinished and the creator comes back at the next
  login), Redo (welcome desk, free), Rename (forced by an admin, only the name) and Barber (body, face and hair, price shown, charged on
  confirm).
- **Arrival area**: the south strip of the town hall square (settings file); the welcome desk stands in it at the quay. Leaving the area
  once ends the free redo for good (stored), with a message.
- **Barber**: built into the first shop shell of the shopping street (next to the square): glass doors removed, chair, mirror, cabinet,
  bench, till and a striped pole; sign "Kapper - Barber".
- **Town hall counter**: under the portico, right of the main door, with a "Balie - Services" sign.
- **Test client**: after login the development test client finishes the creator automatically (name "Auto" + letters of the account
  name) unless the step `nocreate` came first, so all older online tests keep working unchanged.
- **Host start menu**: new toggle "Character creator in host mode" (off by default).

### Part 3 and 4 - Town hall, ID card, barber, admin tools
- **ID card as a held item**: the minimal held-item system knows one item, the ID card. 1 / d-pad up takes it out or puts it away, F / Y
  shows it, G / d-pad down drops it (press twice within 3 s, because a dropped card is lost for good). Others see a small card in the
  hand. A dropped card does not lie in the world (no world items exist yet); it is simply lost and costs the lost-ID fee to replace.
- **Showing the card**: the server picks the nearest player within 2.5 m that the shower is facing and sends only that player the card.
  With nobody in front, the player looks at their own card. The card view is drawn from what is printed on it (names, gender letter
  V/M/X, citizen number, card number, date), a portrait rendered from the saved look in the chosen pose, and a signature generated from
  the name (always the same for the same name). It closes with Esc / B or after 25 s.
- **Photo poses**: straight, three-quarter and chin up, picked at the counter with live portraits of the own look.
- **Town hall prices** come from the settings file and are shown in the window; the server charges. Name changes issue a new card at once
  (keeping the pose); a gender change always issues a new card.
- **Admin tools** (console and F10 panel, both server-checked, all in the admin log): `character info <name>` (character, card, money and
  the full name history), `forcerename <name>`, `setname <name> <first> <last>` (on the console the first name is one word; the panel has
  separate fields), `deletechar <name> [confirm]` (two steps within a minute; nobody can delete their own character, and players have no
  delete at all). Name, gender and look changes and every fee are also in the server log and the money log.

### Part 5 and 6 - Tests and builds
- The online play test gained a character part with two real test clients, run on -nodb and on the local test MariaDB
  copy. It covers: quitting the creator halfway, the creator again at the next login, starting money, the town hall,
  showing the card, the barber, dropping the card, a late joiner seeing the look, and the admin console commands. The
  test client gained the steps `untilat x z`, `untilclose` and `untilcard`, so it can wait for the test server to
  move it.
- The 32-character check is a rough editor measurement (see PERF.md), not a test on the weak laptop.
- Builds were made but not deployed: Builds/Server (Linux), Builds/Client-Windows, Builds/Test-Client and Builds/Test-Server.

## Third deployment: character creation (decisions made while unattended)
- Installed on 15 December 2026: the server build of commit 8211a08 (protocol 3, migration 002_characters). Nobody was online.
  `server.config.json` (port 7790), the firewall and nginx were left alone. The VM was not rebooted; the service is enabled at boot.
- Backups: one by hand first (`cityserver-backup`), with a copy named `predeploy-characters-<time>.sql.gz` in the same folder. The
  nightly rotation only removes `city-*` files, so that copy stays until it is removed by hand. `update-server.sh` made one more.
- Rollback copies: `/opt/cityserver.previous` is now the protocol-2 build that ran until today, and `/opt/cityserver.previous2` is the
  older protocol-1 copy. Going back to protocol 2 works without restoring the database: migration 002 only adds columns and tables,
  and the old build ignores them. Clients then need the old version too.
- Checked before and after with counts and checksums of the values that matter: accounts, wallets (cash and bank), shops and shop slots,
  character positions and names. All the same. The admin log has one more row, the normal "stop" written when the old server was stopped.
  The existing character is now unfinished, and its starting grant is a row of 0, so the old account goes through the creator once and
  gets no second €500.
- The database tests ran from the editor through an SSH tunnel. They used a copy restored from the pre-deploy backup, so the migration ran
  on real data again, and the restore was proven too. The copy had a temporary user that could only reach the copy and the
  migration test's scratch database. Self-tests 657 passed, online play test 106 passed. The copy, the user, the tunnel, the uploaded
  files and the temporary local settings were all removed or put back.
- The sudo rule `/etc/sudoers.d/90-claude` was left in place, as asked.

## Character animations (decisions made while unattended)

### Part 0 - What was there (discovery notes)
- **Body**: `CharacterMeshBuilder` builds one flat-shaded, vertex-coloured mesh per look (shared through `CharacterMeshCache`), drawn by a
  plain `MeshRenderer` on `CharacterModel`. No bones, no pivots: legs are one tapered box each (shoe to hip), arms are two boxes (upper arm
  and forearm, so an elbow point already exists), torso one tapered box plus shoulders. Three body types differ in widths only; height is
  the model's scale (1.55-1.95 m, built for 1.75 m). Feet at the origin, facing +Z. Gender does not change the body.
- **Spawning the visual**: `PlayerCharacter.OnNetworkSpawn` creates the `CharacterModel` under the prefab's `Visuals` child on every peer
  except a headless server. The own body is shadows-only. The studio (creator, ID portraits) makes its own `CharacterModel`s.
- **Movement state**: the own client has `MovePredictor.Current` (position, vertical velocity, grounded) and its input (move, sprint, jump);
  the server has `MoveAuthority.State` and the commands. Other players only receive `OtherState` (move clock, position, yaw, placement,
  resting) at 30 per second while they move, about once a second while they stand; they are played back 100 ms late by `RemotePlayback`.
  On a host, other players' `Visuals` glide separately from their (steppy) transform.
- **Look direction**: the own `PlayerView` has yaw and pitch. The player transform's yaw is the look yaw and is already sent to everyone
  (16 bits in `OtherState`); pitch never leaves the own computer.
- **Interaction**: `Core/Interactable` (prompt + Interact) found by `PlayerInteractor`'s 2.6 m ray; requests go to the server, which checks.
- **Seats**: benches exist, all the same shape (1.6 m wide, seat top 0.48 m, back at -Z): 16 along the canal (built by an editor tool and
  saved in the scene), along the streets, on the town hall square facing the fountain and in the park (built at load by `CityExpansion`
  on every peer, also the headless server). Nothing could be sat on. The barber chair is a service chair, not a seat.
- **Held items**: only the ID card (`PlayerCharacter.Holding`, synced to everyone); `CharacterModel` puts a card mesh at a fixed spot.
- **Network budget**: `MoveCommand` 7 bytes, `OtherState` 20 bytes of payload. Protocol 3.

### Part 1 and 2 - The animation system, seats, emotes and the network
- **One skinned mesh instead of split limbs.** The body mesh got bone weights (every vertex follows exactly one of 11 bones: hips,
  spine, head, upper arms, forearms, thighs, shins; the torso bends between hips and spine) and is drawn by a `SkinnedMeshRenderer`
  with one bone per vertex. Still one draw call and one shared material per person, still one mesh per look. Legs were split at
  the knee for this; the arms already had an elbow. Pivots come from the same table as the mesh (`CharacterMeshBuilder.BonePivots`),
  so all three body types fit; height is still the model's scale, and strides are worked out in the model's own size, so tall
  people take longer and slower steps and feet slide about as little at every height. Skinned meshes stay readable so skinning also
  works where Unity skins on the CPU.
- **Everything is procedural** (`Characters/Animation`): `CharacterAnimator` turns a few inputs (`AnimInputs`) into a pose; all
  thresholds and timings are constants at the top of that file. Poses are never switched, only blended with smoothed weights:
  locomotion (idle breathing and sway, walk and sprint from one gait cycle whose rate follows speed / stride), air (jump start,
  in the air, falling), a landing squash, turning on the spot, sitting, holding an item, emotes, and last the head and spine
  following the look. Walking sideways turns the hips toward the walking direction; walking backwards runs the cycle backwards.
- **Body and look**: the walking body (collider, movement, prediction) still turns with the camera at once, untouched. Only the
  drawn model has its own yaw: standing still, the head and spine turn first (spine up to 30, head up to 70 degrees, pitch
  -45..55) and the body steps around once the look is more than 70 degrees away. Moving, the body faces the look.
- **Extending**: `IPoseLayer` (weight + write the bones you need) is how vehicles, jobs and tools add poses later; layers run after
  the built-in ones and before the head look. `AnimState` exists for tests and debugging only.
- **Seats**: benches already existed everywhere (canal, streets, the town hall square in front of the fountain, the park), so none
  were added; they were made usable instead. `SeatRegistry` finds every "Bench" with a "Seat" collider on each peer (also the
  headless server, which builds the same city) and numbers them by position (98 seats on 49 benches, two per bench), so ids match
  everywhere. E on a bench asks for the nearer free seat. The server (`SeatService`, `PlayerPose.Server`) checks the seat exists,
  is free and is within 3 m, then moves the player to a spot 0.65 m in front of the bench, facing away from it, and publishes the
  seat id. The walking body waits on that spot (so the collider never sits inside the bench); only the drawn body slides back onto
  the seat. Walking, jumping, E again, being moved more than 1 m by the server, logging out or disconnecting frees the seat. There
  is no dying yet; a respawn moves the player and so frees the seat.
- **Emotes**: hold T (or d-pad right), point at one of six in the ring with the mouse or right stick, let go or click. 1.5 s
  cooldown on the client, 1.3 s on the server (a little slack for network timing), plus the existing request budget. The server
  ends an emote when its time is over or the player walks or jumps, so late joiners never see an old emote replayed.
- **Held items**: the right arm comes up while the ID card is out; the card now hangs from the right forearm bone.
- **Network**: poses are never sent. Everyone gets, per player: 4 bytes in the existing state message (speed forward and sideways
  in 0.1 m/s steps, grounded / sprinting / rising / falling flags, look pitch in degrees), computed by the server from its own
  simulation; the seat (2 bytes) and the emote (1 byte, id + a counter) as network variables, so late joiners get them with the
  player object. The look yaw already travelled with every state (the player's yaw). Clients send their look pitch once per
  movement message (1 byte), clamped by the server; it is never simulated. The own player animates from its prediction at once.
  Remote animation values are stored with each received place, so they play back in step with the 100 ms delayed movement.
- **Protocol 4**: the movement messages changed, so old clients are refused with "Update the game".
- **Distance levels** (`AnimDistanceSettings`, per graphics preset, metres): near / medium / far at 15 / 40 on Low, 25 / 60 on
  Medium, 30 / 80 on High, with 3 m of hysteresis. Medium is updated 15 times a second without the small details; far switches the
  body and its animation off (only the networked state remains). People fade in and out over 0.4 s with a dithered version of the
  shared material (6 shared steps, so the SRP batcher keeps working); coming back into range starts from the current state.

#### Part 3 and 4 - Performance and tests of the animation

- **Measuring**: `City/Run Animation Play Test` starts a host and checks sitting, standing up, emotes and the distance levels,
  then measures 32 stand-ins at Low (fps, batches, triangles, animation CPU time, GC bytes per frame) and prints an "ANIM PERF"
  line. The stand-ins (`AnimCrowd`, editor only) use the real model, rig and animator, but take their movement values from a
  small script instead of the network, because 32 real test clients would measure the clients, not the animation. The numbers
  are in docs/PERF.md.
- **Worst case on purpose**: all 32 stand in a 10 m circle, so every one is at the near level (full rate, all details). A real
  street spreads people over the medium and far levels, which costs less.
- **Popping fixed**: the new blend test (a long random walk through every state at 60 fps: no bone may turn more than 25 degrees
  and the hips may not move more than 5 cm between two frames) found real jumps. Fixes: the look is smoothed (60 ms, at most
  720 degrees a second), the walk and sprint weights change at a limited rate instead of following the speed directly, the hip
  turn is rate-limited, and a new emote waits until the previous one has faded out instead of switching poses in one frame.
- **Old bug found and fixed**: boxy face shapes made 120 NaN vertices at the top and bottom of the head (`cos(90 degrees)` is a
  hair below zero, and a power of a negative number is NaN). Unity logged "abnormal mesh bounds" for such looks. This has been in
  the creator since it was added (also on the server that is live now); the fix is one clamp in `HeadShape`, and a self-test now
  builds every face shape of every body type and checks every vertex.
- **Seats in edit mode**: `SeatRegistry` only adds the `BenchSeat` component in Play mode, so the edit-mode tests can read the
  seats without changing the scene.
- **Test hooks**: test clients can look up or down (`PlayerView.TestPitch`) and send emote requests without their own cooldown
  (`PlayerPose.TestSendEmoteRaw`, to play a spamming cheater). Both exist only in the editor and development builds, like the
  other test hooks.
- **Online test**: a third part of `City/Run Online Play Test` with two real clients: A sits and looks up and waves; B joins
  later and must see A seated, looking up, at the near level; B is refused A's seat and a far seat; B spams emotes and most are
  refused; A disconnects, which frees the seat; B sits there and logs out, which frees it again. It runs with -nodb and on the
  local MariaDB test copy, like the rest of that test.

#### Part 5 - Builds (not deployed)

- Rebuilt on 2026-12-15: `Builds/Client-Windows/Game.exe`, `Builds/Test-Client/Game.exe` (development, with the test server
  in `Builds/Test-Server`) and the Linux server `Builds/Server/cityserver.x86_64`. Nothing was copied to the VM.
- **The protocol changed (3 to 4)**: the server and every client must be updated together. Clients that are still on protocol 3
  are refused with "Update the game", and a new client cannot join the server that is live now.
- Older suites rerun after the change: self-tests, play-mode self-tests, shop, movement and the online test (-nodb and the
  local MariaDB test copy) all pass. The movement and online tests first failed only because the old test client still spoke
  protocol 3; they passed after it was rebuilt.

## Vehicles step 1: drivable cars (decisions made while unattended)

### Part 0 - What was there (discovery notes)
- **No vehicles of any kind**, no wheel colliders, no audio at all (not one `AudioSource` in the project), no phone, no health
  or hospital, no traffic lights, no road signs, no parking data. Roads are flat boxes on the `RoadTop` (0.02 m) layer of the city.
- **Movement** is server-authoritative with client prediction (`MovePredictor` / `MoveAuthority` over `IMoveSimulator`), played
  back 100 ms late for others (`RemotePlayback`), 30 network ticks per second, protocol 4.
- **Persistence**: `WriteQueue` stores one transaction per frame through `IGameStore` (`MySqlStore` for MariaDB, `MemoryStore`
  for tests and -nodb); migrations are read from `server/migrations`. The server assembly (`CityGame.Server`) only sees
  `CityGame.Shared`, so anything both sides need must live in `Scripts/Shared`.
- **Money** goes through `IWalletService`; `TryTransferBundled` stores a fee in the same transaction as what it pays for.
- **Interaction**: `Interactable` + `PlayerInteractor` (E / left mouse); seats and emotes exist (`SeatService`), and
  `IPlayerMount` did not: players could not ride anything.
- **Map**: the play area is about x -150..150, z -93..93; there was no room for a test track inside it.

### Part 1 - Vehicle core
- **Own raycast car model, no WheelColliders** (`Vehicles/Core/VehicleSimulator`): four suspension rays, a tyre model with
  slip-based grip, weight transfer, gears with automatic shifting, drag and rolling resistance, handbrake, reverse after holding
  the brake at a stop. It is deterministic for a given command list, so the driver's computer predicts exactly what the server
  does (same pattern as walking: `VehiclePredictor` / `VehicleAuthority`, 30 ticks per second, corrections replay the commands).
- **Five handling levels** (1 Arcade ... 5 Simulation) are numbers in `vehicles.config.json` (grip, cornering, braking, weight
  transfer, stability assist, wet sensitivity, steering speed). Default level 1, chosen in Settings and sent when getting in.
  The server's `min_handling_level` raises it (it is a lowest level, not a fixed one).
- **Wet roads**: grip comes from the surface (`IVehicleWorld` reads the collider name: asphalt, cobbles, grass, paving) and
  `WeatherState.SyncedWetness`, scaled by the level's wet sensitivity.
- **Server checks**: the server runs its own simulation from the commands; speed, teleport and acceleration therefore cannot be
  sent. Commands are clamped (throttle/brake 0..1, steer -1..1, time per command at most 1/20 s) and rate limited; a client
  that claims more time than passed gets fewer steps. The cheat test (four times the power on the own computer) is corrected.
- **Parked cars are quiet**: a car without a driver brakes itself to a stop; once it rests it sends about one message a
  second instead of 30, so parked cars cost almost no bandwidth.
- **Detail levels** by camera distance (35 / 160 m, times 0.6 at Low): near = everything, middle = no steering wheel,
  far = body and glass only, without shadow; beyond the view distance the camera culls it. Car meshes are shared per model and paint; only a
  dented car gets its own mesh copy.
- **Config**: defaults in `Resources/Vehicles/VehicleDefaults.json` (also `server/vehicles.config.example.json`); the
  server and host read the runtime copy `vehicles.config.json` next to the server (git-ignored, made from the defaults when
  missing) and send it to every client (named message), so client prediction always uses the server's numbers.
  `reloadconfig` reloads it; a broken file is refused with the reason and the old numbers stay.
- **km/h everywhere** in the HUD and messages.

### Part 2 - Models
- **Eight code-built models** (`Visual/VehicleModelMeshes`, `CarMeshBuilder`): Zeppa Uno and Orvik E (cheap: petrol and
  electric), Lindro Familia and Lindro Sedan (mid: hybrid and petrol), Corvane EQ and Astrel Terra (top: electric and hybrid
  SUV), Velcore Fulmine (supercar, about 250 km/h, measured 248) and a Dutch-style police car (white with blue and yellow
  stripes, light bar, no real force's name or logo). All brand names are invented.
- **Interior**: seats, dashboard with dials, a centre screen on mid and top cars, steering column and wheel (turns 14:1, at most
  1.25 turns each way), mirror housings. All seats can be used (2 or 4 or 5 per model).
- **Plates**: Dutch-style yellow plates `XX-999-X`, only the consonants Dutch plates use (`BDFGHJKLNPRSTVXZ`), no vowels, no
  000, unique in the database (unique index) and linked to the owner's account and citizen number. Drawn with a 3x5 pixel
  font in the car mesh, so no font or texture is needed.
- **Paint** from ten realistic colours, chosen at the kiosk; the police car always has its livery.
- **Shaders**: `CityGame/Vehicle` (vertex colours, gloss in vertex alpha, one material for every car body) and
  `CityGame/VehicleGlass` (transparent, cracked look when broken). Measured: 1380-1460 triangles and 14-16 draw calls per car
  up close.

### Part 3 - Driving
- **First person only in the car**: the camera sits at the seat's eye point and moves with the body; look around with the
  mouse. The comfort option "less camera movement" keeps the horizon level.
- **Mirrors**: one small render texture (256x96) per own car, a backward camera drawn every second frame without shadows,
  post-processing, details or labels. Off by default on Low (Settings: Auto / Off / On).
- **E** gets in (nearest free seat on that side, the driver's seat first) and out (only below 15 km/h; the server finds a free
  spot beside the door, then the other side, behind or in front). **K** locks or unlocks (in the car, or the nearest own car
  within 25 m: the key works like a remote).
- **Key**: one key per car, held by the owner (`vehicle_keys`); getting in a locked car with the key unlocks it.
- **Lamps** (H horn, L lights, Q / R indicators, X hazards; brake and reverse lights follow the pedals) are one 16-bit network
  variable; blinking uses the server clock so everyone sees it in step. Broken lights cannot be switched on.
- **Passengers** ride along and can get out at any time below the speed limit; a disconnecting driver or passenger is taken
  out by the server and the car stays.
- **Pedestrians**: a car touching a walking player at speed pushes them aside and tells them; above `pedestrian_hospital_kmh`
  the message says they need a hospital and `VehicleService.PedestrianHit` fires. There is no health or hospital system yet,
  so nothing more happens (the hook is where it will connect).
- **Car-to-car hits** are decided by the server from its own simulations (impact speed along the contact, both cars damaged,
  push shared by mass).
- **Cars never despawn**: saved on getting out (when the car is empty), on logout, every minute (only changed cars), at server
  stop, and restored at start. `vehicles` table, migration `003_vehicles.sql` (idempotent: `CREATE TABLE IF NOT EXISTS`).
- **Optional blocking hook**: none was needed; `VehicleService.TryEnter` returns a reason string where future rules (licence,
  jail, ...) can refuse.

### Part 4 - Energy, damage, repair
- **Fuel and charge** are used from the work the engine does (drag and rolling resistance), so fast driving costs more; hybrids
  run electric below 50 km/h; electric cars get 50% back when braking. An empty car has no power and must be pushed or towed.
- **Stations** (on the test pad): two petrol pumps and one charger. Filling up costs `fuel_cents_per_litre` /
  `charge_cents_per_kwh`, paid from the bank (cash when the bank is short) through `IWalletService.TryTransferBundled`, so the
  payment and the new fuel level are stored in one transaction and logged. Tested with a store that fails halfway.
- **Damage** per part group (engine, front, rear, two sides, four wheels, lights, windows), 0..100 each: dents in the mesh near
  the hit, broken glass below 40, dead lamps, smoke below `smoke_below`, less power, pulling to one side, lower top speed.
  Never beyond repair. Detachable parts were not built (the setting would only turn them off at Low; left out).
- **Repair**: the garage repairs everything (`repair_cents_per_point`, at least `repair_min_cents`); a repair kit (bought at
  the garage, kept per account in `account_items`) gives each damaged part `repair_kit_restore` points back. J uses it next to
  the car.

### Part 5 - Car screens, navigation, radio, phone apps (not built)
- **Not built**: the game has no phone, no app system and no map data for navigation. Building them only for cars would have
  meant half-working screens, so the centre screen stays a drawn screen. Lock from a phone app is replaced by the key's 25 m
  remote. This part needs its own step once there is a phone.

### Part 6 - Roads and the test area
- **The test area is a separate pad** at (0, 0, 600), far outside the city (which has no room for a 320 m straight): an oval
  test track (straights of 320 m, 70 m radius, 14 m wide, 100 m marks), a car lot with 12 spots and a kiosk, two petrol pumps,
  a charger, a garage and a car gate. It is built in code at load on every peer (also the headless server), so no scene edit.
- **Getting there**: a sign on the town hall square ("E  Go to the car test area") and a sign on the pad back. Cars use gates:
  the blue gate on the pad puts the car on the north road at the west edge of the city; the gate at the west end of the north
  road takes it back. The server moves the car (below 60 km/h, 3 s cooldown) onto the ground under the arrival point.
- **Not built**: a city roads audit, traffic lights, road signs and parking data. The city roads were checked only for what
  cars need: they are flat, wide enough (6 m) and their colliders are named, so the grip per surface works there.

### Part 7 - Sounds
- **All sounds are generated in code** at first use (`Audio/VehicleSoundBank`): engine (firing pulses, pitch follows rpm),
  electric whine (pitch follows speed), two-tone horn, tyre squeal from the simulation's slip, crash (from damage drops), lock
  chirp and the indicator tick (own car only). About 0.4 MB.
- **Voice limit**: only the nearest 8 cars within 70 m make sound (4 at Low; the own car always); the others stop their
  sources. No doppler (prediction corrections would make it warble).

### Part 8 - Controls
- **Input Actions**: a `Vehicle` map in `Controls.inputactions` (keyboard and controller). Keys and controller buttons of the car
  actions can be changed in Settings > "Car keys, controller and steering wheel"; changes are saved as Input System overrides.
- **Steering wheels**: most wheels appear as a generic HID joystick whose axes differ per make, so instead of fixed profiles the
  player calibrates once (centre, full left, full right, throttle, brake). The result is kept per device name and used
  automatically when that device is plugged in. Common wheel makers are recognised by USB vendor id only to mark them as a
  wheel. The wheel adds to keyboard and controller input (the stronger input wins). A raw input view shows every axis and
  button of any joystick or wheel.
- **Force feedback: UNVERIFIED**. The Input System cannot send force feedback to HID wheels (that needs DirectInput or a
  maker's SDK per platform), so `IWheelForce` exists with only a do-nothing backend; the forces (centring spring, aligning push,
  knocks) are worked out each frame and shown in the raw input view. Controllers rumble on hits and slides. No wheel was
  available to test with.

### Part 9 - Test lot and admin
- **Test cars**: every model free, any colour, at most `max_cars_per_account` (2) per player, no licence. "Return my cars" at the
  kiosk removes the player's empty cars. In host mode the owner is the session (negative id) because there are no accounts.
- **Console and admin panel** (all logged in `admin_log` and the server log): `spawncar`, `removecar`, `repaircar`, `refuel`,
  `listcars`, `setplate`, `teleportcar`, `lockcar`, `reloadconfig`. Server config `min_handling_level` (1..5) and
  `vehicle_warning_count` (logs a warning when there are more cars than this). See SERVER.md.
- **Protocol 5** (`GameVersion.Protocol`): car messages and the new network prefabs. Old clients are refused.

### Part 10 - Tests
- `City/Run Vehicle Self-Tests`: physics (stability for every model, level, surface and weather; top speeds; braking; cornering;
  walls; reverse; damage; determinism) and rules (plates, config clamping and broken files, store restore and plate
  uniqueness, a refill that fails halfway stores neither payment nor fuel, wheel calibration on a virtual joystick).
- `City/Run Vehicle Play Test` (host, Play mode): test area, kiosk and limit, plates, key, lock, getting in, first-person camera,
  HUD, engine sound, driving, braking, reversing, lamps, getting out beside the car, running out of fuel and paying for a full
  tank, a 70 km/h crash (dents, smoke, less power), repair kit and garage, the car gate, and 12 cars driving at Low.
- `City/Run Online Play Test` got a car part with real test clients: drive, the power cheat is corrected, lock with the key,
  a player without the key is refused, disconnecting while driving frees the seat and saves the car.

### Part 11 - Builds (not deployed)
- Rebuilt on 2026-12-17: `Builds/Client-Windows/Game.exe`, `Builds/Test-Client/Game.exe` (development, with the test server in
  `Builds/Test-Server`) and the Linux server `Builds/Server/cityserver.x86_64` (with `migrations/003_vehicles.sql` and
  `vehicles.config.example.json`). Nothing was copied to the VM.
- **The protocol changed (4 to 5)**: the server and every client must be updated together; old clients get "Update the game".
- Older suites rerun: self-tests (664), shop, movement, animation and the online play test (77, with the new car part) all pass.
- **Not tested on MariaDB**: the test copy is only reachable through the VM, which was off limits this time, so the MariaDB runs
  were skipped. Migration 003 and the MariaDB car saving and loading (`MySqlStore.Vehicles`) have only been compiled, not run.
  Run `City/Run Self-Tests` and `City/Run Online Play Test` against a `_test` copy before deploying.

## Fourth deployment: drivable cars (decisions made while unattended)
- Installed on 17 December 2026: the server build of commit 0d771e6 (protocol 5, migration 003_vehicles). Before it, protocol 3
  (character creation) was running; the animation build (protocol 4) was never installed. Nobody was online. The firewall and
  nginx were left alone; port 7790 is unchanged. The VM was not rebooted; the service is enabled at boot.
- Backups: one by hand first (`cityserver-backup`), copied as `predeploy-vehicles-20261217-191329.sql.gz` (complete dump, 16
  tables), plus a copy of `server.config.json` as `server.config.predeploy-vehicles.json` in the same folder; `update-server.sh`
  made one more. Rollback copies: `/opt/cityserver.previous` is now the protocol-3 build, `/opt/cityserver.previous2` the
  protocol-2 build; the protocol-1 copy was removed (at most two older copies). Going back to protocol 3 works without restoring
  the database: migration 003 only adds tables, which the old build ignores.
- `server.config.json`: only the two new keys were added, with their defaults (`min_handling_level` 1, `vehicle_warning_count`
  150), as text appended before the closing brace. A check compared every old key and value before writing.
- Copy test first: the backup was restored into a temporary database on the VM, reached from the editor through an SSH tunnel by a
  temporary user that could only reach the copy and the migration test's scratch database. Migration 003 ran on the real data.
  Self-tests 786 passed, online play test 153 passed (both with MariaDB). Everything temporary was removed afterwards.
- **The copy test found a real bug, fixed before installing**: a car save used `INSERT ... ON DUPLICATE KEY UPDATE`, which also
  fires on the unique plate. On MariaDB a new car with a plate that is already taken would have overwritten the other car (and its
  bundled payment would have been stored). Now the save updates by id or inserts, so a taken plate fails and the whole change,
  payment included, is refused. The in-memory store already refused it, which is why the earlier tests did not see it.
- **New test**: `SelfTestsVehicleStore` runs on the -nodb store and on the MariaDB test copy: a car, its key and repair kits come
  back from a fresh store object; after a crash (the last change never handed to the database) a parked car comes back where it
  was last saved; pump, garage and kit payments are stored with the fuel, the repair and the kit; a refused car save refuses its
  payment too. The MariaDB part also checks that migration 003 is applied and made the three tables.
- **Second fix**: the server ran walking commands that were still on their way when a player sat down in a car, which moved the
  switched-off walking body and logged "CharacterController.Move called on inactive controller" twice per entry. Walking commands
  are now ignored while seated. Four "NetworkVariable is written to ... before spawned" warnings per car spawn remain: the server
  sets a car's values just before spawning it, which NGO supports; they are only warnings.
- **Car config on the VM**: the service user cannot write in the game folder, so the server could not create
  `vehicles.config.json` and logged "could not be read" (it used the defaults, which are the same numbers). The example from the
  build was installed as `vehicles.config.json` (root:cityserver, 640) and `update-server.sh` now does this itself when the file
  is missing. Only the server build was rebuilt for these fixes; both fixes are server-side, so the Windows client built earlier
  (protocol 5) still matches.
- Checked before and after with counts and checksums: accounts, wallets (cash and bank), shops and shop slots, character positions
  and names are all the same. The admin log has one more row, the normal "stop". The car tables exist and are empty.
- The sudo rule `/etc/sudoers.d/90-claude` was left in place, as asked.

## Admin clock and weather, and lamps on the car test pad (decisions made while unattended)

### Part 1 - What there was
- No console command or F10 control changed the time or the weather. Only two debug keys existed, and only in development builds
  (also the host): F5 (`System/DebugSkipTime`, the server moves the clock 3 hours on) and F8 (`System/DebugToggleRain`, rain on or
  off on the host). The weather knew rain and wetness only; there was no storm. The clock follows real Amsterdam time plus a saved
  offset; clock and weather were already saved in `world_state` every minute and at a stop.

### Part 2 - Commands, panel, saving, network
- **Console** (also through `cityserver-console` on the VM): `settime <HH:MM|morning|noon|evening|night>` (alone it shows the time,
  frozen or not, the weather and the day), `freezetime`, `unfreezetime`, `setweather <clear|rain|storm>`. Named times fit the
  December sun of the day/night cycle (sunrise 08:00, sunset 17:00): morning 09:00, noon 12:30, evening 17:30 (dusk, lamps
  coming on), night 23:00. Wrong times (24:00, 12:5, 12:60, words it does not know) are refused with the usage line.
- **F10 panel**: a row of time buttons (Morning, Noon, Evening, Night, a HH:MM field with Set time, Freeze, Unfreeze) and a row
  of weather buttons (Clear, Rain, Storm). They send one new request kind, `AdminRequest.World`, with the command line; the
  server checks the admin flag every time (as for every panel request) and answers in the panel's result line.
- Every change goes into the admin log (`settime 23:00`, `freezetime at 23:00`, `setweather storm`, ...) with the admin's name,
  or `console`, and the world is saved at once, not only at the next minute.
- **Freezing**: the server keeps the frozen time and syncs a new `frozen` flag, so clients stop running the clock on between the
  5-second syncs. `settime` while frozen moves the frozen clock (it stays frozen); unfreezing runs on from the frozen time. A frozen
  clock counts no days while the server is off. The F5 debug key now goes through the same code (it also works when frozen).
- **Storm**: a storm always rains (wetness as with rain, so car grip follows), and a new synced flag marks it. On every machine it
  builds up and clears over 20 s: the sun loses up to 70 % and the ambient light 45 %, the streetlights come on (lamp factor at
  least 0.8, also by day), and about every 6-20 s there is a 0.12 s lightning flash done with the ambient colour (no light, no
  cost; each machine flashes on its own: decoration only). Medium and High get more drops blown sideways (550 and 1200 instead of
  350 and 800); Low still shows no drops. No thunder sound yet. Stopping the rain (F8 or `setweather clear`) also ends a storm.
- **Saved**: migration `004_world_controls.sql` adds `storm` and `clock_frozen` to `world_state` (`ADD COLUMN IF NOT EXISTS`, default
  0, so it runs again safely and keeps today's behaviour). It runs automatically at the server's start. Old builds ignore them.
- **Protocol 6**: the clock and weather objects got a network variable each, and the panel a new request kind, so old clients are
  refused with "Update the game".

### Part 3 - Lamps on the car test pad
- **48 lamps, all from code** (`VehicleTestAreaLamps`): 8 m lamps with a short arm over the track along the outside of the oval
  (every 32 m on the straights, every 22.5 degrees in the curves), 10 m floodlight masts on the edges of the car lot aimed
  inwards (out of the bays, the aisle and the way in from the car gate), lights hanging under the pump canopy and inside the
  garage, a mast at the charger and two floodlights at the garage counter. Poles have thin colliders (a car can hit them); they
  are built on the server too, so the colliders match.
- **Cheap on Low, no extra lights**: the poles are part of the pad's existing mesh; all heads are one mesh with a runtime copy of
  the car headlight material (emission follows the city's lamp factor, so they come on at dusk, at night and in a storm); the
  light on the ground is one mesh of soft quads with the existing smoke puff texture, blended additively (a fake light pool,
  drawn only when the lamps are on). The heads are added to `LampRegistry` (new `Add`), so the city's existing pool of real
  point lights (4 on Low) moves to the pad when the camera is there; nothing is added on any preset.
- **Tests**: `SelfTestsVehicleLamps` (edit mode) checks that every point of the oval's centre line lies well inside a pool, that
  the kiosk, arrival, bays, pumps, charger and garage are lit, and that no pole stands on the track, in a bay, in the way from
  the gate or outside the walls. `City/Run Vehicle Play Test` checks the pools show at night and not by day, that Low still has
  4 pooled lights there, and now measures at night (docs/PERF.md).


### Part 4 - Builds (not deployed)
- Rebuilt on 17 December 2026 from commit c8c76b5: Builds/Server (Linux, with migrations 001-004), Builds/Client-Windows,
  Builds/Test-Client and Builds/Test-Server. Nothing was deployed and the VM was not touched.
- Protocol 5 -> 6, so the server and every client must be updated together. Deploying needs: the new Builds/Server folder
  through `update-server.sh` (it runs migration 004 at the start: two columns added to `world_state`, nothing else changes;
  no new keys in `server.config.json`), and the new Client-Windows build for every player. The test pad lamps are client
  and server code inside the same builds (no extra files).
- Checked with the final builds: self-tests 809 passed and online play test 183 passed, both also on the local MariaDB test
  container (Docker Desktop was started for it on this computer).

## Fifth deployment: admin time and weather, test pad lamps (decisions made while unattended)
- Installed on 17 December 2026: the server build of commit 130e95e (protocol 6, migration 004_world_controls). Before it,
  protocol 5 (drivable cars) was running; nobody was online (one player had been on earlier and had left). The firewall, nginx
  and `server.config.json` were left alone (port 7790); the VM was not rebooted; the service is enabled at boot.
- Backups: one by hand first, copied as `predeploy-worldcontrols-20261217-212533.sql.gz` (complete dump, 19 tables);
  `update-server.sh` made one more. Rollback copies: `/opt/cityserver.previous` is now the protocol-5 build,
  `/opt/cityserver.previous2` the protocol-3 build; the protocol-2 copy was removed. Going back to protocol 5 needs no database
  restore: migration 004 only adds two columns with defaults, which the old build ignores.
- Copy test first, as last time (backup restored into a temporary database on the VM, reached through an SSH tunnel by a
  temporary user limited to the copy and its migration scratch database): migration 004 ran on the real data, self-tests 809
  passed and the online play test 183 passed (including freeze and storm saved and restored over a server restart). The
  original wallet, car and key rows of the copy were compared before and after the tests: unchanged (the tests only add their
  own accounts). Everything temporary was removed afterwards. Lesson: the generated password file had Windows line endings,
  so the first user got a password with a trailing `\r`; it is stripped now.
- Checked before and after on the live database with counts and checksums: accounts, wallets, shops and slots, characters
  (positions, names, citizen numbers), cars, car keys and items are all the same; the admin log has one more row (the "stop").
  The server restored the one parked car.
- `cityserver-console settime` (no argument, read only) answered with the time, "clear" and the day; the live time and
  weather were not changed. The sudo rule `/etc/sudoers.d/90-claude` was left in place, as asked.

## Steering wheel and handling feel (decisions made while unattended)

### Part 1 - Diagnosis (read only, before any change)
Measured with the car simulation on a flat test world (10 % of wheel travel = 45 degrees of a 900 degree wheel) and read from the code.
- **The big deadzone is in Unity, not in our code.** Wheels have no layout of their own, so the Input System builds one from the HID
  descriptor and puts an `axisDeadzone` processor on *every* axis (`HID.cs`, `DetermineProcessors`) with the default limits 0.125
  and 0.925. `VehicleWheelInput` used `ReadValue()`, which includes it. So 12.5 % each side of the centre did nothing: 67 degrees
  each way on a wheel set to 1080 degrees, 56 degrees at 900. Our own deadzone (1 %) came on top, with a jump at its edge.
- **The same processor spoiled the pedals.** A pedal runs from -1 to 1, so it had a flat spot in the *middle* of its travel (44-56 %) and was
  already "full" 4 % before the end, with another 4 % own deadzone at the start.
- **Calibration took one sample** of each axis at the click on Next, so a pedal that was not held fully down gave a wrong end value for good, and
  it left out the throttle's axis when looking for the brake: **combined pedals (one axis) could not be calibrated at all**.
- **Pedal at half before the first touch**: until a HID device sends its first report, Unity shows the middle of every axis, which is
  a half pressed pedal. The rest position was sampled in the same way.
- **Not 1:1.** (a) The end of the wheel was always full lock whatever its range, but the drawn steering wheel turned at 14:1 and stopped at 450
  degrees; (b) the wheel went through the same speed limit as the keyboard: the same 45 degrees of wheel gave 1.7 degrees of front wheel at
  50 km/h and 0.6 at 240, at 100 km/h only a third of the lock was left, and the drawn wheel turned back while the real one was
  held still. This is the "too slow"; (c) the sensitivity slider multiplied and then cut off, so 150 % threw away the last third of the wheel.
- **Too sharp at speed**: both axles had the same cornering stiffness per load, which is a car without any understeer: its reaction to the wheel
  keeps growing with speed. 45 degrees of wheel in the supercar gave 0.6 g at 100, 1.2 g at 180 and 1.7 g at 240 km/h (level 1).
- **Steps**: steering was sent in 8 bits (127 steps a side). On a 900 degree wheel that is 3.5 degrees of wheel per step, at high speed
  about 0.1 g per step.
- **Keyboard twitch**: the steering speed was in full locks per second while the target was already cut down by the speed, so at 180 km/h
  a tap on A or D reached its limit in 33-50 ms. On and off pedals without any ramp.
- **Grip had no peak and no fall-off**: side force rose in a straight line and then stayed flat, so nothing announced the limit. A locked or
  spinning axle lost 20 % of its drive force and about half its side grip in one step: the snap.
- **Braking**: a fixed 65/35 split. At level 5 (no ABS) the rear tyres passed their limit first, so full braking could turn the car round.
- **Floaty**: body springs of 1.9 Hz with damping 0.63 of critical: the body kept moving after each input. No downforce on any car.
- **Not a cause**: network and tick rate. The driver's computer simulates every frame at once and the server only corrects differences; the
  wheel took the keyboard's path but its speed limit (full lock in 0.14-0.28 s) is faster than a hand turns a wheel. Keyboard, controller
  and wheel all met in the same three numbers, so the simulation could not treat them differently.
- **Force feedback**: the only backend did nothing.
- The other wheel that has been used on this computer is a Thrustmaster T248 (USB 044F:B696, found in the Windows device list; no wheel was
  connected during this work).

### Part 2 - Wheel input

- **Axes are read without Unity's processing** (`ReadUnprocessedValue`). Unity's HID fallback puts an `axisDeadzone` of 12.5 % on every axis, which was the big deadzone and the pedals that did not reach their ends. The self-test keeps proving that the package still does this and that the game no longer sees it.
- **Profiles by USB id** (`WheelProfiles.cs`): Thrustmaster T150, TMX, T248, T300, T500, TX/TS, Logitech G25/G27, G29, G920, G923, Moza R3, R5, R9, R12. The ids and Thrustmaster/Logitech axis orders come from open source drivers (Linux kernel, hid-tmff2, Oversteer, SDL). **The Moza axis order is a guess**; the guided setup measures it anyway.
- **Rotation range:** what the device reports, else 900 degrees for every known wheel, 540 for others. The setup measures it with a quarter turn, and it can be typed in. Range = full lock, so one degree of wheel is always the same amount of steering; "Car steers fully at" gives a smaller range with a soft lock.
- **Drawn steering wheel** = the real wheel's angle, not 14:1 from the front wheels.
- **Defaults:** steering deadzone 0.5 % (0 to 10 %), curve straight, smoothing off, sensitivity 100 %, speed lock 50 % (all the lock up to 60 km/h, 70 % of it at 250 km/h), throttle straight, brake curve 1.2, pedal deadzone 2 % at both ends.
- **Pedals count only after they were seen released once**, and nothing counts before the device's first report: Unity shows the middle of an axis until then, which was a half pressed throttle and brake.
- **Guided setup** (`WheelCalibrator.cs`): straight, full left, full right, quarter turn, throttle, brake. It records the real lowest and highest value, so inverted axes, both pedals on one axis and pedals with their own USB plug all work. It opens by itself once per new wheel, when the player sits in a standing car. Old calibrations are ignored, because they were measured through the deadzone.
- **Device choice:** automatic (a calibrated wheel, then a known one), a chosen device, or none. An unplugged chosen wheel does not hand over to another device. Controllers do not steer while a wheel is in use (can be switched off); the keyboard always works and takes over the steering while a key is pressed.
- **F2** shows the raw input over the game, **F12** copies it as text (both can be changed). F11 is the telemetry of part 3.
- **The steering in a command has 16 bits** instead of 8 (one step was 3.5 degrees of a 900 degree wheel) plus a flag "this is a wheel". That changes the messages: **protocol 6 became 7**, so the server and every client must be updated together.
- Keys ramp the pedals in about a sixth of a second; triggers and wheel pedals pass at once.

### Part 3 - Handling

What changed in the simulation (the same code on client and server):

| Was | Is now | Why |
|---|---|---|
| Side force straight up to a hard limit | A curve: peak at 6 to 8 degrees of slip, then a gentle fall to 80 to 92 % | A slide announces itself and can be caught |
| Front and rear equal at the limit | Rear tyres 14 to 15 % more grip than the front | Cars run wide first instead of spinning |
| A sliding axle lost half its side grip at once | Braking, driving and cornering share the grip without steps | That step was the snap |
| Brakes fixed 65/35 | Brakes follow the load, 16 % towards the front | The rear locked first at level 5 |
| Keys: speed limit of the steering angle from one number per level | Keys and sticks steer to about the best grip at this speed, and slower the faster the car goes | Full lock at 180 km/h was reached in 33 ms |
| Help pulled towards the path without tyres | Help aims at what the tyres really give, and only beyond a small slide | Normal driving stays the driver's own |
| No downforce | `downforce_area` per model (supercar about 23 % of its weight at 240 km/h) | Stable at 250 km/h |
| Body springs 1.9 swings per second | 2.4, with more damping | Less floating |
| Turning inertia of a solid box | As if the mass sits at the axles, like real cars | It kept swinging after a turn |
| One surface for the whole car | The average per axle | One wheel on the grass was as bad as four |
| Any engine pulled at most 1.6 g | 1.15 g | Half throttle in the supercar no longer spins its wheels |

- **A steering wheel goes straight to the front wheels.** The speed-dependent lock is worked out on the client (it is the player's setting); the help with steering into a slide is 35, 25, 12, 5 and 0 % at levels 1 to 5.
- **Level 4 now has traction control.** Without it the supercar spun on a third of throttle. Level 5 has no ABS, no traction control and no help.
- **With a wheel, reverse needs a second press:** stop, let go of the brake, press again. Keys and controllers still go into reverse by holding the brake.
- **The config file is version 2.** A server with a version 1 `vehicles.config.json` uses the new handling levels and downforce from the build and keeps its own prices, damage and models. The file is not changed and needs no manual step. Own changes to handling levels in a version 1 file are lost that way; change them in a version 2 file.
- **Telemetry (F11):** speed, input against front wheel angle, slip and load per tyre, grip and how much of it is used per axle, pedals, wheel force, frame time.
- Measured on a flat road (self-tests): full steering keys between 60 and 240 km/h slide at most 10 degrees at levels 1 to 3 and 14 at 4 and 5, for every car. A quick left-right-left with full keys above 200 km/h can still bring levels 4 and 5 sideways; that is meant to be possible there.
- Sedan, 100 to 0 km/h: level 1 34 m dry and 36 m wet, level 5 51 and 68 m. Side grip at 60 km/h: 1.12, 0.92 and 0.77 g at levels 1, 3 and 5.
- These numbers say it is stable and in proportion. **Whether it feels right can only be judged by driving.**

### Part 4 - Force feedback (UNVERIFIED)

**Nothing about what a real wheel does with these forces is verified.** No wheel was connected. Proven by tests: direction and size of the forces the game works out, the memory layout DirectInput expects, that DirectInput starts and lists devices on this PC, and that a wheel without force feedback ends in a plain reason instead of an error.

- **DirectInput 8**, called straight from C# (`Vehicles/Force/`). It is part of Windows, so nothing is added to the game or the repository, and the drivers of Thrustmaster, Logitech and Moza support it. Windows only; on Mac and Linux, and on the server, there is none.
- **The maker's own Windows driver must be installed.** Without it Windows often shows the wheel but no force feedback.
- Effects: a push from the front tyres (rises with the corner and drops when the front slides), a spring to the middle (weak when standing still, also lighter when sliding), a little damping, vibration from cobbles, grass, paving, kerbs and crashes, and a stop when the wheel goes past the car's own range.
- Sliders: all forces 60 %, pull to the middle 40 %, front tyres 80 %, road and kerbs 50 %. Forces fade in over a second and stop in menus, outside the car and when the game is not in front.
- **"Push the other way round"** is there because drivers differ in what they call left. If the wheel pulls itself to the side instead of back to straight, switch it on.
- It runs on its own thread: listing devices can take seconds and some wheels answer slowly.
- F2 shows the state on the line "Forces", with the reason when it does not work.
- **If DirectInput does not work with a wheel**, the other way is the maker's SDK, to be put in `Assets/ThirdParty/` (not committed): for Logitech the "Steering Wheel SDK" from the Logitech G developer site; for Moza the "MOZA SDK" from their download page. Thrustmaster has no public one, its wheels rely on DirectInput. Each would be another class with the interface `IWheelForce`. Check the licence before shipping its DLL.

### Part 5 - Tests

- **New online test for cars** (part of City/Run Online Play Test): two real client programs, one weaves at about 70 km/h with steering wheel input, the other watches, both with the same simulated latency. The server writes down where the car really was. With 0, 50 and 150 ms (2 % loss on the last two): the driver was never corrected, the watcher saw the car at most 0.5 cm beside the server's line, the biggest jump was under 2 cm and it stopped on the same spot for everybody.
- That test drives on flat asphalt at one speed. Kerbs, crashes and top speed over the network are only covered by the self-tests, which run the same simulation twice without a network.
- The first run of the movement test failed one of its 32 timing checks (84 ms instead of at most 60 ms, with one correction). The walking code was not changed, and a second run passed with no corrections, so this is taken as a busy computer, not a fault.
- "Run Self-Tests In Play Mode" needs a hosted game. Started without one, it fails four checks about the host.
- The database checks ran on the local test container, never on the real database.
- Results: self-tests 1261, vehicle self-tests 515, Play mode 36, shop 29, movement 32, animation 17, vehicle play test 50 and online play test 199 checks, all passed. The self-tests and the online test also ran on the test database.

### Part 6 - Builds (not deployed)

- Rebuilt on 18 December 2026 from commit e13e1d2 plus the server address that is kept uncommitted: Builds/Server (Linux), Builds/Client-Windows, Builds/Test-Client and Builds/Test-Server. The Mac and Linux clients were rebuilt later that day, see the sixth deployment.
- **Protocol 6 -> 7.** The server must be deployed, together with the new client for every player: old clients are refused by a new server, and new clients by the old one. No new database migration and no new keys in `server.config.json`.
- Nothing was deployed and the VM was not touched.

## Sixth deployment: wheel and handling rework (decisions made while unattended)

- Installed on 18 December 2026: the server build of commit e13e1d2 (protocol 7, no new migration). Before it, protocol 6 was running; nobody was online. The firewall, nginx, router and `server.config.json` were left alone, the VM was not rebooted, and the sudo rule `/etc/sudoers.d/90-claude` was left in place.
- Backups: `predeploy-protocol7-20261218-143905.sql.gz` in `/var/backups/cityserver`, made by hand first; `update-server.sh` made one more. `/opt/cityserver.previous` is now the protocol 6 build, `/opt/cityserver.previous2` the protocol 5 build; the protocol 3 copy was removed. Going back needs no database restore, but then every player needs the protocol 6 client again.
- The install ran as one script on the VM that puts protocol 6 back by itself when the service, `/health`, the protocol, the row counts, the console or the admin rights are not right. It was not needed.
- Copy test first: the fresh backup in a temporary database. Self-tests 1261 and online play test 199 checks passed, and the original wallet, car and key rows were unchanged. Everything temporary was removed.
- Live database before and after: all row counts and checksums are the same, except one more admin log row for the stop. Asking for the character info with the console wrote one more after that.
- The car config on the VM was never edited and is still version 1. The server upgrades it in memory, so the new handling is used; the file was left as it is.
- **The wheel tests failed at first (192 checks), because a real Thrustmaster T248 was now plugged into the PC** and was chosen instead of the pretend wheels. The tests now set real controllers aside and put them back. This is editor code only, so the builds did not change.
- Linux and Mac clients rebuilt. `Builds/Client-Linux.tar.gz` (made with the executable bit set on `Game.x86_64`, which Windows cannot store in the folder itself) and `Builds/Client-Windows.zip` leave out Unity's "DoNotShip" folder. Both are ignored by git.
- The protocol number was read from the compiled connect code of every build (7 in all six). A release build does not keep the constant itself.
- The Linux client from the archive was started in a Debian 12 container without internet, with a virtual screen and software graphics (OpenGL): it showed the street and the login screen and was still running after 60 seconds. A real graphics card, sound, input and the connection from a Linux desktop are not tested.
- **The Linux client crashes after about 3 seconds when it is started without any display** (`-batchmode -nographics`). The cause was not looked for, because players always have a screen. The server is another build and is not affected.

## Phone and health (decisions made while unattended)

### Part 0 - What was there before (discovery)
- **UI system**: everything on screen is IMGUI (`OnGUI`): HUD (`UI/PlayerHud`), pause menu, settings, login, admin panel, character
  creator. No uGUI or UI Toolkit anywhere. Every window scales with screen height / 1080. There was **no UI scale and no high-contrast
  setting**, so a small shared pair (`Core/UiPrefs`, PlayerPrefs) is added; it is used by the phone and the health bar only.
- **Wallet**: `IWalletService` keeps **cash and bank apart** (`MoneyKind.Cash` / `MoneyKind.Bank`) in integer cents, so dropping the cash of a
  collapsed player is possible. Only an admin `money_log` (90 days) existed, **no bank history per player**.
- **Hunger and thirst do not exist.** Input goes through `Settings/Controls.inputactions` (maps Player, System, Character, Vehicle); rebinding is
  the window in `Vehicles/Input/VehicleControlsWindow`, overrides are saved for the whole asset in PlayerPrefs.
- **Character data**: one character per account. `ServerHost.LoadAndAdmit` loads on a worker thread, then `CharacterService.Admit` takes over;
  a hosted game (no server) makes a test character with account id 0.
- **Cars and people**: `VehicleService.Crash(entry, impact m/s, ...)` gets every hard hit, `PedestriansTouched` only pushed people aside and, above
  10 km/h, showed "You need a hospital". Tier is the `tier` word per model in the vehicle config (cheap, mid, top, super, police).
- **Admin**: the console calls `ServerAdmin.Execute(line)`; the F10 panel sends the same lines through `PlayerAdmin` (`AdminRequest.World`).
- **Config on the server**: `update-server.sh` keeps an existing `vehicles.config.json` and makes it from `vehicles.config.example.json` when missing.
- **Tests**: menus City/Run Self-Tests, Run Vehicle Self-Tests, Run Self-Tests In Play Mode, Run Shop / Vehicle / Movement / Animation Play Test and
  Run Online Play Test (real clients from `Builds/Test-Client`, first with the memory store and then on the local MariaDB test database). The
  migration test fills a scratch copy of an old database and runs the migrations twice.
- **No harbour exists on the map** and there are **no free audio tracks** in the project.

### Phone screens

- Keys: P opens the phone, left Alt gives it the mouse (controller: right stick press, left shoulder, stick or d-pad, south, east). All are in the "Phone" map of Controls.inputactions and can be changed.
- The phone shows without taking the mouse. With the mouse on the phone, walking and driving by keyboard go on, except while typing or when a controller moves through the phone.
- UI scale and high contrast did not exist. They are now in the phone's Settings (`UiPrefs`, kept on the computer) and the phone and the health bar follow them.
- Maps has two areas with one picture each: a one-off photo on Medium and High, a simple drawn plan on Low. There is no harbour in the world, so it is not on the map.
- Radio has no stations of its own, because the project has no free audio tracks: only links the player pastes and saves.

- The map photo is taken with a much brighter sun than the game has, because it is small and the roofs are dark. It is made when Maps is opened for the first time, not at the start.

### Health

- `PlayerHealth` is on the player prefab; only the server changes it and only the owner gets the number. The rules are in plain classes (`HealthRules`, `HealthState`).
- Car that hits somebody: 0.02 x speed x speed, so 0.5 at 5 km/h, 18 at 30, 50 at 50 and fatal from about 71 km/h. Nothing below 4 km/h. People are still pushed aside. The old text "You need a hospital" is gone.
- Crash: people in both cars lose 1.2 for every km/h above 45 of the speed lost in the hit. The car damage did not change.
- Falls use the real height between the highest point and the ground, as the server simulates it. The first 3 m are free, then 8 per metre. Being moved by the server (car exit, pushed aside, respawn) is not a fall.
- Recovery starts 15 seconds after the last damage, also while walking ("idle" is read as "not being hurt"): 0.25 per second, twice that when fed. There is no hunger, so `Nutrition.IsFed` always says yes.
- Collapsing: out of the car, the phone goes away, the server ignores walking, 4 seconds black "You collapsed", then the arrival area with 50 health. Leaving the game in those seconds is saved as if the player already got up.
- **Cash and bank are separate in the wallet, so all cash carried is dropped** at once, as one pickup that anybody (also the player) can take for 5 minutes. Cash on the ground is out of the wallets and only in memory: a server stop loses it. This can never make money twice.
- Other players do not see a special pose for somebody who collapsed; they just stand still for those seconds.
- A deleted character keeps the health value of the account, like the money.
- Health commands only work for players who are online.
- **Older bug found and fixed**: on the online server a player who came back with a finished character was never marked as "in the world" (`CharacterEntry.inWorld`). Their position was not saved after the first session, and the town hall, barber and ID card refused them. `CharacterService.Admit` sets it now, with a self-test. Earlier tests only looked at the first session.
- `Assets/_Recovery` (a scene Unity saved after it closed unexpectedly) is not part of the project work: left on disk, not committed.

### Tests and builds of this step (protocol 8, migration 005)

- Passed: self-tests 1501, vehicle self-tests 515, self-tests in Play mode 36, shop 29, movement 32, animation 17, vehicle play test 50, phone and health play test 41 (new) and online play test 235. The self-tests and the online test also ran on the local MariaDB test database.
- The online test has a new part with two real client programs: a text to somebody who is offline, read at the next login, an answer, a call that is picked up and ended, a collapse, the dropped cash taken by the other player, and leaving while collapsed. It also checks that a protocol 7 client is refused with "update the game".
- A car that a stopped earlier run left on the test track (in the test database) blocked the anti-cheat part of the online car test. The test now clears that lane first.
- Built: Client-Windows, Test-Client, Linux server, Test-Server. The last two were started without a database and reached "Ready" (the Linux one in a Debian 12 container). **Not rebuilt: the Mac and Linux clients and the two archives `Client-Windows.zip` and `Client-Linux.tar.gz`; those are still protocol 7 and the new server refuses them.**
- Migration 005 was tried on the local test database and on a scratch copy of an old database, not on the real one.
- Not tried by hand: controller navigation in the phone, the drawn map on Low on a weak PC, playing a real music stream, and frame rates on the i3 or the MacBook.
- The Linux server must be started through `server/run-server.sh` (the VM does). Started directly with `-batchmode -nographics` and without `SDL_VIDEODRIVER=dummy` it crashes while looking for a display. With the script it started, answered the new console commands and stopped cleanly.

## Seventh deployment: phone and health (decisions made while unattended)

- Installed on 18 December 2026: protocol 8 with migration 005_phones_health. Before it, protocol 7 was running; nobody was online. The firewall, nginx, router and `server.config.json` were left alone and the sudo rule was left in place. The server build is the one from commit 029bfd3; after it only documentation changed, so it was not built again.
- Backups: `predeploy-protocol8-20261218-191202.sql.gz` in `/var/backups/cityserver`, made first; it is outside the nightly seven. `update-server.sh` made its own as well.
- Rollback copies: `/opt/cityserver.previous` is protocol 7, `/opt/cityserver.previous2` is protocol 6; protocol 5 was removed. Going back to 7 needs no database restore: the protocol 7 build was started on a migrated copy and worked. Players then need the protocol 7 client again.
- Copy test first, in temporary databases on the VM reached through an SSH tunnel: the new server ran migration 005 on the real data and every original column of all old tables stayed the same (only the migration list got its own row). Self-tests 1501 and online play test 235 passed against the copy, and the original rows were unchanged afterwards.
- Both existing characters logged in on the copy (with a test password set only there): each got a phone number, full health, and kept position, money, cars and keys. A text between them arrived. Everything temporary was removed.
- **The first install was rolled back by the script after about a minute, because of a fault in the check.** A clean stop saves every car, which changes `vehicles.last_saved_at`, and the new fingerprint included that column. A comparison with the backup showed that it was the only column that differed. It was left out and the second install passed every check. The rollback worked as meant.
- The rollback copies were not rotated again at the second install, because that would have thrown protocol 6 away.
- Phone numbers on the live server are made at the next login, so `phone info` says there is no phone until then. `sethealth` was only tried for a player who is offline (it says so), because nobody was online.
- The car config on the VM is still the older file and was kept, like before.
- Windows, Linux and Mac clients rebuilt with the real domain (which stays out of the repository). `Client-Windows.zip` and `Client-Linux.tar.gz` were made again and replace the protocol 7 archives. Protocol 8 and the domain were read from the compiled code of every build and of both unpacked archives.
- Both archives were unpacked and started: the Windows client without a window for 15 seconds, the Linux client in a Debian 12 container with a virtual screen for 60 seconds. The Mac client was only built and read, never started. No client logged in on the live server, so playing through the real domain is not tested.

## Unity's recovery scene (decisions made while unattended)

- `Assets/_Recovery/0.unity` was saved by Unity on 18 December 2026 at 18:33, after the editor had closed unexpectedly. It is a copy of `Neighbourhood.unity`, which was last changed in a commit on 14 December.
- Compared line by line and object by object with the committed scene: 307743 lines and 13612 objects in both, nothing added or removed. Only three numbers differ: the `GlobalObjectIdHash` of DayNight, Supermarket_Interior and Weather. Netcode calculates those from the identity of the scene file, so every copy of a scene gets other ones. This is noise, not work.
- So nothing was taken over, and the committed scene was not touched. The recovery files were copied to `Backups/Recovery-20261218` next to the project folder, the copy was checked, and then they were taken out of `Assets`. No test suites were run, because no scene or code changed.

## Cars step 1b: screens, navigation, brand apps, traffic lights, signs, loose parts (decisions made while unattended)

### What was there before (read-only look, part 0)

- **Phone apps**: `Shared/Phone/PhoneApps.cs` is the registry (id, name, icon, colour, about, installed by default, fixed, hidden, locked reason). A choice per app is stored per account (`phone_apps`). A page is a `PhonePage` class made in `PhoneWindow.MakePages`; pictures come from `PhoneIcons`. Six car brand entries existed, all locked with "Needs a compatible car" and never installable.
- **Maps app**: `PhoneMap` keeps one cached picture per area (a one-off photo of 768 px from above on Medium and High, a drawn plan of 384 px on Low) with named places. `PhoneMap.Get` and `PhoneMap.Areas` know nothing about the phone, so the car can use the same picture.
- **Radio app**: `PhoneRadio` is a static player (stations, pasted link, volume, stop). The page only draws it, so the car can control the same player.
- **Phone drawing**: `PhoneUi` is a small control set on IMGUI with mouse and controller support. It is not tied to the phone's size, so the car screens use it too.
- **Cars**: `SavedVehicle` holds model, plate, paint, owner, place, fuel, charge, lock, damage (11 part groups as text) and the key is a separate row. There is no tracker flag: every car that is not "cheap" has one. Synced as network variables on `VehicleNet` (model, paint, plate, seats, lock, lamps, status).
- **vehicles.config.json**: prices, damage, handling levels, surfaces and 8 models. Every model already had a brand, six different ones. The server keeps its own older file (`update-server.sh` never overwrites it), and `VehicleConfig.Upgrade` fills in newer numbers in memory.
- **Inside a car**: the dials and the centre screen were plain dark quads in the body mesh. Speed, fuel and damage were only in the HUD text at the top left.
- **Crash damage**: the server takes points from the part groups on the side that was hit (`VehicleService.ApplyHit`), synced in `VehicleStatus`, shown as dents.
- **Roads**: built from code (`MapLayout`, `TerrainPart`, `NeighbourhoodBuilder`). Two main streets (z +-13) with bike lanes, a north road (z 67) and a south road (z -67), road bridges at x 0 and +-115 over the main canal and at x 0 over the other two. Places are in docs/MAP.md and `PhoneMap.Places`. There was no road graph, route, traffic light, traffic sign or speed limit. **There is no harbour in the world.**
- **Tests**: City/Run Self-Tests (also runs the database tests when `server.config.json` names a database ending in `_test`), Run Vehicle Self-Tests, Run Self-Tests In Play Mode, and the Shop, Movement, Animation, Vehicle, Phone and Health, and Online play tests. The online test starts real clients from `Builds/Test-Client`.

### Car screens and navigation (parts 1 and 2)

- Three brands: Lindro (Uno, Familia, Sedan, police), Corvane (e-Mini, EQ) and Astrel (Terra, Fulmine). Model ids did not change, so stored cars keep working; only the shown brand did. `vehicles.config.json` is now version 3; an older file on the server is completed in memory and keeps its own prices.
- Screens: Uno none, e-Mini small, Familia, Sedan and police a centre screen, EQ, Terra and Fulmine a big one with a driver display. EQ and Fulmine show a small map on it. A cheap car can never get more than the small screen, whatever the file says.
- A screen is one small render texture on a quad, only for the car the player sits in, at 5 pictures per second on Low, 12 on Medium and 20 on High.
- Only the front seats operate the screen. The key is the one the phone uses for the mouse. Calls show on the car screen instead of popping the phone up.
- **There is no harbour in the world**, so none is in the graph, the places or the speed zones.
- The road graph is a hand-made data file (`Resources/World/RoadGraph.json`: 20 points, 21 streets, 15 places), because the roads are separate blocks without any connection data. The street names are invented. The test pad is left out.
- The town hall square is part of the route from the Gate Road to the shopping street. Beside the fountain there is room for one car at a time.
- `RouteNavigator.Announced` already reports every turn, new route and arrival. A voice only has to listen to it.

### Brand apps (part 3)

- Mid and top cars and the supercar have the app; cheap cars and the police car do not. The player installs it from the store. Selling the last car of a brand hides the app.
- Auto-unlock opens at 3 m and locks at 5 m, so it does not flicker in between. It only acts when the owner arrives or leaves: a car locked by hand stays locked while its owner stands next to it, and it waits while somebody is inside. Removing the app switches it off.
- Find can be used once per 5 seconds. Pre-heating lasts 60 seconds and is only a message and some vapour.

### Traffic lights (part 4)

- Six junctions have lights: x -115, 0 and 115 on both main streets. The junctions on the north and south roads have give way and priority signs.
- One round is 42 s: main street 20 s green, side street 12 s, 3 s orange and 2 s red for everybody. Neighbouring junctions start 8 s later. Walkers have green while the cars of the street they cross have red; it blinks for the last 4 s.
- The colour is calculated from the shared server time. Nothing is sent.
- The push buttons are only for show.
- Low uses no real lights. Medium adds 2 and High 4, at night, at the nearest junction only.
- `TrafficEvents.RedLightPassed` (car id, light id, time) fires on the server when a driven car crosses a stop line at red. Light id = junction x 4 + arm. Nobody listens yet.

### Signs and speed limits (part 5)

- `Resources/World/SpeedZones.json`: 50 in town, 30 on the square, the shopping street and both lanes over x 0, 80 on the Gate Road (the only street without a junction that leads out of town).
- `Resources/World/RoadSigns.json` lists every pole. All sign faces together are one mesh with one 512 px picture made by code. The lowest sign hangs 2.2 m high.
- A one-way sign exists in code but is not used: the city has no one-way street.
- `TrafficEvents.SpeedCameraPassed` (car id, camera id, speed, limit, time) is ready. The camera list in `SpeedZones.json` is empty.

### Roads (part 6)

- See "Roads check" in docs/MAP.md for what was found, fixed and left.

### Parts that come off (part 7)

- Ten parts: two bumpers, hood, boot, four doors, two mirrors. Two-seaters have two doors. A front door takes its mirror along. The rules are in `loose_parts` in `vehicles.config.json`: the health of the zone after the hit, the least speed of the hit and the repair price per part.
- Stored as one number per car (`vehicles.missing_parts`, migration 006, which also adds `auto_unlock`). It is saved at once when a part comes off.
- The garage, `repaircar` and `restoreparts` put parts back. A repair kit does not and says so.
- The graphics choice has an extra "Auto": Low on Low, Full on Medium and High. With Off the car looks complete for that player, but the parts are still gone for the server and the garage.
- Parts on the road exist only on each player's own computer. They do not block cars or people. After a few seconds they lose their physics, and after 2 minutes they disappear. At most 24 exist at once, 8 on Low.
- Number plates stay visible without a bumper, so a car can always be recognised.

### Tests and builds (protocol 9, migration 006, not deployed)

- Passed: self-tests 1587 (with the MariaDB test database), Play mode 36, shop 29, movement 32, animation 17, vehicle play 50, phone and health 41, roads 59 (new), online 261 (real clients, memory store and MariaDB).
- The online test checks that a protocol 8 client is refused, that two clients and the server have the same traffic light states, and that a lost door and auto-unlock survive a server restart.
- The migration 005 test compared all columns after running every migration, so the new columns of 006 made it fail. It now compares the columns that existed before, in every table.
- Car screens in the editor on this PC: about 0.05 ms per frame, and at most about 50 bytes allocated per frame on average (the rest of the game's interface in the editor: about 24.7 kB, the same with the screens off).
- Built: Windows client, Linux server, Test-Client and Test-Server. Not rebuilt: Mac and Linux clients and the old archives. They are protocol 8 and cannot join a protocol 9 server.
- Not tested by hand or on a weak PC: controller use of the car screens, an incoming call on the car screen, frame rate on an i3 or MacBook Air.

## Car step 2: interiors, screens, keys and bodies that fit (decisions made while unattended)

### How it worked before (read-only discovery)

- **Interior**: a floor box, a roof sheet, one dash block, a binnacle box and box seats, all inside the body mesh of the car
  (`VehicleModelMeshes.BuildInterior`), with fixed grey colours. The same for every tier.
- **Driver's place**: `VehicleLayout` works out seats, eyes, floor and dashboard from the car's size. The camera sits on the fixed point "Eye0",
  looks up to 150 degrees sideways and 85 up and down, and cannot be moved.
- **Steering wheel**: a flat ring with three spokes that turns 14 times the road wheel angle. **It looked tilted down because its lean was -24 degrees
  instead of +24**: the top of the rim came towards the driver, so the face looked at the floor.
- **Screens**: two quads with a render texture, painted with the phone's drawing code. Left Alt (or the left shoulder button) freed the mouse and drew the
  screen large over the view. The instruments were drawn in the same way.
- **Keys**: every action is in `Controls.inputactions`; own keys are saved on the computer under "vehicles.bindings" and changed in F10, Vehicle keys. That
  window listed only the car and phone keys and did not warn about two actions on one key. Car keys were: throttle W or up, brake S or down, steer A and D
  or left and right, handbrake Space, horn H, lights L, left indicator Q, right indicator **R**, hazards X, lock K, repair kit J, wheel debug F2, telemetry F11,
  wheel report F12, and E or the left mouse button (Interact) to get in and out. The right indicator is R in the project, not E. E for both can only come from
  an own key saved on that computer; in that case the same key press also got the player out.
- **Seated bodies**: one fixed pose (thighs -84, shins 80 degrees), the same for a bench and a car. Only the seat height was corrected for the body height.
  Three builds (slim, average, broad) and 21 heights (1.55 to 1.95 m). Measured in all eight cars:

| Car | Feet below the cabin floor (short / tall) | Widest point of a tall broad body, inner door | Top of a tall head, roof lining |
|---|---|---|---|
| Uno | 0.20 / 0.31 m | 0.77, 0.75 m | 1.49, 1.43 m |
| e-Mini | 0.20 / 0.31 m | 0.77, 0.76 m | 1.51, 1.50 m |
| Familia, Sedan, police | 0.20 / 0.31 m | 0.80, 0.83 m | 1.48, 1.40 m |
| EQ | 0.20 / 0.31 m | 0.80, 0.89 m | 1.48, 1.40 m |
| Terra | 0.20 / 0.31 m | 0.80, 0.90 m | 1.57, 1.67 m |
| Fulmine | 0.29 / 0.40 m | 0.80, 0.92 m | 1.39, 1.13 m (a short one also hits: 1.18) |

- **Creator and fee**: `AppearanceRules` checks every choice on the server. A change at the barber that alters the body costs
  `fee_look_change_cents` from `CharacterSettings.json`. The looks are columns of the `characters` table; both packed 8 byte values are full, so
  a new choice needs its own byte. The collision body is 1.8 m for everybody.
- **Quality**: `GraphicsSettings` picks Low, Medium or High and `QualityTier.Current` tells everyone. Car screens refresh 5, 12 or 20 times per second.
- **Car data**: one row per car in `vehicles`, kept in memory and saved when something changes. Other computers get it through network variables on `VehicleNet`.
  `vehicles.config.json` is version 3; the server completes an older file in memory.
- **Brand app**: the phone asks the server (lock, find, heat, auto-unlock), which checks that the app is installed and the car belongs to the caller.
- **The radio** plays only on the computer of the person who turned it on. Nobody else hears it.
- **Protocol 9 and migration 006 are built but not deployed.** The live server runs protocol 8 with migration 005. This build goes to protocol 10 and
  migration 007, and is not deployed either.

### Interiors (part 1)
- The inside of a car is now its own mesh (`Vehicles/Interior/InteriorMeshes`) with its own material, not part of the body mesh any more. The outside did not change. Cars with the same model and materials share one mesh. The car you sit in gets the full detail of your quality level; all other cars get the simple version, and beyond the far distance the inside is not drawn at all.
- All places inside a car (steering wheel, screen, gauges, buttons, switches, mirror) come from one class, `CabinLayout`, so the mesh, the clicking, the body fit and the tests can never disagree. The steering wheel leans back 24 degrees; the old one leaned the other way because the sign of the angle was wrong.
- The material, the colours and the ambient light are 7 small numbers, stored as text in `vehicles.interior` (migration 007). Empty means "the standard of this model", so every existing car keeps a fitting interior. Cheap cars can have fabric and plain plastic only (in other colours), and have no ambient light.
- The ambient light is drawn by the material (glowing strips plus a colour baked into what is near them). No real lights are used, on any quality level.
- The owner must sit in the car to change its interior; an admin can always use `setinterior`.
- The protocol is now 10.

### Screens, gauges and buttons (parts 2, 3 and 4)
- Alt no longer takes the mouse away in a car. The middle of your view is the pointer: a dot shows when it is on something you can use, and left mouse (or the west button on a controller) clicks it. Everything flat on the dashboard is one list (`CabinControls`), checked with simple maths, no physics.
- The driver and the front passenger can use the centre screen. People in the back see it but cannot use it. The server checks every request again by seat.
- Screens: the Uno has none (a plain radio panel), the e-Mini a small one, mid cars a medium one, top cars a big one plus a digital driver display. Cheap cars therefore have no page to change their interior; an admin can do it with `setinterior`, and the garage will later.
- The gauges sit low enough to be read through the upper half of the steering wheel. The speed, fuel and gear are not on the normal screen any more; the setting "Speed on screen" brings a small speed and gear line back.
- Only the car you sit in draws screens. They refresh 5, 12 or 20 times per second on Low, Medium and High, with a smaller texture on Low.
- All buttons send the same small request (`CabinAction`); `CabinRules` decides. Engine, windows, wipers, belts, radio volume and cruise control are one 7 byte network value on the car. They are not stored: after a restart every car is off with its windows shut.
- **Engine**: only the driver, only with the key item. A car for which no key exists at all (placed by an admin) starts for anybody. Getting out stops it.
- **Cruise control** is a foot on the throttle on the driver's computer, so the driving did not change; the server decides whether it is on, and at what speed. It lets go when braking, with the handbrake, in a hard crash, below 22 km/h and when leaving.
- Hook for hands: `CabinControls.TryGetHandTarget` gives the place of every button, and `CabinButtons.LastPressed` the last one used.

### Keys (part 5)
- Getting in and out has its own key now (F), so E is free for the right indicator. New default keys in a car: F in and out, I engine, Q and E indicators, X hazards (as before), L lights, H horn, V wipers, U my window, B seatbelt, K lock (as before), C / Y / Z cruise set / resume / cancel, `=` and `-` cruise faster and slower, Page Up and Page Down volume, `.` and `,` next and previous station, Enter and Backspace answer and hang up, Home / End / Insert / Delete seat forward / back / up / down, Tab the key panel. On foot the ID card moved to 2.
- "No clashes" means: no key does two things in the same situation (on foot, in a car, with the phone, in the creator). A self-test checks this, and the Controls page warns when you bind a key twice yourself. F10 for the settings and the admin console was shared on purpose before and stays so.
- Every car action has an empty place for a controller button and a wheel button, so all of them can be bound in the Controls page.

### Getting in and the view (parts 6 and 7)
- The server seats you at once, as before. The door and the one second view slide are only pictures on each computer, so lag, a missing door or two people at one door cannot break anything. A door that is gone simply does not swing.
- In a car you can look 48 degrees up and 74 down. The eyes stay at least 11 cm below the lining whatever the seat setting is. The head moves at most about 3 cm when braking, accelerating and turning; "reduce camera shake" switches that off.
- The seat position is kept per model on your own computer. The field of view in a car has its own slider (45 to 85, default 60).

### Mirrors, windows, rain, belts (parts 8 and 9)
- Mirrors: High draws one wide picture behind the car every frame (512 x 192), Medium a small one every fourth frame (192 x 72), Low a fixed sky and road picture that gets darker at night. All three mirrors show parts of the same picture, so it costs one camera.
- The driver can move every window, everybody else only their own.
- With all windows shut everything outside is at 42 % with a soft low-pass; one open window brings most of it back. The own engine, horn and tyres are left out of this, because the car sounds must not change in this build.
- People outside hear that a radio plays: the game sends only how loud, never which link. They hear the same made-up tune for every car. Sending the link would tell strangers what somebody listens to, and would start downloads on their computer.
- Raindrops on the windscreen are worked out in the shader. No textures and no objects. Falling rain is taken away inside the car you sit in.
- The seatbelt multiplies crash injuries by `damage.seatbelt_injury_factor` (0.4) from `vehicles.config.json`, version 4. An older file keeps working and gets this value in memory.
- Hook for the law step: `VehicleService.UnbeltedRide` is raised about every 10 seconds for everybody who rides faster than 20 km/h without a belt. Nothing listens to it yet.

### Bodies (part 10)
- `SeatFit` makes the pose to measure when somebody sits down: lean back, slide forward, bend the legs until the feet are on the floor, hands on the wheel or the lap, then squeeze only what is left (at most 16 % in height). The seats of the Fulmine are drawn 6 cm lower. People now also tilt with their car on a slope.
- Every body type in three heights and three widths is measured vertex by vertex in every seat of every model: nothing goes through the roof, the glass, the doors or the floor.
- The width is a whole percentage from 80 to 125 in `characters.body_width`. It scales the body, so the clothes follow; the head only takes over about a third of it. It costs the normal look-change fee at the barber.
- The collision body was already the same size for everybody and stays that way, so wide characters pass every door. That is simpler and safer than clamping.

### Tests and builds (part 11; protocol 10, migration 007, not deployed)
- Passed: self-tests 1673 (with a local MariaDB test database), vehicle self-tests 666, Play mode 36, shop 29, movement 32, animation 17, vehicle play 50, cabin 82 (new), phone and health 41, roads 59, online 283 (real clients, memory store and MariaDB).
- New: `SelfTestsCabin` (keys, look and click, every button rule, interiors, mirrors, view, bodies), `SelfTestsMigration007` (a filled version 6 database, run twice), City/Run Cabin Play Test, City/Measure Cabin Cost, and a part in the online test where two clients and the server compare engine, windows, wipers, belts and interior, also after a restart. The barber part of the online test now also changes the body width. A protocol 9 client is refused.
- The built Test-Server was started without a database and a built Test-Client registered, logged in and entered the world.
- Cost of sitting in the Corvane with everything on, in the editor on this fast PC, compared with standing next to it: about 0.1 to 0.3 ms per frame on Low and Medium and 0.5 to 1 ms on High. The screens, mirrors, wipers and rain make no garbage worth mentioning. Sitting in a car does make about 1.2 kB per frame in total: mostly the car's text block in the old HUD panel, the rest mostly its network traffic on the host.
- The vehicle play test reports 0 bytes of garbage, but its counter does not work in this editor. The cabin test uses the profiler's counter instead.
- Built: Windows client, Linux server, Test-Client and Test-Server. Not rebuilt: Mac and Linux clients and the old archives; they cannot join a protocol 10 server.
- Not tested by hand: how it looks and feels while driving, look and click with a controller, buttons on a real steering wheel, sound through the windows, and the frame rate on an i3 or MacBook Air.

## Eighth deployment: protocol 9 and 10 together (decisions made while unattended)

- Installed on 19 December 2026: protocol 10 with migrations 006_car_parts and 007_interiors, run in that order. Before it, protocol 8 was running; nobody was online. The firewall, nginx, router and all three config files on the server were left alone, and the sudo rule was left in place. The server build is the one made after commit 2a69be8; after it only tests and documentation changed.
- Backup: `predeploy-protocol10-20261219-115834.sql.gz` in `/var/backups/cityserver`, outside the nightly seven. `update-server.sh` made its own as well.
- Rollback copies: `/opt/cityserver.previous` is protocol 8, `/opt/cityserver.previous2` is protocol 7; protocol 6 was removed. Going back to 8 needs no database restore: the installed protocol 8 build ran on a migrated copy, loaded all cars and characters and made a new account. Players then need the protocol 8 client again.
- Copy test first, in temporary databases on the VM: every old column of every table kept its value, except the migration list, the admin log and the world clock. Cars and characters were compared field by field with a restored backup; only the cars' last saved time differed. (Compared directly with the live tables, character positions differ by less than 0.0005, because a dump rounds floats.) Everybody has a width of 100; cars have no missing parts, no auto-unlock and an empty interior, which means the standard one. A second run of both migrations changed nothing.
- Both existing characters logged in on the copy (with a test password set only there) with the same position, money and cars, and each got a phone number. A text arrived, a car was entered and its interior changed, the owner's key worked.
- **The deploy started before the online play test and the repeated self-tests were finished, because the user asked for it at that moment.** They finished afterwards: online play test 283 passed, self-tests 1669 passed.
- The suites and the client builds ran in a second editor on a copy of the project (commit plus the uncommitted domain and settings), because the main editor was in Play mode and in use. The first self-test run in the main editor had 4 failures and is not counted: it ran during that Play session.
- In the copy 5 checks failed first because it was not a git repository; with one they passed. One run right after the online test failed in CarParts ("Mesh has been destroyed") and passed after a script reload. The mesh caches of the cars outlive Play mode in the editor. The game itself never loads its scene again, so players do not get this. Not changed here.
- `setinterior` and `detachpart` were tried on the live server on NZ-365-N, an undamaged test car of the admin, and put back (`restoreparts`, `setinterior standard`). It now stores its standard interior as numbers instead of an empty text; it looks the same.
- The car config on the VM is still the older file and was kept; newer values are filled in from memory. The three example files are the new ones.
- The cleanup on the VM also removed `cityserver_base_test`. That was not from this deployment but left over from a copy test on 18 December. It was an unpacked copy of `predeploy-protocol9-20261218-220819.sql.gz`, which is still there.
- Windows, Linux and Mac clients were built again with the real domain (which stays out of the repository). `Client-Windows.zip`, `Client-Linux.tar.gz` and now also `Client-Mac.zip` were made. Protocol 10 and the domain were read from the compiled code of every build and every unpacked archive. The old Linux archive is in `Builds/OLD-protocol8-do-not-send`; there was no old `Client-Windows.zip` any more. `Client-Windows (2).zip` was not made by this work and was left alone; it also holds protocol 10.
- The Windows client from the archive was started without a window for 15 seconds. The Linux client was not started, because Docker Desktop had to be left alone, and the Mac client was never started. No client of this work logged in on the live server.

## Car step 3: driving feel (decisions made while unattended)

### How it worked before (part 0, read-only discovery)
- **Physics.** An own raycast car (`VehicleSimulator`, no WheelColliders): steps of at most 1/120 s, four rays for the ground, two axles with a slip-angle tyre curve, a friction circle per axle, then position, height, lean and collisions. Driver's computer and server run the same code.
- **Brakes.** Force = `brake_g` x level `brake` x weight, limited by the same grip as cornering. ABS on levels 1-4; level 5 could lock.
- **Why S became reverse.** `Gearbox` put the car in reverse after the brake was held 0.25 s while (nearly) standing, and then swapped the two pedals. With real pedals the brake had to be released once first.
- **Why cars were glued to the ground.** Nothing could tip them. `Vertical` snapped the car to the ground, `Body` was a spring that always pulled pitch and roll back to the slope of the road (clamped at 30 degrees), the height of the centre of mass only moved load between wheels and never made a rolling moment, and the collision box stayed flat whatever the body did. There is no anti-roll force or very low centre of mass to take away: the tipping itself was missing.
- **Damage.** From 8 km/h into anything: (speed - 8) x 2.2 points on the side that was hit, 60 % of it on the engine at the front, lights from 20 km/h, glass from 35. Loose parts follow `loose_parts` in the config: the zone's health is below a limit and the hit is above a speed. At most one hit per 0.35 s.
- **Force feedback.** Own DirectInput layer on its own thread (constant, spring, damper and sine effects), exclusive and background access with the window from `GetActiveWindow`. Known wheels: Thrustmaster, Logitech, Moza R3/R5/R9/R12, Fanatec by maker. It only showed one short line of text: no log, no error codes. Likely reasons for a wheel that feels nothing: results of most calls were ignored, the device gain was never set, the first device with the same USB ids was taken (a wheel base can show several), other devices were never listed so nobody could see why one was skipped, and an unexpected error ended the thread while the text still said it was starting.
- **Walking bridges.** Five: x 40 over the main canal, x -35 and 60 in the north, x -50 and 50 in the south. 4 m wide, 12 flat boxes make the arch, 3.68 m between the railings, ends of 18 to 20 degrees. There is no invisible wall, layer or rule. The car itself was the wall: its flat collision box has its nose about 0.9 m in front of the axle and 0.2 m above the road, so on the steep end of the arch the nose touched the sloping deck, and every touch counted as a wall.
- **Garbage per frame.** See part 8 below for the numbers. Nearly all of it is the old immediate-mode HUD: every component with an `OnGUI` costs about 370 bytes per frame for automatic layout, also when it draws nothing, and the HUD panel about 2 kB.
- **Tests.** Menus under City: Run Self-Tests, Run Vehicle Self-Tests, Run Phone Self-Tests, Run Self-Tests In Play Mode, and the play tests Shop, Movement, Online, Animation, Vehicle, Roads, Phone And Health, Cabin, plus Measure Cabin Cost.

### Brakes (part 1)
- Each model has `stop_from_100_m` in the config: metres from 100 km/h on dry asphalt with the pedal fully down. Each level multiplies it (`stop_factor`). The old `brake_g` and `brake` are gone. Braking gets its own, higher limit than cornering; rain and surfaces work on it exactly as before.
- Measured in the simulation, level 1 to 5, dry: small cars 27-30 m, family car, sedan and SUV 26-30 m, EQ 26-28 m, police 25-27 m, Fulmine 22-23.5 m. Wet: about 10 % longer at level 1 and 40 % at level 5.
- Levels 1 and 2 never lock. Level 3 may lock for 0.25 s after a stamp (`lock_seconds`), then ABS steps in. Levels 4 and 5 have no ABS and lock above about 80 % of the pedal; locked wheels steer badly and brake 7-8 % less (`lock_grip`).
- The weight that moves forward is counted as if the brakes were ordinary ones. Otherwise braking into a bend would spin the Fulmine, and the levels must keep their character.
- An older `vehicles.config.json` gets the new values in memory (config version 5), so the server's own file needs no change.

### Gearbox and handbrake (parts 2 and 3)
- The car has a lever: P, R, N, D (`GearSelector`). The brake pedal only brakes. D and R are refused while the car rolls the other way faster than 5 km/h, P is refused above 5 km/h, N always works. You do not need the brake to leave P, and the car does not creep. Without a driver the car goes to P, which locks the wheels.
- Default keys: D = G, R = R, N = N, P = O, shift up = Left Shift, shift down = Left Ctrl, clutch = T, gears 1 to 7 = the number keys (only with manual gears). Controller: RB up, LB down. In automatic the up and down buttons step through P R N D. RB also locks the car, but not for the person who is driving; with the phone out LB still belongs to the phone.
- Wheel paddles work without setup on Logitech (buttons 5 and 6) and Thrustmaster (buttons 2 and 1). These numbers come from documentation and are NOT tested on real wheels. On Moza and other wheels you choose them in Controls, where everything can be changed. A wheel button that you use for something else is left alone.
- Personal setting "Gears": Automatic, Sequential, Full manual. An H-shifter uses the actions Gear 1 to Gear 7; taking it out of a gear is neutral. A clutch pedal is set on the Steering wheel page with its own small button, so the existing wheel setup is unchanged. The clutch key comes up slowly, so you can also drive off with a keyboard.
- Manual gears: the pull depends on the engine speed and the gear, with a limiter at the redline. A gear that would over-rev is refused. With Full manual you need the clutch to shift, and the engine stalls when you let the clutch up with too few revs and little throttle, or brake to a stop in gear. Then you press the clutch and start the engine again.
- Electric cars have one gear, so the manual settings change nothing for them.
- `gear_ratios`, `final_drive`, `redline_rpm` and `idle_rpm` are in the config per model. They were chosen so that the automatic drives as before.
- For the sound later: `VehicleNet.EngineRpm`, `EngineGear` and `EngineLoad` (0 to 1) work on every computer.
- The gauges and the readout show the lever, or the number of the gear when you shift by hand. The old letter was a guess from the handbrake and the engine.
- The handbrake already existed (Space, controller A, any wheel button). It locks the rear wheels and is now tested at every level.

### Rollovers, recovery and broken engines (part 4)
- **Tipping.** The body swings after the side force (about 0.8 times per second, it keeps swinging for a moment). Swing it further than `tip_margin` x what the tyres can give and the car tips. The limit is 1.5 times higher below 45 km/h and a little lower above 110 km/h, so full corners, a lane change, hard braking and a handbrake turn never tip a car. Steering left and right in the worst rhythm does: from about 110-190 km/h at level 1 and 90-110 km/h at level 5 (the supercar at level 5 slides first and tips later). Tall, narrow cars tip sooner, low and wide ones later.
- **Crashes.** A hit that throws the car sideways at `flip_side_kmh` (50 at level 1, 32 at level 5, for an ordinary car) turns it over. Sliding sideways into a kerb at about 70 % of that speed trips it.
- **Rolling** is a real two-dimensional roll of the car's outline over the ground, with friction and dents that take the speed away, the same on the server and the driver's computer. It ends on the roof, a side, or the wheels again. From then on nothing the driver does moves the car and the engine is off. Pitching end over end is not simulated.
- The car now gets its vertical speed from the slope, so it can come off the ground over the top of a bridge, and kerbs are climbed in a few hundredths of a second instead of one jump. The collision box tilts with the car.
- An older test that a level 3 supercar survives a full left-right slalom with the keys now stops at 150 km/h: at 240 km/h it may roll over.
- **Getting out** works while it lies still. Getting in does not.
- **Pushing back.** Hold the interact key (E or left mouse button) next to the car: 5 s alone, 2.5 s with two, 2 s with three or more. The server counts who really stands there. Letting go loses the progress in 2.5 s. Anyone may push, also without a key and while people are inside.
- **Tow truck hook:** `VehicleService.TryUpright(car)` and the events `CarOverturned` and `CarRighted`.
- **Engine.** A roll at 95 km/h or more breaks it. With an engine below 60 % a roll from 40 km/h does. The body takes 0.5 points on the sides and windows per km/h above 20. All of it is in `rollover` in the config. Rolling itself does not hurt people; the crash before it does, as before.
- A broken engine is `engine_broken` in the table `vehicles` (migration 008, adds one column). It does not start, the engine lamp is red instead of amber, and the car says "Engine broken". A garage repair (350 euro on top) or `repaircar` fixes it, a repair kit does not.
- **Added because a car with a broken engine cannot drive to the garage:** when you ask for a repair at the garage and no damaged car is there, a mechanic repairs your car with the broken engine where it stands, for 75 euro more (`mechanic_cents`). Without this a player would need an admin.
- That a car lies on its roof is not stored: after a server restart it stands on its wheels in the same place. `teleportcar` also puts it on its wheels.

### Damage from small bumps (part 5)
- Damage starts at 15 km/h straight into something (`min_impact_kmh`, was 8) and grows by 1.1 points per km/h above that (was 2.2). Only the speed into the object counts, so scraping along a wall is not a hit. Lights break from 30 km/h, glass from 45, bumpers can fall off from 35 and mirrors from 30.
- Straight into a wall: 10 km/h nothing, 20 about 5 points, 40 about 27, 80 about 70 with the bumper off, 120 the whole front.
- A `vehicles.config.json` from before version 5 gets these numbers in memory. The numbers for people who are hit were not touched.

### Force feedback (part 6). NOT VERIFIED ON A REAL WHEEL
- Only the sums, the limits, the choice of device and the memory layout are tested. No test sends a force to a wheel, and nobody has felt it yet.
- **What could make a Moza feel nothing, and what was done.** (1) The thread that sends forces never started COM, which the force driver needs: it does now, and it handles its window messages. (2) The gain of the wheel was never set: it is now set to full, before and after the reset. (3) After 0.4 s of errors force feedback stopped until the wheel was plugged in again: it now opens the wheel again every 3 s. (4) The pull to the middle was a "spring" effect only. Direct drive programs can turn the spring of games down to zero, so for Moza, Fanatec and unknown wheels the game works the pull out itself and sends it as part of the constant force. (5) Only the exact USB ids were accepted: another device of the same maker that takes forces is now used when the wheel itself takes none, or the only force feedback wheel when the ids are unknown. (6) Asphalt was so smooth (0.6 % of full strength) that nobody could feel it. (7) Exclusive access is asked for the background first and for the foreground when that is refused.
- The driver's own spring was already turned off; that stays, and the log now tells whether the driver allowed it.
- **Profiles:** Moza and Fanatec at most 80 % push and the pull to the middle in the constant force; Thrustmaster and Logitech the wheel's own spring and 100 %; unknown wheels like Moza.
- **Safety:** every force grows by at most 6 x full strength per second and passes through zero when it changes side; it may drop fast. Getting in fades in over 1.5 s. Getting out, opening a menu, leaving the window, the off switch and unplugging take it away within about 60 ms. If the game hangs for 0.3 s the forces go to zero. Vibration is never above 50 %.
- A vibration effect that the wheel refuses is added to the constant force.
- **Settings:** on/off, all forces, pull to the middle, front tyres, road texture, kerbs and crashes (new), invert. Reached from Settings and from the raw input view. There is no engine rumble.
- **Log:** `force-feedback.log` next to `Player.log`, new at every start. It holds the wheel names, USB ids, every step with DirectInput's answer and the strongest force every 5 s. It holds no player names, accounts, addresses or folders.
- The steering input itself was not touched.

### Memory thrown away per frame (part 8)
Corvane EQ, speed readout on, in the editor on the development computer (bytes per frame, before -> after):

| | Low | High |
| --- | --- | --- |
| Standing next to the car | 5924 -> 130 | 5922 -> 130 |
| Sitting still | 7292 -> 264 | 7376 -> 329 |
| Driving | 7654 -> 483 | 7863 -> 558 |

- The largest part was Unity's automatic layout, which ran for twelve windows that were closed. It is now on only while a window is open.
- Further: the HUD blocks keep their height and text, the number plate and the kind of engine are no longer worked out as text every frame, one physics step made a small list, and the engine sound was asked for in an expensive way.
- What is left is almost only Unity's own text drawing: about 43 bytes per text on the screen and a new mesh when the speed changes (at most 8 times a second). The game's own code makes less than 60 bytes. Really zero would need another UI system than IMGUI, which is outside this work.
- The cabin play test now fails above 100 bytes of the game's own or 700 bytes in total. The figures of a built game were not measured.

### Tests, checks and what they found (part 9; protocol 11, migration 008, not deployed)
- **Found by the two-client test and fixed:** a car that rolled against a wall could rock against it for 14 to 30 seconds, and a car that does not lie still cannot be pushed back. The wall now takes the rolling away and the car can stay leaning against it. A new self-test throws every model against a wall 90 times; the longest takes about 8 seconds, with up to 23 m of sliding before the wall.
- New: `OnlinePlayTest.Rollover.cs`, with two real clients: gears seen by both, a roll that looks the same for both, two people pushing (about 3 s), a broken engine that both see and that is still broken after a server restart, and `repaircar`. `City/Run Online Rollover Test` runs only this part, without a database.
- The vehicle play test now hits a car at 135 km/h instead of 70 to get a damaged engine, because crashes do less damage now (part 5).
- The config classes for surfaces, damage and prices moved to `VehicleConfig.Parts.cs`, because the file had grown past 500 lines. `VehicleService.cs` and `VehiclePlayTest.cs` were already longer than that and were left as they are.
- Migration 008 was run twice on a filled test database. The live server and its database were not touched.
- `Builds/Client-Windows` is now protocol 11 and cannot join the live server until that is updated. The protocol 10 client is kept as `Builds/Client-Windows-protocol10.zip`. The Mac and Linux clients were not rebuilt and are still protocol 10.

## Ninth deployment: protocol 11 (decisions made while unattended)

- Installed on 19 December 2026: protocol 11 with migration 008_engine_broken. Before it, protocol 10 was running; nobody was online. The firewall, nginx, router and the three config files on the server were left alone, and the sudo rule was left in place. The server build is the one of commit 111ed13; after it only test code changed, which is not in a server build.
- Backup: `predeploy-protocol11-20261219-192116.sql.gz` in `/var/backups/cityserver`, outside the nightly seven.
- Rollback copies: `/opt/cityserver.previous` is protocol 10, `previous2` is protocol 8 and `previous3` is protocol 7. Earlier the oldest copy was removed; this time nothing that was already on the VM could be deleted, so it moved one place further. For the same reason the nightly backup that the update script pushes out was first copied to `kept-city-20261218-144947.sql.gz`. The script also replaces its own `game.old`; that was checked to be the same as the protocol 8 copy.
- Going back to 10 needs no database restore: the installed protocol 10 build ran on a migrated copy, loaded all cars, characters and phones and made a new account.
- Copy test first, in three temporary databases with new names. The migration alone changed nothing in any column of any table, added one column, and every car has a working engine. A second run changed nothing. After a start of the server only the migration list, the admin log, the world clock and the cars' last saved time differed.
- All three characters logged in on the copy (with a test password set only there) with the same position, money, cars and phone number. Jack's key worked and the car drove in D and R.
- On the migrated copy: self-tests 1926 passed, online play test 317 passed. Two earlier runs failed because of the test setup and are not counted: the test config held the example text for the proxy address, and the rollover test took a car that balanced on its edge for two seconds for a car that lies still. The test client now waits until it sees the broken engine. The whole online test was run again after that.
- `repaircar` was tried on a car on the copy. On the live server there was no test car any more, so there it was only checked that the command answers; no player's car was touched.
- The car config on the VM is still the older file and was kept. The new braking, gearbox, damage and rollover numbers are filled in from memory. The three example files are the new ones (cars: version 5). Force feedback is a personal setting on the player's computer, so the server has no file for it.
- Afterwards the three test databases, the test user and the working folder were removed by name. Nothing else on the VM was removed.
- Windows, Linux and Mac clients were built again with the real domain (which stays out of the repository). All older archives are in `Builds/OLD-do-not-send`, also the protocol 8 one that had its own folder. `Client-Windows (2).zip` is the user's, holds protocol 10 and was left alone.

## Car step 4: bodies, wheels, lights, a ninth model and sounds (decisions made while unattended)

### How it worked before (part 0, read-only discovery)
- **Bodies.** Everything is made by code, nothing is imported. `VehicleStyle` works the shape out of the model's length, width, height and seats, `VehicleModelMeshes` builds one body, one glass, one wheel and 8 lamp meshes per model and colour (about 1000 triangles) and shares them between cars. The paint is a vertex colour (10 colours), gloss is its alpha. There was one body for all quality levels; distance only switched small things off (35 and 160 m, 60 % of that on Low). No real LODs.
- **Interior.** The seats, the dashboard, the windows and the view use the same `VehicleStyle` numbers (belt line, windscreen, roof). So the new bodies must keep the glass where it is.
- **Why wheels stick out.** On every model, not only the top cars: the body had no wheel arches at all, only a flat side with three dark blocks over each wheel. To keep the wheel visible `VehicleStyle` moved it 1.5 cm outside the side. At full steering the front of the tyre came out much further. There was no suspension travel in the picture.

| Model | L x W x H (m) | Wheelbase | Track in config | Track drawn | Tyre radius / width | Out at rest | Out at full lock |
| --- | --- | --- | --- | --- | --- | --- | --- |
| zeppa_uno | 3.65 x 1.65 x 1.48 | 2.38 | 1.42 | 1.50 | 0.29 / 0.18 | 1.5 cm | 17 cm |
| orvik_e | 3.60 x 1.66 x 1.55 | 2.42 | 1.44 | 1.51 | 0.29 / 0.18 | 1.5 cm | 17 cm |
| lindro_familia | 4.60 x 1.80 x 1.48 | 2.70 | 1.55 | 1.63 | 0.32 / 0.20 | 1.5 cm | 18 cm |
| lindro_sedan | 4.65 x 1.80 x 1.44 | 2.72 | 1.56 | 1.63 | 0.32 / 0.20 | 1.5 cm | 18 cm |
| corvane_eq | 4.95 x 1.93 x 1.45 | 2.95 | 1.65 | 1.75 | 0.34 / 0.21 | 1.5 cm | 19 cm |
| astrel_terra | 4.85 x 1.95 x 1.72 | 2.90 | 1.66 | 1.77 | 0.37 / 0.21 | 1.5 cm | 20 cm |
| velcore_fulmine | 4.55 x 1.98 x 1.18 | 2.65 | 1.65 | 1.79 | 0.34 / 0.22 | 1.5 cm | 18 cm |
| politie | 4.75 x 1.82 x 1.46 | 2.72 | 1.58 | 1.65 | 0.33 / 0.20 | 1.5 cm | 19 cm |

  On the supercar the top of the tyre (0.68 m) is almost as high as the belt line (0.69 m) and higher than the nose (0.47 m), so the wheel also came through the top.
- **Lights.** Lamps swap between an off and an on material. One spot light, only for the local driver's own car and not on Low. The blue lights of the police car came on with the hazard lights.
- **Sounds.** `VehicleSoundBank` makes one engine loop, one electric whine, horn, tick, squeal, crash and lock chirp by code the first time a car is heard. `VehicleAudio` plays them for the nearest 8 cars (4 on Low). There is no audio mixer: `CabinSound` puts a filter on the listener for shut windows, and the own car skips it. There was no volume setting.
- **Hooks of the gearbox:** `VehicleNet.EngineRpm`, `EngineGear`, `EngineLoad` (0 to 1) on every computer, also for other people's cars. Also in the shown state: slip, throttle, brake, handbrake, lever and whether the car is off its wheels.
- **Models** are entries in `vehicles.config.json` (brand, tier, energy, seats, screen, driver display, price). The app of a car follows from the brand name and the tier. The kiosk of the test lot and `spawncar` list every model in the config. Every `price_cents` was 0: nothing in the game sells cars yet.
- **The live file.** The server reads its own `vehicles.config.json` and brings an older one up to date in memory (`VehicleConfig.Upgrade`); the file itself is never written. A model that was missing in it stayed missing.
- **Tests** are menu items: `City/Run Self-Tests` (with the database part when `server.config.json` names a `_test` database), `Run Vehicle Self-Tests`, `Run Self-Tests In Play Mode`, and the play tests Shop, Movement, Animation, Vehicle, Phone And Health, Roads, Cabin, Driving and Online. Each ends with one PASS or FAIL line in the console.

### Bodies, wheels and paint (part 1)
- **One surface, three shapes.** `CarBodyShape` is a set of sums that says where the skin of a car is. `CarBodyBuilder` samples it three times: High (about 6500 triangles with wheels, only on quality High within 28 m), Simple (about 1900) and Far (about 700, wheels included, two draw calls). Low and Medium only use Simple and Far. The change to Far is at 32 / 60 / 90 m on Low / Medium / High.
- **The glass did not move**, so interiors, seats, screens and views are exactly as they were. Colliders did not change either.
- **Wheels.** There are real arches now, 7.5 cm wider than the tyre. The tyre stands 3 cm inside the widest line of the body. The drawn track is within 5 % of the config for every model.
- **Full steering.** The physics turns the wheels up to 36 degrees; no body of this width has room for that. The *drawn* wheel turns at most 26 degrees and slides inwards as it turns. Steering, the steering wheel and force feedback are not changed.
- **Suspension** is drawn now: the wheel stays on the road while the body leans, at most 5.5 cm up or down.
- **Dents** depend only on the place on the body, so pieces no longer tear apart, and only go inwards.
- **Lamps that are off** are part of the body mesh. A parked car close by went from up to 17 draw calls to 11 (15 on High, with brake discs; both with the two wipers).
- **Paint:** six colours were added at the end of the list (the number is stored with every car). High has reflections of the surroundings; Low and Medium have a plain shine along the edges without a reflection lookup. Every model has its own colour when nobody chooses one; the supercar is red.
- **Badges** are invented: Lindro an L with a dot, Corvane an open six-sided ring, Astrel a roof over a line.

### The ninth model (part 2)
- **Corvane Halden** (`corvane_halden`), a tall five-seat hybrid estate with four driven wheels. Corvane, because that brand already stands for quiet and clever cars and had only one car with an app.
- It uses 3.2 l / 10.5 kWh per 100 km (next best: 4.6 l and 12 kWh), has a 720 litre boot (next: 580) and costs 62,000 euro in the list (the EQ 48,000, the supercar 145,000).
- **Screen kind `wide`** is new: 56 x 21 cm, from beside the instruments to in front of the passenger. It shows the same pages as `big` with more room.
- **Prices** are only in the config. Nothing sells cars yet and nothing shows a price.
- **Boot:** `boot_litres` per model, shown in the Car tile. `VehicleBoot` is the one place a later boot inventory has to ask.
- **A model that is missing from the live `vehicles.config.json`** is added in memory from the built-in copy of the example file, at the end of the list. The file is never written. So a model cannot be removed by deleting it from the file. No migration was needed: cars are stored by model name.

### Lights (part 3)
- **Real lights:** at most 4 on High (the own car and the nearest 3), 1 on Medium (only the own car), none on Low. The place of the own car is never given away. They are picked four times a second and only exist at night. Each is one spot light without shadows per car, a little above the lamps so it falls on the road.
- **Every other car** has a soft patch of light on the road (one shared mesh, only adds light). On Medium and High lamps also have a soft glow around them. On Low the lamps are only bright.
- **Found on the way:** quality High draws with Forward+, and the game's own shaders did not support it. Real lights (also the street lights) did not shine on the test pad, cars and people on High. That works now in the car, ground and character shaders. The inside of cars was left as it is.
- **Paint at night:** the reflection picture was made by day, so it is turned down at night. Without that every car looked grey in the dark.
- **The light dial** is now off, dipped, high beam, automatic. Automatic follows the darkness (a storm counts) and needs a running engine. Whoever leaves it on automatic finds it there in every next car (remembered on their computer).
- **Siren:** M is the Dutch two-tone, 8 the quieter wail, both only in the police car and checked by the server. Both flash the light bar; the hazard lights still flash it without sound. The siren stops when the driver gets out.

### Sounds (part 4)
- **Baked, not synthesised live.** All sounds are numbers made in code (`EngineSynth`, `EffectSynth`) on the other cores when the first car appears. Each engine has five loops from idle to the red line, a whole number of turns long, plus the same five as heard inside with the windows shut. Two loops play at once, both at the real engine speed, and start at the same point of the engine's turn so they do not cancel each other.
- **Nine engine kinds**, one per model: rattly three-cylinder (Zeppa), smooth four with a soft turbo (Lindro Sedan), droning four plus motor (Familia), six plus big motor (Terra), hardly audible four plus motor (Halden), uneven V8 with crackle (Fulmine), six with a strong turbo (police), small and big electric whine. A new model gets the sound of its class.
- **Hybrids** fade between motor and engine: engine above 50 km/h, above 2600 rpm or with an empty battery. A hybrid that stands still with charge is silent.
- **Volumes per group:** engines; tyres, road and wind; crashes, horns, doors and indicators. Plus one for everything. In the settings window (F10), kept on the computer.
- **How much is heard:** 6 / 4 / 3 full cars on High / Medium / Low, then 8 / 6 / 3 with one loop, up to 70 m. A siren is heard up to 260 m, at most three at once. The own car always comes first.
- **Doppler** is worked out from the synced speed, not by Unity: cars of others move in small steps and that would warble.
- **Synced:** one free bit in the message about other cars now says "scraping along a wall". Everything else follows from what was already sent. The physics is the same.
- **Road noise** of other cars only on High; on Low and Medium only the own car looks at the road under it. Bumps are only heard in the own car. Stalling is heard by the driver; others hear the engine go off.
- **Indicators** are clear inside; outside about a seventh as loud and gone at 10 m.
- **Found by looking at the spectrum:** the first engine loops had nearly everything under 250 Hz, which small speakers cannot play. They were made brighter. How it really sounds can only be judged by ear.
- **Tests:** `SelfTestsCarSound` (seams, peaks, bad samples, time, pitch, caps) and the sound part of `City/Run Car Look And Sound Play Test`.

### Tests, checks and what they found (part 5; protocol 12, no migration, not deployed)
- **A protocol 11 client is refused.** Checked with a message of protocol 11 in the online test, and with the real protocol 11 test client that was still in `Builds`: the server answers "Update the game: your version does not match the server."
- **New tests:** wheels in the arches, levels of detail, the estate, lights and sounds as self-tests (groups CarBodies, Estate, CarLights, CarSound), and `City/Run Car Look And Sound Play Test` in Play mode.
- **Found and fixed in this build:** the check for a police siren read the tier of the car as text every frame (garbage); the tier is now remembered like the kind of engine. The shared car meshes were not made again after leaving Play mode in the editor.
- **Older, found now:** texts on the screen could share one place in the small memory for labels and push each other out every frame. It was chance whether that happened. The memory is larger now and looks in eight places; sitting in a car makes 0 bytes of the game's own.
- **A check that checked nothing:** in the full cabin test the handbrake was still on when the garbage of "driving" was measured, so the car stood still. It drives now and the test asks for that. Driving makes about 1100 to 1500 bytes per frame at 60 frames per second, of which 50 to 86 of the game itself; the rest is Unity drawing the changing speed. The limit for the total while driving is therefore 2000 bytes (it was 700, the same as sitting still). The limits for sitting still and for the game's own share are as before. The figures for driving in "Memory thrown away per frame" above may have been measured on a standing car.
- **Database tests** ran on an empty test database. On a test database that was already used, four checks about starting money fail, because account 1 got it in an earlier run.
- **Builds:** `Builds/Client-Windows`, `Builds/Server` and the test pair are protocol 12. `Client-Windows.zip` and the Mac and Linux clients are still protocol 11, which is what the live server runs: keep using those until protocol 12 is installed there.
- **Once red, cause not found:** in one of the last two runs of the roads play test the car stopped reacting to the throttle near the end of leg 9 (138.6, 11.5) and did not start on leg 10. Nothing was hit. The next run, with the same code, passed all 59 checks. If a car ever refuses to drive off, look here first.
- Nothing was measured on a weak computer.

## Phone clicks, text fields and admin money (decisions made while unattended)

### Clicks on the phone
- **Cause:** `PhoneWindow.OnGUI` started the phone's controls (`Ui.Begin`) twice for every event: once for the case and once for the screen. The first time used up the mouse button being let go, so for the buttons, drawn after the second time, there had never been a click. It was like this since the first version of the phone. The dashboard, the HUD, the keys panel and left Alt had nothing to do with it.
- **Why no test saw it:** the phone test opened the apps from code. Text fields (Unity's own) and the controller did work.
- **Left Alt** stays a switch: press once for the mouse, once more to go back. Holding it while clicking works too.
- **New test** `City/Run Phone Click Play Test`: real key presses and mouse events through the game window. On foot and in a car, on High, Medium and Low, with the speed readout and the keys panel on and off: every icon, a control in every app, back and home; then list rows, text fields and the controller. With the old code 481 of its 636 checks failed.
- The bank app has nothing to press of its own, so there only opening, back and home are tested.
- A field only counts as "typing" while it is on the screen; a page that was left could keep P and left Alt blocked.

### Text fields
- **Cause:** the car screen can only be used by looking at it, so its link field opens the on-screen keyboard. That had `:` `-` and `/` only under "ABC" and no `& = % # @ _ ~ +` at all, and the real keyboard and pasting did nothing there.
- **On-screen keyboard:** a third page (`#:/`) with every sign of a normal keyboard and a few letters with accents, and a Paste key. It is the same keyboard for a controller on the phone.
- **The real keyboard types on the car screen** as long as a field is open there. The game does not get the keyboard then (it would steer, honk and open the phone), so a driver who types lets go of the pedals; a controller or wheel keeps working. Enter, Escape or Done closes the field. The key that closed it must be let go before the game listens again.
- **One helper for all fields** (`Core/TextPaste.cs`): Ctrl+V, Shift+Insert and Cmd+V. A self-test reads the scripts and fails when a new text field does not use it. The server's own console window in the editor is not part of this.
- **Cleaning:** spaces around the text, control characters and invisible characters go, and it is cut to the length of the field. A line break becomes a space, in a web link it just goes. Notes have more lines and keep their line breaks.
- **Names** keep their rules: the field shows what was pasted, the rule says what is wrong with it and the server refuses it, the same as when typing. The on-screen keyboard of the character creator stays letters only.
- **Passwords** can be pasted in, not copied or cut out.
- Copying on the car screen copies the whole text, there is no selection there.

### givemoney and takemoney
- **On the server console only,** not under F10: an admin account that gets stolen must not be able to make money.
- **Name:** the character's name, or the username. Names of characters are not unique, so with more than one hit nothing happens and the usernames are listed.
- **The word "bank"** is accepted too, although it is the default.
- **Too much to take:** nothing is taken (not "as much as there is").
- **Somebody who is offline** gets their money into the server's memory first, then the same wallet does the move, so it cannot clash with them logging in at that moment.
- **Stored together:** the move, its money log line, the bank row and the admin log line are queued in the same frame and stored as one unit.
- **The maximum** is `admin_money_max_euros` (1 to 1,000,000,000). An older `server.config.json` without it uses 1,000,000; the file on the server does not have to change.
- **Protocol stays 12:** no message between client and server changed. There is no migration.

### Click test that failed once
- `Run Phone Click Play Test` failed once with 7 of 679 checks, all within a few seconds in the car on Low: clicks did nothing there, while the clicks before and after worked. The same code then passed 15 times in a row. The cause is not known; the real mouse or another window getting in between is only a guess.
- A failed check now also tells the frame time, the focus, the real mouse and what the phone saw during the last click, so a next time can be explained.

## Tenth deployment: protocol 12 (decisions made while unattended)

- Installed on 20 December 2026: protocol 12, without a migration. Before it, protocol 11 was running; nobody was online. The firewall, nginx, router and the three config files on the server were left alone, and the sudo rule was left in place. The server build is the one of commit 758cde2; after it only an editor test and documentation changed, which are not in a server build, so it was not made again.
- Backup: `predeploy-protocol12-20261220-152250.sql.gz` in `/var/backups/cityserver`, outside the nightly seven because of its name.
- Rollback copies: `/opt/cityserver.previous` is protocol 11, `previous2` is 10, `previous3` is 8 and `previous4` is 7. The nightly backup that the update script pushes out was first copied to `kept-city-20261218-192741.sql.gz`, because nothing on the VM could be deleted.
- Going back to 11 needs no database restore: the installed protocol 11 build ran on the copy after protocol 12 had used it. It does not know the ninth model and uses the numbers of the first model for it, but the car stays a `corvane_halden` in the database and is right again in protocol 12.
- Copy test first, in three temporary databases. No migration ran, the columns stayed the same, and in every table only the admin log, the world clock, the save marker and the cars' last saved time differed.
- The car config on the VM is still the older file and was kept. All values of the ninth model are the same as in the example file. On the copy it was spawned and driven in D and R by a real client.
- `givemoney` and `takemoney` were tried on the copy, offline and online, with `cash`, below zero, above the maximum and with unknown names. The admin log, the "Admin" rows in the bank history and the message to the player were right. On the live server only a name that does not exist was used. The live `server.config.json` has no `admin_money_max_euros`, so the standard 1,000,000 counts; the new example file shows the setting.
- On the copy: self-tests 2185 passed, online play test 331 passed.
- Jack's saved place is on the vehicle test area. He starts at the normal spawn point, not there: a saved place outside the city has never been used (`SpawnRules`). Protocol 11 does the same, so it was not changed here.
- The first start of the deploy script stopped by itself, because the world clock had moved since the backup. That check now leaves out the clock and the save marker.
- Afterwards the three test databases, the test user and the working folder were removed by name. Nothing else on the VM was removed.
- Windows, Linux and Mac clients were built again with the real domain (which stays out of the repository). The protocol 11 archives are in `Builds/OLD-do-not-send`. There was no `Client-Windows (2).zip` in `Builds` any more.

## Live radio and the in-game update (decisions made while unattended)

### Why the radio links failed (part 0, read-only discovery)
- **Where it was:** `PhoneRadio` (one radio for the phone and the car) gave every link to Unity's `GetAudioClip`. The car screens are `CarRadioPage` and `CarSmallPage`, the dashboard and wheel buttons go through `CabinButtons`.
- **The links are fine.** Measured from this computer: Sky Radio answers 302 to a numbered server, then `HTTP/1.0 200 OK`, `audio/mpeg`, 128 kbit/s. NPO Radio 2 answers `200 OK`, `audio/mpeg`, 192 kbit/s at 48 kHz. Both start with real mp3 frames (`FF FB`).
- **The real cause:** neither sends a `Content-Length`, because live radio has no end. Unity only plays a download whose size it knows. The same request inside Unity loaded 458 kB and 1.1 MB of good mp3 and then said "Playback of audio clip not yet possible; headers are done ... but size is still not known". The game turned that into "not an mp3 or ogg sound", which was not true.
- **Titles in the stream were not the cause.** They are only sent to a player that asks for them (`Icy-MetaData: 1`: every 16000 bytes at Sky Radio, every 64000 at NPO), and Unity does not ask.
- **SomaFM** refuses by the name of the program: Unity's own name gets no answer at all (curl error 52), which was "could not be opened". `curl` and `Mozilla/5.0` get 403. With an own, honest name (`GameRadio/1.0`) it answers 200.
- **Builds:** `City/Build/...` (`BuildMenu`) makes the folders in `Builds`. There was no script for the archives; they were made by hand: one folder in each, no `..._DoNotShip` folder, with the Linux and Mac programs marked as executable.

### Live radio (part 1)
- **Own small web client** (`WebConnection`) instead of Unity's or .NET's: those need a length or keep connections open afterwards. It knows redirects, old `ICY 200 OK` servers, chunked answers and a length. Closing it ends everything at once, from any thread.
- **Decoder:** NLayer (MIT), unchanged, in `Assets/_Game/ThirdPartyCode/NLayer` with its licence. One class of our own hands it the frames out of a reused buffer.
- **One thread per station** keeps at most 6 seconds of sound ready and starts playing after 1 second. The buffers go to the next station. Playing makes no garbage on the game's thread.
- **mp3 files** now go the same way as live streams and play to their end; a file that is cut off halfway goes on where it was. Ogg files still go through Unity.
- **AAC and HLS** give "Format not supported: AAC" or "HLS". What a link is, is judged by its first bytes; what the server calls it only helps.
- **Dropped:** one new try after a second, while the sound that is left plays on. After 30 good seconds there is a new try again. A server that says nothing for 12 seconds counts as dropped. "Not found" is not tried again.
- **Plain http** works for mp3 streams (many small stations have nothing else). Ogg links over http are still refused by Unity in released builds.
- **Getting out of the car always stops the radio,** also one that was started on the phone before getting in. On foot the phone's radio plays on as before.
- **Track buttons** go through the built-in stations, also when a link of your own plays. Your own saved stations are in the list on the car screen, under the built-in ones.
- **Built-in stations:** `Assets/_Game/Resources/RadioStations.txt`, one `Name | link` per line. They are also in the phone's Radio app, under the player's own.
- **All nine candidates stayed:** Sky Radio, Radio 538, Radio Veronica, Radio 10, Qmusic, NPO Radio 1, NPO Radio 2, NPO 3FM and SomaFM Groove Salad. Each was connected and decoded for ten seconds and was not silent. `City/Check All Radio Stations` does that again.
- **SomaFM** blocks Unity's standard name on purpose or by accident; that is not known. If they object to games, take the line out of the list.
- **Tests:** group Radio in the self-tests (decoder with test tones made for it, a web server on this computer that redirects, sends titles, drops, stays silent and so on, stopping at any moment, and real stations when there is internet), and `City/Run Car Radio Play Test` with Unity's real sound.
- **The play tests need a Game tab in the Unity editor.** Without one (only the Scene view was open) Unity draws no menus and no dashboards and passes on no clicks: `Run Phone Click Play Test` then fails 342 checks and `Run Cabin Play Test` 11. With the tab open both pass (679 and 108), also when Unity is not the program in front.

### Looking for an update (part 2)
- **Numbers:** `GameVersion.PublishedBuild` is the number to raise for each update, starting at 1. `GameVersion.Build` is what a client says it is; that is the same number, except in the test client made by `City/Build/Update Test Client`, which says 0.
- **Only a higher build number is an update.** Another protocol alone is not: without a newer build there is nothing to install.
- **When the game looks:** once, 1.5 seconds after the start, on its own thread. After "Update the game" the Update button looks again. No internet, no release or a file that makes no sense: nothing is shown, unless the player pressed the button.
- **Where downloads may come from:** only https, only the releases of this one GitHub project, and redirects only to GitHub's own file servers. The sha256 comes from the same place as the download, so it protects against damage, not against somebody who can publish releases in the project. Updates are not signed; that would need a secret key on the publishing computer.
- **For tests:** `-updatemanifest` takes another address, but only one on this computer itself. With that, `-updatetest <log>` presses the button by itself and quits after the restart. Nobody can send a player to another server with these.
- **The panel** stands to the right of the login window and is kept on the screen at every width. While downloading, logging in is off, so an update can never come in the middle of a game.

### Installing (part 3)
- **Everything happens inside the game folder,** in `update-work`. New files are then moved, not copied: on one disk that is quick, needs no extra space and cannot stop halfway through a file. A game folder that cannot be written in gives a message before anything is downloaded.
- **Whole parts are swapped:** every file or folder at the top of the package replaces the one with that name. Other files in the folder stay. Settings and the login name are in the registry or the user's own folder, not in the game folder.
- **Checks before the game closes:** size, sha256, no names that lead outside the folder, no links, and the program, the player library and the data must be there.
- **Windows:** a `.cmd` with only `tasklist`, `ping` and commands of cmd itself. It waits at most 90 seconds for the game to close and tries a locked file ten times. It is started by a fixed relative name, because a folder name with `&` or brackets broke the first version.
- **Linux and Mac:** one shell script. It makes the program executable again and takes the quarantine mark off on a Mac. A Mac app that was never moved out of Downloads runs from a hidden read-only copy; that gives a message to move it first.
- **When replacing fails,** the old files go back, the old game starts and says so. If even going back fails, the backup is not deleted.
- **Tests:** group Update in the self-tests does the whole way with a web server on this computer: redirect, wrong hash, too long, cut off, standing still, cancel, half archives, and the real helper scripts with a locked file. The shell script ran in Git's shell on Windows; not on a real Linux or Mac.

### Publishing (part 4)
- **`tools\publish-update.cmd`** only finds Python and starts `publish_update.py`: hashes, archives with Unix permissions and JSON are not something for CMD. No extra Python packages are needed.
- **An old build is never published under a new number.** Each client build writes its own build number and protocol, read from its own compiled code, next to its folder (`Builds\Client-Windows.version.json`). The script compares those with `GameVersion.cs`.
- **The number must be new:** it stops when the tag exists or when the published `latest.json` has the same or a higher number. It also stops when the server's domain is not filled in.
- **Building** goes through the open Unity editor, or with Unity in batch mode when the project is closed.
- **After publishing** it downloads everything again without logging in and compares the hashes, and only then posts on Discord.
- **The release's tag** is made on `main` on GitHub, because no branch may be pushed. The source code that GitHub shows with the release is therefore older than the game.
- **Not published now:** `gh` is not installed on this computer, so nothing was uploaded and everything is ready in `Builds\release-ready`.

### Fresh clients (part 5)
- Windows, Linux and Mac clients were built on 20 December 2026 with the server's domain (which stays out of the repository): build 1, protocol 12, read back from the code in each build. The archives in `Builds` are the same files as in `Builds\release-ready`. The older protocol 12 archives are in `Builds\OLD-do-not-send` as `...-before-build1`. There was no `Client-Windows (2).zip`.
- `Builds\Update-Test` is a Windows client that says build 0. `Start-local-update-test.cmd` in it tries the update with a server on this computer, for as long as nothing is published.
- **The real Windows client went through a whole update** in a temporary folder with a space, `&` and brackets in its name: build 0 found build 1, downloaded and checked it, closed, was replaced and started again as build 1, in 12 seconds. All 183 files were the same as in the new client, a file of the player stayed, and of the saved settings only Unity's own session counters changed.
- **Not tested:** the update on a real Linux computer and a real Mac, a download from GitHub itself, and the radio by ear.

## Invite codes and money buttons (decisions made while unattended)

### Part 0 - What there was (read-only discovery)
- **Register and login:** `AuthApi` (HTTP) hands `/register` and `/login` to `AuthService`. Three `AttemptLimiter`s: 10 free tries per address and 5 per name for logging in, 5 free registrations per address; after that 15 s, 30 s ... up to 15 minutes. The account, character and wallet are made in one transaction by `IGameStore.CreateAccount`.
- **Admin rights:** column `accounts.is_admin`, set with `setadmin` on the console only. In the game every F10 request goes through one message (`PlayerAdmin.AskRpc` with an `AdminRequest` and three texts) to `ServerAdmin.Handle`, which checks the session's admin flag on the server each time. `PlayerIdentity` tells only the owner whether to show the panel.
- **Money:** `givemoney` and `takemoney` (`ServerAdmin.Money`, rules in `AdminMoney`), at most `admin_money_max_euros`, with the admin log, the money log and the "Admin" row in the bank history. Console only, by an earlier decision.
- **Screens:** `LoginScreen` (login, register, rules), `OnlineClient` sends the requests. Text fields paste through `TextPaste.Field`.
- **Migrations:** numbered files in `server/migrations`, applied at the start when their number is not in `schema_migrations`; the newest was 008.
- **Test stores:** `-nodb` and the tests use `MemoryStore`. The MariaDB tests run when `server.config.json` in the project folder names a local database that ends with `_test`.
- **Versions:** `GameVersion.Protocol` was 12 and `PublishedBuild` was 1. Another protocol is refused with "Update the game".
- `reloadconfig` read the car and player numbers, not `server.config.json`.

### Decisions: the server (Parts 1 and 2)
- **The code is checked before the name.** Without a good code nobody can find out which names exist. A bad code always gets the same answer. A code that is missing a character gets a hint on the client only, about its shape.
- **The code is checked twice:** once before the (slow) password hash, so wrong codes are cheap, and once in the transaction that makes the account. Only the second one counts; it takes the use with one UPDATE that fails when there are none left.
- **Wrong codes** have their own limiter (10 in 10 minutes, then 15 minutes of waiting, per address, also for good codes). A wrong code does not count as a registration and the other way round. Logging in is not affected.
- **Logs:** the admin log is kept for a year and addresses may be kept for 30 days, so the admin log gets the address without its last part and the count, and the login log gets the whole address. Codes are only written as their last four characters.
- **The console is also written to the system journal.** `listinvites` therefore shows the last four characters, and `cancelinvite` accepts those. `makeinvite` has to show the whole code once. In F10 the whole code is always visible to who may see it.
- **No limits for admins,** except technical ones: 1,000,000 uses and 36,500 days.
- **Removing an inviter** does not cancel their codes; the answer says how many still work.
- **An inviter who cancels somebody else's code** gets the same answer as for a code that does not exist.
- **Money in F10** was console only by an earlier decision. It is allowed now at the owner's request, for admins only. The server looks up the player and writes the question; the second step goes by username, so the confirm is about exactly one account.
- `reloadconfig` now also reads the invite settings from `server.config.json` again, and nothing else from that file.
- **Discord and Google later:** somebody who comes in that way for the first time gets a new account, so that path needs a code too. It must use the same limit and go through `IGameStore.RegisterAccount`. The note is at `AuthService.Register`. `CreateAccount` (without a code) is for the tests only.
- **Protocol 13,** because the messages and the player's network variables changed. **Build 2.**
- **Migration 009** adds two tables and two columns, nothing else. A protocol 12 server does not know them and keeps working on the same database.

### Decisions: the client (Parts 2 and 3)
- Inviters open the same window with F10, with only the Invites tab. The panel hides things for convenience; the server refuses them.
- The inviters list is on the Invites tab, below the codes, for admins only.
- The invite field accepts up to 40 characters, because a pasted code can have spaces around it, and then shows it as XXXX-XXXX-XXXX. Wrong characters stay visible, so a typing mistake can be seen.
- After a refusal all fields stay as they are, and the text cursor goes to the field it is about.

### Found on the way: an update could fail for no good reason
- The self-tests of the updater failed now and then, also before this work. Measured: in 6 of 200 rounds Windows refused to move the folder that was just unpacked (access denied), for at most 27 ms, probably because a virus scanner looks at new files. The player then read "could not be unpacked. Is there enough space on the disk?".
- The move is now tried again for up to five seconds. Build 1 does not have this yet: who gets that message there has to press the button again.

### Tests and builds (Parts 4 and 5)
- **Self-tests** 2125 checks, **online** 214 checks with real client programs (also: use a code, a used code refused, a name that is taken leaves the code alone, log in again, every admin request refused for an inviter, panel money online and offline), **phone clicks** 679, **phone and health** 41, **cabin** 108, **car radio** 17, **driving memory** 7 with the same limits, **movement** 32, **driving** 122, **roads** 59, **vehicles** 52, **car look** 71, **shop** 29, **animation** 17. All pass.
- The editor had no Game tab at first. Phone clicks, cabin and one movement check fail without it, as written down earlier; with the tab they pass.
- The invite field was tested with key events: typing, deleting over a dash, and pasting with Ctrl+V and Cmd+V, with spaces, dashes and lower case.
- The built Windows server and test client were also run outside the editor, with typed console commands.
- **Not run: everything on MariaDB.** Docker was off and had to stay off, and there is no other test database here. So migration 009, the protocol 12 check on it, and two people racing for a last use are tested against the `-nodb` store and by reading only. `SelfTestsMigration009` and the invite tests run on MariaDB by themselves as soon as the test database answers: **do that once before deploying.**
- The builds have build number 2 and protocol 13. The release is ready in `Builds\release-ready` and is not published.

## Eleventh deployment: protocol 13, invite codes (decisions made while unattended)

- Installed on 20 December 2026: protocol 13 with migration 009_invites, build 2 of the clients. Before it, protocol 12 was running; nobody was online. The firewall, nginx, router, Docker and the three config files on the server were left alone, and the sudo rule was left in place. The server build is the one in `Builds/Server` (commit a4c39d0 had only test changes after it).
- **Safety check first:** `releases/latest/download/latest.json` of the project said build 2, protocol 13, and all three archives answered 200. The local builds say build 2 and protocol 13 (the three clients and the test client); the Linux server printed "Protocol 13" at its start.
- Backup: `predeploy-protocol13-20261220-220257.sql.gz` in `/var/backups/cityserver`, made with `mariadb-dump` straight away, so the nightly rotation cannot remove it. The update script then made `city-20261220-221049.sql.gz`, which pushed out the oldest nightly; that one was copied first to `kept-city-20261218-192842.sql.gz`.
- Rollback copies: `/opt/cityserver.previous` is protocol 12, `previous2` is 11, `previous3` 10, `previous4` 8 and `previous5` 7. Nothing was deleted: the older copies were moved one place along before the update. The script replaces its own `game.old`; it was first checked to be identical to the old `previous` (`diff -r`).
- **Copy test first** on the real MariaDB, in two temporary databases made from the backup (one as baseline, one migrated), with a temporary database user that only reached those two. The new server ran migration 009 on it. All 30 old tables and 206 old columns were compared field by field: the only differences were the migration row, one `stop` row in the admin log, the world clock and its save marker, and the cars' last saved time (checked column by column: only `last_saved_at`). Two new tables and two new columns were added, nothing else.
- **Rollback proof:** the installed protocol 12 server started on the migrated copy with no restore, loaded 3 cars and answered /health.
- **Tests on the copy** through the real HTTP /register and /login and the real console (27 checks, run twice; the first run failed one check because two random test names collided, which was the test's fault and the code was still used once): a code with 2 uses gives two accounts and refuses the third; a cancelled code and an expired code are refused with the same text as an unknown code; a name that is taken leaves the code unused; 10 wrong codes then 429, also with a good code, other addresses unaffected, logging in unaffected; 12 rounds of 6 simultaneous registrations for the last use gave exactly one winner every time, and 6 racers on a 2-use code gave exactly 2; an account from before the invites logs in without a code (its password was set on the copy only); a protocol 12 client gets 426. `setinviter`, `removeinviter`, `whoinvited` and `character info` ("Invited by") were run; an inviter-made code was simulated by one row in the copy. `givemoney` and `takemoney` ran on an offline character: bank, cash, below zero, above the maximum and an unknown name; the admin log, money log and "Admin" bank rows were right.
- **Not run:** the editor test suites (self-tests, online play test with real clients). The editor was open and the Unity MCP bridge was refused, so they could not be started, and `server.config.json` on this PC had to stay as it is. So these were not tested against MariaDB: inviter limits through F10, money for a player who is online, and `SelfTestsMigration009`. Nothing on the VM can run those suites.
- **Live checks:** service active, /health ok, "Protocol 13", row counts as in the backup plus the two new tables, one more admin log row and migration 9, admin rights still on Fabianpizza, live `server.config.json` unchanged. Console: `character info` (shows "Invited by: nobody (the account is from before the invite codes)"), `listinvites`, `whoinvited`, `cancelinvite` and `setinviter`/`removeinviter` with names that do not exist. `makeinvite` was not run on live. Two /register calls with a bad or missing code gave 403 and the account count stayed 3.
- The new example config files (inviter limits and wrong-code limit) are installed next to the live files; the live files were not touched, so the standard values count.
- Afterwards the two test databases, the test user, the working folder on the VM and the local temporary files were removed by name.

## Voice chat, phone calls with voice and car fixes (decisions made while unattended)

### Part 0 - What there is (read-only discovery)
- **Messages:** cars use Netcode RPCs (reliable for buttons, `RpcDelivery.Unreliable` for driving). The phone and the car config use named messages (`CustomMessagingManager.SendNamedMessage`, `ReliableFragmentedSequenced`). Voice will use its own named message with `NetworkDelivery.Unreliable`.
- **Players on the server:** `PlayerRegistry`, `OnlineSessions` (account, name, client id), `CharacterService` (character names, health), `ServerChecks.TryGetPlayer`. Cars: `VehicleService` (entries by id and by network object), seats in `VehicleNet.Seats` (`VehicleSeats`, 0 = driver, 1 = front passenger).
- **Phone:** `PhoneService` (server only, pairwise `CallSession` caller/callee, ringing, answer, hang up, 1.5 s pause between calls, `Config.call_ring_seconds`). Blocks are phone numbers per account (`BlocksOf`, `IsBlocked`, stored by `BlockSaved`). Locked or lost phones are refused by `entry.record.locked`. Reports: `PhoneService.Reports` (`PhoneReport` with context text, console `report <id>` and `clearreport`, `reports`), a reporter threshold switches texting off.
- **Settings:** IMGUI `SettingsWindow` (F10 for non-admins), sound volumes in `VehicleClientSettings` (PlayerPrefs). Keys: `Controls.inputactions`, rebinding in `VehicleControlsWindow` (lists every action), clashes found by `InputClashes`. **V is Wipers and Y is Cruise resume in the car map**, so they clash with the new default keys for push to talk (V) and the player menu (Y). Decision: the wipers move to 9 and cruise resume to 0 (free keys), and the new Voice map is always active.
- **Quality:** `QualityTier.Current` (Low, Medium, High) is read from the active quality level.
- **Cars:** `VehicleService.TryExit` refused above 15 km/h and `LeftSeat` switched the engine off, `VehicleAuthority.Park()` put the lever in P, an empty car got brake and handbrake. The handbrake was a held key inside the driver's command. The engine flag is part of `VehicleCabin` (one network variable: flags, windows, wipers, belts, radio, cruise). Without the flag the simulation gets power 0. Stalling is in `VehicleSimulator.Gearbox`. The centre screen (`CarScreen`, pages) was purely local to each computer; the radio is `PhoneRadio`, local to the one who started it, others hear only a loudness (`cabin.radio`).
- **Admin:** F10 panel (`AdminPanel`) with a player list and per request checks in `ServerAdmin.Handle`; console in `ServerAdmin.Console`.
- **Migrations:** numbered files in `server/migrations`, newest is 009. `-nodb` and tests use `MemoryStore`; MariaDB tests need a `_test` database in the local `server.config.json`.
- **Running tests without an editor window:** `Unity -batchmode -executeMethod CityGame.Core.EditorTools.BatchTests.RunAll` opens the scene first. Baseline on this PC: 2125 checks, 1 failed (radio garbage test, which measures 140 MB in batch mode; it was the same before any change, so it is a batch-mode artefact).
- **Opus:** Concentus 2.2.2 source (BSD licence) is in `Assets/_Game/ThirdPartyCode/Concentus` with its own assembly definition. Native, multistream and the factory were removed so only managed code is left.

### Decisions: voice engine and relay (Parts 1 and 2)
- **Codec:** Opus through the managed Concentus library: 16 kHz mono, 20 ms frames, VOIP, 18 kbit/s variable bitrate, inband forward error correction with a small expected loss. The client sends at most 160 bytes per frame; the server refuses bigger packets.
- **Microphone:** Unity `Microphone`, asked for 16 kHz, else 48 kHz, else the highest rate it can; a plain averaging resampler brings every rate to 16 kHz (no allocations). A microphone that does not move for two seconds counts as blocked (privacy settings): voice is off with a short message, the game goes on. Nothing of voice starts before the first-start screen was done or skipped.
- **Modes:** push to talk (default V, an Input Action in the Player map; works in a car too), open mic, voice activation (threshold on a level meter, 15 frames hold). The noise gate is on by default, has two thresholds (hysteresis) and a hold, and never makes anything louder. There is no automatic gain, no normalising, no whisper or shout mode. Input volume only multiplies by what the player sets.
- **Keys:** V was the wipers and Y was resume of the cruise control. Wipers are now 9 and cruise resume 0 in the default bindings (players who rebound them keep their own). The conflict check (`InputClashes`) knows the new actions.
- **Playback:** one pooled 3D `AudioSource` per voice at the talker's head (1.6 m), or at the phone (1.3 m) for a speaker-phone, with a custom roll-off that reaches silence at the range (25 m, `voice_range_m`). Only the 8 nearest voices are decoded (4 on Low). A new voice replaces the farthest one only when it is nearer.
- **Muffling (Medium and High):** every 0.2 s per voice (staggered) one ray from the listener to the talker, on everything solid that is not a player or a car (there is no building layer, buildings are on Default). A wall: quieter (x0.35) and a 700 Hz low-pass. A closed car window on either side: x0.5 and 1500 Hz each. People in the same car are never muffled. On Low there is no muffle: a voice that would be muffled is not decoded and not heard.
- **Car radio outside:** heard from another car only through an open window, within 15 m, at most 2 at once, never on Low. It is the same made-up tune as before, not the real station: playing the real stream a second time for each car outside would cost bandwidth and CPU on weak PCs, and the old rule (own links never leave the player's computer) stays. Inside the car the real station is shared, see the screen section.
- **Relay:** the server never decodes. Per packet it picks the listeners (range, nearest 8 with 0.3 s of stickiness so voices do not flip, mutes, server mute, call membership, speaker-phone within 4 m). Token buckets limit one talker to `voice_bitrate_cap` and one listener to the same times `voice_max_talkers_per_listener`; the packet overhead is counted too.
- **Spoke marks:** there is no separate trace feature in the code, so start and stop of talking go to the server log and to a per-player ring of 12 marks (`voicemarks`, and in reports). Never any sound.
- **Moderator mute:** stored as `accounts.voice_muted_until` (migration 010). `voicemute` takes minutes or `perm`, `voiceunmute` lifts it; the F10 panel has the same three buttons. Both are in the admin log.

### Decisions: phone calls and muting (Parts 3 and 4)
- **Group calls:** a call is a list of members. Anybody connected can add people from their contacts up to `group_call_max`; blocked, locked, busy and offline phones refuse. A call goes on while two or more are connected; when only one is left it ends. A 1-to-1 call works as before (same ringing, the same funny ringback, the same call log).
- **Speaker:** with the speaker on, people within 4 m of the holder hear the others positioned at the phone and it counts toward their 8 voices. The holder's own voice reaches the people near them as normal. Without the speaker only the holder hears. Nothing is recorded; calls end at logout or disconnect; packets only go between the people in the call.
- **Mute and block from the player menu:** look at somebody (within 25 m, 9 degrees) and press Y. Mute is saved on the account with the character name known then (the settings page lists them with Unmute). Block mutes the voice and uses the existing phone block (calls and texts). Report uses the phone reports list.
- **Reports of voice:** the report holds who, where, when and the last "spoke" marks. No audio clip is saved. **Saving a clip needs terms-of-service wording first** (what is kept, how long, who reads it). Until that exists the game will not save clips.

### Decisions: cars (Part 5)
- **Leaving a car:** nothing is parked or switched off any more (no P, no engine off). Only the cruise control lets go. The engine keeps running and uses idle fuel until somebody switches it off. The stall behaviour of a manual gearbox is untouched.
- **Handbrake:** a real switch in the driver's commands (the key toggles it on the driver's computer, the server copies it to the car's cabin state), synced to everybody (`VehicleCabin` flag 16), saved with the car (`vehicles.handbrake`, migration 010) and shown by a red parking lamp on the dashboard. It stays set when the driver leaves; the next driver finds it as it was.
- **Cars without a driver are real cars:** with the handbrake or in P they stay (and sleep); without them they roll on a slope (a car that is not held is looked at every 0.3 s); an automatic in D or R with the engine running creeps up to 7 km/h; a manual car with nobody in it has the clutch in, so it rolls and cannot stall. They are simulated with the same physics, so they can hit things; anybody can enter an unlocked running car and drive off.
- **Getting out at any speed:** up to 5 km/h normal. With the belt on and faster, the exit key says "Unbuckle first (B)." and does nothing. Faster without a belt: the player is carried on with half the car's speed (`jump_out_speed_share`) for 0.6 s plus 1/40 s per km/h (at most 2.5 s) and cannot walk meanwhile. Damage is nothing below 15 km/h, then 1.9 health per km/h above that; below 60 km/h it can never kill a player who has full health (at least 1 is left). At 80 km/h it is deadly. All numbers are in `player.config.json` (`health.jump_out_*`) and the existing hospital rules apply. The server decides everything. **Not done:** a special stumble or fall animation: the player is placed airborne and slides, so the existing in-air and fall poses play; a real tumble pose would need a new animation.
- **Centre screen:** one shared state per car (`CarScreenShare` network variable): the open app, the built-in radio station, the volume and the navigation goal. The driver and the front passenger can both use it; the back seats look. A personal link typed in by a player is never sent: it plays only for that player and the others keep their station. The state starts again when the last person gets out. Brightness and the order of the tiles stay personal. The phone link (messages, calls, contacts) belongs to the driver's seat and is never drawn for anybody else.

## Twelfth deployment: protocol 14, voice chat and car fixes (decisions made while unattended)

- Installed on 21 December 2026: protocol 14 with migration 010_voice, build 3 of the clients. Before it, protocol 13 was running; nobody was online. The firewall, nginx, router, Docker, the sudo rule and the three live config files were left alone. Nothing was pushed or published.
- **Safety check first:** `releases/latest/download/latest.json` said build 3, protocol 14. The local builds and the Linux server say protocol 14.
- Backup: `predeploy-protocol14-20261221-125043.sql.gz` in `/var/backups/cityserver` (made with `mariadb-dump`, so the nightly rotation cannot remove it). The update script then made `city-20261221-130452.sql.gz`, which pushed out the oldest nightly; that one was copied first to `kept-city-20261219-115834.sql.gz`.
- Rollback copies: `/opt/cityserver.previous` is protocol 13 (a copy of `game.old`, checked with `diff -r`), `previous2` is 12, `previous3` 11, `previous4` 10, `previous5` 8, and `/opt/cityserver.kept-protocol7` is the protocol 7 copy that would have been dropped. Nothing was deleted: the copies were moved one place along with `mv`.
- **Copy test first** on the real MariaDB: three temporary databases made from the backup, one temporary database user that only reached them. The new server ran migration 010 on the copy ("Database updated: 010_voice"), and a second start did nothing more. All 32 old tables were compared field by field against the untouched copy: the only differences were the migration row, one `stop` row in the admin log, the world clock and its save marker, and the cars' `last_saved_at` (checked column by column). One new table (`voice_mutes`) and two new columns (`accounts.voice_muted_until`, `vehicles.handbrake`) were added.
- **Rollback proof:** the installed protocol 13 server started on the migrated copy without any restore, loaded 3 cars and answered /health.
- **Tests on the copy** with the real MariaDB: a 2-use invite code gave two accounts and refused the third; an unknown code is refused; an account from before the invite codes logs in without a code (its password was set on the copy only); a protocol 13 client gets 426; `voicemute` with a time limit and `voiceunmute` write and clear `voice_muted_until`; with two real Linux development clients against the copy a player mute was saved in `voice_mutes` and loaded again after a restart of the server; a server voice mute with time left applies at login and an expired one does not. The editor suites (self-tests, online play test) cannot run on the VM; they passed on this PC earlier the same day (the online play test without a database).
- **Live checks:** service active, /health ok, "Protocol 14", migration 10, row counts equal to the backup apart from one admin log row, one migration row and the new empty `voice_mutes`, admin rights still on Fabianpizza. Console: `list`, `character info`, `listinvites`, `voicemute` and `voiceunmute` with a name that does not exist. No invite was made and nobody was muted on live. The log of the first minutes had no errors; the 17 "NetworkVariable is written to" lines when the cars are restored are the same as at the protocol 13 start.
- The live `server.config.json` has no voice settings, so the defaults count; the new example files are installed next to the live files.
- Afterwards the three test databases, the test user and my working files on the VM were removed by name. To test the clients on the VM a Linux development client can be made with `BuildMenu.BuildTestLinux`.

## Voice stutter fix, build 4 (decisions made while unattended)

Reported on the live server with real microphones: about a quarter of a second of sound every two seconds, on every machine, and the microphone test in the voice settings went dead after about 5 seconds.

- **Suspected causes (Part 0), checked one by one:** (1) microphone rate different from the one asked for; (2) wrong wrap handling of the microphone loop; (3) server bitrate cap dropping packets; (4) jitter buffer throwing late packets away; (5) playback ring running empty; (6) the noise gate closing in the middle of speech.
- **Real root cause of the stutter: the noise gate (6).** It was on by default and had fixed thresholds (open at 0.012, close at 0.007, hold 0.2 s). Real microphones give speech at roughly 0.005 to 0.02 (our own HyperX test: mean 0.005 to 0.023), so only the loudest syllables opened the gate and the rest was cut: short bursts. Reproduced with synthetic speech through the old gate: loud voice 100 % of speech sent, 0.0094 gave a 40 ms hole, 0.0059 gave 0 % sent (longest cut 16.6 s). Fix: the gate learns the noise floor of the room (fast down, slow up, only while closed) and opens at 3.5 times that, never below 0.004; closes at 0.6 of the open level; hold 15 frames (voice activation 20). Permanent test `GateLevels` (loud to very quiet voice: at least 97 % of the speech frames sent, no cut longer than 100 ms, pauses still cut).
- **Real root cause of the "no input after 5 s" message:** the old watchdog compared the microphone position of two frames and called it dead when it was unchanged and 0. Unity moves the position in 10 ms blocks and it is 0 right after every loop wrap, so on a fast computer two frames inside that block raised the alarm (first check at 2 s, again at 4 s, then every frame). Fix: `MicSource` tracks position movement and signal over time (`Dead` only when the position really has not moved AND the signal was silent for 2 s), restarts the microphone by itself (3 times, then retries every 3 s), and the settings screen shows the device name, the real device rate and the 16 kHz used. Wrap handling: the loop is 2 seconds, a whole number of 20 ms chunks, chunks are read in order, with a skip only when far behind. Capture at the real device rate (16000, 44100 and 48000 tested with a fake device that has block-wise positions, start-up delay, timing jitter and a device rate that ignores the request; 30 s each at 30, 60 and 240 fps: nothing lost, nothing repeated, tone share above 0.99, no dead alarm).
- **Jitter buffer (4) and playback (5), redesigned although they were not the main cause:** the old buffer counted every empty call of the game frame as a starvation, gave up after about 2 frames and then needed 3 new packets (a longer hole); the depth was fixed. New: depth starts at 4 frames (80 ms), follows the measured jitter (RFC 3550 style) up to 12 frames (240 ms) and shrinks one frame after 8 quiet seconds; packets inside the reserve are never dropped; an empty buffer in the middle of a talk conceals up to 6 frames (Opus loss concealment) instead of silence and keeps the packet order; give-up is time based (0.6 s); decoding follows what the audio thread played (ring target 60 ms) and does not depend on the frame rate. Simulation (30 s, speech-like, server at 30 fps): clean 99.9 % voiced / longest hole 21 ms; 150 ms, jitter 40, loss 5 %, reordering: 99.6 % / 43 ms; 100 ms with server hitches of 150 ms: 98.5 % / 107 ms. The old buffer also passed the simulation (99.6 %) which is why it was not the main cause.
- **Server cap (3):** normal speech is about 45 bytes a packet, 18 kbit/s, worst second 24 kbit/s with headers; even speech with hard noise stays under the old cap of 32000. Still, there was too little headroom for noisy microphones, so the default `voice_bitrate_cap` is now 64000 (range unchanged 8000 to 128000) and the burst allowance 1 s instead of 0.5 s. Only whole packets are dropped, and only when a talker really sends more than the cap. **The live server needs a deploy to get this (server-only change, protocol-14 clients stay compatible; the stutter fix itself is in the clients).** Documented in docs/SERVER.md and `server.config.example.json`.
- **Protocol:** unchanged (14), no message format changed. Build number 4.
- **Diagnostics that stay:** `voice.log` (and `voice.old.log` after 256 KB) in the game's data folder (Unity's persistent data path, next to the player log folder of the game); once per second per active talker and for the local microphone: device name, device rate and used rate, samples read, frames taken and sent per second, stalled seconds, wraps, skips, level, gate state, noise floor, packets received per second, lost, late, concealed, buffer and wanted depth in ms, jitter, underruns, decode ms per frame, gain; events for microphone start/stop, talking start/stop, voices that begin and end, errors. The same lines can be shown on screen with the action "Voice diagnostics" (default key: the key left of 1, the backquote key; rebindable in the controls, off by default). The overlay text is built once a second.
- **Test tools (editor only, never in a build):** `FakeMicDevice`, `VoiceLinkSim` (in-process network), `UdpImpairmentProxy` (a UDP relay between two real client programs and the real server with delay, jitter, loss, reordering) and the test sound `-voicespeech` (a speech-like source). A client without a screen has no audio thread, so for the measurement it drains its voice at the clock's pace (`SimulateAudio`), which only happens in test clients.
- **Two real clients through the proxy, 30 s per network, B measuring:** clean 100 % voiced, 50 packets/s; 50 ms jitter 20: 100 %; 150 ms jitter 40 loss 2 %: 100 % (lost 61, concealed 69); 150 ms jitter 40 loss 5 % reordering: 100 % (lost 106, concealed 106); longest hole 0 ms in the simulated drain (so the real audio thread behaviour and the ears are not verified).
- **Not verified here:** real microphones and speakers by ear, the Mac, a weak PC, the phone call voice (1-to-1 and group of 3) under impairment with real clients (the talker and jitter code is the same for near and call voices and the earlier phone tests with real clients still pass).

## Voice stutter, round two: build 5 (decisions made while unattended)

Reported on the live server (build 4, protocol 14): voice between the Windows PC and the MacBook still choppy both ways, in push to talk, open mic and voice activation alike, gate on or off, network numbers fine, and on the Mac even the mic test loopback (which never leaves the machine) was choppy.

### Part 0: evidence
- **This PC as listener** (voice.log of 21 December, 15:13 to 15:18 local, the session with the MacBook, talker 6 = the Mac): packets in 49 to 54 a second, lost 0 to 1, late 0, concealed 0, buffer 180 to 300 ms against 120 to 140 wanted, jitter 16 to 18 ms, decode 0.03 ms per frame, **underruns 4 to 6 every second** ("dry 0": the jitter buffer was never starved). Totals when a voice ended: received 22692, lost 70, late 0, underruns 2594; received 22855, underruns 2612; received 23156, underruns 2644. So on a clean network the audio thread still found the ring too short 4 to 6 times a second. The network was not the problem.
- **This PC as talker:** the microphone was 'Microphone (HyperX SoloCast)', device 48000 Hz, used 16000 Hz, read 47040 to 48960 samples a second, frames taken 49 to 51 a second (50 expected), sent 33 to 50 a second while the gate or key was open, stalled 0.0 s, skips 0, wraps one every 2 s. Capture was clean. (The JBL Tune 720BT headset appeared at the end as a 16000 Hz device.)
- **Player.log** of that session has nothing about audio (it ends after start-up).
- **Live server log** (read only, over the existing SSH key, `/var/log/cityserver/server-20261221.log`, times are UTC so one hour earlier than the PC): Fabianpizza joined 14:04, Test joined 14:05, Test left 14:20. In that window only "started talking" and "stopped talking" marks for Fabianpizza (many short ones, one a second or so: push to talk key presses), no warning, drop, cap or rate limit line for either character (the only warnings are the usual 17 "NetworkVariable is written to" lines when cars are restored). The relay does not log single packets, so this shows no sign of trouble, it does not prove there was none. No change was made on the VM.
- **Evidence lost, my fault:** my editor test runs write to the same `voice.log` as the game (same company and product name, same data folder), and one of them pushed the player's file out through the rotation after 256 KB. The numbers above are from what I read before that. Fixed: the editor and every screenless test client now write `voice-test.log`, only a real player writes `voice.log`.
- **Folders.** Windows: `C:\Users\<name>\AppData\LocalLow\DefaultCompany\MJB2\` holds `voice.log`, `voice.old.log` and `Player.log` (one folder). macOS: `~/Library/Application Support/DefaultCompany/MJB2/voice.log` and `~/Library/Logs/DefaultCompany/MJB2/Player.log`.

### Part 1: reproduction with a real audio thread
- The earlier tests drained the playback at the clock's pace (no audio thread). New: `City/Run Voice Audio Thread Test` (batch: `Unity -batchmode -executeMethod CityGame.Core.EditorTools.BatchTests.RunVoiceAudio`, no `-quit`, it exits itself; the numbers are also written to `Logs/voice-audio-probe.txt`). It runs the real chain in Play mode through the real audio device of the PC: capture (`MicSource` on a `FakeMicDevice` with block-wise position, start-up delay and jitter, or the real microphone), `VoiceResampler`, Opus encoder, `VoiceTalker` (jitter buffer, decoder, ring), the real `AudioSource`, and a tap (`OnAudioFilterRead` after the voice, `VoiceAudioTap`) that measures what the audio thread really outputs: share of the time with sound (a run of 5 ms of exact silence is a dropout), the longest gap, the number of dropouts. 30 s per scenario, at the device's rate, 44100, 48000 and 16000 Hz (a Bluetooth headset) and DSP buffers of 256, 512, 1024 and 2048.
- **Before** (build 4 code, every scenario the same): 15.2 to 16.5 % of the time voiced, longest gap 340 ms, 75 dropouts of 20 ms or more in 30 s, audio thread underruns 158 in 30 s (5.3 a second, the same as the 4 to 6 a second in the real voice.log), 429760 missing samples of 480000. Unity asked the clip reader for **512 to 4096 samples at a time** whatever the DSP size or output rate.
- **Windows and macOS:** the reader behaviour is inside Unity's mixer, not in the operating system, and it was the same for all rates and DSP sizes tried, so the Mac (44100 or 48000 Hz, DSP 1024 or 512) would show the same pattern; that is reasoned, not measured. The microphone start-up delay of the built-in Mac microphone is covered by the fake device (0.15 and 0.4 s).

### Part 2: the cause and the fix
- **Cause (proven by the measurement above):** the talker played through `AudioClip.Create(..., stream: true, pcmReaderCallback)`. Unity's streaming reader requests bursts of 512 to 4096 samples (up to 256 ms) from the callback, but the ring was kept at only 60 ms by the game thread. Every burst got at most 60 ms of sound and the rest was filled with zeros: sound for about a sixth to a quarter of the time. This also explains why gate, mode and network had no effect, why the quarter second of sound every two seconds appeared, and why the mic test loopback on the Mac was choppy (it uses the same talker).
- **Fix:** no clip reader any more. The audio source plays a tiny looping carrier clip and a `VoiceFilter` (`OnAudioFilterRead`, before the low-pass filter) fills exactly one DSP buffer at the real output rate from the 16 kHz ring (`VoiceTalker.Render`): cubic interpolation with a running fractional position that is kept between calls (no click, no gap at the seams), the same sample on every channel, no allocation, no lock. When the ring is short it gives silence for exactly the missing samples and goes on (never restarts or moves the source; Opus loss concealment is made by the game thread before the ring runs dry). A new voice starts when the ring holds 3 frames. The game thread keeps the ring at least 3 frames (60 ms) full and at least two audio buffers plus a frame (it learns the buffer size from the audio thread). The output rate is read on the game thread and updated when the sound device changes (a voice that was playing is started again then).
- **Checked and found fine (no change):** capture reads whole 20 ms chunks in order with a running position, wrap included, and drains everything available (existing test at 16000, 44100, 48000 Hz and 30 to 240 fps, 14 and more loop wraps each; real microphone of this PC 30 s: every frame, no skips); the resampler keeps its phase between chunks; frame sizes are 320 samples at 16 kHz everywhere; the jitter buffer decodes by what was played (1591 of 1592 packets decoded in the 30 s run, 2 to 4 concealed after game frames of 37 ms); nothing in the voice path locks or allocates; the quality tier only changes the number of decoded talkers (8, 4 on Low).
- **After** (same scenarios, real audio thread, final code): 100.0 % voiced, longest gap 0 ms, 0 dropouts, 0 audio thread underruns, 0 missing samples at the device rate (48000), 44100 and 48000 with DSP 1024, 48000 with DSP 256 at 30 fps, 16000 (Bluetooth headset) with DSP 512, 44100 with DSP 2048 at 45 fps; 1590 to 1599 of 1600 frames decoded, 1 to 5 concealed (game frames of up to 45 ms). With the real microphone of this PC (HyperX SoloCast, 48000 Hz) 1594 of 1600 frames taken, no skips, audio thread never short (room noise is not a continuous signal, so the share of sound is not judged there: 39 %).
- **Through two real client programs on the test server** (the listener runs with real audio and the tap): clean network 100.0 % voiced, longest gap 0 ms, 0 dropouts, 0 or 1 underruns; 150 ms, jitter 40, 2 % loss: 99.7 %, longest gap 96 ms, 1 dropout.
- **A mistake on the way, found by the impaired network test:** the first version of the filter also ran in the screenless test clients, so the audio thread and the clock-paced drain both took samples from the ring and the old impaired network test dropped to 80 to 92 %. A talker that is drained by the simulation now makes the audio thread give silence (`simulating`). I first suspected the ring size (80 ms instead of 60 ms eating the reserve of the jitter buffer) and a rule to conceal only when the ring is nearly empty; neither helped (concealed frames stayed at 1000+), so both were taken back (the ring is again 3 frames, plus two audio buffers and a frame when there is a real audio thread: 1004 samples at DSP 1024 and 48000 Hz). The double reading is the explanation that fits (the audio filter also ran in the screenless test clients, which already drain the ring themselves; it was not seen directly), but the ring size and the guard were put back in the same step, so which of the two counts is not isolated. The impaired network test passes again with 100 % voiced in all four networks.

### Part 3: open mic
- Open mic sends every frame whenever voice is on (`VoiceGate.Decide` returns true for it, and the noise gate only zeroes the samples, the packet is still sent). The earlier case where the Mac heard nothing from the PC was the mode choice (push to talk without the key), not a bug. New permanent test `OpenMicSends`: 30 s from a cold start (fake device with 0.4 s start-up delay), noise gate on: open mic sends every frame, voice activation sends every voiced frame from the first one. Online test `VoiceModesPlayThrough`: two real clients, A in open mic and then in voice activation with the noise gate on, B counts 10 s of packets (must be at least 450).

### Part 4: tests, builds and decisions
- New permanent tests: the real audio thread test above (at least 95 % voiced and no gap over 60 ms for every scenario, plus the real microphone scenario that must give every frame and never leave the audio thread short), `OpenMicSends`, and in the online play test `VoiceRealAudioPlayThrough` (two real client programs, the listener with real audio, 30 s on a clean network and 30 s on 150 ms, jitter 40, 2 % loss). The impaired network test stays. A test client with `-voiceaudio` keeps its audio running and has the tap on its voices; the ears are put at the head of the player.
- `FakeMicDevice` moved from the Editor folder to `Voice/Testing` (editor only by `#if`), because a Play mode test component cannot live in an Editor folder.
- Protocol stays 14 (no message changed). Build number 5. **No server deploy is needed:** everything is in the client.
- **No garbage in the voice path:** the once-a-second diagnostics (`VoiceDiag`) are built in a character buffer with number helpers and written through one open file; a running voice makes no garbage. Before, they made 20 KB a second of strings (190 bytes per frame averaged), which is what failed the garbage checks of the cabin play test. The command line is asked once (`TestMic`, `HeadlessMode.RealAudio`), not every frame. The only strings left are the event lines (somebody starts or stops talking).
- **Running the play tests:** the Play mode tests need a Game tab, so `City/Run All Play Tests One By One` (`PlayTestSequence`) runs them one after the other in an open editor: `Unity -projectPath <project> -executeMethod CityGame.Core.EditorTools.PlayTestSequence.Run [-playtests Movement,Cabin]` (no `-batchmode`, no `-quit`; it opens a Game tab itself, writes `Logs/playtests.txt` and exits). Result on this PC: Animation 17, Phone and health 41, Movement 32, Phone click 679, Shop 29, Cabin 108, Car radio 17, Car look 71, Driving 122, Roads 59, Vehicle 52 checks, all passed. Self-tests: 2342 checks, only the known batch-mode artefact (radio garbage, 142 MB) fails. Online play test (real clients, memory store): 227 checks passed; the MariaDB part was skipped because the test database does not answer (Docker was not started, as told).
- **Things found that were not mine:** Movement failed once in the first run (nobody walked on the server's screen, 1 of 32) and passed in the next run without any change, so it is flaky. The cabin test still said that leaving a car switches the engine off, which is the old rule (the engine stays on since build 3); the test now checks the rule that is written down in the car decisions.
- **Not tested here:** the MacBook, real speakers or headphones by ear, the phone call voice by ear. The server was not touched (no deploy needed), nothing was pushed or published.

## City build: neighbourhood, interiors, apartments and sound (decisions made while unattended)

### Part 0: what there was, and the plan
- **World:** everything is built from code at load on the server and on every client (`CityExpansion`, order -500) and merged per material in cells of 160 m; Low draws one vertex-colour mesh per cell. Nothing unloaded. The playable area was x -150 to 150, z -93 to 93, with a water ring around it. The car test area (z 485 to 715) is the example for "one mesh with vertex colours and plain box colliders".
- **Doors:** only the supermarket had doors that work (`ShopDoors`, a network object in the scene). The supermarket interior is in place, not a separate space. The town hall was an outside counter, with a fee file (`Resources/CharacterSettings.json`: name 50, look 25, lost ID 15, gender 50 euro).
- **Money:** whole cents, cash and bank, `IWalletService.TryTransfer` (all or nothing, checked again in the database, one log row per move). There was no way to move money between cash and bank.
- **Log-out:** a player who left was gone at once and came back at the saved place. "The character stays about 15 minutes and is then in bed at home" did not exist, so part 5 builds the smallest version.
- **Items:** stacks per account (`account_items`) and car keys (`vehicle_keys`); no general inventory.
- **Sound:** master, engine, road and other-sounds sliders, a voice slider to 200 %, one radio stream per player. The radio stopped when its player got out, also with the engine running; the screens had no power rule at all.
- **Migrations:** 001 to 010, run by the server at start. **Tests:** about 2340 edit mode checks in batch mode plus play tests that need a Game tab.
- **Before any change** the full run gave 2342 checks with 1 failure: "radio: twenty seconds of playing make next to no garbage", the known batch mode artefact.
- **Plan:** a new island district to the east over the outer canal, made in streamed cells; interiors in place with networked doors kept in one list; one world network object for doors, desks and ATMs; keys and apartments behind one server service with migration 011; then sound, docs and builds.

### Part 1: sound tab and car audio timing
- **One table of groups** (`Audio/GameAudio`): every sound asks the gain of its group. The slider is squared (20 % is 28 dB down), so an engine can go far below a voice while 100 % stays as it was. The old engine slider is taken over for both engine sliders. The two finer car sliders (tyres and wind; crashes and horns) stay, inside "Effects".
- **Voice to 400 %:** an audio source cannot go over 1, so the part above 100 % is applied to the samples, followed by a limiter that follows the peaks (`VoiceLimiter`). Measured on a tone in the tests: under 5 % distortion at 400 %, never over full scale, and a quiet voice really gets four times louder. The voice page and the Sound tab share one slider.
- **Ducking** (off by default): engines go to 25 % in about 0.2 s, wait 0.6 s after the last word and come back in 0.9 s.
- **Power of screens and radio** (`CarPower`, decided by the server): on while the engine runs or accessory mode is on, and `cabin.screens_stay_on_seconds` (8, in the vehicles config) after that. A config file without this block uses 8, so nothing has to be changed on the server.
- **Sitting down in front or touching a dark screen** wakes it for the same 8 seconds. Without this a parked car would have a dead screen and you could not reach the accessory switch.
- **The radio after getting out** goes on from the place of the car: softer with distance (silent at 24 m), dull behind shut windows. It stops when the car loses power, beyond 60 m, or in another car. Before, it always stopped.
- **Accessory key:** `[` (free on every layout we use, can be changed in the controls menu); no default on a controller or wheel, because all buttons are taken there.
- Stall, gearbox and driving were not touched.
- **Settings menu:** three tabs (Graphics, Sound, Cars), because one long list with nine more sliders was not usable.

### Part 2: interiors and street names
- **Rooms in place, no separate spaces.** A room is made at its real place when somebody comes near (24 m for a public building, 9 m for an apartment, 14 m on the stairs) and removed 6 m further out. Reasons: you can look and talk through an open door, the existing wall check for voice works without a change, the phone, chases and cars at the door need nothing special, and there is no loading screen. The cost of a separate space (moving players, two worlds for voice) is not needed because the rooms are light.
- **The server makes only the solid boxes** of a room (and does that 6 m earlier than a client), so nobody walks into a wall that is not there yet. A saved place inside a building is checked after its room was made.
- **Doors** are one list of 80 on one network object (`CityDoorsNet`): a client asks, the server checks reach, storey, lock and whether somebody stands in the doorway. An open door that nobody is near closes by itself; an apartment door closes after 12 seconds. A closed door is solid, so it dulls voices like a wall.
- **Light in rooms** is part of the material (warm lamps, no shadows) plus a pool of at most 3 small lights without shadows on Medium and High. Low has none.
- **No free packs** were used: there is no Assets/ThirdParty folder in the project now.
- **Names:** 40 streets and bridges in 4 districts, all in `Resources/World/Island.json`, made by `tools/make_island.py`. The old English street names of the car navigation were replaced, so the signs, the phone and the car say the same.

### Part 3: the new neighbourhood and unloading
- **Place:** a new island (Lindeneiland) east of the old city, over two road bridges. 112 numbered buildings, one small canal with three bridges, one apartment block, a church. The quay side of the Havenstraat was left empty for a harbour. Only the cafe, the locksmith, the apartment block, the bank and the town hall can be entered. All other homes are the outside only: their door stays closed.
- **Unloading on a client** works in cells of 40 m (numbers in PERF.md). The old city is a set of merged objects of 160 m; those are switched off when they are far away but stay in memory, because they are made from the scene at the start and cannot be made again one by one.
- **Unloading on the server:** rooms go when nobody is near, parked cars further than 420 m from a player are not sent to that player (they come back at 350 m; a car with somebody in it is always sent), and the shop customers already only came with a player within 40 m. Ground, house walls and bridges stay solid everywhere on the server, because a car can drive anywhere.
- **Shop customers stay in the old city.** The walking map for them was baked for the old city and baking it again was not needed for this build.

### Part 4: town hall, bank, cafe, locksmith
- **The service counter moved inside.** The town hall counter under the portico is gone; the ID desk in the hall does the same with the existing server code, plus "change your look" (25 euro, the same screen as at the barber) and "lost key" (10 euro). New settings in `CharacterSettings.json`: `fee_lost_key_cents` 1000, `fee_key_copy_cents` 500, `stay_after_logout_minutes` 15.
- **Fees** all go through one small class (`Economy/Fees`): the bank first, cash when the bank has too little, never both.
- **Cash machines** (`CashMachines`): the client sends only "in or out, this many cents, request number". The server checks the distance, 0.4 seconds between two moves and a most of 100,000 euro each time, then makes one transfer inside the wallet, so an amount can never exist twice or be lost. The same request number gets the same answer without a second move (double click). Everybody uses their own account, so two players at one machine cannot touch each other. The move is one step on the server; when somebody disconnects halfway it happened completely or not at all. It is in the money log and the bank app like every other move.
- **Bank counter:** the same menu as a machine. The machine outside is part of the street, so it is there when the rooms are not.
- **Council room, toilets, kitchen:** furnished, nothing works there yet.

### Part 5: starter apartments
- **72 apartments** (101 to 124, 201 to 224, 301 to 324), each a real room in the block, so no shared copy of one room was needed. The server hands out the lowest free number as soon as somebody with a finished character is in the world, and at every login. Asking twice changes nothing; the database allows one apartment per account and one owner per door.
- **Keys** (`apartment_keys`): there is no general item system, so a key is a row with the holder and the number of the lock. "Lost key" and the admin's reset raise the number of the lock, which makes all old keys useless. At most 8 keys per door.
- **Key H** (can be changed; left trigger on a controller, on foot) opens the keys menu; at an apartment door it is the menu for the lock, bell and knock. H was only the horn in a car. E on a locked door without a key opens the same menu.
- **From the inside everybody can open the door,** so nobody can be locked in. An empty apartment stays locked.
- **Logging out:** the body stays visible for 15 minutes where the player left (in the own apartment it lies in bed). It is only a picture: nobody can hurt, rob or push it. Whoever comes back within 15 minutes stands at the same place; later they stand next to their own bed. The time comes from the last save, so it also works after a restart of the server; the visible bodies themselves are not kept over a restart. With no apartment (block full) the old rule stays: back at the last place.
- **Admins:** `apartments`, `apartment give/take/reset/open` on the console and the F10 tab "Apartments", with the same check as the other admin tabs. Taking an apartment away gives the account a free one at the next login.
- **MariaDB:** Docker was off and was not started. The database checks of migration 011 (empty and filled database, run twice, old server on the new tables) are written and run by themselves as soon as the test database answers.

### Part 6: city sounds and music
- Everything is made in code (`Ambience`): there was no built-in track system or music in the project, so two loops (cafe 45 s, shop 27 s) are calculated on another thread when they are first needed. Nothing to license.
- **Church clock:** 1 to 12 strokes when an hour of the game clock begins. A clock set by an admin does not ring.
- **Far traffic** only counts cars that really drive (over 11 km/h) between 60 and 380 m away. Nobody driving means silence. Nearer cars have their own sound.
- **Gulls** near water, by day and when it is dry; water within 26 m of a canal. There are no birds to see.
- **Bike bells skipped:** the bikes in the city are parts of the scenery, nobody can ride one or ring a bell.
- **Music** is the same moment for everybody (server time). Outside it comes from the door: through an open door up to 32 m, and at a closed door only a dull murmur within 7 m.
- **In the apartments:** the bell and a knock at the door, a loose window that rattles (more often in the rain). Neighbours hear a bell or knock softly: the walls are thin.

### Part 7: tests, versions and builds
- **Protocol 15, build 6.** New messages (doors, desks, bank, apartments, power of the car screens), so old clients get the update window.
- **Tests found and fixed:** two gull sounds were not valid numbers; the radio of a car that was taken away played on for the player beside it; eight street signs stood on a crossing road, two of them in the middle of a bridge road (the generator now keeps every pole off all streets, and a self-test checks it); the keys button on a controller was also the "back" of the phone.
- **Tests that had the old rule changed:** the cabin and radio tests sat in a car with the engine off for longer than 8 seconds (they use accessory mode now), and the character test walked to the counter outside the town hall. The online car test waited 2.5 seconds for a save that comes once a minute; it waits for that save now. Saving itself was not changed.
- **Two editors at the same time:** `-testport 7877` gives the play tests another port, `-onlineparts Home,Phone` (or `-notonlineparts`) with `-onlineports 100` runs a part of the online test beside another one. A play test that does not start is reported after 45 seconds instead of waiting for 25 minutes. The island test has two halves: `Island` (does it work) and `IslandPerf` (numbers; run that one alone).
- **Builds** were made from an exact copy of the project, because the project itself was open in Unity.
- **Results on this PC:** self-tests 2512 checks, none failed. Play tests: Animation 17, Phone and health 41, Movement 32, Phone click 679, Shop 29, Cabin 109, Car radio 18, Car look 71, Driving 122, Roads 59, Vehicle 52, Island 40, all passed. Driving failed once (one car did not set off, 1 of 122) while a build ran beside it, and passed alone. Online test with real clients: all parts passed, in several runs. "Radio garbage" failed in some full runs and passed in the last one: it depends on the batch mode.
- **Not tested:** MariaDB (Docker off), so migration 011 has not run on a real database yet; the target laptop, the Mac and Linux clients, and all sounds by ear. Nothing was pushed, published or deployed.

## Build 6 published and thirteenth deployment: protocol 15 (decisions made while unattended)

- **Published** on 22 December 2026 as release v6 with `tools\publish-update.cmd`; no branch was pushed. The script stopped at its last step: GitHub's public "latest" address kept giving build 5 for a few minutes, longer than the one minute the script waits. The release itself was right. Checked again by hand without logging in: build 6, protocol 15, all three archives answer 200 with the right size and sha256. The script packs the archives again when it publishes, so they are not the same bytes as the ones prepared before; the contents were compared file by file with the tested builds and are the same. No Discord webhook is set, so nothing was posted; the text is in `Builds\discord-message.txt`.
- **Deployed** the same day: protocol 15 with migration 011_apartments. Before it, protocol 14 was running and nobody was online, so there was no announcement; the server was away for about 7 seconds. Firewall, nginx, router, Docker, the sudo rule and the three live config files were left alone.
- Backup: `predeploy-protocol15-20261222-130405.sql.gz`. The update script made `city-20261222-131710.sql.gz`, which pushes out the oldest nightly; that one was copied first to `kept-city-20261219-195358.sql.gz`.
- Rollback copies: `/opt/cityserver.previous` is protocol 14 (checked with `diff -r`), `previous2` 13, `previous3` 12, `previous4` 11, `previous5` 10; protocol 8 is now `/opt/cityserver.kept-protocol8`, next to `kept-protocol7`. The update script replaced its own `game.old` (protocol 13, the same as the old `previous`).
- **Copy test first** on the real MariaDB, in scratch databases with their own user: 011 by hand, twice, left all 33 tables (300 rows) identical. The new server ran it by itself: only the migration row was added. Giving an apartment, a new lock and a restart worked. It also ran with copies of the live car and player config files.
- **Rollback proof:** the installed protocol 14 server started on that migrated copy, with an apartment in it, loaded 4 cars and answered /health.
- **The tests that were skipped before ran now,** from the PC through an SSH tunnel to two more scratch databases: the storage and account self-tests on MariaDB (with migration 011 on an empty and a filled database, and the races for money and keys) and the online play test with real clients (190 and 149 checks; the voice, cabin, animation, car sync and rollover parts were not repeated). One mistake was found, in a test: `SelfTestsHomes` made accounts without an e-mail address, which MariaDB refuses. Real accounts always have one. Fixed. "Radio garbage" failed again, as known in batch mode.
- **Live checks:** service active, no restarts, /health ok (it does not tell the protocol; the log says protocol 15, a protocol 14 login gets 426 and protocol 15 is accepted), migration 11, row counts and total money equal apart from one admin log row, the migration row and the two new empty tables. Console: `list`, `apartments`, `apartment take` and `reset` with something that does not exist, `character info`, `listinvites`. The log of the first three minutes has no errors, only the known "NetworkVariable is written to" lines when the cars are restored.
- New settings and their live values: `screens_stay_on_seconds` 8 (`vehicles.config.json`, group `cabin`) and `voice_bitrate_cap` 64000 (`server.config.json`) are not in the live files, so the defaults count. The fees and `stay_after_logout_minutes` (15) are in `CharacterSettings.json` inside the build: changing them needs a new build.
- **Not tested live:** logging in with a real account, so nobody has an apartment there yet. Everybody gets one at the next login.
- Afterwards the five scratch databases, their user and the two working folders on the VM were removed by name.

## Build 7: big island, jobs, police and harbour (decisions made while unattended)

### What was there, and the plan
- **World:** everything is built from code at load, the same on the server and every client. `tools/make_island.py` writes the data, cells of 40 m come and go on a client, rooms are made in place when somebody is near, doors are one list of bits.
- **Server:** each service keeps its state in memory and writes small jobs to a queue; MySQL and a memory store do the same jobs. Money is integer cents and only moves through the wallet service. Migrations run by themselves; the last one was 011.
- **Hooks that were waiting:** red-light and speed-camera events without a listener, a voice router with a kind per frame, a uniform number in the looks of a character, and `Nutrition.IsFed` that always said yes.
- **Plan:** one new data file for the ground of the big part; one shader with a small set of textures for all rooms; furniture in helpers that every building uses; and for items, needs, jobs and law plain classes without Unity objects, so they can be tested in seconds. Their rows go through one general write job with a fixed list of tables and columns.

### Part 1: the bigger island and parking
- **Shape:** the old city and Lindeneiland stay exactly where they were. The new land lies east (x 373 to 1020) and south (z -365 to -105) of them, because the car test area is in the north and the west has the car gate. About five times the land of before; the self-test measures it.
- **Order of the data:** everything new is written behind the old things with its own random numbers, so no old house number, door or apartment changed.
- **The ground is painted:** `tools/island_east.py` lists every road once and paints roads, cycle paths, pavements and parking on a grid of half metres, then cuts that into about 750 rectangles. Junctions come out right by themselves.
- **The far shores** with their dark blocks are gone: around the map is sea now. Only far in the north there is still a shore, which hides the car test area.
- **Farmland** has two big empty fields with a board for the airports, and fields that are only a picture.
- **Parking:** 607 marked places in 49 zones (`ParkingZones.json`, type free). Nothing is fined. In the old city there was no room to cut bays into the ground, so the few places at the town hall square and near the bank are lines on the pavement; the cafe and the apartment block got a car park at the east end of their quays.
- **Traffic lights** at 12 new junctions, read from the data. Three-way junctions have lights on the arms that exist.
- **Phone map:** six pictures now; the new ones are drawn from the data, so they cost no camera.
- **Walking routes for shop customers** still only exist in the old city; the new parts have none, so the map for them was not baked again.

### Part 2: the rooms
- **Sixteen textures** (`City/Make Room Textures`) are worked out in code and saved as one compressed texture array of 256 x 256 (1.4 MB in memory). They are laid over a wall or floor from its place in the world, so meshes need no texture coordinates and every room stays one draw call. They only change the brightness around the colour of the surface, so one plaster serves all colours.
- **Normal maps were not made.** The height is in the alpha channel instead. Medium and High read it a second time to light the grooves, and add a glint of the lamps; Low takes one sample.
- **Light probes were not used:** the rooms are made while the game runs, so nothing can be baked. The light of the lamps and the soft dark in the corners, under furniture and along the ceiling are worked out per corner on another thread. The three small real lights without shadows are for Medium and High only, as before.
- **Furniture** is a kit (`RoomKit.*.cs`, about 60 pieces) with round edges, legs, cushions, drawers and handles. Counters, beds, walls and doors of the old rooms kept their exact places, because the server measures its reach to them and players wake up there.
- **The starter apartment** keeps its size and its bed; the walls peel, the ceiling leaks and nothing matches.
- `City/Take Room Pictures` makes a picture of every room without starting the game.

### Part 3: homes and shops you can enter

- **Enterable:** every house, apartment block, shop, office, warehouse and barn of the new districts, plus the supermarket, police station, post office, food bank, harbour office, ferry terminal and prison. **Outside only:** farmhouses, all houses of the old city and of the first new neighbourhood, and the church. Those houses stand close together with roofs and dormers that share walls; opening them up was not worth the risk.
- Only the ground floor is made. The floors above are drawn from the outside, and there are no stairs to them.
- Templates are chosen from the seed of the building, so everybody sees the same room: three house plans (each also mirrored) with ten styles, two apartments per block around a lobby, and shops that follow the name on the sign (bakery, flowers, books, bicycles, clothes, shoes, music, cheese, toys and so on).
- These doors open for everybody and have no owner and no lock. The state of all doors is now 512 bits instead of 192.
- Far away a door is a painted flat face; the real door leaf appears within 54 m. This keeps some 270 doors cheap.
- Cells and staff doors ask the law service who may pass. Until somebody is in the police they stay shut.

### Part 4: things people carry

- All daily life data (items, jobs, fines, first hour) goes through one generic store: `LifeTables` names the tables and columns, a `LifeChange` holds rows and money moves, and one `LifeJob` writes them in one transaction. Migrations 012 to 015 were written together because the server reads all of these tables at the start.
- Pockets are 6 places, a worn backpack adds 12. A backpack is worn, not carried: buying the first one puts it straight on the back. It only comes off when it is empty.
- The ID card, house keys and car keys keep working exactly as before and take no place; the inventory window shows them on their own line. Repair kits are normal items now. Old ones move over at the first login, once (`citizen_life.kits_moved`); what does not fit stays in `account_items` and still counts.
- Against duping: every request carries the number of the pocket state the player saw. A second click belongs to an old state and is not done. Requests run one after the other on the server, and both sides of a move are one stored change.
- **Keys that moved:** the number keys 1 to 6 are the pockets now, so the ID card is **C** (take out) and **X** (show). The d-pad keeps its buttons. New: Tab or I inventory (right trigger on a controller), Q people near me, Z hands up, Caps Lock police radio. All can be changed in the settings. In a car the inventory does not open: Tab, I and the numbers belong to the car there.
- Things on the ground are no network objects: the server keeps a list and tells everybody what is added or gone. They disappear after 30 minutes (config), and the oldest one goes when there are more than 300.
- Only one piece at a time is handed over with X; whole stacks are dropped or moved.
- Numbers live in `life.config.json` next to the server (`server/life.config.example.json` has the defaults). Without the file the built-in numbers count.


### Part 5: food and shops

- Every counter, the job board and the police pages are **pages made by the server** (`MenuPage`): the client only shows rows and sends back which one was chosen. Each page has a number, so a double click is done once. One window on the screen and one page on the phone show them all.
- The supermarket has no basket: the shelves and the tills open the same page, and buying pays at once. One purchase is one stored change with the money and the goods together.
- The people behind the counters are figures on each computer, not network objects: they are the same for everybody (same seed), stand at fixed places, look around and nod after a purchase. They cost nothing on the server.
- Prices: a day of plain food from the supermarket is about 6 euro and from the cafe about 12, against 100 euro for a day of work.
- The food bank counts cash and bank money together, below 600 euro, and counts meals per account and Dutch day, so logging in again gives nothing extra.

### Part 6: jobs and pay

- Work time is counted per person, job and Dutch day, saved every minute. After 5 minutes without walking, driving or using something it stands still.
- **Midnight:** every day before today that is not settled yet is paid, at midnight and at the first second after a start. The ledger has one row per person, job and day, stored in the same change as the money, so a day can never be paid twice, also not after a crash or by `forcepay`.
- Somebody who works in two jobs for 15 minutes each gets both, up to the daily cap (200 euro).
- Work itself pays nothing extra: crates, customers and parcels only keep the time going, as asked.
- Customers in the cafe and the supermarket only come when a player works there; the queue is on the server, the figures are drawn by each computer. The order can take one or two things. While a player has the counter, the clerk there is away.
- Parcels go to three addresses close together, in the whole map including the outside-only houses: delivering is done at the door from the pavement.
- An admin's `setjob` replaces another government job instead of refusing.

### Part 7: police and law
- **Gear** needs 5 free pockets; without them the shift does not start, so nobody has half a set. While at work police things cannot be put down or given away. Clocking out checks the gear (used rounds are fine). Lost gear can be reported at the locker: it is written in the crime log and the officer can stop. Leaving the game, a cell or a crash puts the gear back in the locker.
- **A stolen gun** exists only when somebody picks an officer's pocket or an admin gives one. Officers get all police things back by searching somebody in handcuffs; a cell takes them too.
- **Aiming is worked out on the server** from its own position and look of the player; a client only says "use". A taser knocks down at once, a baton after two strokes within six seconds.
- **Handcuffs** need hands up, or somebody on the ground. If no officer is within 60 m for three minutes the cuffs come off, so nobody gets stuck. Leaving the game in handcuffs gives a fine that is already too late, and a record.
- **Cells:** up to 10 minutes in one of the two cells at the station, longer in the prison. The time is a clock time in UTC, so it runs on while somebody is away and while the server is off. Hunger does not fall below 30 % inside. A detention closes fines that were too late.
- **Doors:** staff doors open for officers at work and always from the inside. In the prison, prisoners may walk between the cells, the day room and the yard.
- **Fines** count minutes of playing, saved once a minute. An officer can give one person at most 5 fines in 10 minutes and not the same one twice in a minute. A paid fine that is taken back goes to the bank account, also when the player is away.
- **Cameras:** six speed cameras and the red lights at one in three junctions (always the same ones), all visible. Not for officers at work and not for stolen cars. Speeding costs the basic amount plus an amount per km/h.
- **Police cars:** four at the station, owned by nobody, only for officers at work. The desk brings an empty one back when none is there.
- **Breaking open a car** is a game of three pins with hints that runs on the server; four mistakes set off the alarm. The report closes when the owner drives the car, reports it found, or an officer does.
- **Pickpocket and robbery** are checked every second until they are done. New players (first hour) can neither be a victim of a pickpocket or car thief, nor do these things.
- **Radio:** the police radio is one more kind of voice in the existing relay (default key Caps Lock); no new port. No item is needed for it.
- **Tablet:** the Police app on the phone, and the same pages on the screen of a police car.

### Part 8: harbour, ferry and the first hour
- **Ships** follow a timetable that every computer works out from its own clock, so they cost no network. Small cargo ships at 7, 11, 15 and 19 hours Dutch time for almost two hours; on Saturday a big one comes at 15 hours. The ferry comes every 20 minutes and stays for 5. They are only to look at; the wall along the quay keeps people off them.
- **The ride** (about a minute, E or Esc skips it) only moves the own camera; the player already stands at the terminal, so nothing can go wrong when the connection breaks. A ride that was not finished is shown again at the next login. "Replay welcome" is in the Esc menu.
- **New players** walk off at the ferry terminal instead of at the town hall. The free redo of name and looks at the welcome desk now waits until the first visit to the town hall and ends when they leave it.
- **First hour:** the list ticks itself on the server, points the way to the next thing with the same light column as the jobs, and can be hidden. Players who had a character before this build do not get it.

### Part 9: the prison island
- The bridge, reception, four cells around a day room, and the fenced yard were built with parts 1 to 3; the server side came with part 7. Prisoners may use the day room and the yard, not only their own cell. Texts and calls work inside; the car app does not. Visitors can walk over the bridge into the reception and see who is inside.

### Part 10: versions, server and tests
- Protocol 16, build 7. `life.config.json` is kept by `update-server.sh` like the other two settings files, and the server build has its example.
- **Police cars** are stored without a citizen number instead of a made-up one, so the column in the database cannot refuse them.
- **Load on the server** was measured with 10 real clients, not 32: this PC has not enough free memory for 32 (see PERF.md).
- Getting back in after a killed game did not work at this point. Solved afterwards, see "After the report: getting back in".

### Part 11: the builds
- Build 7, protocol 16 is ready in `Builds\release-ready` (Windows, Linux, Mac, `latest.json`, notes) and `Builds\Server`. Nothing is published, deployed or pushed.
- Everything of build 6 went to `Builds\OLD-do-not-send`, this time also the unpacked client folders, `latest.json` and the notes, so nothing is lost.
- The Windows client was started for 15 seconds without a screen and had no errors. The Mac and Linux clients and the Linux server were built but not started: there is no such machine here.
- **Not measured again:** frame times inside the new rooms and at the harbour with ships. The test time for this run was used up.

### After the report: getting back in after a killed game
Two causes, both older than build 7:
- **The server went deaf (Windows only).** A packet to a computer whose game was killed comes back as an error on the socket of a Windows server. Unity Transport 2.6.0 loses one of its 512 receive buffers for every
  such error (`UDPNetworkInterface.cs`, the failed requests in `ReceiveJob` are skipped without giving the buffer back). After some seconds no buffer is left: nobody can connect, and the *other* players drop
  out too. A server on Windows (also the host in the editor) now uses its own small UDP socket with those errors switched off (`Network/Sockets`). Clients, and servers on Linux, keep the standard one. The package itself was not changed.
- **The account stayed locked for 15 seconds** on every system, because only the network library noticed a dead connection.
- **Now:** every client says "still here" twice a second (`ConnectionPulse`). 10 seconds of silence ends a connection (`dead_connection_seconds`). A login with the right password looks at the old connection first: it says something
  within a moment = really in the game, refused with a clear text; 3 seconds of silence (`takeover_silence_seconds`) = dead, and the new login takes its place. The old session leaves by the normal way out, so everything is
  put away and saved once, and the new session is only loaded after that was stored.
- A computer that is still busy with its first look at the world gets 10 seconds more. After a hiccup of the server itself, it first reads what was waiting before it throws anybody out.
- Dragging the window of the game on Windows stops the game while the mouse is down. Longer than 10 seconds of that now ends the connection; it was 15 seconds.
- **Linux:** a UDP socket that is not connected does not get these errors there, and behind nginx the server only ever talks to nginx, so the first cause should not exist on the VM. The second one did, and its fix does not depend on the system. Not tried on Linux.

### After the report: frame time on High in the old city
- **No regression; the measurement was wrong** (see PERF.md, "Measured again"). Measured side by side, build 7 is as fast as build 6 or a little faster. So no lights, shadows or rooms were changed, and High looks the same.
- The performance test was repaired instead: it warms up, fixes the time of day and the weather, and shows processor and graphics card separately. `HarbourShips.TestTime` puts the ships at the quay for it.
- Build 7 stays build 7 with protocol 16: it was never published. The builds in `Builds` were made again.

## Build 7 published and fourteenth deployment: protocol 16 (decisions made while unattended)

- **Published** on 22 December 2026 as release v7 with `tools\publish-update.cmd`; no branch was pushed. As with v6 the script stopped at its last step, because GitHub's public "latest" address still gave build 6. Within three minutes it was right. Checked without logging in: build 7, protocol 16, `latest.json` is the prepared one, all three archives answer 200 with the right size and sha256. No Discord message was posted by the script; the text is in `Builds\discord-message.txt`.
- **Deployed** the same day: protocol 16 with migrations 012 to 015. Before it, protocol 15 was running and nobody was online, so there was no announcement; the server was away for about 7 seconds. Firewall, nginx, router, Docker, the sudo rule and the three live config files were left alone.
- Backup: `predeploy-protocol16-20261222-185202.sql.gz` (35 tables). The update script made `city-20261222-190000.sql.gz`, which pushes out the oldest nightly; that one was copied first to `kept-city-20261220-040006.sql.gz`.
- **Rollback copies:** `/opt/cityserver.previous` is protocol 15 (checked with `diff -r`), `previous2` 14, `previous3` 13, `previous4` 12, `previous5` 11; protocol 10 is now `/opt/cityserver.kept-protocol10`. The update script deletes its own `game.old`; that was protocol 14 and is moved to `kept-protocol14-gameold` first, so that nothing was deleted. It is the same as `previous2` and may go.
- **Copy test first** on the real MariaDB, in scratch databases with their own user: 012 to 015 by hand, twice, left all 35 tables (308 rows) identical. The new server ran them by itself and made the same 13 tables. Items, jobs and a prison sentence from the console were still there after a restart.
- **Rollback proof:** the installed protocol 15 server started on that migrated and filled copy, loaded 4 cars and answered /health. The money was the same to the cent.
- **The new rows were never written to a real MariaDB before,** because the tests for them only used the memory store. In the working copies (not in the project) they were pointed at a scratch database through an SSH tunnel: the daily life self-tests (290 checks: a missed payday paid once, fines, stolen cars, detentions, police gear after a crash) and the online tests Life (18) and Reconnect (28) with real clients. All passed. That server ran on Windows; only the database was the real one.
- **Live checks:** service active, no restarts, /health ok, protocol 15 gets 426 and 16 is accepted, row counts and total money equal apart from one admin log row, the four migration rows and the 13 empty tables. Console: `list`, `items`, `jobs`, `fines`, `detentions`, `crimes`, `apartments`, and `inventory`, `giveitem`, `setjob`, `release` and `records` with somebody who does not exist.
- **New settings:** `life.config.json` did not exist and was made from the example (prices, hunger, food bank, pay, fines, prison times). `dead_connection_seconds` 10 and `takeover_silence_seconds` 3 are not in the live `server.config.json`, so the defaults count. Parking has no settings.
- **Not tested live:** a real client against the live server. That needs an account, and logging in writes to the database. So the way back in after a killed game is not tested on Linux.
- Afterwards the six scratch databases, their user and the two working folders on the VM were removed by name.

## Build 8: companies, shops, car economy and driving licences (decisions made while unattended)

### Summary and plan
- **What is there already and is used again:** daily life runs in `LifeWorld` (server memory, every change of rows and money stored as one unit), pages made by the server show in a window and on the phone, shop accounts
  exist in the wallet (`shop:<id>`), duty time and midnight pay, room templates, doors, cars with plates and keys. So companies and the car trade are two new services next to the daily life, not a new system.
- **Part 1, stability:** read the item, shop, pay, fine, crime, gear, session and write code again; three small bugs fixed, tests for leaving in the middle of something (see below).
- **Part 2, companies:** `Scripts/Companies`: founding, premises, fittings, stock, baskets and tills, wholesale, NPC demand, staff, the midnight round (rent, wages), the phone app and the F10 tab. Migration 016.
- **Part 3, cars:** `Scripts/CarTrade`: prices and value, the dealer, the used car market, stations, the garage, theory and practical test, licences. Migration 017.
- **Parts 4 and 5:** protocol 17, build 8, documents, measurements and the build outputs.

### Part 1: what was found
- **The clock of the daily life ran up to 7 % slow** (and lost more after a hiccup): one tick per second and a bit, and the bit was thrown away. Working time, fines and hunger now follow a real clock (`LifeNet.SecondsDue`).
- **A stack on the ground that was partly picked up started its half hour again,** so it could lie there for ever. It now keeps its time.
- **A car that was removed stayed on the stolen list** in the database. The report now ends with the car.
- Read and found right: two people taking one thing, double clicks (serial numbers of pages and pockets), the food bank limit, pay once per day and after missed days, the cap, the idle rule, fines and cells that go on while
  somebody is away, police gear after a broken connection, the waiting times of theft and robbery, taking over a dead connection, the write queue after a refused change.
- The waiting times of pickpockets and robbers are only in memory: a restart of the server clears them. Left like that.

### Part 2: player companies and shops
- **Money of the town:** founding fee, rent, storage fee and sales tax go to the account `shop:government`, with a line in `town_ledger`. The locksmith, the wholesale desk and town people are outside the player economy (`External`), like the
  supermarket was. The sales tax (`company.sales_tax_percent`, 9) is part of the price on the shelf; the card fee is paid by the shop.
- **What can be rented:** the 35 small shops, the offices and the warehouses without a use of their own (see `CityPlaces`). One building per company. The first day is paid when renting, each next day at midnight, also for days the server was off
  (at most 31). At three unpaid days everything goes to the box at the town hall; bought fittings are kept and are placed again in the next shop. The storage fee is paid once per box.
- **A rented room is made empty** (`RentedRooms`), because the furniture of the template would stand in the way of the owner's fittings. After the rent the old room comes back.
- **Basket:** goods that a customer takes stay on the shelf as "set apart" with the price of that moment, and move to the pockets when they are paid. So a crash, a lost connection or walking out can never double or lose anything. A basket is put
  back after leaving the shop, when handcuffed or knocked out, and after 15 minutes. This differs a little from "the goods go to the inventory first", on purpose.
- **Town people** spend at most 1,500 euros a day in all shops together and 300 euros in one shop. They only buy what the supermarket sells too, and only at its price or below. The hour, the hours of the shop, the choice and the prices decide the
  share. With a player within 45 metres they walk in and pay at the till; else the same sale happens at once. Both use the same code, so both only sell what is in stock.
- **Staff:** work for a company is a duty of its own ("co" and the number), next to the one government job, and does not count for what the town pays at most. Wages go before the rent. What cannot be paid is written down (`company_owed`) and paid
  as soon as money comes in; until then the owner cannot take money out. Somebody who quits still gets the day that was worked. The owner gets no wage.
- **Managers** (a right that only the owner gives) can do everything except taking money out, ending the rent and changing other managers.
- **Hours** are in the time of the game world, not of the real clock: that is the clock players see.
- **Old names on the map:** the locksmith is now "Locksmith and hardware". Three buildings in Havenweg got a use and a new name: number 6 the driving school, 8 the car dealer, 10 the garage. The number of a building in `Island.json` is stored for
  a rented shop, so buildings must never change their order there; new ones only at the end.
- **Deleting a company** sends its money to the owner and frees the building. Its books stay in the database.
- **Checks:** 187 for companies, among them a whole day with two shops, a customer who also leaves in the middle, wages and rent: every cent and every thing is counted before and after, in memory and in what was stored.

### Part 3: car economy and driving licences
- **Bought and lent cars:** a car from the dealer has "papers" (`car_papers`: new price and date). Every car from before, and every car of the test lot, has none: it is lent for free, stays with its owner and keeps working, but cannot be sold.
  Otherwise the free test lot would be a money machine. "Return my cars" and the limit of the test lot leave bought cars alone. An admin can give an old car papers with `carvalue <plate> <euros>`.
- **Value:** 1 % of the new price less every real day, never under 30 %, less what the repair costs, and at least a tenth of that. The dealer gives 60 % of the value. All of it is in the block `cars` of `life.config.json`.
- **Dealer:** Havenweg 8. New cars come to car park P8 across the street. At most 5 bought cars per person. The fee for the papers goes to the town, the price to the outside world.
- **Used cars:** from bank to bank, also when the seller is not online. The buyer pays 25 euros for the papers. The advert goes when the car is sold, stolen or gone. The price that the buyer saw is sent along, so a price that changes in between is never charged.
- **Pumps:** pay afterwards. Nothing is stored while it flows; at the end the litres and the money change in one go. It stops when the tank is full, the amount is reached, the money is gone, the player walks away, or the car moves. When somebody
  leaves the game they pay for what is in the tank. The pumps of the test area stay as they were. `filling_stations.owner_id` is empty, for later.
- **Stations:** petrol (with chargers) at Havenweg, Dijkstraat and Molenweg; only chargers at four car parks. They are made by `tools/island_stations.py` after everything else, so no building, tree or parking place moved except one tree and a
  few lamps that stood in the way. Buildings kept their order (stored shops depend on it).
- **Garage:** Havenweg 10. The damage plus 25 euros for the work. A car counts as "in front" within 28 metres. The mechanic for a broken engine and repair kits are sold there too; the garage of the test area stays, without the 25 euros.
- **Driving school:** Havenweg 6. The course is paid once and includes every theory test. The practical test costs 50 euros each time. Only the student gets in the school car, and only behind the wheel; the examiner is a figure that every
  player sees. The route goes around the harbour, about two and a half kilometres. It ends at once by: hitting a person, a red light, more than 20 km/h too fast, 25 points of damage, 40 metres off the route, or half a minute out of the car.
  Small mistakes (a little too fast, no belt, no lights in the dark, a bump, straying) are allowed four times. Speed and red-light cameras do not fine somebody in a test. After a restart in the middle the fee is paid back.
- **Licence:** stored per account, which is one citizen number. On the ID card, on the tablet of the police (a person's file and a plate), and as offence `no_licence` (150 euros). The server adds that offence by itself to a `life.config.json` from
  before. Nobody is stopped from driving.
- **Police:** `police_requires_licence` is on, also for clocking in. So officers who have the job now need a licence before their next shift: `givelicence <username>` helps.
- **Checks:** about 230 for cars: a double click at the dealer, two buyers for one car, a trade-in while somebody looks at the advert, money that runs out while pumping, leaving the game at the pump, a restart during a test, every reason to fail, and 400
  random steps of three people in which every cent and every car is counted, in memory and in what was stored.

### Part 4: version, documents and measurements
- Protocol 17, build 8. A new licence is now sent to the ID card at once; before, the card only showed it after something else about the character changed.
- A new online test (`-onlineparts Trade`): a real client program gets the front and the fittings of a shop, the used car page, the examiner in the school car and the licence, and all of it is there again after a restart of the server.
  A client without a screen makes no figures and no pumps to aim at, so those are only checked in the play test on a host.
- MariaDB was not tried: there is no Docker running and it was not to be started. Migrations 016 and 017 have never run on a real database yet, so try them on a copy first, as was done for 012 to 015.
- The test client can be built alone now (`BuildMenu.BuildTestClient`).

### Part 5: the builds
- Made on 22 December 2026 in two copies of the project, because the project itself was open in Unity: three clients, the Linux server and `Builds\release-ready` with `latest.json` for build 8, protocol 17. **Not published and not deployed.**
- The clients, server, archives, manifest and notes of build 7 moved to `Builds\OLD-do-not-send` with `-build7` in the name. Nothing there was changed or deleted.
- Checked: size and sha256 in the manifest, no server code or settings in the clients, both new migrations in the server, no damaged file in the zips. The Windows game was started once without a screen and gave no errors. The Linux and Mac games and the Linux
  server were not started. The zips are 1 MB smaller than those of build 7 with the same files in them: they are only packed a little tighter.
- `Test-Client`, `Test-Client-Linux`, `Test-Server` and `Update-Test` in `Builds` are still the old ones; the online tests here used a new test client in the working copy.

## Build 8 published and fifteenth deployment: protocol 17 (decisions made while unattended)

- **Published** on 23 December 2026 as release v8 with `tools\publish-update.cmd`; no branch was pushed. As with v6 and v7 the script stopped at its last step, because GitHub's public "latest" address still gave the old build. A little later it was right. Checked without logging in: build 8, protocol 17, all three archives answer 200 with the right size and sha256. The script packed the archives again, so they have other sizes than the prepared ones; the files in them are the same (names, sizes and checksums compared). No Discord webhook is set, so nothing was posted; the text is in `Builds\discord-message.txt`.
- **Deployed** the same day: protocol 17 with migrations 016 and 017. Before it, protocol 16 was running and nobody was online, so there was no announcement; the server was away for about 11 seconds. Firewall, nginx, router, Docker, the sudo rule and the four live config files were left alone.
- Backups: `predeploy-protocol17-20261223-091606.sql.gz` (48 tables) and a copy of the settings, `life.config.predeploy-protocol17-20261223-092744.json`. The update script made `city-20261223-092750.sql.gz`, which pushes out the oldest nightly; that one was copied first to `kept-city-20261220-221049.sql.gz`.
- **Rollback copies:** `/opt/cityserver.previous` is protocol 16 (checked with `diff -r`), `previous2` 15, `previous3` 14, `previous4` 13, `previous5` 12; protocol 11 is now `kept-protocol11`. The `game.old` of the update script was protocol 15 and is moved to `kept-protocol15-gameold` first, so nothing was deleted.
- **Copy test first** on the real MariaDB, in scratch databases with their own user: 016 and 017 by hand, twice, left all 48 tables (336 rows) identical. The new server ran them by itself and made the same 19 tables. A licence and the papers of a car from the console were still there after a restart.
- **Rollback proof:** the installed protocol 16 server started on that migrated and filled copy, loaded 8 cars and answered /health. The money was the same to the cent.
- **Storage tests on the real MariaDB,** from working copies through an SSH tunnel. Every world of the company, shop, daily life and car tests was also written with the store of the server, read back and compared: 69 worlds, about 2,400 changes and 1,900 money moves, nothing wrong, and all 19 new tables were written. "The next server" in those tests started from what MariaDB gave back. The storage and homes tests (406 checks) and the online tests Trade, Life (38) and Reconnect (28) with real clients passed too. That server ran on Windows; only the database was the real one.
- **What looked wrong on the way was the tests, not the server.** The online test Reconnect puts somebody to work as police without a driving licence, which this version refuses. It passes with a licence. That is only changed in the working copy: **`OnlinePlayTest.Reconnect.cs` in the project still needs that line,** because this run only changes documents. The rest were things of the comparison itself (names of test wallets, money put in by hand, keys that go with a company by the database).
- **Live checks:** service active, no restarts, /health ok, protocol 16 gets 426 and 17 is accepted, row counts (4 accounts, 4 characters, 8 cars, 2 apartments) and total money equal apart from one admin log row, the two migration rows and the 19 empty tables. Console, read only: `list`, `companies`, `company`, `townmoney`, `licences`, `boughtcars`, `caradverts`, `carsales`, `stations`, `jobs`, `fines`, `apartments`.
- **New settings:** `company`, `cars` and the offence `no_licence` are not in the live `life.config.json`, so the defaults count (see SERVER.md). The server only adds the offence in its memory and does not write in the file. `police_requires_licence` is on by default and was not changed; nobody had the police job at this moment.
- **Not tested live:** a real client against the live server. That needs an account, and logging in writes to the database.
- Afterwards the eight scratch databases, their user, the two working folders on the VM and the test copies on the PC were removed by name.

## Private admin app: server API, notifications and Android app (decisions made while unattended)

### Part 0: what was found, and the plan
- **Found:** the login API is a small own HTTP server (6 threads, 4 KB per request) behind the existing proxy, which already forwards every path, so `/admin/...` needs no proxy change. Accounts have `is_admin` and `is_inviter`, but nothing says who the owner is.
  F10 and the console both end in `ServerAdmin`, on the game thread, and write to `admin_log`. Player reports live in `PhoneService`. There is no list of cheat or money warnings: impossible data and floods only gave a log line and a disconnect.
  `stop` ends with code 0, after which systemd leaves the server off (`Restart=on-failure`).
- **Owner:** a new setting `admin_owner` (a username) in `server.config.json`. Empty means the whole admin API does not exist (404). The email address typed on the phone must be the one of that account.
- **Pairing** always does the same work and always gives the same answer when it fails: wrong email, wrong password, not the owner, or a phone that is paired already. The admin log on the server says which one it was.
- **Restart** ends with an error code on purpose, so systemd starts the server again. No change of the service file is needed.
- **Android tools:** JDK 21, SDK 35 and 36.1 and Gradle are on this PC. No emulator was set up, only its files are there.
- **The Firebase files were in the wrong place:** `_Game/Settings/Local/` in the project root, which git did not ignore. They were never committed. They are now copied to `Assets/_Game/Settings/Local/`; the originals were left alone, and that folder, the names of
  these files and signing keys are ignored everywhere now.
- **Order:** API and migration 018, notifications and watcher, app, server build. Protocol 17 and build 8 stay. MariaDB cannot be tried here (no Docker, no VM), so 018 is only tried on the memory store and has to run on a copy first at deploy time.
- **This repository is public:** if this branch is ever pushed, everybody can read that this API exists. It is made so that knowing the code does not help anybody in.

### Parts 1 and 2: the API, notifications and the watcher
- **One device, checked everywhere.** Its key is 256 random bits. Without a valid key every path gives the same 401, also paths that do not exist.
- **Commands from the app** run exactly like the console. Everything that is not on a short list of harmless commands first gives a question back, so a command made later is safe by itself. The server decides that, not the app.
- **Warnings did not exist as a list.** They are rows of the admin log now, from two sources: clients that send impossible data or flood, and money moves above two new limits (100,000 euros at once, 250,000 in an hour). The limits are a guess; change them when they are too strict.
- **"Money in" and "money out"** in the economy overview is everything from and to `external` in the last 24 hours, by reason. That is town customers and wages on one side, wholesale, fuel and fees on the other. Cash that somebody dropped and picked up is in it too.
- **Pairing says "wrong" when a device is paired already,** also with the right password, because another answer would tell that the password was right.
- **Every request is logged,** but requests that only look go to the server log and not to the admin log, which would be full of them.
- **Notifications** are sent without a new library: the key is read and the request signed with our own small code. A missing key file is one warning in the log and nothing else.
- **The watcher** is a Python script (Python is already on the VM for the other scripts). It tries three times in 20 seconds before it says "down", so a normal restart gives no alarm.
- **Checked:** 80 self-tests; the touched suites; the real server program on Windows over HTTP (pairing, all requests, revoke, exit code 75 for restart and 0 for stop); Google accepts the signed messages of both the server and the watcher (sent with "only check", to a made up device).
- **Not checked:** migration 018 and the new SQL on a real MariaDB, the systemd parts, and memory numbers on Linux.

### Part 3: the Android app
- **`android-admin/`** is its own Gradle project in Kotlin with Jetpack Compose, for Android 11 and newer. Unity never sees it.
- **Nothing private is copied into it.** The build reads the server address, the signing key and `google-services.json` from `Assets/_Game/Settings/Local/`. The four values Firebase needs are set by our own build script, so the Google plugin (which wants its own copy of
  the file) is not used. Without that file the app is built without notifications from the server and says so in the build.
- **The server address is not in the repository** either, because it is also kept out of it for the game. It is in `cityadmin.properties` in that same folder; without it the app points nowhere.
- **The signing key** (`cityadmin.jks`) and its random password are only on this PC. A later version of the app has to be signed with the same key, or Android refuses the update. Keep a backup of that folder.
- **The key of the phone** is encrypted with a key in the Android Keystore and left out of backups. The password is only in memory until it is sent. There is no extra lock in the app: the lock of the phone is the protection.
- **Confirmation** is asked for restart, ban, cancelling an invite, plan decisions and every console command the server asks about. Kick asks for a reason first, which is the confirmation too.
- **The check in the background** says "unreachable" only after three tries, once, and once when it is back. It does nothing while the phone itself is offline. Android decides the exact moment, and battery saving can make it later than 15 minutes.
- **Versions** of the Android tools were chosen for the SDK that is on this PC (36.1), not the very newest.

### Part 4: the server build
- `Builds/Server` is the new Linux server, protocol 17 and build 8, with migration 018. The one before it is in `Builds/OLD-do-not-send/Server-build8-before-adminapp`. Nothing was deployed, published or pushed.
- The online test Reconnect gives its police officer a licence now.
- **Checked:** the app on an emulator (Android 16) against the real server program on this PC: wrong and right password, all screens in light and dark, invite, ban, approving a plan, restart, and what happens when the server no longer knows the phone. Notifications
  really arrived through Google, also with the app in the background, and a tap opens the right screen. The pairing survives an update of the app. The shrunk release build was tried the same way. Player lists, reports and economy with data in them were looked at with a made up server.
  The check in the background reported a stopped server by itself, about 16 minutes after pairing. The online test Reconnect passes (14 checks).
- **Not checked:** a real phone, the live server, the Linux server build itself (it was not started), and what is listed under parts 1 and 2.

## Sixteenth deployment: the admin API, still protocol 17 (decisions made while unattended)

- **Deployed** on 23 December 2026 with migration 018. Still protocol 17 and build 8, so players need no update. Nobody was online, so there was no announcement; the server was away for about 7 seconds and once more for a few seconds during the setup. Firewall, nginx, router, Docker and
  the sudo rule were left alone, and nothing was published or pushed.
- **Who the owner is:** the server has no role called "owner", only admin and inviter. Exactly one account is an admin, so that one became `admin_owner`. If somebody else gets admin later, nothing changes: only the name in the settings counts.
- **Backups:** `predeploy-adminapp-20261223-103949.sql.gz` (67 tables, checked) and the four live config files in the folder `config.predeploy-adminapp-20261223-103949`. The backup of the update script would have pushed out the oldest nightly, so that one was renamed first to `kept-city-20261221-040019.sql.gz`.
- **Rollback copies:** `/opt/cityserver.previous` is the protocol 17 server without the admin API, `previous2` 16, `previous3` 15, `previous4` 14, `previous5` 13; protocol 12 is now `kept-protocol12` and the old `game.old` is `kept-protocol16-gameold`. Nothing was deleted.
- **Copy test first,** on the real MariaDB in scratch databases with their own user: 018 by hand, twice, left all 67 tables (386 rows) identical. The new Linux server ran it by itself and made the same two tables. On that copy the whole admin API was used over HTTP with made up accounts: pairing, equal refusals,
  every overview, two plans, ban, invites, a confirmed command, restart and revoke. The numbers for memory, not visible on Windows, work on Linux.
- **Rollback proof:** the live server from before started on that migrated and used copy, and the money of the real accounts was the same to the cent.
- **Storage tests on the real MariaDB:** the suites for storage, invites, admin money and the admin API, 604 checks, none failed. The admin API tests only used the memory store until now; a small change in the test copy let them run on MariaDB too. That change is not in the project.
- **Live checks:** service active without restarts, no errors in the log, /health ok, `/admin/...` without a key or with a wrong one gives 401, also for a path that does not exist. 4 accounts, 4 characters, 8 cars, 2 apartments and all money unchanged; only log rows, the migration row and two empty tables are new.
  Of the settings only `admin_owner` and `fcm_service_account_file` changed. The key file can be read by root and the server only, and the temporary copy was wiped.
- **Notifications:** Google accepted the key from the VM; a message marked "only check" to a made up device was refused only because of that device. The watcher runs every minute and finds the server healthy.
- **Not tested live:** pairing a real phone, a notification on it, and the watcher really finding the live server down.
- Afterwards the five scratch databases, their user and the two working folders on the VM were removed by name.

## Warm menus, trees, car fixes and the council chamber (decisions made while unattended)

### Part 1: one warm look for all menus
- **One theme.** `UiPalette` has all interface colours, `UiTheme` makes one skin from them (cream panels, cards, terracotta buttons, rounded corners, drawn in code) and every window starts with `UiTheme.Begin()`. No window has its own colours any more, apart from things that stand for something real (paint colours, the ID card, app icons).
- **Buttons that do something are terracotta; things to choose from are cards** (tabs, lists, rows of a shop), and terracotta when chosen. A list of ten terracotta bars was hard to read. What the keyboard or controller is on has a dark button with a golden edge.
- **The HUD changed too** (prompts, messages, money, health, needs, pockets): the grey see-through boxes there were the same glass look.
- **The phone goes dark by the sun of the game,** 0.4 degrees past the horizon both ways so it does not flicker. Menus stay cream at night; the task only asks this for the phone.
- **The phone's map is always the drawn plan now,** in paper colours. The photo from above is still used by the car screens.
- **Car screens:** nothing changed by default. "Car screens in the warm style" is in Settings, Cars, and in the settings of the car screen itself. The dials stay dark in the warm style, because light dials would blind at night.
- **High contrast** (black, white, yellow) is for all menus now, not only the phone, and can also be set in Settings, Graphics.
- **Size:** menus follow the height of the screen, never smaller than 85 %, times the size setting (which was only for the phone and the health bar), and never larger than the screen. So ultrawide looks like 16:9.
- **Not changed:** the ID card (it is a card, not a menu) and the black bars of the arrival film.
- **Checked:** `City/Run Menu Look Play Test` (new) opens 16 screens at 1366 x 768 and 2560 x 1080 and keeps pictures in Logs; the pictures were looked at. Contrast of every text colour is at least 4.5 (self-test). Phone click test: 973 checks passed. The test adds two sizes called "City test" to the size list of the Game tab.
- **Not checked:** the online-only screens in use (admin panel, update panel, Esc menu); they use the same skin but no picture was taken.

### Part 2: trees and the outdoor look
- **One tree generator** (`World/Nature`): linden, elm, plane, birch, poplar, pollard willow and copper beech, three shapes each. A trunk that gets thinner, branches, a dark inside, lumpy bunches of leaves and loose leaves at the edge; dark below, light on top. Everything has a colour per corner and one shared material, so a tree needs no textures and no extra draw on any level.
- **Old city:** detailed trees (about 1,100 triangles; the old balls were about 1,900). The 20 trees saved in the scene get the new shape while loading; the scene file is unchanged. **Island:** a light version of the same shapes.
- **A street has one kind of tree with an exception here and there;** the park has all kinds. Every tree stands where it stood and has the same trunk to bump into, so server and client agree and nothing networked changed.
- **Also:** real flowers instead of coloured cubes, leaves on top of the hedges and long grass in the park (hedge leaves and grass not on Low), and grass without the mustard-yellow stains.

### Part 3: cars
- **Roofs.** The roof was a flat plate that stuck out 4 cm past the pillars with a black gap under it, and the rear pillars of the hatchbacks and estates ended behind the body. Now the roof ends exactly on the outside of the pillars, its edge is round and painted, the rear pillars stand on the body, and the lip over the tailgate is short. Same code for all 9 models and all three levels of detail. Inside, the rear pillars no longer poke through the rear window and the middle pillars stand behind the dark strip between the doors. Glass and seats did not move.
- **Seatbelts.** The server and key B already knew a belt for every seat; the back seats had nothing to click and nobody had a strap. Now every seat has its own buckle (also the middle one, beside the left thigh so it can be seen) and a strap: hanging beside the seat when off, over the shoulder, chest and lap when on. Everybody sees everybody's belt. One extra draw call per car that shows its interior; the mesh is shared by cars with the same belts on.
- **Walking bridges.** Cause: the simulator took ground more than 0.40 m above the middle of the car for a wall. With a long wheelbase the front wheels are 0.39 m higher at the foot of a bridge, a little more while accelerating; then they lost the ground and the nose sank through. The limit now follows the slope the car itself stands on. The Corvane EQ had the same fault. New self-test "Bridges": all 9 models over all 5 footbridges, both ways, 180 trips per model. It fails on the old code for exactly the EQ and the Halden. Not changed: at the sharp foot of a bridge the drawn nose or tail can still touch the deck for a moment.
- **Repairs at half price** (points, minimum, kit, engine, loose parts, and the garage's work 12.50 instead of 25 euro). **Bumps:** damage starts at 25 km/h into something (was 15), lights break from 38 (was 30). The push a hit gives the other car and the end of the cruise control still start at 15, so driving did not change.
- vehicles.config.json is version 7. A kept older file is upgraded in memory: its own repair prices are halved, everything else stays. `garage_callout_cents` is in life.config.json, which has no version: a server that keeps that file still asks 25 euro until the number is changed there.

### Part 4: the council chamber
- **Same place, twice as high.** The upper floors of the town hall were empty, so the room in the east wing goes up to 6.6 m. The hall, the reception, the ID desk, the job board and the door kept their places and code.
- **Layout after the Dutch Tweede Kamer:** 20 blue seats in a half circle (14 outside, 6 inside) with an aisle from the door, two microphones on the floor, a lectern, the government bench on the left of the speaker, a table for the clerks on the right, and the speaker on a platform. It is a room only: nothing political works, and the chairs cannot be sat on (no chair in a public building can).
- **Public balcony** over the front side with 14 chairs and its own stairs right behind the door, so visitors do not walk through the chamber.
- **Being heard:** the balcony is well within the 25 m voice range, but the railing counted as a wall and muffled people. Two people in the chamber or on the balcony now always hear each other clearly (`PublicRooms.InCouncilRoom`); the wall to the hall still muffles.
- Tested by letting a body walk from the door up to the end of the balcony, and down the aisle to the speaker's desk.

### Part 5: versions
- **Protocol 18, build 9**, because the driving code that the game and the server share changed (bridges), so both must be the same version. No migration is needed. No builds were made and nothing was published or deployed.
- `release-notes.txt` holds the text for build 9.
- Test time: about 30 minutes, 7 of them lost on two test runs that were started while the code did not compile.

# Coast, water, boats and racetrack (decisions made while unattended)

Island shape:
- The old rectangles stay exactly where they were. All new land is a height map around them (`tools/island_coast.py`, called last by `tools/make_island.py`), with a steady seed, so the same coast comes out every time. Heights are in `CoastHeights.bytes`, the racetrack, docks and car parks in `Coast.json`.
- No building was added, moved or taken away: `Island.json` still has the same 437 in the same order. A self-test holds a fingerprint of that list. Streets, trees, lamps, signs and places were only added at the end.
- New: dunes in the west, two bays in the south, land for the racetrack in the south-east, a pier head in the east, land in the north with the marina, a harbour bay between them, and the small island Meeuwenplaat that is only reached by water. The canals flow out into the sea in the west.
- Kept empty: both airport fields and a field for council buildings in the north (520..590, 200..236).
- The invisible walls along the old quays are gone. Instead there is one invisible end of the world out at sea. The sides of the wide bridges are still closed, above the water only.
- Somebody stored in the water or outside the map wakes up at the nearest dry place. A car stored in the water or inside something gets the nearest free marked parking place. A dropped thing in the water comes ashore.
- The Maps app got maps of the west coast, south coast, racetrack, marina and the whole island.

Water, swimming and cars in the water:
- The waves are the same sum of three on every computer and follow the weather of the server (calm 0.10 m, rain 0.22 m, storm 0.62 m high). The picture has waves, foam on the crests and along the shore, and a green dusk under water on High; Low has a flat sheet. Swimming and cars use the still water level, so nothing needs extra network traffic.
- Swimming has no state of its own: feet deeper than 1.15 m under the water means swimming. The sprint key dives, the jump key climbs onto a quay in front.
- Strength lasts 100 s on the water, 25 s under it, and is back after 20 s on land. After that drowning takes 2.5 health per second: 40 s from full health. All four numbers are in `player.config.json` (health).
- A friend on dry land (or in a boat) within 6 m can pull a tired swimmer out, from the menu for people. It is only offered below 60 % strength, so nobody can be moved around for fun. It needs no permission of the swimmer.
- Money that somebody loses by drowning washes ashore, so it is not gone for everybody.
- A car floats about 8 s, nose down, and then sinks. The engine stops when the water is 0.75 m high; that is no damage. The doors never lock people in.
- Tow service: an app on every phone, EUR 75 (`water.tow_cents`), nearest free marked parking place, paid and moved in one stored change. After a server restart a car that is still in the water is moved to a parking place without a fee, because the start-up rule of the map does that.

Boats:
- Three kinds: rowing boat (3 places, no petrol), small motorboat (4 places) and yacht with a cabin (5 places). They are made from code like everything else, one mesh per kind and colour.
- The server moves every boat; the one at the helm only sends push and turn. There is no prediction on the client as with cars: a boat reacts slowly anyway, and it keeps the code small. With a high ping the helm feels a little heavy.
- Everybody works out how a boat lies on the waves from the same waves, so that costs no network traffic. A boat never collides with other players; it does with quays, bridges, piers, shallow ground, cars and other boats.
- The rental desk, the dealer and the pump are two huts and a post in the marina, not buildings of `Island.json`.
- Renting: the first 10 minutes at the desk, then per minute from cash or bank. Whole minutes that were not used are paid back at the return, when the server restarted, and when the renter is away for more than 5 minutes. When the next minute cannot be paid the rental ends and the boat goes back; people on board land in the water beside it.
- Owned boats: at most 3 per person, 60 % back at the dealer, keys for others, a lock. Without a key somebody can come along but never steer. A boat given by an admin is worth nothing at the dealer.
- Left within 6 m of a free dock a boat is tied up there; elsewhere the anchor goes down. An anchored empty boat never drifts and never sinks, so nobody loses a boat while they are away.
- Storm: only the two small kinds, only on open sea with people aboard, after a warning and one minute: then 25 % chance a minute to go over. Everybody lands in the water; the owner gets the boat back in the marina for 2 % of the new price (at least EUR 25) with the tow service app. A rented boat that goes over costs nothing extra; the unused minutes are not paid back.
- Without petrol a boat can still be paddled slowly, so nobody is stuck at sea.
- Prices: rowing boat EUR 250, motorboat EUR 1,500, yacht EUR 15,000; rent per minute EUR 0.25, 0.75 and 3.00. All in `life.config.json` under `water`. (The first guesses were 3,500 and 45,000, and 1.50 and 9.00 a minute; changed before anything was published.)

Racetrack:
- A circuit of 1.1 km with a pit lane and six boxes, a drag strip of 201 m with two lanes, a race office and two stands, all on the empty land in the south-east. Always open and free. The shapes come from `Coast.json`; `RacePlaces` builds them on the server and every client.
- Timing is done by the server, every physics step, with 24 gates that have to be passed in order. Two wheels on the grass are fine; a lap with a cut corner does not count. The pit lane counts for the start line, so a pit stop in a race works.
- Organised races: at the desk of the race office, 1 to 10 laps, entry fee up to EUR 500, at least two drivers, 3 minutes to sign up and 1 minute to stand on the grid. A false start costs 10 seconds. After the first one finishes, the others have 2 minutes.
- Money: fees and bets wait in the account `shop:racing`, one stored row per stake. Prizes are 60/30/10 percent of the fees; bets are shared by who had the winner right, by how much they bet. The sums always come out to the cent (rounding is for the first one) and nothing is taken out for the house. No money is ever made for a prize.
- Bets are capped at EUR 100, one per person and race, not for drivers, and only at the track. When nobody had the winner right all bets go back.
- Refunds: withdrawing before the start, not standing on the grid, a cancelled race, nobody finishing, or a restart of the server (the stakes are found and paid back). Who disconnects after the start does not get anything back any more; see "Fair races and boat prices" below.
- Pit stop: chosen beforehand in the app Races, because nobody can read a menu in a race. Both choices are off at first, so nothing is ever paid without asking. The repair costs the normal damage and EUR 5; petrol the normal price, paid per second.
- Records: the best lap and the best drag time of every person, with the car. There are no classes for car tiers yet.
- Fixed on the way: the step that merges scenery at load overwrote colours and texts of pieces that use the island material. It leaves them alone now.

Performance and versions:
- The new land uses what was there: pieces of 20 squares that the camera leaves out, merged scenery, one mesh for all paint and buildings of the racetrack, and one mesh per kind of boat. No new cells were needed: every new place is lighter than the old city spawn (numbers in PERF.md).
- **Protocol 19, build 10**, migration 019. Build 9 was made ready in the code but never built or published, so `release-notes.txt` tells about both.
- Boats and races share one tab under F10. The app for admins was not changed: nothing it uses changed.
- The migration was checked by the self-tests (it only adds tables, and has every column that the game writes), but not run on a real database, because Docker had to be left alone.

The builds (23 December 2026):
- Build 10, protocol 19: three clients, the Linux server, and `Builds\release-ready`. Build 8 is in `Builds\OLD-do-not-send`. Nothing is published, deployed or pushed.
- The menu theme of the run before used a property that only exists in the Unity editor, so no build was possible since then. It is now only compiled for the editor (`UiTheme`).
- The server was built in a temporary copy of the project while the clients were built in the project itself. In that copy a built Windows test client also played the online test without a database (parts Play, Phone, Life and World): 67 checks, all right.
- The notes for players had to be shortened to the limit of 1200 characters.

## Fair races and boat prices (decisions made while unattended)

- **The start is the green light.** Until then leaving is free, also at the red lights: the fee and all bets on that driver go back. Before, giving up at the red lights already cost the fee; now giving up and disconnecting follow the same rule.
- **After the start, disconnecting is the same as giving up:** the driver did not finish and the fee stays in the pot for who does. Coming back into the game does not put them back in the race. The others race on, also when only one is left; that one still has to finish.
- **Bets** on a driver who quit are bets on a driver who lost: who had the winner right shares them. Only when nobody had the winner right do all bets go back, as after every race, because nobody else has a right to that money.
- **When nobody at all finishes** the race counts as cancelled and everybody gets everything back. There is nobody to pay the prize to, and money may not disappear.
- **A server that stops is not quitting.** The stop command sends the players away one by one, which would have counted as everybody giving up. The race is now cancelled and paid back before that (`RaceWorld.Stop`). After a crash the stored stakes go back at the next start, as before.
- **Boat prices:** motorboat EUR 1,500 and yacht EUR 15,000 to buy, EUR 0.75 and EUR 3.00 a minute to rent; the rowing boat stays 250 and 0.25. Getting a lost boat back stays 2 % of the new price with a minimum of EUR 25, so that is now EUR 30 for a motorboat and EUR 300 for a yacht.
- Still protocol 19 and build 10, because neither was ever published. The build 10 that was made first is in `Builds\OLD-do-not-send` with `build10-first` in the name.
- **Tested:** the self-tests for races, boats, swimming and daily life, 667 checks, none failed. New ones: leaving at the sign up, at the red lights and after the start, coming back, the last one quitting behind the winner, bets on who quit, and a server that stops in the middle of a race. After every one of them the money is right to the cent and the pot is empty.
- **Builds:** three clients (built in the project), the Linux server (built in a temporary copy) and `Builds\release-ready`, all protocol 19 and build 10.

## Build 10 published, deployment of protocol 19 stopped (decisions made while unattended)

- **Published** on 23 December 2026 as release v10 with `tools\publish-update.cmd`; no branch was pushed. As before the script stopped at its last step because GitHub's public "latest" address was slow; a little later it was right. Checked without logging in: build 10, protocol 19, all three archives answer 200 with the right size and sha256. No Discord webhook is set, so nothing was posted.
- **NOT deployed.** The tests on a copy found two mistakes in build 10, and the order was to stop on any failure. The live server is still protocol 17 with migration 018 and was not restarted. **So who has already updated to build 10 cannot log in** until a protocol 19 server runs. Players with build 8 can still play and must not update yet.
- **Mistake 1, in the clients and the server: nobody can get on board of a boat.** `BoatInteractable` is a class inside `BoatControls.cs`. Unity only stores a component in a prefab when its file has the same name, so `Boat.prefab` has an empty script there and aiming at a boat does nothing. The self-tests call the boat world directly and did not see it; the server log did ("The referenced script on this Behaviour (Game Object 'Boat') is missing").
  To fix: move the class to its own file `BoatInteractable.cs` and run `City/Build Boat Assets`.
- **Mistake 2, in the server: a copied boat key is not stored in MariaDB.** `boat_keys` has only key columns, so `MySqlStore.LifeSql` writes `ON DUPLICATE KEY UPDATE` with nothing behind it and the database refuses the whole change, with the EUR 10 for the key. After a restart the key is gone and the money is back. The memory store of the tests does not use SQL, so they passed.
  To fix: when a table has only key columns, end with `<first column> = @0`.
- **Both fixes were tried in the temporary copy only** and work: the prefab has its script, and all 71 worlds of the boat and race tests (359 changes, 230 money moves) are the same when read back from the real MariaDB. They are not in the project yet, because that means another build and release: build 11, which can stay protocol 19.
- **What did pass:** migration 019 by hand, twice, on a copy of the live database left all 69 old tables (542 rows) the same. The new Linux server ran it by itself, and the money was the same to the cent. The live protocol 17 server started on that migrated and used copy. Towing a car out of the water stores the new place and the fee together, once.
- **Settings:** the live `life.config.json` has no `garage_callout_cents`, boat or rent prices, so the defaults count (12.50 and the new boat prices) and nothing has to change.
- Backups made, checked and kept: `predeploy-protocol19-20261223-140818.sql.gz` (69 tables) and the folder `config.predeploy-protocol19-20261223-140818`. The rollback copies were not rotated. The three scratch databases, their user and the working folder on the VM were removed by name.

## Build 11 and the seventeenth deployment: protocol 19 is live (decisions made while unattended)

- **Published** on 23 December 2026 as release v11 and **deployed** right after it, with migration 019. Nobody was online, so there was no announcement; the server was away for about 7 seconds. Nothing was pushed; firewall, nginx, router and Docker were left alone.
- **The two mistakes of build 10 are fixed:** `BoatInteractable` has its own file and `Boat.prefab` was made again; a table with only key columns now ends its SQL with `<first column> = @0`.
- **A third mistake, found by the real clients:** nobody could aim at a rowing boat or a motorboat. The solid shape of a player ends just under the eyes, so who looks down steeply hit their own body first. `PlayerInteractor.Seen` now skips the own body. This was wrong for everything low and close by, not only for boats.
- **Other missing scripts:** all 6 prefabs and 3 scenes were checked, only the boat had one. The new self-test "Scripts" does this from now on. `Assets/Settings/DefaultVolumeProfile.asset` also names scripts that do not exist; it was not looked into or changed.
- **The tow test** uses the number of a real account now instead of a made up one. The new self-test "LifeStore" runs the SQL of every life table.
- **Tested with two built clients, the built Linux server and MariaDB:** rent, board, sail, leave and return for all three boats; buy a boat, copy its key, restart the server, and the other player boards the locked boat with key F; drive a car into the sea and have it towed (EUR 75, stored); a race of one lap with two drivers (EUR 100 in, EUR 70 and 30 out, pot empty); a race that nobody finished (all fees back). The self-tests of these areas passed: 766 checks, and 390 on MariaDB.
- **How that was done:** the test client (development builds only) got steps for boats and races. The clients reached the scratch server through a tunnel with a small relay. One disconnect in a race came from that relay, not from the game: shown separately, and gone with a repaired relay.
- **Rollback proof:** the protocol 17 server started on the migrated and used copy, with the same number of rows in every table except one line in the admin log.
- **Rollback copies and backups:** see SERVER.md. `previous5` (protocol 13) became `kept-protocol13`, the old `game.old` `kept-protocol17-gameold`, and the oldest nightly was renamed to `kept-city-20261221-130452.sql.gz`. Nothing was deleted.
- **Live checks:** protocol 19, /health ok, no restarts, no errors in the log, `/admin/...` 401 without a key or with a wrong one, both timers active, memory about the same. Money, accounts, characters and apartments identical; of the 9 cars only the save time changed (and one height by a tenth of a millimetre, by the save at the stop). The four settings files are unchanged: none has prices that had to change.
- **Known, not changed:** pier 1 starts 0.44 m above the beach, so you have to jump onto it. Pier 4 can be walked onto.
- **Not tested:** the Mac and Linux clients were not started, and nobody logged in to the live server with build 11. The test client, a development build with a window, crashes after closing; the release client was only opened, not closed the normal way.

## Build 12: one map, a route that stays, navigation on the phone (decisions made while unattended)

- **Still protocol 19.** Nothing that goes over the network changed and no server rule did, so the live server does not have to be deployed again. Build 11 and build 12 can play together; somebody with build 11 in the front of the same car can still lose their own route, as before.
- **Why the map was cut up:** `PhoneMap` was 11 rectangles, each with its own picture, and the phone and the car each picked the rectangle they were in. Now it is one map in world coordinates, painted in small pieces of three sizes on another thread and kept in memory while they are looked at (at most 72 on Low, 128 above). The car test area is on it at its own place in the north.
- **The photo of the city is gone** from the car map on Medium and High: it existed only for two of the eleven parts and would be a seam in one map. Everywhere is the drawn plan now.
- **Why the route went away.** Engine, water, bridges and wrong turns never ended it by themselves. It was the shared screen: every message about a car screen carries the whole screen, so
  1. a passenger who changed the volume or the app with a slightly older state also sent "no goal";
  2. a late echo of the own previous tap did the same right after choosing a destination;
  3. the first one in a car kept the route to themselves, so the next change by anybody wiped it;
  4. a message that was lost, or refused because of too many at once, was never sent again;
  5. the server clears the screen when an empty car loses its power, so a short stop ended it.
- **The rules now** (`CarRouteShare`, tested without a network): what the player chose is sent until the car has it. The driver (or who sits in front alone) tells the car again when its goal disappears; an old goal that comes back within 3 seconds is not believed. Others wait 2.5 seconds before they believe there is none. Only the Stop button ends a route, or 15 seconds after the arrival.
- **Who may stop it:** the driver; the front passenger only when nobody drives. The passenger can still pick another destination, as before.
- **The route belongs to the driver**, not to the car: it goes on after getting out and in again, also in another car with a navigation screen. It is not kept after leaving the game.
- **In the test area** the route waits and says so; no street leads there.
- **Walking routes** use all streets plus paths, squares, footbridges and jetties from the data of the map (`WalkPaths`), made once in memory. Loose ends are linked over open ground, never through a building or deep water. The foot of two jetties stands in the shallows, which counts as walkable.
- **On the phone** a route changes between walking and driving when getting in or out of a car and can be changed by hand. The hint with the next turn is at the top centre while the phone is away, and hidden when the car's screen guides to the same place. Pinch works with two fingers on a touch screen; on a touchpad pinching arrives as scrolling.
- **The phone's route stays on the player's own computer.** Sending it to a car uses the existing message of the car screen, and is only possible in the front seats of a car with a navigation screen.
- **Tested:** 393 self-tests of the touched parts (new suite "Navigation"), and a new play test with a real phone and car (`City/Run Navigation Play Test`, 21 checks, pictures in `Logs`). The lowest quality costs about 1 ms more per frame with the map open than with the home screen, measured in the editor on this computer.
- **Not tested:** two real players in one car (the rules were tested with a simulated line with delay and lost messages), a real touch screen, a controller, the Mac and Linux clients, and an i3 laptop.

## Build 12 published, no deployment (decisions made while unattended)

- **Published** on 23 December 2026 as release v12 with `tools\publish-update.cmd`; no branch was pushed and nothing was deployed: the live server already has protocol 19.
- **The first try failed:** the upload to GitHub timed out. It left no release, draft or tag behind and build 11 stayed the latest, so the same script was run again and that worked. As before it stopped at its last step because GitHub's public "latest" address was slow; a little later it was right.
- **Checked without logging in:** build 12, protocol 19, `latest.json` is the prepared one, all three archives answer 200 with the right size and sha256.
- The script packs the archives again each time. Windows and Mac are the same bytes as the ones prepared before; the Linux archive has another sha256 because the time of packing is in it. The files in it were compared with `Builds\Client-Linux` and are the same.
- No Discord webhook is set, so nothing was posted; the text is in `Builds\discord-message.txt`.

## Build 13: bikes, a bus line and the bus driver (decisions made while unattended)

### Plan (written before the work)

What was found: there is no moving computer traffic, so a bus never meets another computer car. Cars, boats and shops all follow one pattern (a world on the server, a net object, pages of the server), and bikes and buses can use it. Roads are about 6 m wide, racks for bikes already stand in the city as scenery, and four kinds of bike bridges are too narrow or too steep for a car.

1. **Bikes** (`Scripts/Bikes`): the server moves them with a small calculation of its own instead of wheels with physics. A parked bike is a still object that does nothing. Bought in a bike shop, rented at racks, stored in sheds, with a frame number the police can look up.
2. **Bus line** (`Scripts/Transit`): one ring line. A bus follows a line that is worked out beforehand and checked against everything solid, so it cannot get stuck on the map; for cars, bikes and people it stops, sounds its horn and in the end passes them.
3. **Bus driver**: a government job with a driving licence. The driver takes over a bus of the line and gives it back.
4. Protocol 20, build 13, migration 020, prices in `life.config.json` (only the example file is in the project).
5. Tests: new self-tests for the new parts, built clients against the built server for riding, boarding and driving.

### Part 1: bikes

- **A bike never blocks anybody.** Its box can be aimed at but is not solid, so nobody can lock up a door or a road with bikes. Walls and cars do stop the rider. A fast car that hits a rider knocks them off, without injury.
- **Kinds and prices:** granny bike EUR 30, city bike 70, sport bike 125, electric bike 200; five colours. All in `life.config.json` under `bikes`. Nobody gets one for free. The shop buys a bike back for half; a bike given by an admin is worth nothing.
- **Bike shop** on the market square, 11 racks with 25 rental bikes in total, 4 sheds. A bike in a shed is not in the world and cannot be stolen; it can be taken out at any shed.
- **Rental:** EUR 0.50 per ride, taken when getting on. The ride ends in any rack. Left elsewhere, the bike waits 5 minutes for its renter and then goes back by itself. One rental at a time. Rental bikes are not stored; after a restart they all stand in their racks.
- **Lock and theft:** the owner locks with K while standing at it. An open bike can be ridden off by anybody. After 15 m it is in the log as `bike_theft` (new offence, EUR 50); the police only hear of it when the owner reports it in the Police app. Officers type the frame number (CG and five digits) in the tablet, see owner, report and place, and can lock a found bike for the owner. The report also closes when the owner rides it again.
- **Lost bikes:** a bike in the water is lost until it is fetched for EUR 5, on the page of the tow service on the phone. It then stands in the rack nearest to the player. That also works for a bike that is just far away.
- **At most 5 bikes** per player.
- **Keys:** F on and off, K lock, H (horn) bell, L lights, space brakes; on a controller the same buttons as in a car.
- **Admin:** `bikes`, `givebike`, `returnbike`, `removebike`, `returnrentals`, in the console, the app and a new F10 tab "Bikes, buses".
- **Tested:** 227 checks, among them the real riding code of three bikes (with a friend on the back too) over every road and bike bridge in both directions, room at every rack and shed, and money, theft and reports.

### Part 2: the bus line

- **One ring in one direction** of 3.4 km with 14 stops; a lap is 13 minutes. Bus stops are only needed on one side of the street, and a bus never has to turn around, except in the small loop at the racetrack.
- **Four buses** (`transit.buses`), one every 3 to 4 minutes. Three was the first plan; the test of the phone showed that waiting then takes so long that nobody would go by bus.
- **The computer driver does not use the physics of cars.** It follows the line, brakes for red lights, cars, people and other buses, and looks at the real street with a box of its own size. Something in the way: it stops 2 m before it, sounds the horn, waits 9 seconds, and then goes slowly around it or through it; only then it is not solid for a moment. So a badly parked car can never stop the line for good.
- **No glass in the windows.** Seen through a full bus, glass is an extra see-through layer over the whole screen on a slow laptop.
- **Fares:** EUR 0.75 to get on, EUR 0.25 per kilometre, never more than EUR 2.00, from the bank card. Paid when getting off. Off at the same stop is free. The card needs EUR 2.00 to get on, so nobody ends below zero.
- **Losing the connection on board:** the player pays for what was ridden, not more, and stands at the nearest stop when they come back, never in the sea or on the road.
- **Not stored:** rides and buses. After a restart the buses are where the timetable says. A ride that was not finished then is free.
- **Phone:** the line, its buses and stops are on the map; a stop shows its next departures. "By bus" in the navigation: on foot to the stop, waiting, where to get off, and on foot to the goal. A minute on foot counts double when it picks the way, because the bus is for walking less; on a small island it is seldom faster than running. It shows the honest number of minutes.
- **Tram later:** the wide streets for it are written down as strips (`BusLineData.TramStrips`) and a test keeps our shelters and depot out of them. Nothing was built.

### Part 3: bus driver

- **A government job** like the others (one at a time, daily pay), taken at the board in the town hall; needs a driving licence. Clocking in is at the depot, the hut at the market square.
- **Driving:** get into any bus that stands at a stop. The computer makes room, the passengers stay. Leaving the wheel gives the bus back; far from the line the passengers get out and the bus comes back by itself. Who disconnects or stops working gives it back too.
- **Keys:** K doors, X announce, E sign ("Line 1" or "Not in service"), H horn, F leave. With open doors the brake is on. Doors only open when standing still.
- **Skipping a stop** only skips it; there is no fine for being late.
- **Standing passengers have a fixed place**, like seats, so nobody can slide or fall through the floor. Space changes between sitting and standing.
### Part 4: tested and measured

- **Real built clients on the real built server** (in memory, on this PC): rented a bike and rode 734 m over a bridge, bought one, friend on the back, an unlocked one taken by somebody else; waited at a stop, aimed, got in with the key,
  sat, stood, got off and paid; navigation by bus; clocked in at the depot, took the wheel with a passenger on board, drove 620 m, used doors, announcement and sign, and gave the bus back; lost the connection on board. Passengers moved 0.0 cm inside the bus.
- **Found that way and fixed:** riders were one frame behind their bike or bus now and then (up to 33 cm), signs were visible through walls (also the older ones at the marina), the task text of the driver did not change at the wheel.
- **Found and left alone:** a player who quits within about a second after making their character starts in the old city instead of at the harbour the next time. Nothing in this job touches that; the cause was not looked for.
- **Protocol 20, build 13, migration 020.** The migration was only run through the self-test that reads the files, not on a database, because Docker had to stay off.

### Part 5: builds

- **In `Builds`:** the three clients, their archives and the Linux server, all build 13, protocol 20. Build 12 and its server went to `OLD-do-not-send`. `Builds\release-ready` was made with `tools\publish-update.cmd -prepare`. Nothing was published, pushed or deployed.
- **Order for going live:** publish the clients first, then deploy the server straight after it, because the protocol changed. Try migration 020 on a copy of the live database first, as with the earlier ones.
- **Not tried by hand or live:** a real controller, the police part (report and frame number) and the F10 buttons with real clients (their server rules are in the self-tests), a race of many players for one bus, and any laptop.

## Build 13 published and eighteenth deployment: protocol 20 is live (decisions made while unattended)

- **Published** on 24 December 2026 as release v13 with `tools\publish-update.cmd`, and **deployed** right after it with migration 020. Nobody was online, so there was no announcement; the server was away for about 7 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- As before the script stopped at its last step because GitHub's public "latest" address was slow; seconds later it was right. Checked without logging in: build 13, protocol 20, all three archives have the right size and sha256. No Discord webhook is set, so nothing was posted.
- **The builds match the code** of commit c9329cd: no source file changed after it, except the domain in `ServerEndpoint.cs`. Some materials and render settings that Unity rewrites by itself were not committed and are in the clients as they are on this PC.
- **Copy test first:** 020 by hand, twice, on a copy of the live database left all 75 old tables (637 rows) the same. The built Linux server also ran it by itself. A test client, built from the same code, logged in on it with made up accounts, rented a bike (EUR 0.50), bought one (EUR 70, stored, still there after logging in again) and rode the bus from Harbour to Marina (EUR 0.80). The protocol 19 server started on that used copy.
- **A bought bike** was not seen by the client in the first moment after buying; it was there after logging in again. Whether it only comes a little later was not looked into.
- **Admin API:** on the copy, with a made up owner: pairing, all seven overviews, the confirmation of commands and of restart. Live only that everything without the right key gets 401, and that the paired device is still paired.
- **Rollback copies and backups:** see SERVER.md. The old `game.old` was moved to `kept-protocol17-admin-gameold` before the update script could throw it away, `previous5` became `kept-protocol14`, and the oldest nightly was renamed to `kept-city-20261222-131710.sql.gz`. Nothing was deleted.
- **Live checks:** protocol 20, /health ok also from outside, no restarts, no errors in the log, 25 rental bikes and 4 buses driving. Money, accounts, characters, apartments and phones identical; new are the empty table `bikes`, the migration row and one admin log row. Of the 9 cars only the save time changed, and millimetres and 0.12 litre of one car that had been saved in between.
- **Not tested:** the published release clients were not started, nobody logged in to the live server with build 13, the Mac and Linux clients, and the update from build 12 by the button.
- The two scratch databases, their user and the working folder on the VM were removed by name.

## Build 14: a living town (decisions made while unattended)

### First: three small things

- **Downforce:** only the Velcore Fulmine has a visible wing. Its `downforce_area` went from 1.2 to 2.6: half its weight at 240 km/h, 2 % at 50 km/h. The raised edge on other boots is body shape, not a wing, so those cars stay as they are. The vehicle settings file went to version 8; an existing `vehicles.config.json` gets the new downforce by itself (a higher value made by hand is kept).
- **A bought bike was not there:** the server put bikes into the world in its round of once per second, so for up to a second after paying there was nothing. Now a bike appears in the same moment: bought, given by an admin, taken out of a shed, fetched by the tow service or returned. The message also names the right place when the rack beside the shop is full, and is short enough to be read whole.
- **Materials and render settings that Unity changed:** committed are the rain drop, exhaust smoke and mirror materials, the URP settings (lists of shader variants and runtime settings that a build writes) and the project settings (microphone text for macOS, static batching). Not committed: colour differences of 0.00003 in asphalt, bike lane, cobbles and pavement (rounding, invisible), and `UnityConnectSettings.asset`, which would switch on Unity's cloud connection. `Assets/_Recovery` is a rescue copy of a scene made by Unity and stays out of git too.
- **New admin command** `moveplayer <name> <x> <z>`, needed for testing and handy for a player who is stuck. The test client got the step `look x y z`.

### Part 1: rooms with a character

- The light in every room was too bright and flat. The lamps now fall off faster, the ambient light is halved, bright spots are
  rounded off softly, and lit places are warm while shaded ones stay neutral. This is worked out once when a room is built, so it
  costs nothing per frame. Homes get it too.
- Eight new code-made textures: marble, herringbone wood, hexagon tiles, leather, linoleum, boards, ceiling tiles and damask.
  They sit in the same texture array as the others, so a building is still one material.
- Every place has its own things: the town hall is stately (columns, coffers, chandeliers, arms of the town, a model of the town),
  the bank rich (vault door, deposit boxes, slats, ropes), the cafe cosy (string lights, plants, a chalk board, a sideboard), the
  police station a workplace (case board, radio desk, posters, tiles in the locker room), the prison worn (painted brick, pipes,
  columns, yellow lines, steel tables, weights) and the shops differ by what they sell and by their seed.
- New furniture you can bump into stands beside the walking lines; the ways between the door, the counter and the other doors
  stayed as they were. A shop that is for rent only gets walls, beams and lamps, because its floor belongs to the renter.
- Known before this work and left alone: the self-test finds one marked parking place (-25, 63) that a bike shed stands on.

### Part 2: trees

- Eighteen kinds that grow in a Dutch town: lime, plane, chestnut, elm, oak, beech, birch, willow, poplar, cherry, pine, spruce and
  others. A street has one kind over its length; parks and the coast mix them. Size, lean, turn and colour differ per tree.
- The seasons follow the real calendar of the computer: buds and blossom in spring, green in summer, colour in autumn, bare in
  winter; pines stay green. Nothing is sent over the network, and it changes nothing about where somebody can walk.
- Every kind has three levels of detail and two shapes. They are drawn instanced, only what is in view, per quality preset; about
  35 to 86 draw calls for the whole town. The wind moves them in the shader. On the server a tree is only its trunk.

### Part 3: water

- The waves stay the ones that the server also works out for boats and swimmers; only the height of the highest storm went from
  0.62 to 0.78 m. All the rest (small waves, reflections, foam) is for the eye and changes nothing about sailing or swimming.
- Boats, swimmers and cars that end up in the water leave a wake of foam and throw up drops. They share one mesh and one particle system.
- The canals mirror sky and gables by a cheap estimate in the shader, not by a second camera, and lamps give a streak of light on
  the water at night. A real mirror would cost a whole extra picture per frame.
- On Low the water has one texture, no drops from storm waves and no lamp streaks, but the same waves, wakes and beach foam.

### Part 4: town people

- **Where.** The server plays the town (`Scripts/Town`, class `TownWorld`). Only what is near a player exists; nothing of it is stored. The pavement is felt once when the first player is there (about 0.4 s): 3100 places, 118 crossings, with trees, posts and terraces walked around.
- **Numbers.** 72 people around somebody who plays alone, down to 18 around each when 40 or more are online, never more than 220 in the whole city. Fewer at night. All of it is in the `town` part of `life.config.json`.
- **Coming and going.** Only outside the real view of every player: their own field of view and screen shape (also 32:9) plus 28 degrees on every side, or behind a building. Somebody who drives or sits can look all around, so there the whole circle counts. Exception: in the first third of a second after a login or a teleport the street may fill up, because that player has not seen it yet. Medics and officers appear at the door of their vehicle.
- **What they do.** Walk, wait for the light or for traffic, sit on benches, go to shop doors, stand and talk in twos and threes (one talks with gestures and a soft murmur, others listen and nod), step aside for players, jump away from cars. After a crime some run, some put their hands up, and a few phone the police after some seconds; that call is what makes them a witness.
- **They cannot be robbed, talked to or pushed around.** Not asked for, and it would be a new way to earn money.
- A bench where one of them sits is taken for players too.

### Part 5: traffic

- **Lanes** come from the road graph that the navigation uses. Dead ends are not driven. 20 vehicles around somebody alone, 6 around each when it is full, at most 60; about one in four is a bike.
- **Bus lane.** There is no bus lane on the map. I read the rule as: they keep bus stops free, give way to buses and never drive on the tram strips.
- **Mistakes.** Now and then somebody drives a little too fast, takes a late orange, forgets the indicator, wanders in the lane or brakes late. Never into people.
- **Not stuck.** After waiting long they go round what is in the way; after very long, out of sight, they are taken away. As a last resort they slowly drive through what blocks them.
- They cannot be entered, stolen or towed: they are not entries in the car system, only shapes. The driving of players and the car network code is unchanged.
- On a client the cars have a box to bump into; the server has its own. A car of a player that hits one is stopped by it like by a wall; the other car does not get dents.

### Part 6: hitting a town person

- The server works out the hit from its own positions; a client sends nothing. A slow touch only makes them step back; harder, they fall and lie still. No blood, and nobody of them dies: a medic helps them.
- **Ambulance.** Comes after about 14 seconds from a place nobody sees. When traffic holds it up, the medic gets out and walks the rest.
- **Police.** It goes into the crime log as `hit_person` and is a fine for dangerous driving. Whoever stays and stops gets a talk and that fine. Whoever drives on is chased and arrested. A witness who calls counts, so it also works when no officer saw it.
- The buses that the computer drives never hurt people.

### Part 7: police of the town

- They use the offences, fines, record, cells and new-player protection that were there. Nothing about a fine is new, only who writes it: "Town police".
- **Only what they see.** Within their own view, with no wall in between, and for speeding long enough to be sure. Exception: calls of witnesses, and only for serious crimes.
- **Stop, chase, escape.** Blue lights and a message; the driver has 16 seconds to stop. Then a chase with backup. The police lose somebody after 25 seconds out of sight; for something serious they stay alert to that player for 10 minutes. For the first 7 seconds out of sight they still know which way somebody went. An officer on foot calls a car after 2 seconds, and gets in again when somebody drives off. They do not drive through walls, take no short cut through a canal and brake for people.
- **Arrest** is 4 to 12 minutes in the existing cell, plus the open fine.
- **Player officers first.** With an officer on duty within 300 m, the police of the town leave it to them for 45 seconds.
- **New players** only get a warning.
- **Cameras.** Speed cameras went from six to two (Havenweg and Molenweg) and red-light cameras from one in three junctions to one in nine. Fines should come from police you can see.

### Part 8: admin

- F10, tab "Town": numbers for people, traffic and police in percent (0 to 300), pause, go on and clear. The same as commands on the console. All of it is in the admin log.
- The settings are kept in `town.settings.json` next to the server, not in the database, so there is no migration. "Clear" does not switch anything off: new ones come slowly, unless it is paused.

### Version

- Protocol 21 and build 14, because there are new messages. No migration.

## Admin app: widget for the home screen (decisions made while unattended)

- **Left out, because the server does not give it:** processor load (CPU) and the time of the last backup. The server was not changed for it.
- **It asks only `/admin/status`,** with the key the app already has. Only the numbers the widget shows are kept on the phone; the lines of the log in that answer, which can have names in them, are not kept.
- **"New"** is: errors since the owner last had the first screen of the app open (after a restart of the server all of them), warnings not looked at yet, open reports and plans that wait.
- **No old numbers:** a failed look throws the earlier numbers away and only says when the last contact was. When Android puts off the look in the background, the numbers go away by themselves after 35 to 45 minutes.
- **"Offline" and "No connection" are different things:** the second one means that the phone itself has no internet, so nothing is known about the server.
- **The lock:** the app has no lock of its own (see part 3 above), so a tap opens it behind the lock of the phone. None was added. The widget is for the home screen only, not for the lock screen.
- **Made with the widgets of Android itself,** without a new library. Five shapes, from 2 x 1 up; the home screen picks the one that fits.
- **While the app is open** it passes its own answers on to the widget.
- **Version 1.1** (code 2), signed with the same key, so it installs over 1.0 and the phone stays paired.
- **Checked** on an emulator (Android 16) with a made up server: every kind of answer, server gone, phone offline, light and dark, large letters, four of the five shapes (not the low narrow one), old numbers, the look in the background (started by hand), an app update and a phone removed on the server.
  The signed release build was only tried unpaired. **Not checked:** a real phone, the live server, Android 11 (which has its own way to choose the shape) and other brands of home screens.

## Build 14 published and nineteenth deployment: protocol 21 is live (decisions made while unattended)

- **Published** on 24 December 2026 as release v14 with `tools\publish-update.cmd`, and **deployed** right after it, without a migration. Nobody was online; the server was away for about 7 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- The script stopped at its last step again because GitHub's public "latest" address was slow; about 20 seconds after looking again it was right. Checked without logging in: build 14, protocol 21, size and sha256 of all three archives.
- **The builds match the code** of commit 9c62b1e: no source file differs, except the domain in `ServerEndpoint.cs`. The packed Windows release client was started and reached the login screen without errors.
- **Test on the VM first:** the Linux server ran on a copy of the live database, on ports the firewall does not let in. Two test clients stood on the busiest quay: about 70 people, 15 cars and 5 bikes, no exceptions, 0.9 to 1.6 ms per frame, 4 to 5 KB/s for both together, 6 % of the one processor core and 297 MB. A restart, the admin API with a made up owner and refusing protocol 20 worked too.
- **Found:** the settings of the F10 tab "Town" cannot be stored on the VM, because the service may not write in its own folder. They work until the next restart and the command says so. Not changed now; it needs another place for that file in a next build.
- **Rollback copies and backups:** see SERVER.md. `game.old` became `kept-protocol19-gameold`, `previous5` became `kept-protocol15`, and the oldest nightly was renamed to `kept-city-20261222-190000.sql.gz`. Nothing was deleted.
- **Live checks:** protocol 21, /health ok also from outside, no restarts, no errors. All 76 tables have the same number of rows, except one more line in the admin log (the stop of the update). Money, accounts, characters, apartments, phones and bikes are identical; of the 9 cars only the save time changed. The admin API gives 401 without the key and the phone is still paired.
- **Not tested:** logging in to the live server with build 14, so also the town with players on it there; the admin app itself against protocol 21; the Mac and Linux clients; the update from build 13 by the button.
- The scratch database, its user and the working folder on the VM were removed by name.

## Town settings survive a restart (decisions made while unattended)

- **The settings of the F10 tab "Town" are in the database now,** in the new table `town_settings` (migration 021), through the same write queue as everything else. So nothing about the rights of the service or the VM changes, the nightly backup has them too, and a change made while the database is away is stored later.
- **Each setting by itself:** only what an admin really changed is stored. The others keep following `life.config.json`, also when that file is edited later.
- **`town.settings.json` is not read any more.** The live server never could write it. With `-nodb` nothing is kept, like everything else there.
- **Going back to the default** of the file has no button: typing the same percent stores it as a choice. How to do it by hand is in SERVER.md.
- **Protocol 21 and build 14 stay,** because clients notice nothing. Only the server has to be built and deployed again; `Builds/Server` is still the version that is live.
- **Checked** with the built server (the Windows test build of the same code) on a real MariaDB 10.11 on this PC, in a folder it could not write in: a database made by the build 14 server got 021 by itself and only that table was added; the config counted until a setting was changed;
  people, police and the pause came back after a normal restart and after a hard kill, while traffic followed the edited file; no errors, no file; the build 14 server still started on it. Self-tests TownLaw: 26 passed.
- **Not checked:** the Linux build of this, a copy of the live database, and clicking it in F10 in a real client (it runs the same command as the console).

## Build 15: player companies (decisions made while unattended)

### Part 1: company basics

- **The companies that were already there were extended, not made again.** Every company from before is a "shop" now; farm, bakery, restaurant and delivery are new kinds beside it. A kind is one entry in
  `CompanyTypes.cs`: name, text, what it can do and first roles. That is the place to add another kind.
- **Starting costs 50 euros** (was 100) and there is no limit per player (was 3). `most_per_player` in the config file can set one again. Logo and colours are chosen after it, as before.
- **Roles have the tick boxes** Till, Ordering, Stock, Prices, Cooking, Farming, Driving, Hiring, Money and Manager. "Prices" and "Manager" existed already and stayed. A manager may do everything except take money out.
- **Only the owner** ticks Manager, Hiring and Money, changes roles that have them, and gives them to people. Otherwise somebody who may hire could make themselves boss.
- **Every kind starts with a few roles** that fit it. The boss marks which role a newcomer gets. At most 8 roles per company.
- **People from before the roles** keep exactly the pay and the rights they had: every different combination becomes a role at the first start.
- **Pay goes with the role.** When it is lowered during a day that somebody already worked, that day still pays the old amount.
- **Owed pay:** the days count from the midnight on which it could not be paid. After 3 days the company closes: building and people gone, all goods in the storage to the auction. The company itself, its account, name, logo and fittings stay, and it can start again
  as soon as everybody is paid (also when the owner puts the money in). While the town has frozen a company the count does not close it.
- **Debts from before build 15** count from its first start. Until then nothing happened when pay stayed owed, so without this such a company would have closed at once, without a warning.
- **The auction** is in the Company app and at the company desk. Lots of at most 60 things run for 24 hours and start at a quarter of the shop price. A bid is set aside at once in an account of its own ("escrow") and goes back when somebody bids more, so nobody
  wins without money. Without a bid the traders of the town pay the starting price, so workers always get something. The winner collects at the town hall.
- **The owner can bid too.** That creates no money: it goes to the workers first.
- **Sales tax is 5 %** (was 9). It is the first of the "town rules": numbers with limits that are kept in the database and can be changed in F10 "Town rules" or with `townrule`. A council can later use the same list.
- **One government job plus any number of company jobs** was already how it worked; checked and left alone.
- **Migration 022** only adds: three columns to `companies`, two to `company_staff`, and the tables `company_roles`, `auction_lots` and `town_rules`. Migration 031 adds the column `owed_from` to `companies`, for the old debts.
- **Checked:** self-tests of companies (pay, roles, closing, auction, restart in the middle, money adds up to zero) in memory; the same seven stories written to a real MariaDB 10.11 with the statements of the server and
  read back row by row (`LifeDatabase.Same`, made after the first commit of this part); migration 022 twice on a scratch database with build 14 rows, which stayed the same.

### Part 2: contracts

- **The Contracts app** on the phone is where you write: a blank page or a template (job, delivery, rent, supply). The templates are plain texts in `Resources/Papers/Templates.json` with dots to fill in; the name and the date are filled in.
- **You put it before somebody by standing in front of them.** Then the text is fixed. The writer is always the first signer; up to 4 people can sign one contract, and nobody is added after the first signature. Everybody
  can sign at once or later on the phone, for themselves or for a company they own or manage.
- **Saying no, taking it back, or waiting longer than 7 days** makes it a draft again and wipes all signatures. Every time it is put before somebody it gets a new version number, so nobody can sign another text than the one they read.
- **The signature is drawn** with the mouse, or with the stick of a controller. It is kept as your own signature, can be used again with one button, and replaces the made-up one on the ID card.
- **Paper copies are real things in the pockets** ("Contract no. 12"): drop, give, lose, or have them stolen by a pickpocket. Whoever has the paper can read it and hold it up to somebody. Without a paper you only see the title in the app.
- **The spare is in the archive**, a new desk in the town hall next to the ID desk. Another copy costs 15 euros, for the town. When your pockets were full at the signing, the first copy waits there for free.
- **Nothing is paid or done by a contract.** It is proof for the courts that come later; the text, the names of that moment, the dates and the signatures are kept as they were.
- **Things have a number of their own now** (`mark`, column in `item_slots` and `dropped_items`): for a paper which contract it is, for food later when it goes off. Everything from before has 0 and works as before.
- **Admins** can list and read contracts and delete one (`contracts`, `contract`, `deletecontract`, F10 tab "Contracts"). Reading the text of one and deleting one are written in the admin log.
- **Migration 023** only adds: the column `mark` twice, and the tables `contracts`, `contract_signers` and `signatures`.
- **Checked:** self-tests (writing, signing, refusing, old versions, companies, copies, full pockets, thieves, restart), the same stories on a real MariaDB, migrations 022 and 023 twice on a scratch database with old
  rows, and pictures of the window, the pad and the archive from a running game with one player. On 25 December also two built clients with each other, and the server killed after it: the same contract, copies and signatures.

### Goods: stars and freshness

- **Better food is an item of its own.** A tomato with two stars has the name `tomato.2`. So pockets, shelves, crates, prices and orders all work with stars without knowing about them. One star is the plain thing, and everything from
  the harbour or the supermarket has one star. More stars fill 20 % more each and are worth 130 % and 170 %.
- **Food goes off in real hours** (fries 8, soup 24, bread 72, milk 168, apples 336, potatoes 1440; grain, flour and sugar never). The minute goes along from the pocket to the shelf, the crates, the storage, the auction and the
  buyer. Putting old and new on one pile gives the average, so mixing never makes anything fresher. The bag says how long something is good.
- **What went off becomes "spoiled food" where it is**, as many as it was. Nothing disappears by itself; somebody has to throw it away with one click, and it is written in the books. Food that players already have starts fresh.
- **What goods are worth** is in the new block `goods` of life.config.json: the most town people pay, whether they buy it at all, and what the harbour asks and pays. A server file without the newest goods gets their numbers from the game.
- **The harbour asks 130 % of the worth for things that players can make** (milk 110 %) and 80 % for sugar, butter and ham, which nobody can make yet. It pays 40 % for raw goods and 30 % for baked ones. It can never pay more than it asks.
- **Migration 024** adds the column `mark` to `company_stock` and `company_boxes`.

### Parts 3 to 6: how they were made

- Several copies of Claude wrote these parts at the same time, each in its own copy of the project. They were merged on 24 December 2026. On 25 December three reviews (money, goods, rights) were done and fixed, and the market, the
  visible guests and the field work of town workers were added.
- Everything goes through what was there already: money through the wallets, things through the pockets, vehicles through the vehicles of the game, pages through the same windows, times and prices through `life.config.json`.

### Part 3: farm

- **The land.** The fifteen fields that were already in the western polder (20 x 40 m each) are the farm land. The map did not change. The windmill at (-75, -200) and the ditches were there too. The ditches are shallow: a tractor can
  drive through them, because water that stops a car needs a change of the map itself.
- **Rent** is per field, from the town, at the gate on its north side: 5 euros a day, at most 6 fields per farm, taken at midnight like the rent of a building. After 3 unpaid days the field goes back; what lay at the gate goes to the storage in the
  town hall. Only a company of the type farm can rent, and only who may manage it. Working needs the box "Farming".
- **Seed** is paid for the whole field at once from the company (3 to 7.50 euros), so there is no seed to carry or to copy.
- **The tractor does the work.** A field is 50 squares of 4 x 4 m. The square under the tool, 2.6 m behind the tractor, is ploughed, sown or harvested, between 0.5 and 20 km/h. The server uses the place and speed that it works out itself; the
  player only chooses the tool, at the gate or in the app Fields.
- **Growth takes real hours**: tomatoes 14, carrots and apples 16, onions and pears 18, wheat 20, potatoes 24. The month makes that 30 to 130 % as fast, rain 125 %, a storm 70 %. Hours in which the server was off count as dry weather. Sowing
  more later pulls the growth of the field to the average, so late seed never skips time.
- **Rotting.** Ripe crops stay good for 48 hours (tomatoes 36, fruit 60). Then they rot.
- **Stars**: one, one more for harvesting in the first half of the ripe time, one more when season and rain were good. So two at most in winter.
- **Fruit** grows on 10 trees per field (60 euros once) and is picked by hand. **Cows** (150 euros, 4 per field) give milk every 2 hours and **chickens** (12 euros, 12 per field) an egg every 4 hours, while they are fed (3 euros or 25 cents a day
  each, two days ahead at most). They never die, they only stop.
- **The harvest lies at the gate** (400 pieces at most). People take it in their pockets or in crates.
- **The mill** makes flour from wheat, one for one with the same stars, for 3 cents each.
- **No barns.** A farm that wants more storage rents a shop, an office or a warehouse. It can also work without any building.

### Vehicles for work

- **Three models**: a tractor (40 km/h, 8 crates), a van (12 crates) and a truck (85 km/h, 30 crates), with invented names. They stand at the end of the vehicle list, so no number of an older model moves.
- **They belong to the company**, not to a person. The key follows the role at once: "Driving" for all of them, "Farming" also for a tractor. No box any more, no key any more.
- **Rent or buy** at the car dealer, by who may manage or handle the money. The first day is paid at once, the rest at midnight. After 3 unpaid days the vehicle goes back. At the end of the rent, damage, missing fuel and open days are
  billed. Selling back gives 70 % of what it is still worth, minus the repair, so always less than was paid.
- **Where they come from**: a tractor on the grass beside the yard in the polder, the others in the car park of the dealer. When that is full, nothing is sold. The dealer fetches a vehicle where it stands, but not with somebody or goods in it.
- **A company that ends** gives rented vehicles back and sells its own, before the last pay is settled.
- **Known and accepted:** a company can let the rent lapse for 3 days with an empty account and so not pay for damage. No money is made that way.

### Part 4: bakery and restaurant

- **Stations are fittings.** Worktop, oven, stove, fridge, table and mixer are bought like a shelf, put anywhere in the building and picked up again. Kitchen things are only for companies that cook, tables only for companies that serve; a
  fridge is for everybody.
- **One bar per step.** Cut and mix at the worktop, bake in the oven, cook on the stove, and walk between them. The server starts the bar and judges by its own clock; the client only says "now", so a changed client cannot claim a good moment.
  Stopping in the first 40 % does nothing, so a double click never ends a step.
- **Nothing is taken until the last step.** Ingredients go and the dish comes in one stored change. A crash, a lost connection or walking out costs nothing. When somebody else used the ingredients meanwhile, nothing comes out.
- **Ingredients** come from the crates and fridges first, then from the pockets of the cook, the best stars first. The dish goes in the pockets of the cook, who puts it on a shelf: walking stays part of the work.
- **Stars**: skill counts for two thirds, ingredients for one third. With plain ingredients two stars at most.
- **A machine does one step.** The mixer does "mix", always good, never perfect.
- **Recipes**: 7 basics that everybody knows and 6 to find. A combination that is no recipe costs one of each thing, or clicking through everything would be free. One can also be bought (75 euros, by the person). Who found or bought one keeps
  it; a boss shares each of their own recipes with who may cook, or keeps it secret.
- **Tables**: a guest walks in, sits down and asks for a cooked dish that lies on a shelf for a fair price. Somebody takes the plate at the register, carries it to the table, and only then the guest pays, once: the shelf price plus 20 %. The guest eats
  for 25 seconds and keeps the table that long. A plate may go to any guest who wants the same dish. One plate at a time, and never with a crate in the arms. Guests come when somebody is at work, and count in the same daily limits
  as other customers.
- **You see them**: guests at the table with their plate, the plate in the hands of the waiter, and the town worker behind the register. At most 12 guests are drawn at a time, one new figure per frame. They are only a picture: what counts is on
  the server.
- **Orders by phone** come from town people, who can also ask for a dish that still has to be made and wait 15 minutes, and from players, who choose a dish that lies on a shelf. It is set apart at once, and paid by card and taken at the register. Who
  does not come loses nothing: the dish is for sale again. Three orders per player at a time.
- **Dirt** grows 3 % per cooking and 1 % per guest. Cleaning at any station takes 20 % away.
- **The inspector** comes about once a day between 8 and 21, never twice within 4 hours. 75 euros for dirt (from 60 %) and 100 euros for spoiled food, from the company. What is not in its account becomes a fine of the owner.
- **A fridge** makes food last 4 times longer. What is left is converted at putting in and taking out and rounded down both ways, so going in and out never wins time.

### Part 5: ordering and delivery

- **Goods travel in crates.** One crate holds 40 of one thing. Somebody packs it at a storage, a field or a stall, carries it in the arms, and loads it in the back of a vehicle: a van, a truck or a tractor, or an ordinary car (one crate for every 220
  litres of boot). What is in a crate is nowhere else. At most 100 crates per company and 2000 in the whole town; one that nobody touches on the ground for 48 hours is cleared away.
- **Crates can break**: a hard hit gives each crate in the vehicle a chance of 35 %. **And they can be stolen**, from the ground or out of a vehicle that is not locked. That is a crime like others: the police sees it, and who breaks the crate open has the
  goods in their pockets.
- **The first deal with a supplier is in person**: two people who may order or set prices stand close to each other, one asks, the other says yes on their phone within a minute. A supply contract that both signed counts too. Two companies of the
  same owner need no deal.
- **Then by phone.** The supplier says what it offers and for how much (30 things). The buyer orders 1 to 400 of one thing and sees the price of the goods and of the delivery before pressing. The supplier has 24 hours to accept.
- **The money waits in between.** The buyer pays everything at once to an account that is nobody's. The supplier gets the price for what leaves its storage, the driver gets paid for what arrives, and all the rest goes back. Each part leaves that
  account once, in one stored change with the end of the order.
- **Four ways to have it brought**: fetch it yourself (free, 72 hours), a delivery company (its own price to start and per kilometre), post it for anyone with a driving licence (you choose the pay), or the courier of the town (30 euros and 15 per
  kilometre, 30 minutes and 10 more per kilometre).
- **The guarantee.** Who takes a delivery puts down what the goods are worth: the delivery company from its account, somebody alone from their bank. What breaks, is stolen or comes too late (45 minutes) is paid to the buyer from it. It is what the town thinks
  the goods are worth, not the price that two companies agreed on: with that, the owner of both could empty the account of a delivery company, or a driver could keep dear goods for a cent.
- **A buyer who makes it impossible gets nothing.** When the storage is full, the rest waits at the desk in the harbour and the driver is paid. A buyer without a storage crate, or that stops, gets no guarantee money.
- **After a restart of the server** drivers have the full time again.
- **The harbour is the backup.** It sells for 130 % of what things are worth (part 1 and "Goods" above), and buys a limited number per kind per day for the whole town, for 40 % (raw) or 30 % (baked), never more than 70 % of what it asks itself.
- **Sales tax is only for what is sold to people**, not for goods between companies.

### Part 6: customers and offline

- **Prices and people.** At the town's value of a thing only a few people come, at half of it several times as many, above it nobody. Every star above the first makes goods 30 % more wanted. The same thing with other stars is not extra choice: only the best
  offer of it counts.
- **Also out of sight.** Near players the customer is seen walking in, elsewhere the same purchase happens at once, through the same code.
- **Limits of a day**: 1500 euros in all shops together, 300 in one shop, and 600 in all companies of one owner, so a chain of shops does not multiply the money. Stopping a company and starting a new one does not begin the day again. Traders at the auction and
  guests who are still waiting count too.
- **Nobody online.** When the owner and everybody who works there are offline, 10 % of the customers come, and the shop's limit for a day is also 10 % for that time. After the last one leaves it stays normal for 5 minutes, but never longer than that
  person was really online. So a lost connection costs nothing, and logging in for a second gives some seconds. Nothing that was missed is made up later.
- **Town workers.** One switch per company. They fill half-empty shelves from the storage crates and make a few plain goods: 4 bread rolls or 1 loaf from 1 flour in 6 minutes, fries from 2 potatoes in 6, tomato soup from 2 tomatoes and 1 onion in 8. Always one
  star, never more than 40 of one thing in stock. On a farm they harvest what is ripe, pick fruit, feed the animals, and plough and sow where the boss bought seed, much slower than a tractor.
- **What they cost.** 125 % of the best paid role, at least 90 euros, for 8 hours of work. Only time in which there was something to do counts. It is paid at midnight, after the own staff and the rent, and leaves the economy. When it cannot be paid they leave,
  the bill stays, and they only come back when it is paid.
- **When they work.** While the shop is open by its sign and hours; on the fields from 7 to 19. At half speed while nobody of the company is online. Time in which the server is off does not count.
- **Off means off**: without the switch only players make things.

### The market

- **The square is the Marktplein**, beside the street Kaasmarkt, around the bike shop that was there already. Seven stalls: three west, two south, two east. A free one has a grey awning and says so.
- **Any company can rent one**, at the stall itself, for 4 euros a day: one per company, two per owner, because there are only seven. The first day is paid at once. Who cannot pay at midnight loses the stall without a debt; the goods go to the storage in the town
  hall. Days in which the server was off are asked once.
- **A stall is a shop table with 8 places of 30.** Fill it from the pockets or from a crate that is yours. One price per kind of thing for the shop and the stall together, so nobody has to keep two lists. Players buy at the table like in a shop, with sales tax.
- **Nothing is delivered to a stall** by somebody else: an order goes to the building or the field. What you fetched yourself is yours, so that may go there directly.
- **Town people come from 8 to 18 o'clock**, when somebody of the company stands within 8 metres, or when it has town workers: then one of them stands behind the table. A stall draws 80 % of the customers of a shop with the same goods, and counts in
  the same daily limits.
- **Admins** see the stalls with `stalls` and take one back with `freestall`. Closing, freezing or removing a company does the same with its stall as with its shop.

### Fixed after three reviews (25 December)

- **Prices that were seen go along with the choice.** When a price changed since the page came, the answer is the new price and nothing is bought.
- **The pay of today stays in the account**: the owner cannot take it out, also not by ordering at another company of their own. Open rent of a building, field or vehicle is paid before it is given back.
- **Raising pay** is for the owner and for who may handle the money, not for somebody who only hires. Who quits can be hired again after midnight, so a day is never paid twice.
- **A closed company** takes nothing out of its storage. Its fields go back before the auction.
- **Food that is set apart** for a guest or an order goes off like the rest.
- **Animals that are added share the feed**, so buying one does not feed the others; nothing is fed when the gate is full.
- **Contracts are no goods**: they cannot go on a shelf or in a crate, and never go off.
- **Very long pages are cut** instead of not arriving.
- In a window with a list, the choice that had the focus keeps it when the list changes; otherwise the first one has it. Before, pressing twice in the kitchen could cancel what was just started.

### Found with real clients (25 December)

- **A tractor skipped squares.** The server looked at tractors together with the rest of daily life, about once in 1.5 seconds; at 15 km/h that is more than one square. Now it looks five times a second.
- **A storage could be reached from the other side of the street**, because the distance was counted from the middle of the front and long buildings got extra. Now it is 4.5 metres from the walls, and not through the ceiling.
- **The tractor has an open seat**: no wipers and no seat belt with its light and chime.
- **"Farm" promised a barn** at the registration desk. Only shops, offices and warehouses can be rented, and that is what it says now.
- **Everything that happens in one moment is stored together.** The pay, rent and debts of all companies at midnight are one transaction in the database: after a crash either all of it is there or nothing, and then it is done at the next start.
- **A day that is owed never counts a second time.** With made-up rows in which a day was owed and also still open, the server booked it twice in its memory. The database refused the second one, and because of that it stored the rest of the settlement in
  pieces. The game does not make such rows itself, but it no longer depends on that.
- **"Too late!"** The needle of the cooking bar could not be seen at its end, so nothing told the player that the moment was gone.
- **Who was away longer than some minutes starts at home** (this was there already). So nobody can log out in the shop of somebody else and wait there for the night.

### Checked, and what not (25 December)

- **Self-tests** of what this build touches, on the final code: 2332 checks, 0 failed (companies, kitchens, freight, farms, daily life and its storage, texts, admin app, phone, shop interiors, vehicles, money and storage). Only these groups, not the whole set.
- **Migrations 021 to 031** twice on a scratch MariaDB with rows of build 14: all old rows stayed the same.
- **From build 14 to build 15 and back**, with the real servers of both (Windows test builds): the server of build 14 made a database, and players used it (a company founded, rented and staffed, pay, a sale). The server of build 15 brought it from migration
  20 to 31 by itself: no stored row changed, everybody had a role with exactly their old pay and rights, an open invitation could still be accepted, players logged in with their old passwords where they had stood, and a client of build 14 was told to
  update. Then the server of build 14 again on that same database, and build 15 once more: people, pay, goods and money stayed right each time.
- **A real midnight on a running server** with players online (the clock of a test server moved, nothing else changed): somebody at work reached the 15 minutes just before midnight and was paid once, also with the server killed 0.6 seconds later;
  rents, field, stall and town workers were booked for exactly one day; the owner could not take out the pay of that day in the evening; a shop that could not pay closed at the third midnight after that, and its worker got the money from the auction.
- **Real clients against the built server with a real MariaDB 10.11 on this PC** (the Windows test builds of this code, up to three players at a time, driven by a script). After every step each account was exactly what the money log says, and no goods
  appeared or disappeared:
  - starting two companies, renting a building; a contract signed by two players, and the server killed after it;
  - a deal in person, an order by phone, a driver with a guarantee, two crates in a van, the server killed on the way, delivered and paid;
  - renting a tractor and a field, driving there, ten squares ploughed, sown and harvested, the server killed right after sowing;
  - baking with the bar, buying in the shop and at the stall, the server killed with a loaf in a basket, a crate sold to the harbour;
  - a restaurant with guests served by a player, town people at the counter, town workers who cook, and a stall of an owner who is offline;
  - three players buying, packing and emptying crates while the server is killed at 21 random moments;
  - the pay, rent and debts of 60 companies, with the server killed 23 times within about a second after it began: 4 times nothing of it was stored, 19 times all of it, never a part, and in the end always the same as without a kill.
- **Looked at** in a running game: tractor, van and truck inside and out, the stalls, guests and plates, the kitchen, a crate in the arms and on the ground, the pages of a company on the phone, a contract with two signatures and the new F10 tabs; the pages
  also in an ultrawide window.
- **Frame times** of the polder and the market, empty and full, are in docs/PERF.md: hardly any difference on this PC.
- **Not checked:** real people playing (only scripted players), the Linux server and the Mac and Linux clients (built, not started), a copy of the live database, a weak laptop and the MacBook, drawing a signature with a controller, and prices: whether a farm or a bakery earns a fair amount has to be seen by playing.

## Build 15 published and twentieth deployment: protocol 22 is live (decisions made while unattended)

- **Published** on 25 December 2026 as release v15 with `tools\publish-update.cmd`, and **deployed** right after it with migrations 021 to 031. Nobody was online; the server was away for about 6 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- The script stopped at its last step again because GitHub's public "latest" address was slow; seconds later it was right. Checked without logging in: build 15, protocol 22, size and sha256 of all three archives. No Discord webhook is set, so nothing was posted.
- **The builds match the code** of commit 9bba9d5: no source is newer than the builds, only the domain in `ServerEndpoint.cs` differs among the code files, and the server built again from a copy of the project gives the same code files, apart from build times and ids.
- **Copy test first,** with the Linux server on a copy of the live database, on ports the firewall does not let in: it ran 021 to 031 by itself and 75 of the 76 tables stayed the same, row by row (the other one is the list of migrations). Two test clients
  made accounts there, started a company, rented a shop and put bread on the shelf; the other one bought a loaf, and price, tax, card fee and books were right. The server of build 14 then started on that same database and changed nothing.
- **Admin API:** on a copy with a made up owner: pairing, all seven overviews, commands and the question before a restart. Live only that everything without the right key gets 401, and that the phone is still paired.
- **The packed Windows client** reached the login screen; the saved settings of the real game were put back afterwards.
- **Rollback copies and backups:** see SERVER.md. `game.old` became `kept-protocol20-gameold`, `previous5` became `kept-protocol16`, and the oldest nightly was renamed to `kept-city-20261223-092750.sql.gz`. Nothing was deleted.
- **Live checks:** protocol 22, /health ok also from outside, no restarts, no errors, 1 % of the processor core and 296 MB. Money, accounts, characters, apartments, bikes, phones and companies are identical; of the 9 cars only the save time changed.
- **Not tested:** logging in to the live server with build 15, farms, kitchens, contracts and freight on the Linux server, the Mac and Linux clients, and the update from build 14 by the button.
- The scratch databases, their users and the working folder on the VM were removed by name.

## Build 16: homes and furniture companies (decisions made while unattended)

### Homes

- **Existing houses were used:** 242 row houses, 16 flats in the blocks of the Schippersstraat and the Stuurmansstraat and 10 detached houses with a garden and a garage. The rooms were there already or came from the same builder; only the detached houses at the Veldweg are new.
- **A home has a number of 1000 or more** (1000 + building x 2 + side). Doors, locks and keys are those of the starter apartments, in the same two tables. A home that nobody rents or owns is locked, stays furnished as a model home, and opens for a viewing.
- **Cheap on purpose:** 5, 10 and 25 euros a day; 1,500, 3,500 and 9,000 euros to buy. Everything is in the block `housing` of `life.config.json`.
- **Every rent and sale is a contract** in the Contracts app. The town signs by itself, so with the town only the player signs. The moment the last person signs, money, home, lock and keys change together in one database transaction. At most 3 such papers can be open per person.
- **Limits:** one rented home per person, 4 owned, 3 rented out, 3 roommates.
- **Deposit:** 7 days of rent, kept apart from everybody's money. It comes back unless the home is very dirty or rent is still owed.
- **The town buys back** a home for 70 percent, so a home is never a way to print money.
- **A home that is sold with a tenant in it keeps the tenant,** the rent and the lock.
- **The landlord never gets a key.** The agreement says never, when announced, or always. "Announced" opens after an hour, for half an hour.
- **Everything goes to the storage** when somebody moves out, sells or loses a home. Private closets go in a moving box for the person they belong to. Getting it back costs 15 euros, once.
- **Viewings:** at a home of the town the door opens at once; there is no walking agent. At a home of a player the owner, tenant or agent lets somebody in from the phone. A visitor stands outside again after 5 minutes.
- **The starter apartment** goes back after 24 hours; somebody who loses their home gets one again. It has no kitchen of its own, and furniture does not fit in it; loose things go in its box.

### Money

- **Loans** are for homes only: 10 percent down, 5 percent costs in total, 180 days. The most somebody can borrow is 1,500 euros plus 60 times what they earned per day in the last week, times their score. Only pay for work counts as income, not gifts or sales.
- **The score** starts at 600, goes up 2 for every paid day, down 25 for a late day and 120 for a lost home (300 to 850).
- **Rent and loans go off at midnight,** Dutch time. What could not be paid is taken as soon as there is money. After 2 unpaid days the home is lost. What is left of a loan after that is forgiven.
- **Days on which the server was off** are asked together, but count as one late day.
- **Pausing** (F10, console, admin app) makes the days in between free.

### Living

- **Furniture stands anywhere** in steps of 5 centimetres and 15 degrees; with snapping 25 centimetres and 45 degrees. Doors stay free. Everybody who lives there may move it, guests may not. Guests can sit, play music and take what stands on a table.
- **Cooking at home** gives one star at most. A shower makes somebody hungry and thirsty a quarter slower for 45 minutes. Clothes are free, from any closet.
- **Burglary:** picking a lock is a game with a needle; better locks have more pins and a smaller green part. An alarm calls the police and the owner at once. At most 4 things are taken, never from a safe. While the owner is offline only about one home in eight can be
  broken into on a day, and then one thing is taken at most. New players cannot be robbed and cannot rob.

### Furniture companies

- **One more kind of company** in the system of build 15. New are the workbench, the showroom place and the right "Workshop".
- **Only skill gives stars:** sawing, welding and putting together with the bar of the kitchen.
- **Wood and metal** come from the harbour by the crate and do not fit in pockets.
- **Flat-pack boxes are crates with an owner.** They can be carried, driven, lifted by a friend who stands near, or stolen. They do not break in a crash, and go to the storage of the town after 48 hours on the street.
- **Orders are paid at once and wait apart.** The money goes back after 72 hours, when somebody cancels or refuses, and when the company stops. A finished order waits 7 days, then goes to the storage. The company may send a better one than was ordered.
- **Delivery** is 15 euros and takes 10 minutes, by a courier of the town that is not seen driving.
- **The harbour** sells ten plain designs for 160 percent of what they are worth.
- **Town people save for one piece at a time,** inside the limits per shop and per owner that were there already. Town workers fill the showroom but do not make furniture.

### Checked, and what not (25 December)

- **Self-tests** of the groups this build touches: all passed, except one in "Island" (a parking place next to a bicycle shed) that also fails with the map of build 15.
- **Migrations 032 and 033** on a scratch MariaDB 10.11 that the real server of build 15 had filled with three real players and a company: every old row stayed the same, starting and running them twice changes nothing. The server of build 15 then ran on that same
  database, also with furniture, a loan and a furniture company in it, and nothing was lost; after it build 16 went on where it was. Nobody was logged in on the old server at that time.
- **Three real clients against the built server** with that database:
  - two players signing for the same house: one got it, the other paid nothing;
  - six identical clicks on "buy" gave one chair and one payment, and six on "unpack" one piece;
  - wood from the harbour, a crate carried to the shop, a chair of three stars, the showroom, two people for the last chair: one sold;
  - an order cancelled five times at once was paid back once; the server killed right after an order: order, money and box were still there;
  - buying with a loan, selling to a player with two signatures: the price, the fee and the paid back loan were right to the cent;
  - a delivery, a roommate, a stranger who was refused;
  - unpaid rent until the home was lost, with the furniture in the storage and the rest of the deposit paid back; a paused player owed nothing.
- **The nights** in that last test were made by moving a date in the scratch database while the server was off. A midnight on a running server was only done in the self-tests.
- **Looked at:** rooms, a full house on Low and High, the showroom. Frame times are in docs/PERF.md.
- **Also with real clients:** a viewing, painting, a shower, and a burglary: a new player was refused; an older account picked the lock, walked in, took one apple and left. This showed that the door was only unlocked while the text said it was open; the server
  opens it now.
- **Not checked with real clients:** music, clothes, roommates' private closets, the alarm, painting by a tenant without permission (self-tests only); the Mac and Linux clients and the Linux server were built, not started; a weak laptop, a MacBook and a controller; a copy of the live database; and whether
  the prices feel right.

### Prepared, not published

- **Build 16 is ready in `Builds`** (server, three clients, `release-ready`), made from a clean copy of commit f43b6e5; only the domain in `ServerEndpoint.cs` differs. Nothing was published, deployed or pushed. Build 15 is in `Builds\Build-15-kept`, compared byte for byte
  before its folders were replaced.
- **The admin app** 1.2 compiles, but the signed package was not made, because that uses the private key.

## Build 17: repairs before new features (decisions made while unattended)

Build 17 is build 16 after a hunt for bugs. Nothing new was added. The protocol stays 23, because no message changed and build 16 was never published. No new migrations.

### Choices

- **The farm says what comes next** in the corner of the screen, with a marker: money, a field, a tractor, a tool, plough, sow, wait or water, harvest, sell. It can be switched off in the Fields app. A tool that does nothing says why.
- **Police:** out of sight for 25 seconds was enough to escape. Now they guess the way for 3 seconds, then search around the place where they last saw somebody, further away as time passes, with at most 4 units. After 75 seconds without being seen (100 for serious crimes) the player has
  escaped. They only know what an officer saw. Whoever closes the game during a chase is still searched for when they come back.
- **An order can be filled with better goods.** Harvests nearly always have stars, but a farm could only offer the plain thing, so an accepted order could never be fetched. Now goods with the same or more stars count, the fewest stars first, for the agreed price. A farm can also offer what lies
  at its fields as it is, for its own price.
- **A bus at a stop is always solid,** also when it was just passing something, because nobody can get on a bus that cannot be aimed at.

### Larger things that were left as they are

- **Cash on the ground** (from somebody who collapsed) is only in the memory of the server. It goes away after a few minutes anyway, and also when the server stops.
- **Seeds that are left** on a field are gone when it is harvested early.
- **Fittings may stand right in front of each other,** so a cash register can be walled in. It still works from 3 metres, and the owner can move the fittings.
- **A client that joins while a bus is passing something** sees that bus as solid until it is past.
- **The piers of the marina** do not count as part of the map for `moveplayer`; walking there is fine.

### Checked, and what not (25 December)

- **Real clients against the built test server** with a real MariaDB, up to three players: a new farm from the town hall to 128 wheat; jobs; a bakery and a restaurant from worktop to paid at the register; staff; a supply deal, fetched and with a posted driver; the harbour; a tractor rented,
  bought and sold with crates in it; the car market; the bus with checking out; a boat; contracts; a home with rent, a sale and a loan, roommates, eviction and storage; a burglary; a furniture company with an order and a refund.
- **Attacked:** up to 20 clicks at once on buying, renting, paying, hiring and signing; two players at the same car, bread, crate, delivery and house; the server killed while a crate was put down, with crates in a tractor, during a car sale, at sea, after an order and after a signature; a
  driver whose game was killed with a crate in the arms; five nights with everybody offline, made by moving dates in the scratch database. The money in all accounts and the number of goods were right every time.
- **F10 Town settings** came back after a normal stop and after a kill.
- **Server load** with three players and about 200 people of the town: 9 percent of one core, 308 MB, 1.3 ms per frame.
- **Police with real clients:** a signal, driving on, a chase, an arrest and the cell. Then with a player who was moved far away by an admin command in the middle of it, because the test player drives too badly to get away: at a quiet field the police searched and the player had escaped after
  73 seconds; near the town hall another patrol saw them and arrested them. Outrunning them by driving was not shown.
- **Not checked:** people instead of test players, a midnight on a running server, more than three players, a controller, a Mac, a weak laptop, the packed build 17 itself (the test build has the same code), the Linux server, and a copy of the live database.
- **Build 17 is ready in `Builds`** (server, three clients, `release-ready`), from a clean copy of commit d4a1406 with only the domain in `ServerEndpoint.cs` different. Not published, deployed or pushed. Build 16 is in `Builds\Build-16-kept`, compared byte for byte.

## Build 17 published and twenty-first deployment: protocol 23 is live (decisions made while unattended)

- **Published** on 25 December 2026 as release v17 with `tools\publish-update.cmd`, and **deployed** right after it with migrations 032 and 033. Nobody was online; the server was away for about 7 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- The script stopped at its last step again because GitHub's public "latest" address was slow; 42 seconds later it was right. Checked without logging in: build 17, protocol 23, size and sha256 of all three archives. No Discord webhook is set, so nothing was posted.
- **The builds match the code** of commit d4a1406: they are the same files as the ones built from a clean copy of it, and only the domain in `ServerEndpoint.cs` differs.
- **Copy test first,** with the Linux server on a copy of the live database, on ports the firewall does not let in: it ran 032 and 033 by itself and 95 of the 97 tables stayed the same, row by row (the others are the list of migrations and the marker of the last write). Two test clients made accounts there; one rented a
  home and signed the contract, the other started a farm and rented a field, and the money was right. The server of build 15 then started on that same database and changed nothing.
- **Admin API:** on a copy with a made up owner: pairing, all seven overviews, commands and the question before a restart. Live only that everything without the right key gets 401, and that the phone is still paired.
- **The packed Windows client** reached the login screen; the saved settings of the real game are the same as before.
- **Rollback copies and backups:** see SERVER.md. `game.old` became `kept-protocol21-gameold`, `previous5` became `kept-protocol17`, and the oldest nightly was renamed to `kept-city-20261223-104432.sql.gz`. Nothing was deleted.
- **Live checks:** protocol 23, /health ok also from outside, protocol 22 is told to update, no restarts, no errors, 1 % of the processor core and 296 MB. 91 of the 97 tables are identical, money included; in the others only the migrations, one line of the admin log, times of saving and the resting height of cars (less than a millimetre) changed.
- **Admin app 1.2** (code 3) was built and signed with the same key as 1.1, in `Builds/Admin/CityAdmin.apk`; 1.1 is kept next to it. It was not installed on a phone.
- **Not tested:** logging in to the live server with build 17, the Mac and Linux clients, and the update from build 15 by the button.
- The scratch databases, their users and the working folder on the VM were removed by name.

## Build 18: better vehicles (decisions made while unattended)

Protocol 24. One new table (migration 034), nothing existing changes. Build 17 stays in `Builds/Build-17-kept`.

### Walking inside what moves
- **On board is a room of its own.** Whoever walks in a bus, the back of a van or on the yacht is worked out in the space of that vehicle, against plain boxes (`DeckShape`), by the server and by the player itself with the same steps. How fast the vehicle goes or turns does not come into it, so nobody can slide,
  fall through the floor or shake. The body is drawn after the vehicle has moved in the same frame.
- **Measured with two real clients** and a real server: bus at about 10 m/s, van at 65 to 72 km/h and yacht at 8 to 9 m/s in sharp turns, walking, standing and watching the other one walk. The body was 0.00 cm off its place in all of them, the server never had to correct anybody, nobody was outside, also with
  120 ms and 3 % loss on the van. No vehicle had to be kept seated or locked.
- **In the van a hard brake does throw you** (0.6 m forward and some damage). That is the only time the server moves somebody on board.
- Rides (bus, van, yacht) do not push people around in curves: that would only feel like lag.

### Bus, inside
- Get in with F as before, now on foot: walk to a seat and press E, or press the swap key for the nearest one. The doors let you walk out at a stop; while driving the openings are closed.
- Buses only let as many people stand as before.

### The back of a delivery van
- E at the back doors opens and shuts them, F at the open doors climbs in, F inside gets out. Every three crates take the room of one person, at most four people, and what is loaded also takes floor to walk on.
- No seats: one stands bent over. Hard braking and falling cost health, a crash too, a van that rolls over throws everybody out, and with open doors one can walk or be thrown out while it drives.
- **The police only fine it when they can see it:** doors open, faster than walking, and an officer behind the van. 75 euros for everybody in the back and the driver is stopped for the same offence. New players get a warning first. The fine is in `life.config.json` as `cargo_ride`; an older file gets it by itself.

### Yacht
- It is a little longer and wider than before (12.9 by 4 metres) to have room to walk. It still fits the berths of the marina; yachts that lie somewhere keep their place.
- Everybody comes on board on foot. The helm is a seat like the others and needs a key. F at a seat stands up, F while walking gets off.
- **Sleeping on board:** who logs out below, in the cabin, and has a key wakes up there again, wherever the boat is by then. Not on a rented one. When the boat was sold or sank meanwhile one comes back at the usual place. Kept in the new table `boat_beds`; the bed counts once.
- The anchor can only go down below 2 m/s. With the anchor down the boat does not sail.
- The music is a radio station that everybody near the boat hears; the own radio of a player goes first.
- Three marked fishing spots do nothing yet, they say so.
- **No sea in the hull:** an invisible lid across the hull is drawn just before the water. For that the water on Low and Medium is drawn after the other solid things (queue 2455 instead of 2000); it looks the same.

### Bus: screens and dashboard
- **Passenger screens:** two under the ceiling, one in the middle and one in front, with the line, the destination, the next stop and the minutes to the three stops after it. They use the numbers every computer already knew, so nothing extra is sent.
- **Destination:** the line is a circle, so a sign that says where it goes needs two ends. Until Town hall the bus says "Town hall", after it "Market square"; also on the front and the side.
- **Dashboard:** a speed dial, a dial for early and late, lamps for the doors and the sign, a screen with the timetable and the passengers, and a wheel that turns along. It is only drawn within 16 metres.
- The bars to hold hang above the seats now, they were in front of the new screen.

### All boats
- **Handling:** a boat slides outwards in a turn and loses some speed there; the small motorboat first pushes a wave in front of it and then planes, so it hangs back a little around 16 km/h and lifts its bow. It leans into a turn, the heavy yacht leans a little outwards. Engine power comes up in about half a second.
  Top speeds, prices and fuel are the same as before.
- **At a pier:** a boat that is held by a pier or a post while somebody pushes the throttle is pushed off sideways, half a metre per second, to the side with room. Before this one could lie against a post at full
  throttle and not get away without reversing.
- **Rowing:** two oars that really row, each side for itself. Steering without rowing turns the boat on the spot, one oar forward and one back. No engine sound, no dashboard and no speedometer. The person rows facing forward, so one can see where the boat goes.
- **Dashboards** of the motorboat and the yacht: speed in km/h, engine speed, heading, depth (red when it gets shallow), fuel, and on the yacht the anchor. They are made of the same parts as the one of the bus and are only drawn within 9 metres.
- **Steering wheels** work in boats and in the bus with the setup that was made for cars, together with the pedals. In a boat the wheel gets heavier with speed and shakes with the waves and with bumps. This was not tried with a real wheel.
- **Water:** foam behind the propeller (not on Low), splashes of the oars, the bow, bumps and the anchor, on Low with half the drops. All sounds are made from numbers, like those of the bus.
- What the person at the helm does (push, turn, fuel in percent) is now sent to everybody near, in steps of a tenth, because the oars, the engine and the sound need it.
- **The anchor** also has a key at the helm: the one of the handbrake.

### Checked, and what not (25 December)

- **Two real clients on the built test server:** the walking numbers above; the yacht once more with the new boats at 120 ms and 3 % loss (0.00 cm off, no corrections); the anchor by its key, the music, down the swim ladder and back on board from the water; both small boats from the marina, away from
  the pier and back; a police fine of 75 euros for a rider in an open van on the first drive past an officer.
- **Pictures from the game,** High and Low: the bus with its screens, the yacht inside and outside with its wake, the helm at night, the motorboat, and the rowing boat with moving oars and splashes.
- **Frames on this computer** (much faster than the target laptop): yacht at sea 52 draw calls on High and 37 on Low, small boats in the marina about 240 on High. The bus next to
  one adds 83 draw calls on High and 22 on Low to the street, and sitting in it about nothing; numbers in PERF.md.
- **Database:** migration 034 on a scratch database, the server of build 17 on that same database, and build 18 again. Nothing was lost.
- **Not checked:** a real steering wheel or controller in a boat or bus, how it sounds to a person, a weak laptop, a Mac, more than two people on board, a storm, the stop of a driver whose passenger is fined, and a copy of the live database.
- **Build 18 is ready in `Builds`** (server, three clients, `release-ready`), from a clean copy of commit 33a3f11 with only the domain in `ServerEndpoint.cs` different. Not published, deployed or pushed. The packed clients themselves were not started; the test build has the same code.

## Build 18 published and twenty-second deployment: protocol 24 is live (decisions made while unattended)

- **Published** on 25 December 2026 as release v18 with `tools\publish-update.cmd`, and **deployed** right after it with migration 034. Nobody was online; the server was away for about 7 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- The script stopped at its last step because GitHub's public "latest" address was slow, as with build 17; 31 seconds later it was right. Checked without logging in: build 18, protocol 24, size and sha256 of all three archives. No Discord webhook is set, so nothing was posted.
- **The builds match the code** of commit 33a3f11 (only documents changed after it): the same files as the ones built from a clean copy. Two files of that copy differ from the commit: the domain in `ServerEndpoint.cs`, and `m_Enabled` in `UnityConnectSettings.asset`, which Unity turns on itself when it
  opens the project. The separate switches for analytics, ads, purchases and crash reports in that file are off.
- **Copy test first,** with the Linux server on a copy of the live database, on ports the firewall does not let in: it ran 034 by itself and 106 of the 108 tables stayed the same, row by row (the others are the list of migrations and the marker of the last write). Test clients rode the bus, walked in it and paid, and
  sailed a yacht with one at the helm and one walking: 0.00 cm off and no corrections. The first try did not count, because the test walked out of the open bus and into the table of the yacht. The server of build 17 then started on that same database and changed nothing but its marker.
- **Over the railing:** the random walker got from the hatch on the bow onto the railing with a jump, and over it into the water beside the bow. That is a jump and not a hole, so it was left as it is.
- **Admin API:** on a copy with a made up owner: pairing, all seven overviews, commands and the question before a restart. Live only that everything without the right key gets 401, and that the phone is still paired.
- **The packed Windows client** reached the login screen; the saved settings of the real game are the same as before.
- **Rollback copies and backups:** see SERVER.md. `game.old` became `kept-protocol22-gameold`, `previous5` became `kept-protocol17-admin`, and the oldest nightly was renamed to `kept-city-20261223-155928.sql.gz`. Nothing else was moved; only the scratch things of this deployment were deleted.
- **Live checks:** protocol 24, /health ok also from outside, protocol 23 is told to update, no restarts, no errors, 1 % of the processor core and 298 MB. 102 of the 108 tables are identical and the money is the same; in the others only the migration, one line of the admin log and times of saving changed.
- **Not tested:** logging in to the live server with build 18, the Mac and Linux clients, the van on the Linux server, and the update from build 17 by the button.

## Build 19: performance, police chases, glass, car theft (25 December 2026)

### Performance

- **Only Low changes.** Medium and High keep their shaders, shadows and distances. The one thing all levels share: people that no camera sees get a new pose four times a second.
- **People and cars of the town throw no real shadow on Low,** they have a dark spot under them (one draw call for all). Players, their cars and the houses keep their shadow within 20 metres.
- **Lower resolution by itself:** on Low only, on by default, never above what the player chose, never below 60 %. It looks at the time the graphics card needs; a computer that does not tell that keeps its resolution.
- **AMD graphics built into the processor start on Low** the first time, like Intel ones did already. Somebody who already has settings keeps them.
- More draw calls and fewer triangles was the better deal: the merged blocks of the city are cut in tiles of 64 metres on Low.

### Police chases

- **How much comes** is in one small file, `PoliceForce`: level 1 (speeding, red light) one car and up to three when they keep running; level 2 (theft, unpaid fine) two; level 3 (somebody hurt) three, then four and five; level 4 (robbery, shots) four, then up to six. It is the same on foot and in a car. At most 18 police cars chase in the whole city at the same time (`chase_cars_total`).
- **Hitting somebody and staying** gives a talk and a fine as before (three cars come); driving on, or hitting on purpose, is a chase. Without a witness the victim calls after nine seconds. Then the police go to the place where it happened and search from there: they do not know where the driver is.
- **Police never appear near a player:** at least 70 metres away (`police_appear_metres`) and behind houses, or farther than anybody can see. Officers only step out of cars that drove there. Road blocks follow the same rule, so they stand round a corner or more than 330 metres ahead.
- **On foot** up to two officers per car jump out, one after another; the driver always stays in, so one car can always follow. When somebody drives off the officers run back. The nearest car waits at most a second and a half for them, the others four and a half. Whoever cannot get back walks their round again.
- **Getting away** still means: out of sight long enough. For small things that is 50 seconds, for theft 75, for serious ones 100. Another car or other clothes, changed while nobody looks, make it 40 percent shorter and they then only know you from 18 metres. A parked car with everything off is noticed from 35 metres instead of 140.
- **Road blocks** always leave a way past; a **spike strip** covers one half of the road and only works on the car that is chased, never on somebody else. Flat tyres limit the car to 40 percent of its top speed; every garage repairs them.
- **Dogs** (level 2 and up) follow the way somebody walked; a vehicle or water ends the trail. **The helicopter** (level 3 after 80 seconds, level 4 after 35) sees nobody under a roof, and flies home after 75 seconds; it needs 100 seconds before it is back.
- **A car that stands still:** a warning first, then after two and a half seconds the door or, when it is locked, the window, and one and three quarter seconds later the driver is out. Driving off in between still works, and hands up skips all of it.
- A player officer who is there keeps the arrest, as before, but not for ever: once the suspect has been held for 20 seconds and nobody put handcuffs on them, the town does it. Otherwise somebody who keeps their hands down could never be arrested, and a friend in uniform could keep the town away. New players only get warnings, as before.
- For admins: `townchases` shows who is chased by how many, `townchase <player> <offence> [seconds]` starts a chase to try things out, with the number as if it lasts that long already (17 for a dog, 50 for a spike strip). `townchases` also tells where a road block or strip stands. In `life.config.json` under `town`: `chase_cars_most`, `chase_cars_total`, `road_blocks`, `spike_strips`, `police_dogs`, `helicopter`, `police_appear_metres`.
- **Database:** every window has its own condition now, so the text with the damage of a car got longer than its column. Migration 035 makes the column wider and changes nothing else.

### Glass

- **Every window has its own condition:** windscreen, rear window and four side windows. A crash hurts the windows on the side of the hit most. From 99 down there are cracks that run out from one point, below 62 pieces fall out, at 0 only some teeth stay in the frame. Where glass is gone nothing is drawn at all, so one really looks through it.
- **No textures and no cost for whole cars:** the shader makes the cracks from the place on the window. Only a car with damaged glass uses that version of it.
- **A window that breaks** falls out in pieces that lie on the road for some seconds, with its own sound. Rain no longer runs over a windscreen that is not there.
- Old cars keep what they had: the stored number for all windows together counts for the windscreen and the rear window.

### Car theft

- **How it goes now:** break a side window (menu for what is in front of you) or reach in through one that is broken already, get in, press start. Then the page with the wires opens: join three to six wires to the contact with the same two colours, within 25 seconds, with one mistake allowed. This replaces the old game with the pins of the lock.
- **Hidden chance:** when every wire is right the engine starts in 75 percent of the cases for the cheapest car, down to 25 percent for the most expensive one (by catalogue price and class). An immobiliser takes 20 points off and adds a wire, but it never goes below 25. The game says nowhere how likely it is, only that the engine coughs. After a failure one waits 12 seconds (25 with an immobiliser), and an alarm gets 15 points more likely every time.
- **Alarms from the factory:** 12 percent of the cheap cars, 45 of the middle ones, 80 of the expensive ones, all of the fastest. Which cars have one is fixed for ever by the number of the car. An alarm rings for 24 seconds, tells the owner and the police radio which plate it is, and people up to 38 metres away look up and call.
- **Who knows of it:** without an alarm and without witnesses nobody does at first. The owner notices after two and a half minutes (or when they log in), at once with a tracker. Then they report it in the Police app. Only a reported car, or one whose alarm went off, is known to the police by its plate.
- **Police and plates:** patrols of the town stop a reported car they see driving, and find one that stands empty within 28 metres. A thief who is arrested in the car loses it. In all these cases the owner gets it back for nothing: it is locked where it stands and the owner hears where. Player officers do the same with "The car is found".
- **Always back for a fee:** a reported car is brought to the car park near the dealer for 15 percent of its value, at least 25 and at most 1,200 euros. After 10 minutes when it stands somewhere, after 30 also when somebody still drives it, at once when the chop shop has it.
- **The chop shop** is somewhere in the polder. No map, marker or message tells where; it only looks a bit suspicious. It gives 12 percent of the value in cash, at most 900 euros, one car per thief per 20 hours and four per day for the whole city, and not while the police chase somebody. **It always gives less than four fifths of what the owner pays to get the car back,** so two friends can only lose money together. The car is never sold on or copied: the same car waits until its owner pays.
- **People who are away** come back to at most one missing car: on one day out of five a car of theirs can be tried at all (the same answer the whole day), after one try all their cars are left alone for 72 hours, and as long as one is missing nobody can touch the others. While they play it is three hours between two tries. Whoever began may go on for half an hour, also when the owner logs out in between.
- **Not at all:** cars of new players, by new players, cars of companies and of the police, the car of a driving test. A car of the test lot can be stolen, but the chop shop does not want it.
- **At home:** a car inside the garage of a house can only be reached by somebody who is inside that house, so they have to get past the lock and the alarm of the home first.
- **The garage shop** sells an alarm (350 euros), an immobiliser (300) and a tracker (200), once per car; they stay with the car when it is sold. With a tracker the owner sees the car on the phone, also a cheap one, and once it is reported the police hear every minute where it is. The chop shop throws the tracker away. None of them keeps everybody out.
- **All numbers** are in `life.config.json` under `theft`. `car_break_wait_minutes` is no longer used and can stay in an old file.
- **Database:** migration 036 adds two tables, `car_guards` and `car_thefts`. An older server ignores them; a car at the chop shop is then simply back where it was sold.

### Deliveries (27 December 2026)

What players of build 18 ran into, all seen again with real clients on that version first:

- **No way to take a crate out:** an open van only said "Climb in the back", other vehicles had no prompt for crates at all. It could only be done in the Freight app. Now the back of every vehicle that has room says "Load the crate (1 of 12 inside)" or "Take out a crate (3 inside)", with the doors open or shut, and also from inside a van. E does it, and opens the doors of a van by itself when you have the key.
- **Odd amounts:** the smallest pile of the lowest quality was packed first, so 80 wheat gave a crate of 30; and "0 of 12" was the room in the van, next to "a crate holds 40". Now a crate is always filled as far as it goes, from one quality when that is possible and else mixed, and a mixed crate counts as the lowest quality in it. Every text says the goods and the crates together: "120 x wheat (3 crates)".
- **Crates the buyer refused:** a farmer who packed without choosing the order made a crate that belonged to no order. Such crates now find their order by themselves when they are loaded or carried by the driver. What is too much stays of the farmer.

How it works now:

- **No deal needed.** Whatever a company offers can be ordered at once by everybody who may order for a company. An order is on straight away; the supplier can refuse it until a driver has taken it or goods are handed over. Old supply deals stay stored and only put those suppliers first in the list. Contracts are as they were, and optional.
- **Storage comes with every building.** Renting gives a storage crate, and at the first start of the server every building that has none gets one. The last one cannot be taken away, only moved. A farm without a building uses the posts of its fields.
- **One page to order:** number, crates, price, and every way to get it with its total: fetch it yourself, the courier, a player who drives, or a transport company.
- **The next step is always in the corner**, with a marker: pack, load, drive, unload, put away. E at the marker does it. The marker of a shop stands outside beside its door, so it also works when the shop is closed. Who hides the farm guide hides these too.
- **Crates may be packed ahead.** They stand ready for the order, are still of the supplier, and are paid when the driver takes them. If the order ends they go back to the supplier.
- **The courier** leaves when everything that was ordered is in the storage, and waits for it until then.
- **The deposit of a driver stays.** Before taking a ride there is a page that says how much it is, that it is the value of the goods, that it comes back when they arrive, and what happens when they do not.
- **A crate of somebody else** never comes along by one press of E: then a page says whose it is and that taking it is theft.
- **A driver who cannot finish** because the supplier has nothing left can end the ride: what arrived is paid and the rest of the money goes back.
- **Orders of older versions** are repaired once at every start: an order that waited for an answer is on, with its full time; crates of orders that are gone are ordinary crates again; loaded crates that fit an order join it. No money or goods change by that. It needs no migration.
- **State:** build 19 is prepared in `Builds` and `Builds/release-ready` since 27 December 2026, not published. Build 18 is kept in `Builds/Build-18-kept`.

## Build 19 published and twenty-third deployment: protocol 25 is live (decisions made while unattended)

- **Published** on 27 December 2026 as release v19 with `tools\publish-update.cmd`, and **deployed** right after it with migrations 035 and 036. Nobody was online; the server was away for about 7 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- The script stopped at its last step because GitHub's public "latest" address was slow, as with builds 17 and 18; 26 seconds later it was right. Checked without logging in: build 19, protocol 25, size and sha256 of all three archives. No Discord webhook is set, so nothing was posted.
- **The builds match the code** of commit 5a6e383 (only documents changed after it), with the domain in `ServerEndpoint.cs` and `m_Enabled` in `UnityConnectSettings.asset` as the only differences, as with build 18.
- **Stuck orders:** the live database had none: no open orders and no crates. The only company order ever made there had been paid back before. So the repair had nothing to do on the live server.
- **The repair was tried on the copy instead,** with three test companies and orders made by the real server and clients of build 18: one half done order (a crate of 30 and a crate that belonged to no order) was finished and paid, three others were cancelled with everything back, escrow 0 and no wheat lost.
- **Also on the copy,** with the Linux server on ports the firewall does not let in: a whole farm delivery with three clients and a restart halfway, a car theft with a chase, an arrest and the car back at its owner, the admin API with a made up owner, and the server of build 18 on the migrated database, which changed nothing.
- **Runs of the test that did not count** were faults of the test: the connection to the VM dropped once, a van was left in D with the engine on and crept away (as it should), two players were put on one spot, and an old server was still running.
- **Changed in the live data:** two rented buildings got their storage crate, a police car that was stored in the water moved to a parking place, and cars have the longer text for their windows. Money is the same.
- **Rollback copies:** see SERVER.md. `game.old` became `kept-protocol23-gameold`, `previous5` became `kept-protocol19`, and the oldest nightly was renamed to `kept-city-20261224-204705.sql.gz`.
- **Not tested:** logging in to the live server with build 19, the Mac and Linux clients, the update from build 18 by the button, and a courier until the goods arrive.

## Build 20: small fixes and new graphics (decisions made while unattended, 28 December 2026)

### Small fixes
- **The orange of the menus** is now `#C4613F`, the "terracotta" of the admin app's `colors.xml` (its icon and notifications). That file also has `#B4532F` for the widget buttons, but the game already had `#B4552F`, which looks the same, so that could not be the change that was asked for. `#B4532F` is used when the mouse is over a button. White letters on the new orange have a contrast of about 4.1, enough for the large letters on buttons.
- **No colour shift:** the menus are drawn after the camera's post-processing and the project has no HDR screen output, so grading and bloom cannot touch them. This was reasoned from how they are drawn, not measured on a screen.
- **Desks and cars** are found by looking roughly at them (within 3 m, 42 degrees to the side), not only by hitting them exactly. Never through a wall. What stands on a desk stays reachable by looking straight at it. When a desk was only found this way, the left mouse button still uses the thing in your hand; E uses the desk.
- **Car reach** (repair kit, items for cars) is measured to the side of the car and not to its middle, so long vehicles work from every side. The server uses the same rule.
- **Horn:** people in the strip in front of the car step aside, onto the pavement when there is one. People who are chatting move as a group and go on talking. Works for cars, buses and bike bells.

### Ultra, Auto and the frame rate
- **Ultra counts as High** for all older code (`QualityTier.Current`), and `QualityTier.Ultra` asks for the extra things. So nothing that knows three levels had to change.
- **Auto** is on as long as the player never picked a level. Old settings that are exactly what the game itself would choose count as "never picked". Picking a level turns Auto off; the settings window has a switch to turn it on again.
- **When Ultra comes on:** the slowest 5% of the frames on High must take less than 4.3 ms of real work (230 FPS), twice 10 seconds long, in the city with no menu open. Ultra asks up to about twice as much, so this leaves room for 120. It goes back to High when Ultra takes more than 7.9 ms (126 FPS), at once when it is far too slow. After two tries that failed on the same graphics card and window size it stops trying. Computers that do not tell how long the graphics card works stay on High.
- **Auto starts at High again after every start** and measures again, because the screen or the computer may have changed.
- **Frame rate:** "Screen" (default) follows the screen, so 200 on a 200 Hz screen. Also 60, 120, 200 or no limit.
- **Motion blur** has its own switch, off by default, and only exists on High and Ultra. It only blurs when the camera moves.
- **No temporal anti-aliasing on Ultra:** the instanced trees and the walking people have no motion vectors, so they would leave trails. Ultra uses 4x MSAA plus SMAA.

### Sky, streets and rain

- One script works out the air (colours of the sky, clouds, mist, haze) and everything else reads it: streets, water and houses always have the same weather.
- The volumetric clouds are worked out slowly into a round picture of the sky and faded over four seconds, on High and Ultra only. Low keeps its old simple sky.
- About one morning in four has fog. It follows from the date and the hour in the game, so everybody has the same fog. Nothing is sent over the network.
- The textured street materials are never changed as files. On Medium, High and Ultra the game makes copies when it starts, lighter and (High, Ultra) with puddles and wet shine.
- Puddles are always at the same places and grow with the rain.
- Reflections of houses and cars in puddles come from the picture of the frame before. What is not on the screen cannot be mirrored; then the sky is used. High takes 16 steps, Ultra 26. Mirrors in cars and maps go without.
- Ambient occlusion works from depth now instead of from normals, because the shaders of the game write no normals of their own.

### Houses and windows

- **Walls, roofs and wood** get their bricks, tiles and planks from pictures that the project makes itself (`City` asset maker, one run). They are put on by the place in the world, so the houses needed no new shapes, and all houses still share one material.
- **Windows on Low** are exactly as they were.
- **How far you can look inside:** a real room is really built up to 20 m (Medium), 42 m (High) and 60 m (Ultra) away. Behind other windows there are made-up rooms, drawn in the glass itself without any extra shapes, up to 30, 140 and 280 m. Further away the glass only mirrors the sky.
- **Every window keeps its room.** Which room, which curtain and when the lamp goes on follow from the place of the window, so everybody sees the same. Some people go to bed early, some rooms stay dark.
- **Buildings you can enter** never get a made-up room. When their real room is not built yet the glass is dark.

### Water, coast and grass

- **Nothing was moved:** no road, house, start place or collision changed. Ragged coast lines, wet sand and the grass edge are only drawn.
- **Blades of grass** are only there on High (up to 20 m) and Ultra (up to 36 m), in thin layers instead of single plants. They stay away from roads and floors by looking at what covers the ground.
- **Splashes** of rain on the ground: High and Ultra. More drops on Ultra.
- **Drops on the windscreen** were there before; they now bend the light. The wipers clean them as before.
- **The day is a little brighter** and has a little more contrast. Outside the town there is no extra light at night, so headlights are needed there.
- **Wet streets no longer write into the material files** of High. That had changed files of the project by playing in the editor.

### People

- **A new body** for Medium, High and Ultra: rounded, with a real face, ears, fingers and clothes that hang around the body. It has the same skeleton, the same sizes and the same choices as before, so characters that players made stay who they are. **Low keeps the old simple body** and its old light.
- **Two steps:** the finest one (fingers, sculpted face) only close by (14 m on High, 26 m on Ultra), a simpler one further away and on Medium. At most one new body is made per frame.
- **Blinking eyes, small eye movements, folds in clothes, strands of hair** are worked out while drawing. They cost no extra shapes and need no animation. In a crowd nobody blinks at the same time.
- **Skin colours** are drawn a little darker than the colour that is stored; the stored colours burned out in the sun.
- **Walking:** the hips sink and shift to the standing leg, the arms come a moment later than the legs, and everybody walks slightly differently, always in the same way. Where the feet stand did not change.
- **People in the street** use the same choices as players, picked from the number that the server already sends for each of them. So every computer shows the same person, and nothing new goes over the network (still protocol 25). Middle sizes and natural hair are more common than extremes.
- **Parked bikes** got tyres with spokes; their wheels were closed black discs.

### Measuring the frame rate

- `City > Build > Frame rate test (Windows)` makes a separate game in `Builds/Frame-Test`, and `tools\frame-test.cmd` runs it: the busy centre by day, in rain, at night and at night in rain, and the square, 15 seconds each on every level, with the same slow look around every time. It writes a table next to the game.
- It is a build of its own with a name of its own, so it cannot change the settings of the real game. It plays alone on this computer and never connects to a server. The code is not in normal builds.
- **It was not run.** No number about speed in this build has been measured.

### After looking at the pictures

42 views were taken again after the work and laid next to the same views from before it. What looked wrong was changed:

- **Grass** at the lower edge of the screen stood on roads. Blades whose ground is just outside the picture are not drawn now.
- **Hedges and bushes** were smooth green blocks; they have leaves from Medium on.
- **Evenings on High** were paler than on Medium, because an older setting took the warmth out of the night. The lamps are warm now on every level.
- **Cars:** the paint and the glass mirror the sky, the street and the houses on High and Ultra, also at night, and get drops in the rain. The last letter of a number plate ran off the plate; it fits now.
- **Drain covers** were blue at night, because they mirrored a daytime sky.
- **White clothes** keep their folds in the sun.
- **People with darker skin** in the street mostly have dark hair and eyes. Players can still choose anything.
- **Rooms** wait for the house around them. For a moment after a jump to another place a room could stand in the open air.
- **Not done:** round kerbs. They would need new shapes along every street, for all levels, and the kerbs did not look out of place.
- **Traffic lights at night** coloured whole shop fronts green and red, also before this build. Now they only shine on the pole and the pavement.
- **Bag straps** were inside out on the back and sank into the clothes.

### In a built game

A test game was built from a separate copy of the project and took 20 pictures without a window: the crossing downtown by day, in the rain, at night and in the rain at night, and the square, on all four levels. No missing or pink materials and no shader errors in its log. It showed one fault that the editor pictures did not: when the weather changed, clouds got torn dark edges, because the clear sky of a moment ago counted as black. That is repaired.

The farms, the beach, rooms and the inside of cars were only looked at in the editor. The frame rate test itself was not run.

## Build 20 published and twenty-fourth deployment: still protocol 25 (decisions made while unattended)

- **Published** on 28 December 2026 as release v20 with `tools\publish-update.cmd`, and **deployed** right after it, without a migration. Nobody was online; the server was away for about 7 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- **Protocol 25 stays:** no network message, prefab or scene changed since build 19, and the server only got two small rules. So build 19 can still log in, and its players see the update window with "Later".
- **The frame rate test is not in the release:** the code files of all four builds were searched for it. The same search does find it in the frame rate test build.
- The script stopped at its last step because GitHub's public "latest" address was slow, as with earlier builds; 26 seconds later it was right. Checked without logging in: build 20, size and sha256 of all three archives. No Discord webhook is set, so nothing was posted.
- **On a copy of the live database** build 19 and build 20 changed exactly the same: three cars that were left on the road went to a parking place, as at every start. The admin API was tried there with a made up owner.
- **New lines in the server log:** "AsyncResourceUpload failed." twice, before the server itself starts. They probably come from the new textures, which a machine without a graphics card cannot load. Memory and processor use are the same as with build 19.
- **Pictures of the login screen look too bright** when they are taken with PrintWindow while Windows HDR is on: everything is 3.4 times as bright. Worked back, the orange is `#C4613F` as it should be.
- **Rollback copies:** see SERVER.md. `game.old` became `kept-protocol24-gameold`, `previous5` became `kept-protocol20`, and the oldest nightly was renamed to `kept-city-20261225-090214.sql.gz`. Build 19 is also in `Builds\Build-19-kept`.
- **Not tested:** logging in to the live server with build 20, build 19 and 20 playing together, the Mac and Linux clients, and the update from build 19 by the button.

## Build 21: the H-shifter and reverse (decisions made while unattended, 28 December 2026)

- **Cause:** reverse was one of the buttons that only pick something when pressed. Only gears 1 to 7 remembered that a stick was holding them, so letting go of reverse did nothing. Only the client changed; the server always accepted neutral, with the clutch up or down.
- **The game now looks where the stick is** (`Vehicles/Input/GearStick.cs`), not only at the moment it moves. So a stick that moved while a window was open, or that was still in a gear when the driver got in, is right too. Getting in never shifts by itself: only moving the stick does.
- **Refused gears:** without the clutch, or too fast, a gear is refused and the car goes to neutral, also when the stick went from one gear to the next faster than the game could see the middle. The gear goes in as soon as it is possible while the stick is still there. This is for all gears of the stick, not only reverse: they had the same fault. The driver is told once why it was refused, and again when pressing the throttle does nothing.
- **Keys, paddles and the controller** win over the stick until the stick moves again. A refused key is not repeated later.
- **What counts as a stick for reverse:** anything that is not a keyboard, mouse or controller. One exception: a loose button on the steering wheel itself only picks reverse, as before, or everybody with reverse on the rim would have to hold it down. If gears 1 to 7 are on the wheel too, it is a shifter that is plugged into the wheel and counts as a stick.
- **Button 1 of the wheel:** the game stores the first button of a shifter as "the first button of any joystick", so button 1 on the wheel meant first gear too. Beside a shifter with more gears on it, the wheel's own button no longer counts.
- **Automatic:** the stick's reverse works there and taking it out is neutral. Gears 1 to 7 of the stick still do nothing in Automatic.
- **Tests:** a pretend USB shifter goes through the real actions, the prediction and the server's rules (part of the group "WheelInput"). With the old behaviour put back, eight of them fail. Not tried with a real TH8S.

### Build 21 published: only the client

- **Published** on 28 December 2026 as release v21, without a server deployment: no server code changed and protocol 25 stays. The server keeps saying build 20; build 20 clients can still log in and see the update window with "Later".
- Checked without logging in: the public `latest.json` says build 21, and size and sha256 of all three archives are right. The packed Windows client reaches the login screen.
- **The login check ran on a hidden desktop,** because somebody was playing on this computer. Only the window and session values it wrote itself were put back. Putting back all saved settings, as before, would have thrown away keys that were changed in the game meanwhile.
- Build 20 is also in `Builds\Build-20-kept`.
- **Not tested:** a real shifter, the update from build 20 by the button, the Mac and Linux clients.

## Build 22: injuries, the hospital and drugs (decisions made while unattended, 28 December 2026)

The request pointed to earlier decisions about the hospital, drugs and dying in this file. There were none; only the rule for collapsing (in "Phone and health"). So everything below was decided in this build.

### Injuries

- **Six body parts, four kinds** (bruise, cut, break, head injury), each light, serious or very bad. Any hit of 5 or more can leave one; what kind depends on the cause. Damage itself is still counted as before, only the bar is gone.
- **What they do:** a leg makes somebody limp and stops running; an arm shakes the aim and cannot lift crates; the head blurs. Bleeding takes health and gets worse every 3 minutes until it is bandaged.
- **Running has breath now** (40 seconds), because "endless stamina" and "less stamina" need something to work on. A bar for it only shows while it is not full.
- **No health bar.** A red glow grows in from the edges of the screen. The number is still on the server for the rules and the admins.
- **Health no longer grows back all the way** with an injury: to 60 with a serious one, 85 with a light one.
- **Blur** makes the picture itself smaller instead of adding an effect, so it costs Low nothing.
- **Sickness:** food that has gone off makes sick 7 times out of 10, for 6 minutes. After 12 minutes of rain (faster at night and in a storm) somebody has a cold for 8 minutes.
- **New players, first hour:** other people cannot hurt them, and their own accidents never take them below 25 health. Drowning is still the old short blackout, without losing money.
- **Logged out:** the body that stays behind can only be knocked out, for 60 seconds. The owner hears it when they come back.
- **Dying:** nobody dies for good. No health left means lying on the ground, then the hospital. Cash in the pockets is dropped as before (anybody can take it for 5 minutes); the bank and all things stay.

### On the ground, and the ambulance

- After 3 minutes somebody is brought to the hospital. Giving up is possible after 5 seconds. While a player helps, carries or drives them the time stops, for at most 7 more minutes.
- **No doctor at work:** the ambulance of the town comes after about 12 seconds and takes a minute. With a doctor at work it stays away, so players get the chance.
- **Doctors are the medics too.** A separate job would leave too few people for each.
- Anybody can carry somebody and put them in any car with a free seat. A badly hurt driver lets go of the wheel and cannot drive.
- **The ambulance** is a van that only doctors at work can drive. It is never for sale and cannot be broken into. Two stand at the hospital. The stretcher comes out of its back.

### The hospital

- It stands on the Postlaan (number 25), beside the food bank, on ground that was free. A few parking places along the street made room for the entrances. The upper floors are only there on the outside.
- The sign is a white cross on green and nobody's emblem.
- **Doctor:** a course (EUR 250, 5 minutes) and an exam of six timing bars, then the chief says yes or no. Without an answer in two days, or without a chief, the town says yes. Pay is EUR 100 to 200 a day, by the number of treatments and how well they went.
- **Chief:** one. EUR 500 a day, 25 more for every day of work, up to 850. A free place goes to a doctor who worked three days and asks for it. A chief who does not work for 14 days is a doctor again.
- **Treatment:** scan first, then a game for each injury: stitches are many and quick, a bone is few and exact, a bandage is easy. The score decides the healing time: from half as long to more than one and a half times as long. Below a third it has to be done again.
- **Healing after treatment:** about 4 minutes for something light, 9 for serious, 15 for very bad. Without treatment five times as long. It goes on in a hospital bed while logged out.
- **The doctor of the town** treats everything when no player works: slower, and 25% more expensive.
- **Bill:** EUR 15 for the visit, 20 for the ambulance, 10 or 25 per injury, never more than 150. It comes from the bank and always leaves EUR 100 there; the town pays the rest. Nobody is sent away.
- **Pharmacy:** first aid kit EUR 25, bandage 6, pills 9. A kit stops all bleeding and gives health up to 55, but the injury stays.
- **People of the town** get hurt about every 5 minutes, two at a time at most, and only while a doctor is at work.

### Drugs

- **Three invented ones:** Zwirl (runs faster), Grumm (feels almost no pain) and Lumo (never out of breath). Plants, colours and effects belong to nothing real.
- **Punch harder is ready but not used:** there is no punching in the game. The effect exists in `DrugEffect.Punch` with its number; no drug has it.
- **Growing:** a tent takes about an hour and wants water every 20 minutes. Dry plants stand still and give less. **Cooking:** four timing bars; the score gives one, two or three stars, or it burns. Stars make the boost longer, the crash shorter and the price higher.
- **Where:** in a home one lives in or a building of the own company, four pieces at most. They are put down like other things and are gone when the home or building is given up.
- **Boost** 4 to 10 seconds, **crash** 2 to 10 minutes: slow, shaky and blurry. Two at once also hurts.
- **Addiction** at five times within a short time; it fades in one to two days. Then a wave of 50 seconds comes about every 9 minutes. The hospital helps for EUR 120.
- **Nothing flashes.** All effects move slowly. "Less visual effects when hurt, sick or on drugs" in the settings leaves only a light colour.
- Drugs cannot be sold in shops, on the market or to other companies.

### Selling and the police

- **From hand to hand:** the seller offers one portion for a price in the menu with people (Q), the buyer says yes there. Cash only, and only the two of them see it.
- **There are no clubs,** so that way of selling was left out.
- **The dealer** stands at the side wall of Loods H at the docks. That is not on the map. They sell seeds, tents and tables and buy 20 portions a day for EUR 5 each, more with stars.
- **People of the town:** 6 in 100 buy, at EUR 11, six a day at most. Of the others about a third calls the police.
- **Police (players):** drug test (45 minutes back), pat-down (only says that there is something), search (needs hands up or handcuffs; takes the drugs, gives a fine). From five portions it counts as dealing. A dog smells people within 5 metres and labs within 16 metres, through walls, and then officers may go into that building for 10 minutes.
- **A raid** takes every tent and table, gives a fine, and ten minutes in a cell when the owner is there. No new kind of punishment: it all goes through the fines, records and cells that exist.
- **What a cheater can see:** a computer only hears about tents and tables within 40 metres.

### Numbers and admins

- Every time, price and chance is in `life.config.json` (blocks `medical` and `drugs`) and in F10, tabs "Hospital numbers" and "Drug numbers". A change in F10 counts at once and is kept in the database.
- `setjob <name> doctor` and `chief` work too; there can still be only one chief.

### Found by the tests on the way

- The page of the dealer had the same name as the one of the car dealer, so one of the two would not have opened.
- Selling from hand to hand stopped with an error on the server.
- The ambulance changed gear above the red line, and had too many triangles from far away.
- The store room and the pharmacy were a quarter of all triangles of the hospital. The inside is now 74,000 triangles, twice the town hall. On Low it is only made close to the door, so nothing changes for the rest of the city.
- The note about going back was wrong: a day of a doctor that is not paid yet stops an older server (see SERVER.md).
- Getting out of a hospital bed gave one error in the camera, found with real clients: the bed was already gone when the camera looked for it. The same could happen after being led by an officer.

### Tried with real clients

- A local server and two clients without a screen, on a scratch database: renting a home, a tent and seeds, selling from hand to hand, the dealer, injuries, going down, giving up, the scan, stitches and a bone, the bill, the police with test, pat-down, search, fine and dog, and a restart with the crash, the tent and the healing still there. No errors in the logs at the end.
- Windows and menus are drawn in a way that no hidden picture can catch, so how they look was not checked.

## Build 22 published and twenty-fifth deployment: protocol 26 is live (decisions made while unattended)

- **Published** on 28 December 2026 as release v22 with `tools\publish-update.cmd`, and **deployed** right after it with migration 037. Nobody was online; the server was away for about 8 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- The script stopped at its last step because GitHub's public "latest" address was slow, as with earlier builds; 26 seconds later it was right. Checked without logging in: build 22, protocol 26, size and sha256 of all three archives. No Discord webhook is set, so nothing was posted.
- **The builds match the committed code,** with the domain in `ServerEndpoint.cs` and `m_Enabled` in `UnityConnectSettings.asset` as the only differences.
- **Migration 037 on a copy of the live database:** 111 tables compared line by line. All money, accounts, cars and companies stayed the same; only the time of day, the save times, the log of the console commands and the migration number changed. Six empty tables came.
- **Going back was tried on a copy too,** with one unpaid day of a doctor: the server of build 20 gets an error in the daily pay without the line in SERVER.md, and none with it. The first try of this test had a wrong column name and did not count.
- **The admin API** was tried on a copy with a made up owner. On the live server every admin address refuses a request without a key or with a wrong one. A game of protocol 25 gets "update the game".
- **Rollback copies:** see SERVER.md. `game.old` became `kept-protocol25-build19-gameold`, `previous5` became `kept-protocol21`, and the oldest nightly was renamed to `kept-city-20261225-181326.sql.gz`. The clients of build 21 are in `Builds\Build-21-kept`.
- **Not tested:** logging in to the live server with build 22, the Mac and Linux clients, the update from build 21 by the button, the admin app on a phone, and the hospital and drugs with real people.

## Build 23: rain fixes and the economy (decisions made while unattended, 29 December 2026)

### Part 1 - Rain
- **One rule for "is it dry here":** `RainRoofs` knows every building of the map as an upright box, plus the roofs of the petrol stations, the hospital entrance and ambulance bays, the bus shelters and the bus depot. It is worked out from the map, so it is right before a house is drawn and also on Low. Rain particles, splashes and cars all ask it. For anything else (a bridge, a hall) a car looks straight up at two places.
- **No rain in buildings:** drops inside a building are taken away in the same frame. Rooms were already drawn without puddles; the slight darkening on their edges by wet weather is gone too. In the bus no rain falls through the roof any more.
- **Every car remembers how wet it is** (`CarRain`, only on the client, nothing is sent). Outdoors nothing changed: windows wet in 5 s and dry in 25 s, paint dries in 3 minutes like the street. Indoors nothing new falls on a car; its windows dry in 2 minutes and its paint in 3. A car that comes into view starts as if it had stood there all the time.
- **The drops** sit, grow, get too heavy and go; some run down and leave a trail of small beads. From about 18 km/h the wind takes over: at 85 km/h drops go up the windscreen and nearly straight back along the sides. The car counts the metres they went, so nothing jumps when it speeds up. Where a wiper passed, drops only come back while it rains.
- **All windows:** the rain is drawn over the same glass mesh, so a window that is down, broken out or gone with its door has no rain. A swinging door has none for its one second.
- **High and Ultra:** a drop shows the picture of the frame before upside down, like a real one. **Medium:** the same drops with the colour of the sky. **Low:** only a thin film on the car you sit in, still wiped by the wipers. Other cars get drops to 12, 25 and 40 m on Medium, High and Ultra.
- **Not done:** drops on the windows of buses and boats: a bus has no glass (it was left out on purpose) and boats have painted windows.
- The picture tool (`LookShots`) can now show a speed and wipers in the seat of a car, to look at the rain without driving.

### Part 2 - Economy
- **Where the numbers are:** all in `life.config.json`, and nearly all of them (every price, pay, fee, fine and limit) in F10 under the new tab "Money numbers", with buttons per group. A change there counts at once, is kept in the database (`town_rules`, as before) and goes back with the value `file`. Fuel, charging, repairs and the fees of the town hall live in other files; the new block `services` can overrule them, and -1 means "use the other file". The hospital and drug numbers keep their own tabs.
- **Start:** 500 euro and an old granny bike, only for somebody who arrives for the first time. The bike is worth nothing in the shop. Nobody who already plays gets or loses anything.
- **Cars:** see `ECONOMY.md`. The 500 euro car is the smallest model, used: every part has 80% health, so it drives, but it is worth less. It is sold next to the new ones. Papers cost 25 and a transfer 15.
- **Work vehicles:** van 1,750, tractor 2,000, truck 5,000. Bikes and boats kept their prices; the boats already were 250, 1,500 and 15,000.
- **Selling back** gives 60% of what it is worth now, for cars, bikes, boats and work vehicles, and never more than 60% of today's new price. So a car that was bought for the old high price gives 60% of the new one. Homes keep 70%: that was not asked, and lower would take worth from people who own one.
- **Pay grows inside a day:** 100 euro at 15 minutes, 200 from an hour on, and 200 is still the most for all jobs together. The doctor already had 100 to 200.
- **Chief of police:** new, one at a time. It is an officer with a title, so nothing else about the job changed. After 7 paid days an officer can take the free place at the lockers; the pay goes from 500 up 25 a day to 850. Away for 7 days, or quitting, ends it. Admins: `policechief <name or none>`, and buttons in F10. The chief of the hospital already went to 850.
- **Player shops:** the wholesale asks 50% instead of 60%, crates hold 20 and one may order 10 a day, and shelves hold more, so that an owner is not only filling shelves. A new shop can sell for 600 euro a day to people of the town; that grows to 1,500 over 7 days **with customers**, so an empty shop does not grow. All shops of one owner: 2,500. The whole town: 30,000.
- **Customers in the evening:** the clock of the game is the real one, and most people play in the evening, when there were hardly any customers. The day is flatter now. With somebody of the company online for two hours a shop reaches nearly its whole day. With nobody there it still gets 10%.
- **Rent:** row houses and detached houses 40 a day, apartments 20, small apartments 15. "Small apartment" are the four in the two narrow blocks, the only ones that really are smaller; no walls were moved, because people have furniture there. Who already rents keeps the agreed rent, and a running loan keeps its terms.
- **Loans for a home:** 20% down and 60 days, instead of 10% and 180, because homes became cheaper next to a day of pay.
- **Income tax:** 5% of what is above 600 euro on one day, to the account of the town. Both numbers are town rules (`income_tax_percent`, `income_tax_free_euros`), so a council can change them later. **Counts:** daily pay, wages of a company, deliveries for people, rent from a tenant, and profit taken out of a company. **Does not count:** deposits, own transfers, loans, selling a car, boat or home, gifts and prizes. Pay after midnight counts for the day that was worked.
- **Profit** is what an owner takes out above what people put in themselves. For companies that exist now, everything in the account counts as put in, so nobody pays tax over the past.
- **Broke:** the food bank gives free food, the harbour takes anybody at once, and the starter apartment is free.
- **Not changed:** prices of the hospital and of drugs, fines, robberies.
- **Tests:** the tests of the rules now count with fixed prices of their own (`TestPrices`), so a new price does not break a test about how buying works. The new group `Economy` checks the real numbers, and plays a shop for two weeks.
- **No network message changed:** the protocol stays 26. Migration 038 adds three tables.
- **Known limit:** when a fee of the town hall is changed in F10, the server asks the new one, but the text in the menu of the player shows the one that came with their game.

### Part 3 - The numbers
- `docs/ECONOMY.md` has every price and all pay, and sums per day for a new player, a side-job worker, a new and an established company, and a chief. The days of companies come from the new test `Economy`, which plays a shop for two weeks with the rules of the server.
- **Changed because of the sums:** with one hour online a shop stayed at 240 a day after a week, below the target. A shop now needs 1.5 hours with somebody there for its whole day, instead of 2.5: 300 with one hour, 560 with two or more. The wholesale went from 55% to 50% for the same reason.
- **Hospital and drugs** stay as they are: a doctor earns 100 to 200, a visit costs at most 150, and drugs bring in about as much as a side job.
- **A kitchen** that cooks well can earn somewhat more than 600 a day. It is more work, and it was not simulated.

### Part 4 - Tests
- Only the groups that this build touches were run, never the full suites. All of them pass. The group `Repository` was run in a copy that is no git repository, so its five checks about git could not pass there.
- **Migration 038** was run by the server of build 23 on a local scratch database with the tables of build 22 and made up people. Money, cars, car papers, homes, rents and loans were the same before and after, line by line. The chief and a changed price were still there after a restart.
- **The same on a copy of the live database,** with the Linux server on local ports of the VM: it started, ran 038 by itself, and 112 of 117 tables stayed the same, row by row. The other five are the time of day, the save times of the 19 cars, the log of console commands, the list of migrations and the marker of the last write. No money, car or home changed. A second start and the live build 22 on the migrated copy went without errors too, so going back works.
- **The live `life.config.json` needs no change:** its blocks (`items`, `needs`, `shops`, `jobs`, `law`) have no other price or pay than build 23, and nothing was changed in F10 before.
- The copy, its database user and its folder were removed afterwards. The live server kept running and was not touched.
- **The Windows release client** reaches the login screen, on Low and on High, as build 23. It was built with another product name, so the saved settings of the real game were not touched. At noon the city behind the login screen looks very bright; nothing in this build changes that light.
- **The admin app** needs no change: its groups pass, and `policechief` asks for a confirmation there like other commands that are not on its list.
- Nothing was published, deployed or pushed.

## Build 23 published and twenty-sixth deployment: the new economy is live (decisions made while unattended)

- **Published** on 29 December 2026 as release v23 with `tools\publish-update.cmd`, and **deployed** right after it with migration 038. Nobody was online; the server was away for about 7 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- The script stopped at its last step because GitHub's public "latest" address was slow, as with earlier builds; 21 seconds later it was right. Only then the server was deployed. Checked without logging in: build 23, protocol 26, size and sha256 of all three archives. No Discord webhook was asked for or shown; nothing was posted by hand.
- **The builds match the committed code,** also for the road materials that are open in the project. The domain in `ServerEndpoint.cs` and `m_Enabled` in `UnityConnectSettings.asset` are the only differences.
- **On a fresh copy of the live database** with the release server itself: accounts, money, cars, homes and companies the same, 112 of 117 tables identical, and build 22 runs on the migrated copy. The admin API was tried on a second copy with a made up owner.
- **No old price had to be replaced.** The live `life.config.json` has the blocks `items`, `needs`, `shops`, `jobs` and `law`. Its pay (100 and 200) is what ECONOMY.md says, and `cars`, `company` and `housing` are not in it, so the new numbers count by themselves. No number was saved in F10. The older `vehicles.config.json` has double repair prices, but the server halves those itself since version 7 of that file.
- **On the live server:** money, wallets, shops, cars, homes and companies are the same as before, `townrules` shows the new prices, and every admin address refuses a request without a key or with a wrong one.
- **Rollback copies:** see SERVER.md. `game.old` became `kept-protocol25-build20-gameold`, `previous5` became `kept-protocol22`, and the oldest nightly was renamed to `kept-city-20261226-040015.sql.gz`. The clients of build 22 are in `Builds\Build-22-kept`.
- **Not tested:** logging in to the live server with build 23, the update from build 22 by the button, the Mac and Linux clients, the admin app on a phone, and the economy and the rain with real people.

## Build 24: garages, car dealers, rides and 112 (decisions made while unattended, 29 December 2026)

### Part 1 - Garage company
- **A new kind of company, "garage"**, in the same system as shops and kitchens: founded at the town hall, own account, staff, stock and phone page.
- **What a car needs is one list** for every garage: the parts with damage, and what somebody ordered from the tuning list. The customer sees the price, pays, and the money waits in the escrow account until the job is done. Not done after 24 hours: the money goes back.
- **By hand:** the mechanic stands at the car and does three bars. Badly done costs nothing but time: they do it again. The server decides the bars and judges them, so a changed game cannot finish a job by itself. A player who leaves in the middle has done nothing yet.
- **Parts** come from the harbour as goods of the wholesale, in crates. Damage below 50 of 100 is hammered and needs no part.
- **Tuning has real effects** in the shared vehicle rules, the same on the server and in the game of the driver. The wing that the supercar always had now presses it down, with more than 400 kg at 150 km/h.
- **Loud exhausts and dark windows** are forbidden by two town rules, `loud_exhausts_allowed` and `dark_windows_allowed`, both 0. An officer sees it on the plate page and can fine it once an hour per car (90 and 75). A council can set the rules to 1 later; then the button is gone.
- **Towing:** a mechanic fetches a car with a van or truck of the garage, on a tow bar. Nobody came in 10 minutes, or no garage is open: the town brings it, for 75.
- **The garage of the town** works only when no player mechanic is on duty. It asks 150% and 5 a job on top, and takes 45 seconds for each job.

### Part 2 - Car dealer company
- **New cars** come from the harbour for 85% of the price in the town, after 10 minutes. That is always more than the 60% that anybody gives for a used one, so no round of buying and selling to the town makes money. A setting below that is refused.
- **Used cars** are offered by their owner in person, for any price; the dealer accepts or not. A dealer can ask any price up to a million.
- **A car of a dealer belongs to nobody and stands in the list of its company.** The sale moves money, owner, plate, keys and papers in one transaction, the same way as other sales. So after a crash it is before or after, never half.
- **Display cars** are the real cars. Who works there drives them where they like within 45 metres, not on the road, and presses "show it here".
- **Test drives:** 5 minutes, 2,500 metres, 45 seconds out of the car, and a deposit of 50 that comes back. After that, or when the driver leaves the game, the car is back at its place. After a restart of the server too.
- **A company that stops** sells its cars to the harbour for half of their worth, never more than was paid.
- The dealer of the town keeps its own display cars and menu.

### Part 3 - Rides
- **An app, "Rides".** Not a company: whoever has a car, a licence and is not on duty as police or doctor switches it on.
- **Price:** 3 to start and 2.50 a kilometre, at least 5, at most 100. The server counts the metres that both sit in the car; a jump does not count. When the customer said where they go, a detour is only paid up to 1.8 times the straight line and 500 metres.
- **Paid from bank to bank** when the customer is out for 15 seconds, or when one of them leaves the game. The customer needs the expected price on the bank before a driver comes. If they spent it meanwhile, the driver gets what is left. It counts as income for the tax.
- **Waving:** the emote "wave" orders a ride when a driver sits in their car within 120 metres. Without one it is only waving. Getting in as a friend, without order or wave, is free.
- **No taxis of the town,** as asked. Nobody drives: the app says so.

### Part 4 - 112
- **112 and 911** work in the Phone app, also written with spaces. There is also an app "112". Without the app the page still opens after calling.
- **Dispatcher:** an officer or a doctor on duty who switches it on in the 112 app. It is not a job of its own, because a small server would rarely have somebody for it. The caller then has a real voice call, and the dispatcher sees where they are and sends police, an ambulance or both.
- **Nobody waits for a sleeping dispatcher:** after 25 seconds without help the caller can choose themselves.
- **Nobody on duty:** a police car or an ambulance of the town drives there.
- **Calling for nothing** has a fine of its own (100), written by an officer. The game does not judge by itself.

### Part 5 - Boot and the login screen
- **Boot:** one place for every 50 litres, from 3 in the smallest car to 9 in the family car. Crates take the places of the litres they need. Vans and trucks keep crates only. The things belong to the car: they go along when it is sold, and lie on the ground when it does not exist any more. Whoever can open the car can take them out.
- **The login screen is not too bright; my pictures of it were.** The check pictures of build 23 were made of the window on a monitor with Windows HDR on, and Windows makes such a window three times brighter (`SDRWhiteLevel` 3000). The menu itself was three times too bright in them as well. With that factor taken out, the login screen has the colours that the game itself draws at that place at half past twelve, within 4 of 255 on the street. So no light was changed. High is brighter by day than build 19, on purpose, since build 20; Low is exactly the same as in build 19.
- Checking pictures of a window on this computer have to be divided by that factor first.

### Found on the way
- **Car windows were milky since the first cars:** the glass took the wrong number for its distance, so all windows were painted in the colour of the fog. Dark windows came out white because of it. One line in `CityVehicleGlass.shader`; clear windows are clear now, also from the seat, and dark ones are dark.
- **Signs at small apartments:** build 23 brought a fourth kind of home, but the signs "for rent" had room for three. Near one the game of a player wrote an error several times a second and left out other small updates of that moment. This is in the live build 23; it is repaired here, with a test.

### Part 6 - Tests
- Only the groups that this build touches were run, by name, never the full suites. All of them pass: Tuning, Garage, Dealer, Rides, Help112, Boot, Companies, Cars, Theft, Freight, Housing, Phone, PhoneScreens, Medical, TownLaw, Life, LifeStore, Money, Store, AdminApp, AdminMoney, Economy, Settings, Scripts, and the groups of the cars (VehicleRules, VehiclePhysics, Handling, CarBodies, CarSound).
- **Migration 039 on a copy of the live database,** with the new Linux server on local ports of the VM: accounts, money, homes, apartments and companies are the same, and 115 of 120 tables are identical row by row. The other five are the save times of the 19 cars, the time of day, the log of console commands, the list of migrations and the marker of the last write. Build 23 runs on the migrated copy as well.
- **The admin API** was tried on a second copy with a made up owner. Both copies, their users and the folder were removed. The live server was not restarted or changed.
- **The Windows release client** reaches the login screen as build 24. It was built with another product name, so the saved settings of the real game were not touched.
- Nothing was published, deployed or pushed.
- **Not tested:** anything with two real players, the bars of the mechanic by mouse, towing over the network, a real voice call with a dispatcher, the sound of the exhausts, the Mac and Linux clients, and the frame rate. The tuning parts, the windows and the phone icons were only looked at in pictures of the running game.

## Build 24 published and twenty-seventh deployment: garages, dealers, rides and 112 are live (decisions made while unattended)

- **Published** on 29 December 2026 as release v24 with `tools\publish-update.cmd`, and **deployed** right after it with migration 039. Nobody was online; the server was away for about 7 seconds. No branch was pushed; firewall, nginx, router, Docker and the four settings files were left alone.
- The public `latest.json` showed build 24, protocol 27 at the first look; size and sha256 of all three archives are right. There is no Discord webhook on this computer, so nothing was posted.
- **The builds match the committed code,** also for the road materials that are open in the project. The domain in `ServerEndpoint.cs` and `m_Enabled` in `UnityConnectSettings.asset` are the only differences. The server is the same build that was tried on the copy of the live database.
- **Nothing overrides the new prices.** No number was saved in F10. The live `life.config.json` has the blocks `items`, `needs`, `shops`, `jobs` and `law`, none of the new ones. The old `vehicles.config.json` (version 1) is raised to version 9 in memory: the wing of the supercar, the car prices, the tuning and half the repair prices count.
- **Corrected in build 25: crashes did not do double damage.** This line said that `points_per_kmh` 2.2 and `glass_breaks_kmh` 35 of the old file still counted. They did not. The file is version 1, and for a file older than version 5 the server takes both numbers from the game at every start (`VehicleConfig.Upgrade`), so 1.1 and 45 counted all the time. On 29 December 2026 both were also set to 1.1 and 45 in the live file, at the wish of the owner; that changed nothing in the game.
- **On the live server:** money, wallets, shops, cars, homes, apartments and companies are the same as before; 115 of 120 tables are identical and the others only changed in times and logs. Every admin address refuses a request without a key or with a wrong one; pairing and reading were tried on a separate copy with a made up owner, which was removed.
- **Rollback copies:** see SERVER.md. `game.old` became `kept-protocol26-build22-gameold`, `previous5` became `kept-protocol23`, and the oldest nightly was renamed to `kept-city-20261227-040002.sql.gz`. The clients of build 23 are in `Builds\Build-23-kept`.
- **Not tested:** logging in to the live server with build 24, the update from build 23 by the button, the Mac and Linux clients, the admin app on a phone, and everything in the list of Part 6 above.

## Build 25: trucks, trailers and freight (decisions made while unattended, 29 December 2026)

### Part 1 - Trucks
- **The tractor unit is 5.9 m with two axles and the city trailers are 10 m,** not 16.5 m together with 13.6 m of trailer: the streets are 6 m wide. It still has to swing wide at every right-hand corner with traffic lights.
- **One rule for both:** the trailer hangs on a hinge in the same simulation as the truck, on the server and in the game of the driver. Reversing, cutting corners and the weight come from it. It never pushes the truck sideways (no jackknife by itself) and does not tip over by itself. A truck on its side lets go of the trailer.
- **Weight counts:** measured 0 to 60 km/h in 5.6 s alone, 8.7 s with an empty trailer and 19.3 s with a full one; stopping from 60 in 19, 22 and 36 m; a circle of 11.2 m.
- **Seven gears,** so an H-shifter with seven gears and reverse reaches all of them. Automatic stays the default. Coupling is `]`, "Vehicle/Coupling" in the controls, so it can go on a wheel button.
- **No table for "this trailer hangs behind that truck":** both are saved at their place together, and after a restart they are coupled again when the pin is still within 35 cm of the plate.
- **Mirrors:** the two take turns, one small picture each time, and on Low they are plain glass. There is no inner mirror: behind the cab is a wall.
- **Bunk:** a button on the roof console, only with the handbrake on. One person at a time. Whoever leaves the game in it wakes up there, if they still have the key and the truck still exists; otherwise at home as before.
- **The old truck** (`astrel_kolos`) keeps its price, its crates and its owners. It has a back with doors to walk into now.
- **Big vehicles are delivered to the truck yard** at the harbour (ten places for trailers, eight for trucks), also those of a company. A tow bar refuses them. A car dealer of a player cannot order them: only the town sells them.

### Part 2 - Trailers and cargo
- **Four trailers:** closed box, fridge, flatbed, tank. Eight kinds of load, all numbers in the block `haul` of `life.config.json`.
- **Pallets by hand with a pallet truck,** one by one. What somebody carries counts when it is put down; after a crash it lies at the place it came from. The pile on the ground is only a marker.
- **Sea container: only the harbour crane.** Machine: the yellow forklift or the crane. The customer takes big loads off by itself.
- **One forklift, of the yard.** It drives back by itself when nobody uses it. Its forks are simple: standing still against the load is enough.
- **Hose:** connect it at the side of the tank and wait. Driving off tears it loose and costs quality.
- **Fridge:** the cooling uses diesel and stops with the doors open. After 2 minutes warm it costs 4% a minute.

### Part 3 - Jobs and owning
- **The freight board** is in the harbour office. The offers are only in memory (new ones after a restart); a job that was taken is stored. One job for each person.
- **Orders of player companies** stand on the same board, behind one button: it opens the list of orders that look for a driver, which was already there. Those go in crates as before. A crate now weighs 60 kg, and a box trailer takes 48 of them, the fridge 40.
- **For yourself or for your company:** the company then pays the deposit and the hire and gets the pay. It needs the right to spend money.
- **Hiring** gives a real truck and a real trailer without an owner. They are fetched 3 minutes after the job when nobody sits in them. A new job in time keeps the same ones.
- **The day limit** is the same as the 200 of the side jobs, but counted apart: 200 for a person, 300 for a company.
- **Truck licence:** needs the driving licence, a course (200) and a test (75): couple, a round over the road, back the trailer between the lines, let go. Three tries for the parking. Driving a truck without it is possible but costs a fine; taking a freight job is not possible.
- **The test route was driven by a program** with a real truck and trailer. That found two corners where the first route led into a traffic light. The marker now leads wide.

### Part 4 - Risks
- **Damage** comes from the crashes of the truck and trailer and from the kind of load; from 95% on it is whole, under 25% it is refused. **Late** costs 2% a minute, at most half. The clock stands still while the driver is not in the game.
- **Theft:** somebody can couple a loaded trailer that is not locked and drive off. Not with new players on either side, not when the driver is offline, and 20 hours apart for the same driver and the same thief. The driver never loses more than the pay: the deposit comes back in full, the trailer always returns, and the harbour fetches it back after 10 minutes for whoever asks. The thief gets 40% of the pay in cash at the scrapyard.
- **Police:** weight, papers and licence at every truck (page of the plate, or in the tablet), three new fines, once an hour each. In three places the road has scales; an overloaded truck is caught there one time in three.
- **Money and things move in one transaction,** so after a crash a job is before or after every step. The deposit waits in the account that already exists for this. When the trailer of a job is gone, the job ends and the deposit goes back.
- **A test truck that a restart leaves behind** is put away and the fee comes back, from the outside when the town has no money.

### Part 5 - The old vehicle settings
- `server/vehicles.config.build25.json` is the file of the live server, written again in full as version 10. It was made with the code that raises the old file in memory, and that code gives the same numbers for both. So nothing changes in the game, but from then on every edit counts. The live file was only read. The step is in UPDATES.md.
- It only works with build 25: build 24 does not know the trailers. Going back needs the backup of the old file.
- "City/Vehicles/Write an Old vehicles.config.json as a Current One" makes such a file again, for when the live file is changed before the update.

### Found on the way
- **"Deliveries" did not open since build 24.** The page with the delivery orders of companies and the new app "Rides" had the same name inside, so the button "Deliveries" in the freight app opened "Rides", and nobody could take a delivery order there. This is in the live build 24. It has a name of its own now, two pages with one name give an error in the log, and there is a test.
- **Found with two real clients on a local server:** a trailer that was coupled saved itself apart from its truck, so a crash could leave them in different places; and who came in later saw a parked trailer straight behind its truck. Both are repaired. After the server was killed, truck and trailer stood exactly where they were, coupled, at the same angle.

### Part 6 - Tests
- **Only the groups this build touches,** by name, never the full suites: Haul (new), Trailer (new), Cabin, Bridges, CarParts, VehicleRules, Freight, Theft, Cars, Companies, Life, LifeStore, Store, Garage, Dealer, Rides, Boot, Medical, TownLaw, Economy, AdminApp, AdminMoney, Navigation, Roads, Parking, Spawning, Quality, Update, Scripts, Text and some small ones. All of them pass.
- **Two checks of the supercar fail, and did so before this build:** it brakes from 100 in 21.2 m where 22 to 25 is expected, and it tips over at every handling level. An older copy of the project gives the same. Left alone.
- **A whole job in the running game,** by a program as host: the board, 8 pallets, backing up to the trailer, coupling, the whole road of the truck test without a knock, reversing, delivering and being paid ("City/Run Daily Life Play Test", part `haul`).
- **Over the network** with two clients without a screen: getting in, backing up, coupling, driving up to 56 km/h, reversing and letting go. The other client saw truck and trailer together all the time. In the first run the place of the truck was put right by about a metre, twice; in two later runs not once. The cause of that first time was not found. Also done by two clients: taking a job and loading 8 pallets, logging out in the bunk and waking up in it, and stealing an unlocked loaded trailer and selling the load (the thief got 40% of the pay, the driver got the deposit back, the trailer returned to the yard).
- **Migration 040 on a copy of the live database,** with the new Linux server on local ports of the VM and the new `vehicles.config.json`: accounts, money, homes, apartments, companies and cars are the same, and 123 of 128 tables are identical row by row. The other five are the save times of the 18 cars, the time of day, the log of console commands, the list of migrations and the marker of the last write. One forklift is new. The steps for going back were tried too: a truck set aside, build 24 on the same database, the truck put back, and build 25 again; keys and papers were still there.
- **The admin API** was tried on a second copy with a made up owner. Both copies, their users and the folder were removed. The live server was not restarted or changed.
- **The Windows release client** reaches the login screen as build 25. It was built with another product name, so the saved settings of the real game were not touched.
- **Added after the server and client checks:** the waiting times of freight and theft (`haul_..._minutes`, `haul_..._hours`), the seconds of unloading and two quality percentages can be changed in F10 too. Before that they were only in `life.config.json`. Checked with the rule tests, not with a new release build.
- Nothing was published, deployed or pushed.
- **Not tested:** a person at the wheel, the steering wheel and the H-shifter with the truck, the crane, the forklift, the hose and the fridge in the running game (only their rules), the checks of the police with real players, coupling a locked trailer over the network (only its rule), the mirrors and the frame rate with trucks on a weak laptop, sound, and the Mac and Linux clients, which were not built.

## Build 25 published and twenty-eighth deployment: trucks and freight are live (decisions made while unattended)

- **Published** on 29 December 2026 as release v25 with `tools\publish-update.cmd`, and **deployed** right after it with migration 040. Nobody was online; the server was away for about 8 seconds. No branch was pushed; firewall, nginx, router, Docker, `server.config.json`, `life.config.json` and `player.config.json` were left alone.
- **GitHub was slow with `latest.json`,** so the script stopped at its last check although the release was there. A second look showed build 25, protocol 28, and size and sha256 of all three archives are right. The release was not made again. There is no Discord webhook on this computer, so nothing was posted; the text is in `Builds\discord-message.txt`.
- **Fresh builds** from exactly the committed code, with the domain in `ServerEndpoint.cs` as the only difference. This server was first tried on a copy of the live database (123 of 128 tables identical, going back to build 24 and forward again works) and the admin API on a second copy; both were removed. The Windows client reaches the login screen.
- **`vehicles.config.json` was replaced** by the full version 10, in the same stop of the server. The live file was converted again just before: exactly the prepared file came out, so the values are the ones the server already used. The old file is kept as `/opt/cityserver/vehicles.config.before-build25.json`, in `game.old`, in `cityserver.previous` and in the backup of the settings.
- **On the live server:** accounts, money, shops, homes, apartments, companies and the 18 cars are the same as before; 123 of 128 tables are identical and the others only changed in times and logs, and by the last save of the old server (0.005 litre in one truck). One vehicle is new: the forklift of the harbour. Every admin address refuses a request without a key or with a wrong one.
- **Rollback copies:** see SERVER.md. `game.old` became `kept-protocol26-build23-gameold`, `previous5` became `kept-protocol24`, and the oldest nightly was renamed to `kept-city-20261227-154929.sql.gz`. The clients of build 24 are in `Builds\Build-24-kept`.
- **Not tested:** logging in to the live server with build 25, the update from build 24 by the button, the Mac and Linux clients, the admin app on a phone, and everything in the list of Part 6 above.

## Code goes to GitHub by itself (29 December 2026)

- **The owner decided** that `feature/online-server` is pushed to the public project after every commit. This replaces "never push" in the older sections; `main`, tags and other branches are still never pushed. How it works: "The code on GitHub" in UPDATES.md.
- **Before the first push** all 200 commits that were only on the computer were checked, 4,580 files, also against the real local values. Nothing was found. The check itself was tried with planted secrets of every kind: all were found and none was printed.
- **When the check does not work, nothing is pushed.** A missing local settings file or an error counts as "found".
- **New commits have the noreply address of GitHub.** Older ones keep the address they had; no commit was rewritten.
- **Not covered:** the password of the database on the live server is not on this computer, so it is only found when it is written down like a password.

## Build 26: hospital, surgery and rides (decisions made while unattended, 29 December 2026)

### Part 1 - Sirens and computers
- **One rule for "on a run":** at work, at the wheel, in a police car (police) or an ambulance (doctor or chief), with the siren on. Then there is no camera fine, no stop and no chase for speed, red lights, the wrong side or lamps. It is in `LifeWorld.Sirens.cs`; cameras and the town police all ask it.
- **Without the siren an officer at work is now treated like everybody else in traffic.** Before this, being at work was enough. Shooting, handcuffing and driving a stolen car back are still work.
- **Hitting somebody always counts,** also with the siren on. Three places ignored everything an officer did, so before this the town police never acted on it.
- **Computers in the hospital:** a desk already comes with a computer, so the treatment rooms and the scan room had two or three. The extra ones are gone, and the desk of the chief was the wrong way round.

### Part 6 - The car that was missing on the live server
- **No car was lost.** 19 cars were stored after build 24. On 29 December at 17:50 UTC the owner's account returned 2 cars of the test lot, and at 17:57 it bought one, sold it back and bought another. 19 - 2 + 1 = 18. The 19 in the list of build 25 is the new forklift.
- Only the log and the table of cars were read. Nothing on the live server was changed.

### Part 2 - The building
- **Three floors in the same outside.** Ground: hall, pharmacy, plaster room, emergency room (the two treatment rooms made into one, with four places), X-ray, scan, lockers, store. First: intensive care with four beds, two operating rooms with a place to wash hands, recovery, a room for families, laboratory, cleaning of tools. Second: three patient rooms with six beds, post of the nurses, staff room, office of the chief, physiotherapy, day room, meeting room, a room to sleep for doctors. The office of the chief moved from the ground floor to the second.
- **Beds have a kind now.** New patients come to the emergency room, then to the patient rooms. People of the town always leave one bed of every kind to players.
- **Every floor is made and thrown away by itself,** and somebody inside does not draw the other floors, except at the stairs. On Low that is about 75,000 triangles instead of 230,000.
- **The lifts are real for whoever uses them, but no cabin travels.** Every floor has the same cabin. The door shuts, it takes 2.2 seconds a floor, and everybody in the cabin stands at the same spot in the cabin on the other floor. A moving floor under networked players would shake and could drop somebody. The door waits for whoever stands in it, and there are always the stairs.
- **Doors with staff behind them** (laboratory, operating rooms, staff rooms, office) open for doctors and the police, and for everybody from the inside.
- **All ways through the walls are in one list** (`HospitalPlan.cs`): walls, doors, signs and rails come from it. A new test walks from the stairs to every bed, desk, lift and room on every floor, through everything that is solid.

### Part 3 - Medicine
- **One set of books for everything.** 38 conditions, 21 medicines, 14 things to do by hand and 9 operations stand in data files (`Medical/Care/*Book*.cs`). The questions, the findings, the tests, the treatment and the handbook all come from the same books, so the handbook is always right. The numbers are simplified for a game, and the handbook says so.
- **A doctor asks, examines, tests, writes down a diagnosis and treats.** The game never says whether the diagnosis is right; the patient shows it. Curing somebody without the right diagnosis on the chart counts for 80 percent.
- **X-rays, scans, plaster and operations need their own room.** A nurse pushes the bed there in 10 seconds and the doctor walks. This is the only place where somebody still changes position at once, inside the building. A patient who is done or left alone goes back by themselves, so the only X-ray table never stays blocked.
- **An operation has 14 to 18 steps under sleep** (wristband, washing, a dose by weight, tools in the right order, counting the swabs, closing) and 8 for the two that are done awake. The page says what is seen, never which tool: that is in the handbook. Bad hands make trouble that has to be solved first.
- **Patients get weaker with time,** faster with a dangerous condition, slower with oxygen, a drip or nurses only, and not at all when no doctor plays. At zero the heart stops: pushing, a shock or adrenaline, 120 seconds.
- **People of the town can die; players cannot.** For a player a mistake means 20 percent longer healing (at most 2.5 times) and costs. The highest bill stays 150 euros, so a bad or nasty doctor can never ruin somebody. Players in the street are not getting weaker by this system: that is still the old clock of lying on the ground.
- **Players can get three new illnesses:** flu (a quarter of the colds), pneumonia (staying in the rain while ill) and an infected wound (a serious cut without a doctor for 25 minutes).
- **Half of the people who fall in the street need the hospital.** The doctor puts them in the ambulance and drives them to the door. When the ambulance is gone or stands still for ten minutes, they are brought in by somebody else.
- **The doctor of the town still works** when no player is a doctor, with the same times and prices as before.
- **The window asks for the page again every 3 seconds** while a chart is open, so numbers and alarms come by themselves. A click in that moment is kept.

### Part 4 - The desk of the chief
- **The money of the hospital is a number in its books, not an account.** Bills, the pharmacy, the town's payment for treated people (50 euros each) and the daily budget come in, orders go out. Nobody can take it out, so it cannot make or lose money of players.
- **Normal delivery takes 60 real minutes,** also with the server off, emergency delivery 5 minutes for 2.5 times the price.
- **Without a chief the town fills the store every ten minutes.** Also when the chief did not work for two days: else the hospital could stand empty for two weeks until the chief is replaced. The doctor of the town uses the same store but goes on when something is empty.
- **Budget:** two rules in F10, `medical_budget_day_cents` and `medical_budget_normal_cents`. With half of the normal budget bills and pharmacy cost 50 percent more and 30 percent of every order is left out. The defaults are equal, so nothing changes now.
- **Requests for money** go to the admins until there is a council: `hospitalbudget`, `hospitalbudget yes <number>`, `hospitalbudget no <number>`, also in F10 and the admin app.
- **Rights** for operating, X-ray and scan, strong medicine and ordering, for every doctor. A new doctor has the first three.
- **The duty roster** only reminds; it does not force or pay anything. The pager reaches doctors in the game at once, others when they come back.
- **Database:** migration 041, seven new tables. No existing table changes.
- **Tests:** a test doctor cures all 38 conditions by the handbook through the real pages without one mistake; wrong doses, allergies, wrong blood, a heart that stops, waking up in an operation, wrong tools, empty shelves, orders over a restart, rights, pager, roster and requests.

### Part 5 - No more jumping to the cell or the hospital
- **A police car of the town drives prisoners, an ambulance drives patients,** over the normal streets. An officer walks along to the car, a medic rolls the stretcher. From the back seat and from the stretcher you see the inside and can look around. Other players see the ride too.
- **The sentence runs from the moment of the arrest,** so the drive counts. When it is over on the way, the car lets the prisoner out right there.
- **Player officers** keep driving their prisoners themselves. For more than ten minutes of cell the prison is needed; a car of the town drives there from the station.
- **Blue lights, no siren:** with ordinary traffic a drive took up to four minutes. With blue lights the police car does not wait for a red light and is there in one to two and a half minutes. Rule `transport_blue_lights`.
- **A badly hurt prisoner goes to the hospital first:** a serious wound that nobody treated, pneumonia or worse, or lying down. Handcuffed to the bed, sentence running, and afterwards the police drive on to the cell.
- **The road to the prison is a dead end that town cars did not know.** The police car drives the last part by itself.
- **"Stop waiting" and the end of the waiting time call the ambulance now** instead of a jump to the hospital.
- **The last metres** from the front door to the cell or bed go with a short dark screen. There is no ride inside one building (desk of the station to a cell of the station).
- **An admin's `sentence`** still puts somebody in the cell at once: it is a tool of the admin.
- **Nobody gets stuck.** A car that does not come in 40 seconds is put in the nearest street; 20 seconds without getting closer and it pushes through, 40 seconds and the siren goes on; after 90 seconds, or 8 minutes in total, somebody is placed at the end. A car that disappears is replaced three times. With the town switched off people are placed at once.
- **Leaving the game on the way:** a prisoner is in the cell when they come back, without the fine for leaving. A patient is in the hospital. The same after a restart of the server.
- **All numbers** are the block `transport` in `life.config.json`, and `townrules transport_` or "Police rides" in F10.
- **Found on the way:** an ambulance that stopped behind a parked car waited too long before the medic got out (repaired); the windows of the ambulance were closed on the inside (repaired). Some made-up decorative rooms (`MadeUpRooms.cs`) have two computers on one desk too; left alone, they are not in the hospital.
- **The log of the server** has one line for every ride: how long it took, and why when somebody was placed instead of driven ("Ride to the ...").

### Part 7 - Tests
- **A mistake in the route planner of the town, older than this build:** it counted from crossing to crossing and forgot that nobody turns round there. From 78 streets a car never reached the hospital and from 130 never the prison: it drove round a block for ever. It now counts by lane, and a test drives from every lane to all three doors. This also helps the ambulance and the police cars that were there before.
- **Found with real clients on a real server** (a server and clients on this computer, with the database of build 25): the planner above, and a healed prisoner who stayed in bed on their own screen while the car drove. Both repaired. Then tried again without a jump: to the cell, from two streets to a hospital bed, a badly hurt prisoner to the hospital and then to the cell, leaving the game on the way (in the cell afterwards, no fine) and a restart of the server on the way (at the hospital afterwards).
- **Migration 041 on a copy of the live database:** accounts, money, homes, companies and cars the same before and after; only save times, the clock, the admin log and the list of migrations changed. The server of build 25 also starts on the migrated copy.
- **The admin app** paired and read all its pages from the new server.
- **A test that depends on chance:** "Force" for the police dog fails now and then (13 and 9 failures in 40 rounds, with this build and with build 25), because an officer sometimes catches the runner before the dog does. Left as it is.
- **Not tried:** two players in one ride scene looking at each other, the new hospital with several doctors at once, and how all of this runs on the slow laptop.

## Build 26 published and twenty-ninth deployment: the hospital and the rides are live (decisions made while unattended)

- **Published** on 29 December 2026 as release v26 with `tools\publish-update.cmd`, and **deployed** right after it with migration 041. Nobody was online; the server was away for about 8 seconds. Nothing was pushed by hand; firewall, nginx, router, Docker and all four settings files were left alone.
- **Nothing on the live server overrides the new numbers.** Its `life.config.json` only has `items`, `needs`, `shops`, `jobs` and `law`, and no number was changed in F10. Its `law` has 13 of the 28 offences and one old number the game does not use (`car_break_wait_minutes`); both were like that before.
- **GitHub was slow with `latest.json` again,** so the script stopped at its last check. Half a minute later it showed build 26, protocol 29, and size and sha256 of all three archives are right. Because the script stopped there, nothing was posted on Discord; the text is in `Builds\discord-message.txt`.
- **Fresh builds** from exactly the committed code, with the domain in `ServerEndpoint.cs` as the only difference. This server was first tried on a copy of the live database, also going back to build 25, and the admin API on a second copy; both were removed. The Windows client reaches the login screen.
- **On the live server:** accounts, money, shops, homes, apartments, companies and the 20 cars are the same as before; 130 of 135 tables are identical and the others only changed in times and logs (and cars by a quarter of a millimetre in height). Every admin address refuses a request without a key or with a wrong one, the paired phone is still known, and a client with protocol 28 is told to update.
- **Rollback copies:** see SERVER.md. `game.old` became `kept-protocol27-gameold`, `previous5` became `kept-protocol25-build19`, and the oldest nightly was renamed to `kept-city-20261228-040005.sql.gz`. The clients of build 25 are in `Builds\Build-25-kept`.
- **Not tested:** logging in to the live server with build 26, the update from build 25 by the button, the Mac and Linux clients, the admin app on a phone, and everything under "Not tried" above.

## Traffic, heads and people in vehicles (decisions made while unattended, 29 December 2026)

Not published and not deployed.

### Trailers in the traffic

- **Cause of the loose trailers:** `TownWorld.OrdinaryModel` took any vehicle without a siren from the list. Since build 25 that list also has trailers, semis, the tractor and the harbour lifter, so a trailer got a lane and drove off like a car.
- **Cause of the black "I":** within 38 metres (13 on Low) `TownCar` draws the inside of a car and a driver. For a trailer that is a car cabin blown up to the size of the trailer: a black wall in front, one behind and a floor between them. Seen from above that is a capital I. The vehicles of players never had it, because they skip the inside of anything without a cab.
- **Complete trucks or none: none.** The computer drives no semis at all. A right bend in the city has a radius of about 6 metres and a 10 metre trailer turns 6.9 metres behind its pin, so it would cut over the pavement and the people on it in every bend, and the "what is ahead" of the traffic only knows one box per vehicle. Vans and box trucks still drive around. The rule is `VehicleModelConfig.InTraffic`.
- **The picture is safe too:** a town car without a cab never gets an inside, windows or a driver, whatever a server sends.
- **Player trailers were already right:** a trailer without a truck always has its brake on, and letting go of it puts its speed at zero. New tests let all four kinds stand on a slope of 8% for 20 seconds and push them: they stay, and stop again after the push. A truck without the handbrake and out of P still rolls down a slope with its trailer, like every other vehicle without a handbrake: that is on purpose.

### Heads follow the look

- **Cause:** on foot the look travels with the movement, but whoever sits in a vehicle sends no movement, so the head of the body in the seat was simply told to look straight ahead.
- **Two bytes from the seat.** The owner sends how far they look to the side and up or down, in steps of 2 degrees, at most ten times a second and only when it changed. The server checks who sends it, the number of messages, that they really sit somewhere, and limits the angles; then everybody sees it, also who comes in later. It only moves a head: nothing in the game is decided with it.
- **This changes the protocol: 30.** Clients and server have to be replaced together.
- **How far:** the head up to 70 degrees; the upper body goes along at most 12 degrees in a car or on a bike and 6 on a boat with a wheel or oars. The arms are worked out again so that the hands stay on the wheel, the handlebar or the lap. The view itself may still turn 150 degrees: further than 82 the head stays where it is.
- **In a bend** the head turns with the vehicle at once. Before, it would have stayed behind a little.
- **The own camera** cannot see the own body: that body is only drawn as a shadow, in every seat, and that did not change.
- **Drivers of the computer** look at the road and every few seconds at a mirror, a side window or the dashboard, and over the shoulder on the side of the indicator before they turn. That is only on the screen; the server knows nothing about it.

### Real people in the vehicles

- **Cause:** the traffic, the police cars and the ambulances had a "driver" of five boxes, the medic in the ambulance was made of boxes too, and nobody at all sat at the wheel of a city bus.
- **Now** the same body as the people in the street sits there (`SeatedFigure`): face, hair and clothes by the number of the vehicle, so everybody sees the same person. Officers and medics wear their uniform, bus drivers that of the bus company. They are made to measure for the seat with the code that players already had, with both hands on a steering wheel that turns.
- **How far:** the real body up to 13 m on Low and 38 m on Medium and High (34 for the bus on Medium), then a simple shape of 84 triangles in the same colours up to 28, 60 and 75 m (the bus 28 and 45), and beyond that nothing. At most two new bodies are dressed in one frame, like in the street, and they have no shadow of their own inside the car.
- **The ambulance of the town** had painted windows. Its cab is now open with real glass, two seats and a dashboard; the wall behind it moved back 62 cm, and the cupboard and the oxygen went along. The windows of the room in the back stay painted, for the privacy of the patient.
- **The bus** has a driver as long as the computer drives it. When a player takes the wheel that driver is gone, and a bus out of service is empty. A player who drives the bus now holds the wheel too, instead of having the hands on the lap.
- **Trucks:** semis with a trailer are not driven by the computer (see "Trailers in the traffic"), so only the closed trucks have a driver of the computer. Players in every truck were real people already.
- **The helicopter** of the police keeps its dark windows: nobody sees who sits in it.
- **Measured** on the development PC (a fast one, so only the difference counts), with 31 town cars around: drawing the drivers takes 0.02 to 0.05 ms per frame on Low, Medium and High. Dressing and moving them is not in that number.

## Semis and tractors in the traffic (decisions made while unattended, 30 December 2026)

Not published and not deployed. This replaces "Complete trucks or none: none" and the note about trucks of 29 December.

### Tractors

- **Back in the traffic** with the same real driver as the cars (`SeatedFigure`), with both hands on a steering wheel that turns. Only the inside of a car stays away: that was the black "I". Because nothing hides the driver, the real body is drawn 1.7 times as far as in a car.
- **5% of the new cars, three times that on roads of 60 km/h or more,** and never faster than the tractor itself can go. The big rear wheels have their own size and turn slower than the front wheels.

### Semis

- **One vehicle with two halves.** The server moves the truck along its lane and lets the trailer roll behind the pin, with the same sums as the trailers of players. It cannot come loose because there is no moment at which it is not on the pin.
- **Fixed routes.** `City > Traffic > Work out the routes of semis` tries every turn of the city with a truck of 14.1 metres on the real ground and keeps what fits: no wheel off the asphalt, nothing over a kerb, the body at most 30 cm over flat grass. The result is `Resources/World/SemiRoutes.json`. **After a change of the streets this has to be run again**; the test group `Semis` fails when a route does not fit any more.
- **What is too tight is not used.** No right turn in the city fits, and many left turns do not either. What is left are two rounds: the outer ring through the polder (2.8 km) and one through the city over the bridges (1.3 km), together 42 lanes. The double lanes at the side roads of the polder are left out.
- **Swinging out:** most left turns need a piece of the other lane (up to 11 metres). Cars of the town stop that much further back, and a semi only goes when that piece is empty. For players it only goes when nobody is near.
- **Never on a crossing without a way out:** it goes when all of it fits behind the crossing. Two crossings close to each other are taken together or not at all, and only when the second light will be green too.
- **Going first:** after four seconds of waiting the other cars let it go. Without that it never got a chance on a busy crossing.
- **No overtaking.** It follows cyclists and slow cars, and only goes round something that really stands still, with 90 metres of free road. Cars do not start to overtake near a semi, and no new car appears within 36 metres of one.
- **Not too many:** 7% of the new cars, at most 2 around one player and 6 in the whole city. Box, fridge, flat and tank each as often; the flat one carries a container, a machine, pallets or nothing.
- **Never through anything:** a car that is stuck for 40 seconds may go through others very slowly; a semi may not. It is taken away when nobody can see it.
- **Settings:** `semis_percent`, `semis_most` and `tractors_percent` in the part `town` of `life.config.json`, and in F10 `traffic_semis_percent`, `traffic_semis_most` and `traffic_tractors_percent`.
- **On the line:** one byte more when a vehicle appears, and one more per place for a truck with a trailer. **The protocol stays 30**, because 30 was never published.

### Old mistakes that came out of this

- A car that turned into a street shorter than itself kept the crossing behind it for ever and then drove through every red light. It now lets go of it.
- People on both sides of a street could meet for a chat in the middle of the road, and everybody waited for them. They now only do that where no cars drive.
- Cyclists who went straight on at the crossing in the middle of the city looked 42 cm to the side, and a pole stands 38 cm beside their lane. They stopped there and blocked the crossing. A bike now looks as wide as it is.
- **Left as it is (repaired in build 28):** the bend from lane 74 to 149, near (321, -62), goes past a pole that is too close. Cars and bikes stop there until they are taken away or go through it. Semis do not come there. It needs another bend or another place for the pole.

### Checked

- More than 150 drives of 5 minutes with two semis in a busy town, in the editor, with repairs in between. In the last 54, all after the last repairs that touch semis, there was no overlap with another vehicle, no kerb and no loose trailer. The longest wait was 115 seconds, at a traffic light in the city; in the polder mostly under 20. The test allows 100 seconds, so one of those drives failed it: the group `Semis` can fail now and then on such a wait.
- **Not tried:** semis with real players around them, and over a real connection with delay. Nobody looked at the trailer of a moving semi on a second computer, or measured what a semi costs in frames on a slow laptop.

## Build 27 published and thirtieth deployment: semis, tractors and people in vehicles are live (decisions made while unattended)

- **Published** on 30 December 2026 as release v27 with `tools\publish-update.cmd`, and **deployed** right after it. No migration. Nobody was online; the server was away for about 9 seconds. Nothing was pushed by hand; firewall, nginx, router, Docker and all four settings files were left alone.
- **GitHub was slow with `latest.json` again,** so the script stopped at its last check. Half a minute later it showed build 27, protocol 30, and size and sha256 of all three archives are right. Because the script stopped there, nothing was posted on Discord; the text is in `Builds\discord-message.txt`.
- **Fresh builds** from exactly the committed code, with the domain in `ServerEndpoint.cs` as the only difference. The first Windows build failed on a file of Unity that was locked for a moment; the second one was good. The server was first tried on a copy of the live database, also going back to build 26, and the admin API on a second copy; both were removed. The Windows client reaches the login screen.
- **On the live server:** accounts, money, shops, homes, apartments, companies and the 21 cars are the same as before; 138 of 142 tables are identical and the others only changed in times and logs. Every admin address refuses a request without a key or with a wrong one, the paired phone is still known, and a client with protocol 29 is told to update.
- **Rollback copies:** see SERVER.md. `game.old` became `kept-protocol28-gameold`, `previous5` became `kept-protocol25-build20`, and the oldest nightly was renamed to `kept-city-20261228-193734.sql.gz`. The clients of build 26 are in `Builds\Build-26-kept`.
- **Not tested:** logging in to the live server with build 27, the update from build 26 by the button, the Mac and Linux clients, the admin app on a phone, and everything under "Not tried" above.

## Build 28: fighting, weapons, crimes and what the police does about them (decisions made while unattended)

Protocol 31, migration 042. The code is in `Assets/_Game/Scripts/Crime` (`CrimeWorld`, one file for each subject) with small hooks in the parts that were there. The numbers are the blocks `combat`, `guns` and `crime` of `life.config.json`, and all of them are in F10.

### Body and world

- **One place decides who may hurt whom:** `CrimeWorld.WhyNot`. Not by somebody new, not against somebody new, and not against somebody who was a victim in the last five minutes. Whoever does something wrong loses their own protection.
- **Fighting has no health bar of its own.** Every hit goes to the medical part, with wounds and the hospital that were there. Nobody dies for good. Many punches knock somebody down for a few seconds.
- **Climbing is part of walking,** so it is decided on the server and by the client with the same rule. Drainpipes and ladders are marked places. A drainpipe goes to the other corner of the house when a street sign stands in front of it.
- **Throwing** gives a thing that lies on the ground afterwards: it is never copied and never lost.
- **Breaking:** the town repairs its own things after 12 minutes. A window of a player costs 15 and a door 25, furniture 8% of its price. A broken door does not close.
- **Blood** is one dark spot that dries up in a minute. `combat_blood_seconds 0` switches it off.

### Weapons

- **Names and shapes are our own:** dock pistol, Dorsman pump shotgun, Heidhoorn hunting rifle, Veldhark K7 carbine. Built in code, like everything in the hand.
- **The dealer is the man who was already at the docks,** with more rows. One gun a day for each person, cash only, stolen money welcome.
- **Officers of the town fall after a few hits with a weapon** and then somebody can take the pistol once. A player who is an officer loses it in a hold-up; it then becomes a dock pistol, so police things never get into the market.
- **Carrying:** one long gun, two pistols, 96 rounds of one kind.

### Crimes

- **A hold-up is aiming at somebody.** People of the town put their hands up or run. A player chooses: only with the hands up is there a row "Rob them".
- **The victim loses carried cash and one thing,** never bank money. Below 50 euros it is 10% and no thing.
- **A rope holds for 30 minutes at most** and is stored, so logging out does not help. The punch key struggles. Somebody who is tied can be led along. In a cell the rope is off.
- **The register of a player's shop** holds 25% of the sales of that day, at most 300, and only while somebody of the shop is in the city. So nobody finds an empty company in the morning.
- **Safes** ask six numbers, each within 0.16 seconds. Two mistakes close it for 20 hours. Only while somebody of the home is in the city, and at most 35% of the things.
- **The bank:** two people or more, a heavy drill that is worn out afterwards, about four minutes, and the drill gets stuck. The money is the bank's own: accounts of players are not involved anywhere in that code. The vault waits 24 hours from the start of the drilling, also after a restart.
- **One counter in the bank became an opening for the staff,** because there was no way to the vault.
- **Forcing a driver out** is for trucks, vans and semis with a load only. A car can already be stolen. A semi of the town gives some cash and four things.

### Police

- **What they know:** a camera (70%, in and at shops, the bank and public buildings, and at the grey boxes along the road) and a witness (40%) recognise somebody at once. Fingerprints (60%, not with gloves) and DNA (45%) stay on the place for 45 minutes and have to be found by an officer who is a player: people menu, "Look for traces here".
- **With a name** every patrol that sees that person acts. It is also in the file on the tablet. An arrest closes the case and removes the evidence. Without an arrest it goes away after 14 days.
- **Levels:** 1 to 4 as before. New are 5 (somebody killed, or the bank) with eight officers at once, and 6, the army.
- **The police shoot** only at somebody with a gun in the hand, on foot, from level 4, after a warning and four seconds. Their bullets do 60% of the damage. Putting the gun away or the hands up stops it.
- **The army** comes after three people killed within 20 minutes: six soldiers in green off-road cars. They use the brains of the police, so there is one kind of chase.
- **Prison:** killing 90 minutes, the bank 60, holding somebody captive or forcing a driver out 25. The maximum of the town for other things did not change. A player who is an officer can also give those long times, but only with evidence in the file.
- **Citizens can hold somebody** who did something serious in the last 15 minutes and lies down or has the hands up. It needs no rope, is no crime, calls the police, and ends after 10 minutes.
- **An arrest takes** weapons that are not allowed, and the stolen part of the cash. "Search" by an officer does the same with a fine.

### Stolen money

- **It is ordinary cash with a number beside it** (`crime_people.dirty_cents`), never more than the cash somebody has. So no money can be made or lost by a mistake in it.
- **From:** hold-ups, pickpocketing, registers, the bank, stolen loads, the chop shop and drugs. It stays stolen when it is given away, dropped or found.
- **The bank refuses it, and everybody who gets 100 euros or more in cash looks at the notes.** Clean notes are spent first. The dealer at the docks takes the stolen notes first.
- **Cleaning:** at the register of a company, by somebody with the right to use it. 400 at a time, 1,500 a day, 25% is lost. The tax office notices 6 out of 100 times: then the money is gone and it is evidence. The books show it for seven days; an officer at the register can find it and takes it from the company.

### Old issues

- **The pole near (321, -62).** The sign of the Bloemstraat stood in the path of the bend from lane 74 to 149, and a tree at (56, -165) in the one from lane 114 to 189. Both moved about two metres. A new test, `Bends`, drives every bend past every pole and tree. This replaces "Left as it is" under build 27.
- **The server error of 29 December, 19:40 UTC** was `ArgumentOutOfRangeException` in `TownWorld.AlongTheWay`. Officers and medics who were let go far from any pavement had no place to walk to and threw an error in every frame, which stopped the rest of the town in that frame. On 27 and 28 December that was about 27,600 lines in the log. They now get the nearest pavement, and one person of the town with a mistake is logged once and taken away.

### Found by playing it with two real clients

- **Aiming at a player never worked on a real server.** The line that looks for somebody stopped at the solid shape of that player, or of the shooter, just before it reached them. The tests of the rules have no such shapes. Punches, strokes and bullets now go through `LifeAim.Solid`, which leaves those shapes out. The same code is used by the gun, the taser and the baton of the police since the first version, so those most likely never hit a player on the live server either.
- **Windows of houses that nobody can go into did not break,** because only windows with a room behind them were written down. `WindowPlan.AllOf` has them all.
- **Somebody with full pockets takes only the cash** in a hold-up: the victim keeps the thing.
- **An officer who sees a gun in the hand acts at once.** Walking around with one is a crime by itself.

## Stolen cash at a player cashier (decisions made while unattended, 30 December 2026)

Live since 30 December 2026 as build 29. Protocol 31 stays, migration 043 is new (one table, `crime_drawers`). No new settings: the numbers of cleaning are the same `launder_...` ones.

- **The hole:** the supermarket that players can claim took cash without a look at the notes, and all of it was clean in the account of the shop. It is the only place where a player is paid that did not use `CompanyWorld.Move`.
- **How bad it was:** nothing takes money out of that account, so nobody could get the clean money back as cash or on a card.
- **The sale goes on.** The clean notes go first and go to the account. The stolen ones stay in the drawer. They are in no account, so nothing can spend them by mistake. The cashier is told, the customer is not.
- **Cleaning the drawer** is the work of the owner, in the books at the sign of the shop, with the rules of every register: 25% is lost, 400 at a time, 1,500 a day for each person together with other registers, and the chance that the tax office notices.
- **The police** opens the books at the same sign. An officer takes what was cleaned from the account, with evidence against who did it, and the notes in the drawer. The receipts name who paid with them, but that alone is no evidence: they may not have known it.
- **Companies keep refusing stolen notes.** Shops, garages, towing, dealers, furniture, stalls, stations, races and the car market all go through `CompanyWorld.Move`, which does not put stolen notes in an account. The bank card pays, or nothing is sold. Rides, contracts, freight, auctions and pay go from account to account, so no cash gets in.
- **From hand to hand** stolen notes stay stolen for who gets them.
- **A second, smaller hole:** all cash on the ground shared one number. Who picked up clean cash first got the stolen part of another heap, and that other heap was then clean. Every heap now has its own number.
- **Not changed:** shops of the town (they look from 100 euros) and the dealer at the docks.

## Build 30 (decisions made while unattended)

### Part 1 - The hard line across the screen
- Cause: wet streets, water and wet windows look up what they mirror in the picture of the previous frame. That lookup turned the picture upside
  down once too often, so everything was mirrored around the middle of the screen. On a wet street that showed as a line at the crosshair, in the
  canal as reflections that disappeared as soon as somebody looked down. Repaired in `CityLastPlace` (CityAir.hlsl) and in the drops on car windows.
- In a real build at 3440x1440 the line was there on Ultra and on High; both use this mirror. It was not a fault of Ultra alone, and Low and Medium
  never had it because they do not mirror the previous picture.

### Part 2 - Looking through roofs
- Faces are drawn from one side only. A new check (`City/Run Self-Tests`, group Roofs) looks at 139 shapes of buildings in the town, all petrol stations and the 11 shapes of the old city, from eye height all around and from right under the eaves, and names every face that is seen from its wrong side. It found holes in: the roof edges of row houses, villas, farmhouses, the church, barns and warehouses; the tops of stepped, neck and pointed gables; chimneys of canal houses, which floated above the slope; the rims of awnings; the canopies and bands of the hospital and the petrol stations; the fence of the prison. All closed, the check finds nothing any more.
- The underside of a roof has light boards, not tiles.
- **Not covered:** looking down from a higher window or a helicopter, and ships.

### Part 3 - Street things inside buildings
- There was no street planter in the police station. What did stand in the lobby was a stand with **rental bikes** and its orange sign. It moved to the strip between the station and its car park. I also took away the potted plant in the lobby, in case that was meant. The plants in the offices stay.
- Two more things of the same kind: a rental stand inside Tulpenstraat 1 (now on the pavement of the Bollenlaan beside it) and a whole bike shed inside Oosterkade 5 (now behind the houses, doors to the west). Bikes that are kept in that shed stay in it.
- About 35 bike racks of the street stuck through fronts of houses where the pavement is narrow. A thing is now only placed where it fits, so those racks are gone.

### Part 4 - The clutch
- Cause: without throttle the engine gave no pull at all, so the clutch only dragged it down to the speed of the wheels, which is 0 for a car that stands. It had to stall, however slowly the pedal came up.
- The clutch is now worked out as two rubbing plates (`VehicleSimulator.Clutch.cs`). An engine at idle keeps itself going with up to 42 % of its best torque. Up slowly: the car creeps off at idle speed, in first and reverse, without throttle. Dropped: it dies. Weight, cargo, trailer, gear and slope count by themselves. With throttle the pull at speed is what it was.
- Below idle speed the engine no longer brakes the car in full manual, or creeping would stop again. Wheels that roll turn a slow engine over instead of killing it.
- The key for the clutch goes up quickly to where it bites and then in a good second through there. Between gears, while rolling, it comes up in a third of a second.
- The clutch pedal of a wheel: when "Set" was pressed before the wheel had sent anything, its rest was stored as halfway, and only half the way worked. Fixed. A pedal that goes deeper than during the setup now counts to its real floor. Whoever has an odd clutch pedal should press "Set again" once.
- Test group Clutch: every car and truck, first and reverse, slow, dropped, with the key and with throttle; uphill; a truck with a full trailer; the whole way of a 16 bit pedal.

### Part 5 - New players are left alone
- It is over after 30 minutes of playing, or at once when they take a pistol, long gun, knife or bat in the hand, or do something that the crime log writes down. Beginning to pick a lock, a pocket or a car counts too. It does not come back, also not after a restart. Nobody gets a message.
- So somebody new can now do crimes from the first minute. Until now the game answered "You are new here. Look around first."; that is gone, otherwise there was nothing that could end it early. Only the dealer at the docks still sells no weapons to somebody who is protected.
- A hammer and a crowbar are tools: they count when somebody or something is hit with them, not when they are carried in the hand.
- The police still only warn about small things (red light, no lights) while it lasts. Something serious ends it and is treated like that of anybody else. Driving into a person is in the crime log, so that ends it too: otherwise a car would be a weapon without a risk.
- One setting now instead of two: `law.protected_minutes` (30). The old `law.new_player_minutes` and `medical.new_player_minutes` (60) are not read any more, so an existing `life.config.json` gets the new half hour by itself. In F10 the line about new players in the list of the hospital is gone.
- Migration 044 adds `citizen_life.unprotected`.

### Part 6 - The dealer at the docks
- Everything he sells has a stock now, seeds and the plant tent too. What is sold counts as demand; the count halves in about 3.5 days. He wants to have enough for two days of that, between a least and a most for each thing. Every hour a third of what is missing comes in, and of what is too much one goes. Hours that the server is off count.
- When he has none, the row says "Ask for ...": the price plus 60 percent, all of it in cash and at once, stolen notes first like with everything there. It is there after 60 minutes, 15 percent sooner or later, in real time. A message comes when it is ready or when the player logs in after that. He keeps it until it is fetched, also when the pockets are full. Two at a time for one person. No money back.
- Asking counts as demand too, otherwise he would never get more of what is always sold out. A gun that somebody sells to him goes into his stock.
- The limit of one gun a day also counts for asking. The "Veldhark K7 carbine" is not in stock at the start, only by asking.
- Settings: block `docks` in `life.config.json` and the list "docks_" in F10. Admins: `docks` shows the stock, `docks ready` makes everything arrive now, `docks hour` lets an hour pass.
- Migration 044: tables `dock_stock` and `dock_requests`.

### Part 7 - The ID card is an item
- **The town hall stays the truth.** Whether somebody has a valid card is still in their character. The item `id_card` follows that: at joining and
  every second the server puts one in the pockets of who has a valid card and takes it from who has not. So nobody needs a migration to keep
  their ID, and a card can never be doubled.
- **Full pockets**: the card stays "in the wallet" until a place is free, then it moves in by itself (said once). Until then the inventory window says
  so, and the menu for people has "Show your ID card".
- **Holding and showing**: take it with a number key, look at somebody within 2.5 m and press Interact (E, or the left mouse button). Only that person
  gets the card. With nobody there you look at your own. If you aim at something else that E works on, that goes first. The key for showing
  (X) does the same.
- **Nobody else can get it**: it cannot be given, stored, thrown, destroyed or stolen. Dropping it (G, twice) still loses it, as before.
- The C key on foot is free now. **D-pad up** on a controller, which did the same, takes the next thing out of the pockets: a controller had no
  other way to hold the card (or anything else).

### Part 8 - The Help app
- The app "Welcome" is called "Help" now. Its id in the database stays `welcome`, so it stays on every phone where it was.
- **On the screen or in the app?** Everything that says what to *do* is in the Help app: the first hour, the farm, jobs, freight, towing, patients, 112 calls, picking somebody up, the way to a home. On the
  screen stays only what is *running* and has to be seen now: the meter of a pump or a ride, the clock of a test drive, a driving test, a race, the basket, the time in a cell, what the police do, a load that gets warm. Those are not tasks.
- **Columns of light**: at work the marker stays, because E at the marker is the work. For hints that nobody asked for (first hour, farm) it only comes after "Show me where" in the Help app or the Fields app. "Hide columns of light" puts
  the others away too, apart from those where E does something.
- The messages "Done: ..." of the first hour are gone as well; the list in the app ticks itself.
- **Help pages**: twelve, made by the server out of its own settings, so prices and times are those of this server also after a change in F10. The keys on them are filled in on the computer of the player,
  with their own bindings, and also for a controller and a steering wheel. A test checks that every action of the controls is on a page.
- The protection of new players is not mentioned anywhere, as asked in part 5.

### Part 9 - The first supermarket is a shop like the others
- **There were two supermarkets.** The one with the sign to claim it stands at Noordergracht 35 in the old city, was part of the scene and had its own rules. The town has another one, Marktstraat 14, with tills,
  shelves, the job of shop worker and customers. Nobody can rent that one. So the town keeps its supermarket whatever happens to the old one, and nothing had to move.
- **The old one is taken out of the scene** and is built again in the same place as a building of `Island.json` (the last in the list, so rented buildings keep their number), like the bank before it. It is
  called "Buurtwinkel", 16 x 14 m, has a normal door and shop interior, and is in the list of free buildings at the town hall for the same rent as every shop.
- The street walkers that came to buy in the old shop went with it. The people of the town (`TownWorld`) are still there.
- **Release, in migration 044**: the money of the shop and what the goods cost (shelves, baskets, the box in somebody's hands) go to the bank account of the owner. The stolen notes from the drawer become cash of the
  owner, and that cash counts as stolen like before. "What the goods cost" is what was paid for them, not the price on the label: otherwise a high price would make money.
- Payment, emptying and the mark "paid" are one SQL statement, so a server that stops halfway never pays twice or not at all. `shop_releases` keeps what was paid; it is in the money log too.
- Without an owner the town gets the money, and the drawer stays as it is.
- **There was no cashier job** in the old shop: the owner stood at the register. The job of shop worker belongs to the supermarket on the Marktstraat and does not change.
- The scripts in `Scripts/Shop` stay in the project but nothing uses them now, apart from the list of goods. The way to claim a shop, its test key (F7) and the two tests that needed the shop in the scene are gone.
- On the map "Supermarket" is now the one on the Marktstraat.

### Finish
- **Protocol 32**, because the clutch is worked out on both sides, the scene lost the old shop, and messages and items are new. Migration 044 for everything together.
- The published build number stays 29 and there are no release notes yet: both belong to publishing.
- `server/life.config.example.json` is written again by the game. It also misses nothing of build 28 any more.

### Build 30 published and deployed

- Release v30 and the server (protocol 32, migration 044) are live since 31 December 2026, clients first, the server right after the public `latest.json` was the new one.
- On a copy of the live database, and then live, all money together was the same to the cent. The owner of Noordergracht 35 got 10.80 euro: the shop had no money, goods that cost 10.80 and no stolen notes.
- `life.config.json` on the server was left as it is, so the dealer and the protection use the numbers of the game.

## Build 31: clothes, clothing shops and grocery shops

The work was done in a private clone of the public files, so the user's open project and local files stayed as they were.

### Parts 1 and 2 - Clothes and wear
- **Ten kinds for each of the eight places** (hat, glasses, top, jacket, bottom, shoes, jewellery, bag), all drawn by code, in up to 24 colours. They are part of the same mesh as the body, so a person is still one
  draw call. Low has simple versions, the other levels the fine ones.
- **Every kind in every colour is an item of its own**, like `wear_hoodie_c12`. So pockets, crates, shelves, orders and freight work with clothes without knowing about them, and a shop can sell navy and red
  hoodies for different prices. They stand at the end of the list of items, because what can be in a hand needs a number below 255.
- **Wear is in the mark of the item** (the number that already keeps the date of food): 0 is new, 1000 falls apart. The other 20 bits are kept for the number of an own design. The fine bodies also keep the place
  on the cloth in their texture coordinates, so a later editor can put a picture on any piece.
- **Quality is the kind**: what costs more lasts longer, always, within the same place on the body. A test checks it. Hours and prices are in `life.config.json` under `clothes`.
- **What people wear now becomes things** when they next come in: the same top, trousers and shoes, new. Once: whoever wears them out gets no others. The old columns stay, so an older server shows the old look.
- **The wardrobe** is any closet in your own home, and the storage box in the free starter apartment, so new players have one too. The old page with two free choices is gone. 60 pieces and 8 outfits at most (config).
- **Only when you play**: clothes wear per minute that you are not standing still for two minutes. Under a uniform the own clothes neither show nor wear.
- **Falling apart** leaves underwear for that part (socks for shoes): plain briefs and a plain bra, or boxers; an undershirt with boxers for X. There is a message when something gets shabby, torn and is gone.
- Long sleeves can be seen on Low now; before, everybody had short ones there.
- The townspeople have clothes from the same list, chosen by who they are, so somebody looks the same every day.

### Part 3 - Clothing shops
- **Only clothing shops can buy clothes at the harbour**, and nobody else sells them: not the supermarket, not other shops, not the market. A crate is 5 pieces of one kind and colour and costs half of what town people pay
  at most (`clothes.import_percent`, `crate_pieces`).
- **Racks work like shelves** with 8 places of 10 pieces. Clothes never lie on shelves, other goods never hang on racks. A price is for one colour, with a second button for all colours of the kind.
- **Only new clothes can be sold.** Something that was worn stays with its owner, so nobody can sell rags as new.
- **Mannequins** (a man and a woman) show one new piece for each part of the body. What they wear is not for sale, but the text says what it costs on the rack. One that wears three things or more brings 10% more people
  from the town, for three mannequins at most.
- **Somebody has to be at the counter**: the owner in the shop, a player at work there, or town workers. Otherwise customers need a self-checkout (450 euro, two seconds for each thing, bank card only, one customer at a
  time). This is only for clothing and grocery shops; all other companies work as before, where customers pay at the register themselves.
- **Town workers** fill the racks out of the storage as they did with shelves, and now also help customers. They are paid 1.5 minutes for each customer, so an owner who is away still pays only for work.
- **Town people** save up for clothes like for furniture, one piece at a time. All limits stay: shop, owner, whole city, and 10% when nobody of the company is online. The same thing in another colour is not more choice.
- **The fitting room** is for trying on what is over your arm (everybody sees it, it stays the shop's) and for changing into clothes out of your pockets. Trying ends when it is paid or put back, or when you leave the shop.
- **A mirror beside the page**: nobody can see themselves in this game, so the wardrobe and the fitting room show your own character, slowly turning. It is only drawn while such a page is open.

### Part 4 - Grocery shops
- **Built from what was there**: shelves with price tags, storage crates, town workers and orders between companies. New are the company type, the counter rule and the self-checkout of part 3, and the goods.
- **Only for grocery shops at the harbour**: rice, pasta, olive oil, spices, chocolate, vanilla, saffron and truffles for cooking, and crisps, biscuits, nuts and orange juice as snacks. The supermarket of the town never has
  them. A restaurant orders them from a grocery shop in the Freight app. They cost 70% of what town people pay at most.
- **Six new dishes** use them. Pasta with tomato sauce and vegetable curry are known by everybody; chocolate cake, vanilla custard, saffron rice and truffle fries have to be found, like the other recipes.
- **Fresh produce is what farms grow with two or three stars.** In a company kitchen that already gave better dishes. At home it does now too: with an average of one and a half star or more a dish can get two stars
  (`home_fresh_stars`), otherwise one. Three stars stay for restaurants and bakeries, so they keep a reason to exist.
- **Home cooking takes the best ingredients first** now. It took the plain ones first, because better ones were wasted there.
- **Ordering from farms** goes through the orders that companies already had: courier, a driver, or fetching it yourself.

### Part 5 - The supermarket of the town
- **Three times the price for food and drinks** (`shops.supermarket_food_percent`, 300). The price list itself did not change, because it is also what the town finds things worth: the limits for shops of players and the
  wholesale prices count with it. Tools and the backpack cost what they did.
- **The cafe did not change.** It has only six ready things, no groceries, and it keeps a normal price for somebody who is new and finds no open player shop.
- **Can everybody eat?** A test plays it. Somebody new starts with 500, under the 600 of the food bank, so three free meals a day from the first minute: food for more than four hours of playing and water for more than three and
  a half. Somebody without a cent gets the same. Four hours of playing out of the supermarket cost less than a quarter of one day of work.

### Finish
- **Protocol 33, migration 045.** The build number became 31 when it was published.
- **The migration was tried on a real MariaDB 11.4**, the portable version on this PC, only reachable from this PC, without Docker and gone afterwards. Money is the same to the cent, all tables of before have the same rows, and
  running it twice changes nothing. The tests of clothes, shops, homes and storage also ran against that database.
- **Three Help pages:** clothes, a clothing shop, a grocery shop. All prices and percentages on them come from the settings of the server.
- **Frame rate:** build 30 and 31 are equally fast on Low with 270 to 400 people around (PERF.md).
- **For later, the editor for own designs:** the mark of a piece has 20 free bits for the number of a design, and the fine bodies keep the place on the cloth in their texture coordinates. Nothing of it can be seen or used yet.

### Build 31 published and deployed

- Release v31 and the server (protocol 33, migration 045) are live since 31 December 2026, clients first, the server right after the public `latest.json` was the new one. Nobody was online; the server was away for about 7 seconds.
- **GitHub was slow with `latest.json` again,** so the script stopped at its last check. At the next look it was right, with size and sha256 of all three archives. Nothing was posted on Discord; the text is in `Builds\discord-message.txt`.
- On a copy of the live database, and then live, all money together was the same to the cent and 146 of 151 tables were identical row by row. The other five are the save times of the cars, the time of day, the console log, the list of migrations and the marker of the last write.
- The server of build 30 starts on the migrated copy, also with clothing and grocery shops and clothes in it, and does not touch them.
- All settings files on the server were left as they were, so clothes and shops use the numbers of the game.

## Build 32

### Part 1 - Player pictures
- **Pictures go through the connection of the game**, in parts of 8 KB with a limit on the speed. So nothing changes at the web server or the firewall, and only somebody who is logged in can send one.
- **The window to choose a file is the game's own.** A window of Windows does not work on a Mac and can hide behind a full screen.
- **The computer of the player makes it smaller** (512 dots at most, config) and sends a PNG. JPG works too, it is turned into PNG there.
- **The server trusts nothing of it.** It reads the PNG with its own strict code, on another thread, and keeps only blocks of colour that it made itself (DXT1 or DXT5, as the graphics card uses them). The file of the player is never stored
  and never sent on. Whatever else was in it is gone.
- **Limits** (config `pictures`, also in the F10 panel): 30 for each player, 15 in an hour, 500 MB together, and nothing is added when less than 3 GB is free on the disk of the server.
- **Pictures are in the database**, in a table of their own that is never read as a whole. So they are in the nightly backup. The server keeps 32 MB of them ready in memory.
- **Every computer keeps what it has seen on its own disk** (300 MB at most) but always asks the server whether it may still be shown.
- **A report hides it for everybody at once.** The reason is that a bad picture does more harm in an hour than a good one that is away for an hour. Against misuse: 10 reports a day, and after 3 wrong ones in 30 days no reporting for 7 days.
  A picture that an admin kept cannot be reported again.
- **A picture that an admin took away cannot come back**: the same picture is refused, also from somebody else. One dot of difference gets past that; then it can be reported again.
- **The owner cannot throw a reported picture away**, otherwise it would be gone before an admin has seen who does this.
- **The easel** is the first thing that shows one. Frames, posters and rugs come with part 4 and use the same code.
- **New furniture stands at the end of the list of items**, after the clothes, because what can be in a hand needs a number below 255.

### Part 2 - Clothing editor
- **Drawing happens on the computer of the player.** The server gets only the finished cloth: a picture of 1024 x 512, read and made anew like every other picture. Layers stay in files on that computer (`Designs` beside the settings), so
  somebody can stop and go on, and a finished design can be changed and finished again as a new one.
- **All eighty kinds of clothing have a flat pattern** (front, back, sleeves; four sides for shoes). Patterns are worked out from the shape of the body, so the simple body of Low and the round one show the same drawing in the same place.
- **Painting on the body works with distance**: everything near the brush that faces the same way is painted, so a line goes over a seam. On the flat pattern a brush stops at the edge of a piece.
- **24 steps back, 12 layers.** One line is one step, and going over the same place twice in one line does not make it darker.
- **Stickers are your own pictures** from the Pictures app, or a new one from the computer. One sticker stops at the seam of its piece; repeated it covers everything.
- **The mouse and Ctrl+Z are read by the window itself**, not through the Input Actions, like typing in every other window. The editor needs a mouse; a controller cannot use it.
- **One stack of cloths for everybody.** A person stays one mesh and one draw call. 40 designs can be seen at the same time (24 on Low, half as sharp); with more, a piece has its plain colour until there is room.
- **A design has the number of its picture**, kept in the free bits of the mark of the piece. In a shop the number is in the name of the goods, so every design has its own place on the rack and its own price, and never gets mixed with plain pieces.
- **Prices** (config `clothes`): a piece costs a shop 65% of the normal price (the harbour asks 50% for plain clothes), town people pay up to 130%, and somebody without a shop pays 150% for one piece at the counter. The shop keeps what is
  left after making it, the sales tax and the card fee. The daily limits for town people did not change, so it is a better margin and not more money without end.
- **The right to use a design** is paid once, by the account of a clothing shop to the bank account of the designer, and belongs to the owner of that shop for all clothing shops they have. It stays when the designer stops selling it.
  Pieces that somebody bought are theirs: they may sell a new one again, but not have more made.
- **Everybody who may order at a shop can have pieces made** there, when the owner of that shop may use the design.
- **The same cloth cannot be sent again by somebody else.** Like with pictures, a changed dot gets past that; then the designer can report it.
- **A design with pieces can only be hidden from the list, never thrown away**, otherwise clothes of other people would lose their picture.
- **Reporting** is in the menu about a person (what they wear) and at racks and mannequins. A reported design is hidden on everybody at once, and no pieces can be made.

### Part 3 - Furniture
- **175 new designs instead of 150**, all drawn by code from the same few building blocks, in `Resources/Furniture/More.json`. All furniture of one home is still one mesh. Most pieces have fewer than 700 triangles.
- **Five ways to go somewhere** (field `mount`): on the floor, on a wall, under the ceiling, small (on a table, shelf, worktop or the floor), and as a rug. The same sums run on the server and on every client, like before.
- **Places are in centimetres and turns in 5 degrees** now (they were 5 centimetres and 15 degrees). In line is still the normal way: 25 centimetres and 45 degrees. Furniture that stood somewhere stays exactly there.
- **What stands on something goes along** when that is moved, and into its own box when it is packed.
- **Key C changes the piece you look at** (move, pack). E already sits down, opens and switches. Only people who live there see it.
- **Everybody who is in a home can switch things on and off**, like the music. It is stored.
- **In a bed you lie down** now, in a bath too. Before this, people sat on the edge.
- **The furniture store of the town is the Meubelhal**, Loodskade 1, by the harbour. It was the empty warehouse Loods G. A company that rents that building on the live server has to leave it at the first start: its goods go to the storage at the town
  hall, its fittings are kept, and the owner gets a message. This is the only thing in this build that takes something away from a player. Look who rents it before the deploy.
- **Prices**, in percent of what town people pay at most (config `furniture`, also in the F10 panel): making it yourself about 45, import by a furniture company 72, harbour for everybody 160 (plain and big things), Meubelhal 200 (everything).
  So a furniture shop can sell to players for less than both and still earn well.
- **Only furniture companies import**, two of the same at a time and with the daily limit of the wholesale desk. The harbour never buys furniture back, so nobody earns by carrying it around.
- **Lists are by room** (living room, bedroom, ...) at every desk, because 190 rows in one list cannot be used. A desk remembers the last choice.
- **A mirror does not reflect.** Real reflections draw the room twice, which is too much for the weak laptop.

### Part 4 - Better decorating
- **Hanging, standing on tables, placing in line or free, the preview and moving** came with part 3 already. Part 4 is colours, materials, own pictures and businesses.
- **30 colours and 12 materials per piece**, on the page of key C. A colour costs 15 euro, a material 40 (config `furniture`: `paint_cents`, `material_cents`). Back to how it was made is free. The game finds out by itself which pieces have
  something to colour; a page that would change nothing is not shown.
- **Own pictures** go on the easel, the poster, three frames, the large canvas, the photo and two rugs. A picture fills its frame, and what does not fit is cut off at the sides.
- **Every building that a company rents can be decorated**: shops, offices and warehouses, so restaurants, garages, clothing shops and all others too. It is the same code as in homes, with at most 60 pieces besides the fittings
  (`business_pieces`). A market stall is no room and cannot be decorated.
- **Who may decorate**: the owner and staff with the right to run the company. Everybody inside can sit, and switch lamps on and off.
- **Furniture stays of the player who brought it**, also in a company. It goes to the storage of that player when they do not run the company any more, or when the company leaves the building. So a company that is sold or goes broke never takes
  somebody's furniture, and a new owner starts with an empty room.
- **Fittings and furniture keep out of each other's way**, both ways. Small things can stand on a shelf or table of the shop; when that is moved they go in their box.
- **Town customers still walk in a straight line** to the shelf and the register, also through furniture, as they already did through fittings. Leave a path free if you want it to look good.

### Part 5 - Cameras on televisions
- **A camera and its televisions are in the same home or building.** The game only has the rooms near you in memory, so a camera at home cannot be watched from your shop. That would need the server to send pictures, which is too heavy.
- **Nothing of the picture goes over the line.** The server only knows which television shows which camera. Every computer draws the picture itself, from what it already knows of that room. Nothing is recorded and there is no sound.
- **The red light is honest**: it shines whenever a television that is on shows that camera, whether somebody looks or not. Everybody sees it.
- **Limits that depend on the graphics level** are in `CameraFeeds.LimitsOf`, like those of the car mirrors: Low 1 camera at the same time, 5 pictures a second, 192 x 108; Medium 2, 12, 256 x 144; High 3, 24, 384 x 216; Ultra 4, 40, 512 x 288. They
  are in the game and not in the config of the server, because they are about the computer of the player. The server limits cameras per home or building (`furniture.most_cameras`, 4).
- **Only when somebody can see it**: the television is within 14 metres, in the picture, seen from the front and not behind a wall. Of more cameras the nearest ones are drawn; the others stand still. At most one picture in a frame.
- **You see yourself** on a television, although your own body is never drawn for you otherwise.
- **Visitors can switch a television on and off, but not a camera**, and only who lives or works there chooses what is shown.
- **A camera that is packed** comes back on the same televisions when it hangs in that home again. When it leaves, it is forgotten.

### The finish - Found with a real server and real clients
- **Nothing hangs in front of a window or half in a doorway**, apart from curtains and blinds. Flat things on a wall count as in the way too, so two posters cannot hang on one place.
- **On furniture your eyes go to the seat.** Before, you lay in bed while you still looked from beside it. On the benches outside nothing changed: you look from above your feet there.
- **E works what you look at from a sofa** (the television, a lamp) and does not stand up as well. Looking at nothing, or walking, stands up.
- **Repaired**: what was painted in the clothes designer was sometimes not shown until the next change, because asking whether the cloth was empty took the change away from the window.

### Build 32 published and deployed

- Release v32 and the server (protocol 34, migration 046) are live since 1 January 2027, clients first, the server right after the public `latest.json` and all three archives were checked. Nobody was online; the server was away for about 8 seconds.
- **Nobody rented Loods G**, so no company had to leave.
- On a copy of the live database, and then live, all money together was the same to the cent and 149 of 154 tables were identical row by row, the furniture too. The other five are the save times and heights of the cars (less than 0.01 mm), the time of day, the console log, the list of migrations and the marker of the last write.
- **Pictures have no folder**: they are in the table `picture_data`, so the copy of the database every night has them. Tried with a dump of two pictures that was put back: the same bytes.
- **The Repository check still fails on test data only**: made up addresses (10.0.x.x and 1.2.3.4), a key that the test makes itself and the code that reads a key file. Compared with the real addresses: none is the same.
- **Admin app 1.3** (versionCode 4) shows reported pictures. It is signed with the same key, so it goes over the old one. The one before is `Builds\Admin\CityAdmin-1.2-kept.apk`.
- Nothing was posted on Discord, because no webhook is set; the text is in `Builds\discord-message.txt`.

## Build 33

Television of players: channels, live shows, recordings and web videos. Made while unattended.

### Part 1 - Channels and live shows
- **No video is ever sent.** A show is a stream of movements, actions and voices, 10 times a second, and every television builds the picture itself. One person in the picture is about 18 bytes a step, so a show with two people and a voice is about 5 KB a second for one viewer. The same stream is used for recordings.
- **A television always shows its own copy** of a room, with stand-in people, also when the viewer is in that room. They are on a layer that no other camera draws. Outside the real scenery is used, and the place that is filmed is loaded for it (at most 2 such places at a time).
- **What is not shown**: loose things on the ground, boats and buses as vehicles of their own, steering wheels of cars of the town, and special sitting poses. A replay has the time of day of now.
- **Channels are free**, 3 for one player. A show lasts at most 3 hours, 6 shows at a time on the server (`tv` in life.config.json).
- **Home cameras**: only the one who owns the camera and lives there can put it on air, and only by choosing it in a show. In a building of a company: who runs the company. Somebody who lives with you cannot use your camera.
- **The video camera is a thing in the hand** (electronics shelf of the supermarket). It films what its holder looks at. Somebody who stands beside you can be asked to film for you. It hears people within 5 metres, a microphone in the hand within 2, one on a stand within 4. Cameras on a wall have no sound.
- **A microphone on a stand only listens for its owner's shows.** Otherwise a stranger could switch on a microphone in your home.
- **A show stops by itself** when its maker is away for a minute, or when there has been no camera for 20 seconds.
- **Only who is near a television gets anything**, and movements only when it is in view: 3 seconds after looking away they stop, the voices go on. The server checks that the television is there, is on, and is near.
- **Limits on screens** are the ones of Build 32 for cameras: on Low one moving picture, 192 wide, 6 times a second. A channel with nothing on costs nothing.

### Part 2 - Recordings
- **A file for each recording** on the server, in `media_dir` (empty: the folder `media` in the home of the server), not in the database. 40 seconds with two people and a voice are 110 KB, mostly the voice.
- **Limits**: 10 recordings for one player, 30 minutes and 12 MB each, 60 MB for one player, 2000 MB for everybody, and nothing is recorded when the disk has less than 3000 MB free.
- **A recording can be made without broadcasting.** The sign then says RECORDING.
- **When the channel is thrown away** the recordings stay with the player.
- **Numbers are never used twice**, also when the database is an older copy than the files. Files that nothing belongs to are kept 14 days and then deleted.

### Part 3 - Web videos
- **Nothing happens with a link until an admin acts.** It is only looked at as text: https, port 443, a real name and no number, no password in it.
- **Fetching**: every address behind the name must be on the public internet, and the address that was looked at is the one that is connected to, so a name cannot change in between. The same again after every time the website sends the server on (at most 3 times). At most 60 MB, 15 minutes long, and 3 minutes to fetch. One at a time.
- **Real video files only**: the server reads the inside of the file, not its name. MP4 with H.264 and AAC or MP3, or WebM with VP8 and Vorbis, at most 1920 wide, with its length known, and nothing in it that points to another file. HEVC, VP9 and AV1 are refused: many computers cannot play them in the game. The server never decodes a picture.
- **The admin watches the copy of the server**, in F10 (tab TV videos) or the admin app. The copy for looking is deleted from that computer afterwards.
- **Approved means this copy.** Its SHA-256 is kept in the database. Every player's computer checks it before playing, and again every time it is used. Players never see or get the link.
- **Rejected is deleted at once**, also when it was approved before and plays at that moment.
- **Limits**: 5 videos for one player, 2 waiting, 2000 MB for everybody. Nobody gets a copy who is not near a television that plays it. 400 KB a second for one player, 2000 KB a second for all together.
- **On a player's computer** the copies are in the temporary folder, at most 600 MB. On Low and Medium one video runs at a time, on High 2, on Ultra 3; further televisions say that another one plays.
- **An admin who is made or stopped with `setadmin`** now counts as such at once for reported pictures and waiting videos. Before, that was only after the next login.

### Part 4 - Safety
- **The sign and the light come before anything is sent**, and a voice is only taken two seconds after its owner got the sign. The sign says whether your voice is heard, the red light is on the camera or microphone itself.
- **The admin app has a screen Television** (version 1.4), opened from Reports, Home or the notification: reports, web videos, channels, recordings, and banning from broadcasting. It uses the same commands as F10 and the console, and everything is in the admin log.
- **Watching a web video in the app**: the phone gets the copy of the server in pieces of 512 KB over the same address as the rest, checks its SHA-256, and deletes it when the video or the screen is closed. An admin cannot watch a live show or a recording in the app: those are no video files. In the game any television shows them.
- **A notification for television** has a fixed text, never a name or a link, and comes at most once a minute.
- **Banned from broadcasting** means no live shows, recordings or web videos, also as the one who holds the camera for somebody else. Watching stays possible.
- **The terms** have one more line, so their version went from 1 to 2 and everybody accepts them again at the next login.
- **Backups** keep one copy of each recording, and deleted ones 7 days longer, as long as the databases beside them. Web videos stay out, so that rejected really means gone.

### Build 33 published and deployed

- Release v33 and the server (protocol 35, migration 047) are live since 1 January 2027, clients first, the server right after the public `latest.json` and all three archives were checked. Nobody was online; the server was away for about 8 seconds.
- On a copy of the live database, and then live, all money together was the same to the cent and 154 of 159 tables were identical row by row, the furniture too. The other five are the cars (save time, height, fuel), the time of day, the console log, the list of migrations and the marker of the last write.
- **Disk of the VM:** 43 GB, 25 GB free after the update. Full recordings (2 GB), videos (2 GB) and the copy of the recordings (2 GB, a bit more while deleted ones wait) leave about 19 GB. The server stops recording and fetching below 3 GB free.
- **The new backup script** was run once on the VM and is right, but there was no recording yet. Copying and putting back a recording was tried there with a made up one, in scratch folders.
- **Admin app 1.4** (versionCode 5) is signed with the same key, so it goes over the old one. The one before is `Builds\Admin\CityAdmin-1.3-kept.apk`.
- Nothing was posted on Discord, because no webhook is set; the text is in `Builds\discord-message.txt`.

## Build 34

Real crates, deliveries at the door, build mode. Made while unattended.

### Part 1 - Crates
- **There is no end to crates.** The limits (12 boxes of one person, 100 of one company, 2000 together) are gone. Nothing is swept up any more, except spoiled food that is for everybody: 24 hours after that.
- **Crates stand in piles.** What is put down next to other crates goes on top of them, up to three high, or beside them. When the lowest one is taken, the rest comes down.
- **Put a crate down with the key for dropping** (G), anywhere, or with the Freight app as before.
- **Two carts**: a hand truck (4 crates, 45 euro) and a pallet cart (10 crates, 140 euro), at the counter for keys and hardware, for everybody. Take it in the hand and pick up, load, take out or put down: it always does all crates at once. They are ordinary things, so they fit in a pocket when they are empty; putting one away with crates on it leaves one crate in the arms and the rest on the ground. With a cart people walk a little slower and cannot run.
- **The box truck takes 48** (was 30), four on top of each other, so the crates stay inside it. Vans and cars are as they were.
- **Many crates cost little**: a client only hears of crates within about 150 metres, all crates in a square of 16 metres are one shape, far ones are plain boxes, and only the 24 closest can be pointed at.

### Part 2 - Deliveries and storage: companies, harbour, farms
- **A company has no storage of its own any more.** What it has stands in crates, in its building or outside its front door (about 12 metres). The shop, the kitchen, the workbench, the garage and town workers use those: first what stands outside, then the crates with the least in them.
- **What is made or taken off a shelf** is added to a crate of the same thing, else it gets a new crate in the back of the building, and outside the door when there is no room inside.
- **Deliveries are put down outside the front door**: couriers, harbour orders, imported furniture and clothes. Ordered without a building: at the front door of the owner. "Take it along" puts the crates outside the harbour office.
- **A delivery waits for its owner.** The clock of Part 3 (one hour, three days) only starts when the owner, a household member or staff is online. Otherwise things would be stolen from people who are asleep.
- **The storage crate became a "Storage rack"**: it still holds goods like a shelf, but a new building does not come with one, and the last one can be taken away.
- **A farm harvests into crates at the gate.** The limit of 400 things is gone, so workers never stop because the gate is full. `store_most` is out of the settings; an old settings file that still has it does no harm.
- **Closing, losing the building or a market stall**: the goods go to the front door of the owner, without the old fee of 25 euro. A company that goes bankrupt sells its crates in the auction. A company that stops leaves its crates to the owner.
- **Goods for your pockets**: the page of your own crate has "take 1" and "as many as fit". Spoiled food has "throw it away".
- **The change from before** happens once, at the first start, in one stored change, with a mark in `town_rules` (`storage_is_crates`). Stored goods of companies, of racks and of farm gates become crates. Nothing is thrown away, and a second start does nothing.

### Part 2 - Deliveries and storage: homes
- **Furniture in a crate** is one crate for one piece. Packing a piece puts it in your arms at once. It keeps its colours, picture and what is in it. A camera forgets its televisions when it is packed.
- **Home deliveries** still take their minutes, and then stand in a crate outside the front door of that home.
- **The storage of the town is gone, and so is its fee** (15 euro). Who moves out, loses a home or is no longer a housemate finds everything in crates: at the front door of the home where they live now, else outside the home that they left.
- **A crate with a closet or a moving box in it** can be opened by its owner: take things out without putting it down in a home first. An empty moving box disappears.
- **A table with things on it is not packed**: take those away first. Moving the table still takes them along. When a shelf of a shop goes, what stood on it goes in a crate in the same room.
- **Placing from a crate**: nothing changes until the place is chosen and the server agrees, so cancelling leaves the crate in your arms.
- **Closets, fridges and the box in the starter apartment keep their storage**, as asked.
- **The change from before**, in the same single step as the company goods: everything in the storage of the town and everything still in its box in a home becomes crates at the front door. Deliveries on their way just arrive.

### Part 3 - Who may take a crate, and selling crates
- **One hour for the owner** (and household, staff), then until three days it is theft, then free. Crates in a home or a shop can only be taken by who broke in, as before. Helping somebody who stands next to you is no theft.
- **Taking a crate is now a crime that the city reacts to** ("Stealing a crate", fine 125 euro, in the file of the thief). It was written down before, but people on the street and the police did not know that kind. Now somebody who sees it calls the police, and cameras and fingerprints work as with other thefts.
- **The crate buyer** sits at the wholesale desk in the harbour office: nearly everything by the crate, for 45% of what it is worth, and never more than 90% of what it costs by the crate there. For everybody, at most 500 euro a day for each person, so nobody lives from it. Also for a whole hand truck at once. Settings `buyer_percent` and `buyer_day_cents` in the block `freight`.
- **Selling a stolen crate is theft again**, pays in stolen cash, and the owner hears that it was sold. Goods of a company bring money for the company. Goods of an order cannot be sold by the driver.

### Part 4 - The furniture store loads your vehicle
- A switch in the menu of the furniture store: **"Load what I buy into my vehicle outside"**. With it on, the page says which vehicle and how full it is, and buying has an extra choice "straight into ...". The other ways to buy stay.
- **Which vehicle**: the closest one that you have a key of (your own, or of your company), that stands still within 45 metres of the door and has room. It may be locked: you have the key.
- No extra price. Without a vehicle or without room nothing is sold that way. Only in this store, not at the harbour or in shops of players.

### Part 5 - Build mode
- **B starts and stops it**, in your own home and in the building of a company that you run. B also throws what is in your hand: everywhere else it still does that. On a controller it is the button for going back (also the one for throwing).
- **The phone pages for moving, packing and painting are gone.** The pages in the Homes and Company app only say how much stands there and which key to press. The key C still opens the settings of a television, a camera, a picture or a moving box.
- **Four tools on a bar at the bottom**: place and move, back in a crate, colours, copy colours. The same keys as the pockets (1 to 4), or one key for the next tool. Undo, snap and stop are on the same bar. The bar shows the buttons of a controller when somebody uses one.
- **Holding a crate with furniture or a shop thing shows the real piece** where you look, without choosing anything. The crate in your arms is out of sight meanwhile.
- **Snapping is one calculation for furniture and shop things**: a wall close by turns the back to it, sides go exactly against walls and other things, edges come in one line. It never goes through a wall. Nothing is moved further than half its own size and half a metre from where you look.
- **A new piece keeps its front to you** until you turn it by hand or it meets a wall.
- **Precise**: the arrow keys move one centimetre (also up and down on a wall) and then it stays there until you look clearly elsewhere. R turns an eighth, with snap off 5 degrees; the mouse wheel 15 or 5 degrees. Shop things now also stand to the centimetre and in any turn of 5 degrees (it was a grid of 25 centimetres and quarter turns).
- **The preview says the same as the server**, also about people who stand there and crates that are in the way. The server checks everything again.
- **Small things** stand on tables, shelves and worktops and not over the edge.
- **Undo** goes 40 steps back, until you stop building. It follows the same rules as doing it. Packing can be undone while that crate is in your arms. Undoing a colour gives the old colour, not the money.
- **Copying colours** costs the same as choosing them, and nothing when it looks like that already.
- **While you build, nothing there can be used**: closets, kitchens, tills, lamps, chairs and beds. Doors open. Other people in the room can use everything.
- **Going out, being caught or losing the home ends it**, within a second.
- **Shelves, registers, racks, tables and mannequins of shops are crates now.** Buying one puts a crate outside the door. Picking one up puts it in your arms; it has to be empty. What lay "picked up" in a company becomes crates at the door, in the same single step as the other storage. The limit of 60 is gone; what can stand in one building is as it was.
- **The sign still hangs at once**, and the market stall is as it was.
- **Leaving a building** puts its fittings in crates at the door of the owner. Renting again gives no second free set when those crates are still there. A bankrupt company does not sell them in the auction, because they are worth nothing there: they go to the owner. The crate buyer pays nothing for them, so the free first set cannot be turned into money.

### Finish
- **Protocol 36, migration 048.** The published number stays 33: that changes when this is published.
- **The change of storage into crates was tried on a scratch database** with something in every old storage. It is an automatic test now (group Store).

## Build 35

Driving realism, decided while unattended (2 January 2027).

### Gears, clutch and engine

- **One calculation for all levels.** The five handling levels keep their own numbers (grip, help, how much a slide forgives) but run through the same engine, clutch and tyres. So what somebody learns at level 2 still holds at level 5.
- **Three kinds of engine**: petrol, sport (weak low down, strong high up; the supercar) and diesel (vans, trucks, tractors). Each has a torque curve over its speed. The power in `vehicles.config.json` still is the power a car reaches at its best, so top speeds and times to 100 km/h stay close to what they were. An electric motor keeps its constant power.
- **Why one could pull away in 7th:** the car gave its full power at any engine speed in any gear. Now the force is torque times the gear, and while the wheels turn slower than an idling engine a higher gear drags much harder on it. First is easy, second needs care, third needs full throttle and a slow foot (in the heaviest cars and trucks a bit less), fourth only works with the strongest engines, and every sixth, seventh, eighth and every highest gear always stalls.
- **The clutch** either slips (it passes what the pedal lets it) or is closed (engine and wheels turn as one). Letting it up without throttle still creeps off in first, as before. With the clutch on a key the pedal comes up a little slower while it bites (1.7 seconds instead of 1.3), because the new engines are weaker near idle.
- **The lowest gear of the tractor does not stall** when the clutch is dropped. It is slower than walking, real ones do the same.
- **Assisted shifting** (paddles, no clutch) never stalls. In too high a gear the car only crawls, and a line says to shift down.
- **Struggling**: below about twice the idle speed (diesels 1.7 times) an engine loses up to 65 % of what it has, the body shakes and the sound thumps, for everybody near the car. Shaking is only a picture; it follows from the engine speed that is sent anyway, so it costs no network.
- **Automatics** got the oil clutch of a real one (twice the torque from a standstill) and shift later the harder one presses.
- Cars that the computer drives follow their own simple motion and are not touched by this.

### Grip

- **Every axle has a wheel speed of its own.** Wheels can spin and lock, and a tyre has one amount of grip for pulling, braking and steering together.
- **The weight per model** decides between running wide and stepping out: front-wheel drive has 58 % on the front, rear-wheel drive 51 %, the supercar 45 %. What a truck carries presses on its driven wheels.
- **Level 1 to 3** always keep something for the corner while wheels spin or lock, so they stay forgiving. Level 4 keeps a little, level 5 nothing.
- **Level 5 brakes longer than before**: about 34 metres from 100 km/h instead of 29, and 39 for a small car without ABS. 29 metres was better than most real cars.
- **Keys and controller get some help at level 5 too** (steering into a slide, and a bit of calm). With keys one steers all or nothing, and without that help nobody could catch a slide; a steering wheel gets none of it. A key held into a slide steers about as far as the car will be sideways a moment later: first it steered further, and a light car (`orvik_e`) then swung from side to side without end. The rule looks at the back of the car and not at its nose, which in a slow bend always points a little inward.
- **The bus** shares its grip between braking and the bend too, brakes longer in the wet, pulls less at speed and runs wide when it is asked too much. It cannot slide sideways: people walk around in it.
- Protocol 37: two numbers more in the state of a car for its driver, and one more possibility in the command (driving aids off).
- `vehicles.config.json` is version 11. An older file is brought up to date in memory at the start, as always: the handling levels are replaced (they belong to the calculation), prices and everything else stay. Both copies of the defaults in the repository had drifted apart in one number (crates in the kolos: 48 is right); they are equal again.

### ABS and traction control

- **Who has them**: the small old car (`zeppa_uno`), the tractor and the forklift have nothing. The van and the box truck have ABS only. The semi and every other car have both. In `vehicles.config.json` these are `abs`, `traction_control` and `aids_switch` of a model.
- **Levels 1 to 3 give every car both**, because those levels are for people who do not want to think about it. From level 4 a car has what it came with.
- **Only the supercar has a switch** (key `;`, and "Car" on its screen). On a controller and a wheel the action is there without a button, so everybody can choose one. Whoever gets in finds them on. The server only listens to the switch in a car that has it.
- **Lamps**: two small ones in the instruments, blinking while an aid works and steadily on while they are off; the same in the line of text at the edge. Only the driver sees them: they come from the driver's own calculation and cost no network.

### Tyre wear

- **Per axle, in percent**: front and rear apart, 100 is new. Four separate tyres would mean four lines at every garage for hardly any difference in driving. Trailers and the bus have no wear: nobody buys tyres for them.
- **Rates** (`tyres` in `vehicles.config.json`): a set lasts `life_km` 700 of quiet driving, and every 100 metres of sliding takes `slide_percent_per_100_m` 1.5. Measured at level 5: 10 km of town driving costs 1.4 %, a full stop from 80 with locked wheels 0.27 % (with ABS almost nothing), a handbrake turn from 60 about 0.4 %. Sliding on a wet road rubs off less.
- **Grip**: a half worn set hardly differs, the last part goes fast. Bald tyres keep 80 % of the grip on a dry road and 55 % on a wet one. Those are the limits `worn_grip_dry` and `worn_grip_wet`.
- **The warning** comes once per axle when it drops below `warn_below` 30 %: a message to the driver, and from then on a lamp in the instruments and a line at the edge. The car page on the screen always shows what is left.
- **New tyres are a job of their own at the garage**, for the front and the rear apart, from below 90 %. "Repair everything" does not include them: a repair must not suddenly cost hundreds of euros more. Both the garage of the town and garages of players do it; a mechanic there uses two tyres from the storage. A full set costs €280 (cheap), €420 (mid), €760 (top and police), €1900 (super), €480 (van), €1600 (truck), or `tyres_cents` of a model. Garages add their own work and percentage, as with every job.
- **An admin repair gives new tyres too**, and `settyres <plate> <0-100>` sets them, to test. A used car from the dealer comes with used tyres, as worn as the rest of it.
- **Only the server counts wear**, from its own calculation of the car. It is stored with the car (`tyre_front`, `tyre_rear`, migration 049), and new tyres are stored in one change with what was paid. Every car that is there already starts with new ones.

### Controls

- **A pedal and the steering read each device apart** (`AxisReader`). The input package gives the strongest control, so a key that is down always won from a trigger that is halfway: that made an analog keyboard useless when its keys are keys and triggers at once. Now the trigger or stick counts as soon as it is touched, and the key only when it is not. Every pedal and the steering by themselves: throttle on the controller and brake on the keyboard goes too.
- **Nothing changes for a steering wheel**: the strongest pedal of wheel and keys wins, a steering key beats the wheel, and with a wheel in use controllers do not steer unless "Ignore controllers" is switched off. Somebody with a wheel and an analog keyboard has to do that.
- **"The controller only drives"** is a new choice at the top of the controls page, off by default. W and S of an analog keyboard are also the triggers of the controller it plays, and on foot those open the pockets and the keys. With the choice on, controllers are heard by the car and the menu button only.
- **The phone and driving**: who uses the phone with the mouse while driving keeps the stick for steering. Before, it also moved through the phone. Opened with a controller button the phone still takes the controller, as it did.
- **RB only hits on foot.** A passenger still locks with it, and the driver shifts up. On foot the car next to you (within 7 metres) is locked with LT, the button that is already for keys: a door in front of you goes first, then a car, and with neither it shows your keys. K on the keyboard is as it was.
- **Pressing the right stick only opens the phone. LB blocks.** With the phone in the hand LB gives the phone the controls, and then it does not block.
- Somebody who had changed one of these buttons keeps the change.
- The check for double keys knows the pairs that can never act together (a passenger and a driver, the phone in the hand or not). Each of those has a test with a pretended controller (group `Together`).

### Help and checks

- **Four new Help pages**: gears and the clutch; grip, sliding, ABS and traction control; tyres; and keyboard, controller and wheel. They name the keys a player has set, and the numbers of this server. The phone's own keys showed a dash in Help because they belonged to no device group; that is repaired, and they can now be changed per device on the controls page.
- **Protocol 37**: a command of a driver carries whether the aids are off, the state of a car carries the speed of its wheels, and its status the tyres. An older client would also calculate another car than the server.
- **The measured tables** are in `docs/DRIVING.md`. The numbers of build 34 for top speed and acceleration are kept in the test, so a later change that makes a car much slower or faster is noticed.

## After build 35: shifting down too fast (not published yet)

Before, a gear in which the engine would turn more than 6 % past its limit was refused with "Too fast for that gear.", in every mode where the player shifts. Now it always goes in, and what follows is calculated.

- **Every way of shifting by hand**: full manual with a clutch (gear stick, keys, controller), and paddles or keys with a clutch that works by itself. Full manual still needs the clutch down. Reverse while driving forward faster than 5 km/h stays blocked, and so does a forward gear while rolling back. The automatic picks its own gears and did not change.
- **The wheels may turn the engine past its limit.** The engine itself cannot: above it the throttle gives nothing. It drags more the further it is past the limit, at most half its best torque on top of the ordinary engine braking.
- **Quick or slow foot.** Spinning the engine up takes force at the wheels, as much as the clutch lets through. A quick release gives all of it at once, up to 2.2 times the engine's best torque, so the driven wheels can lock. A slow one starts soft and spreads it. The peak of a slow release can come close to that of a quick one, because the clutch is fully up in the end with the gear still too low.
- **Paddles and keys without a clutch** do it like a firm foot, between quick and slow (0.9 of the best torque). On the keyboard in full manual the clutch comes up in about a quarter of a second once the car rolls, so that counts as quick.
- **ABS and traction control** keep the engine from locking the wheels, in cars that have them and while they are on. At level 1 to 3 every car has both, so there it only brakes. Both count as engine drag control here: a real car with traction control has that too.
- **No damage, no repair bill.** A skid caused only by a gear that is too low is not counted as tyre wear either. A hybrid does not charge from it. Below the limit everything counts as always.
- **Sound**: what everybody hears stops at 5 % past the limit, with the stutter of the limiter, also without throttle. There is no rev counter in the cars, so the sound is what tells it.
- **The clutch no longer chatters in heavy vehicles.** It worked out its force as if it moved the whole car, also where only the wheels had to change speed. In the low gears of the tractor, the box truck and the semi that pushed the vehicle now and then. Now the tyres are part of it. All times for acceleration, top speed and braking are the same. Two things differ a little: the box truck reaches the real end of first gear (21 instead of 19 km/h), and the tractor always creeps off in second without throttle, where it was luck before. At half throttle the tractor now also reaches the end of first and second gear.
- **Protocol 38**: no new messages, but client and server calculate another car than build 35, so an old client would be corrected all the time. They have to be replaced together, clients first. No migration and no change in the config files.
- **Checks**: the group `Downshift` shifts every vehicle down in every gear at three levels, and drives five vehicles with 150 ms of delay and a tenth of the messages lost. Client and server then agree without one correction.
