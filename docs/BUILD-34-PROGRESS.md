# Build 34: where it stands

Real crates, deliveries at the door, build mode. Protocol 36 and migration 048 (not live: never publish or deploy it without being asked).

- [x] Part 1: crates without an end, piles, hand truck and pallet cart, 48 in the truck
- [x] Part 2: deliveries and storage as crates outside the front door. Companies, harbour, farms: `FreightWorld.Stock.cs`. Homes: `HousingWorld.Pieces.cs` (into a crate), `HousingWorld.Boxes.cs` (out of one). The one-time change: `FreightWorld.Once.cs`
- [x] Part 3: who may take a crate (`FreightWorld.Owners.cs`), the crate buyer (`FreightWorld.Buyer.cs`), the offence `crate_theft`
- [x] Part 4: the furniture store loads into the vehicle outside (`FreightWorld.Loading.cs`, `HousingWorld.Store.cs`)
- [ ] Part 5: build mode. Written but NOT in the repository yet: kept as a patch on top of commit 143abe5 outside the repository. The game code compiles; nothing of it was tested or tried.
  - What it does: B starts it in the own home or business; `BuildMode*.cs` and `BuildBar.cs` (preview, toolbar), `HomeFloor.Fit.cs` (snapping and pushing out of walls), `HousingWorld.Build.cs` (who builds, undo, packing, copying colours), fittings of a shop as crates (`FittingItem.cs`, `CompanyWorld.Placing.cs`), moving furniture through the phone is gone.
  - Still to do: old tests that use `BuyFitting` then `Place` need `TestBuy`; old tests of the phone pages (`own:`, `furnish:`, `fit:`) need the new calls; new tests for snapping, undo and fittings in crates; the map "Placing" in the list of keys (`VehicleControlsWindow.Keys.cs`); start build mode in an empty own home; a live try with a test client; DECISIONS "Part 5".
- [ ] Help, speed on Low with many crates, protocol 36, migration on a scratch database, client and Linux server

Where things are: rules `Shared/Life/FreightRules.cs`; server `Freight/FreightWorld.*.cs` (`Book` = which crates are where, `Put` = putting down and delivering, `Owners` = who may take one), places `Freight/CrateSpots.cs`; picture `Freight/Scene/`; network `Life/LifeNet.Freight.cs`; the carts `Life/HeldModel.Cart.cs`; tests `Freight/Editor/SelfTestsFreight.Crates.cs`.
