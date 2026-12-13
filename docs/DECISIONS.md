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
