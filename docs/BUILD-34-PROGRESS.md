# Build 34: where it stands

Real crates, deliveries at the door, build mode. Protocol 36 and migration 048 (not live: never publish or deploy it without being asked).

- [x] Part 1: crates without an end, piles, hand truck and pallet cart, 48 in the truck
- [ ] Part 2: deliveries and storage as crates outside the front door, with the one-time change of everything that is in storage. Companies, harbour and farms are done (`FreightWorld.Stock.cs`, `FreightWorld.Once.cs`); homes, packed furniture and the storage of the town are next
- [ ] Part 3: selling crates (the clock and theft are there already, `Freight/FreightWorld.Owners.cs`)
- [ ] Part 4: furniture store loads into the vehicle
- [ ] Part 5: build mode
- [ ] Help, speed on Low with many crates, protocol 36, migration on a scratch database, client and Linux server

Where things are: rules `Shared/Life/FreightRules.cs`; server `Freight/FreightWorld.*.cs` (`Book` = which crates are where, `Put` = putting down and delivering, `Owners` = who may take one), places `Freight/CrateSpots.cs`; picture `Freight/Scene/`; network `Life/LifeNet.Freight.cs`; the carts `Life/HeldModel.Cart.cs`; tests `Freight/Editor/SelfTestsFreight.Crates.cs`.
