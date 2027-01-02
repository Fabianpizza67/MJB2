# Build 34: where it stands

Real crates, deliveries at the door, build mode. Protocol 36 and migration 048 (live since 2 January 2027; migration 048 never changes any more).

- [x] Part 1: crates without an end, piles, hand truck and pallet cart, 48 in the truck
- [x] Part 2: deliveries and storage as crates outside the front door. Companies, harbour, farms: `FreightWorld.Stock.cs`. Homes: `HousingWorld.Pieces.cs` (into a crate), `HousingWorld.Boxes.cs` (out of one). The one-time change: `FreightWorld.Once.cs`
- [x] Part 3: who may take a crate (`FreightWorld.Owners.cs`), the crate buyer (`FreightWorld.Buyer.cs`), the offence `crate_theft`
- [x] Part 4: the furniture store loads into the vehicle outside (`FreightWorld.Loading.cs`, `HousingWorld.Store.cs`)
- [x] Part 5: build mode. Client `Housing/UI/BuildMode*.cs` (tools, preview) and `BuildBar.cs` (toolbar); snapping `Housing/HomeFloor.Fit.cs`; server `HousingWorld.Build.cs` (who builds, undo, packing, colours), `CompanyWorld.Placing.cs` and `FittingItem.cs` (shop things in crates); tests `SelfTestsHousing.Build.cs`
- [x] Help pages, speed on Low with 400 crates ([PERF.md](PERF.md)), protocol 36, migration 048 with the change of storage on a scratch database (`SelfTestsMigration048.cs`)
- [x] The Windows client and the Linux server compile. Tried in a real client with a real server: building at home and in a shop, with a controller too, copying colours, a mannequin, a cart, the crate buyer with stolen crates, loading a truck at the furniture store, a delivery at the front door
- [ ] Nobody has tried: a Mac, an i3 laptop, two people who build in one room, witnesses and police after a crate theft, hired workers and farms with real crates in the game, the change of storage on a copy of the live database

Where things are: rules `Shared/Life/FreightRules.cs`; server `Freight/FreightWorld.*.cs` (`Book` = which crates are where, `Put` = putting down and delivering, `Owners` = who may take one), places `Freight/CrateSpots.cs`; picture `Freight/Scene/`; network `Life/LifeNet.Freight.cs`; the carts `Life/HeldModel.Cart.cs`; tests `Freight/Editor/SelfTestsFreight.Crates.cs`.

## Publishing and deploying (started 2 January 2027)

- [x] Build number 34 and release notes
- [x] Release clients and server built from the committed files
- [x] Storage change tried on a copy of the live database: money the same to the cent, 44 pieces of furniture, 20 shop fittings and 96 stored goods the same for each owner, 14 things became 14 crates that a player can pick up at the right door, nothing twice at the second start. Also with 620 things in every old storage
- [x] Build 33 server on the changed copy, way back in [SERVER.md](SERVER.md)
- [x] Windows client reaches the login screen, calls of the admin app
- [x] Release v34 public
- [x] Server deployed and checked: money, furniture, shelves and goods the same for each owner, 14 new crates
