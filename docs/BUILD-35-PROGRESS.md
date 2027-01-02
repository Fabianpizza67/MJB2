# Build 35: where it stands

Driving realism: engines, clutch, tyres, driving aids, tyre wear, controls. Protocol 37 and migration 049. Not published, not deployed.

- [x] Parts 1 and 2: engine torque per rpm, a clutch that slips or is closed, struggling and shaking in too high a gear, wheels that spin and lock, one grip for everything, weight per model, the bus
- [x] Part 3: ABS and traction control per car, the switch of the supercar (key ; or the car screen), the small lamps (`VehicleNet.Aids.cs`)
- [x] Part 4: tyre wear (the numbers are in `vehicles.config.json`, nothing wears yet), saving, garage, warning
- [x] Part 5: keyboard and controller at the same time, RB and right stick press on foot
- [ ] Part 6: Help pages, the change of storage on a made-up database, real builds of client and server

Where things are: calculation `Vehicles/Core/VehicleSimulator.*.cs` (`Clutch`, `Gearbox`, `Wheels` = speed of the wheels and the aids, `Tyres`), engines `Vehicles/Core/EngineCurve.cs`, wear and prices `Vehicles/Core/TyreRules.cs`, numbers per level and model `vehicles.config.json` version 11 (`VehicleConfig.Upgrade.cs` brings an older file up to date), shaking `VehicleNet.Gears.cs`, bus `Rides/RideMotion.cs`, measured tests `Vehicles/Editor/SelfTestsRealism*.cs` (group `Realism`, its tables are in the log).
