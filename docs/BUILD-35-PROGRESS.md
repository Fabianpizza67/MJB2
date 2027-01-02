# Build 35: where it stands

Driving realism: engines, clutch, tyres, driving aids, tyre wear, controls. Protocol 37 and migration 049 (live since 2 January 2027; migration 049 never changes any more).

- [x] Parts 1 and 2: engine torque per rpm, a clutch that slips or is closed, struggling and shaking in too high a gear, wheels that spin and lock, one grip for everything, weight per model, the bus
- [x] Part 3: ABS and traction control per car, the switch of the supercar (key ; or the car screen), the small lamps (`VehicleNet.Aids.cs`)
- [x] Part 4: tyre wear, saving, garage, warning
- [x] Part 5: keyboard and controller at the same time, RB and right stick press on foot
- [x] Part 6: Help pages, the change of storage on a made-up database, real builds of client and server

Where things are: calculation `Vehicles/Core/VehicleSimulator.*.cs` (`Clutch`, `Gearbox`, `Wheels` = speed of the wheels and the aids, `Tyres`), engines `Vehicles/Core/EngineCurve.cs`, wear and prices `Vehicles/Core/TyreRules.cs`, numbers per level and model `vehicles.config.json` version 11 (`VehicleConfig.Upgrade.cs` brings an older file up to date), shaking `VehicleNet.Gears.cs`, bus `Rides/RideMotion.cs`, measured tests `Vehicles/Editor/SelfTestsRealism*.cs` (group `Realism`, its tables are in the log).

Checked on 2 January 2027:

- Test groups: Realism, VehiclePhysics, Handling, Brakes, Gears, Clutch, Tuning, Trailer, Rollover, Haul, Force, VehicleRules, CarParts, CarSound, WheelInput, Together (new), Cabin, Garage, Bikes, Buses, Phone, Life and Store. Store ran on a real MariaDB with made-up data, with migration 049 and the money unchanged.
- The normal Windows client and the Linux server build. A test client drove on a real server (both on Windows) at level 5 with 150 ms there and back and 2 of 100 messages lost: a sedan, the supercar and the box truck. One correction per run, of 18 to 25 cm. Tyres were stored with the car and the money stayed the same.

Nobody has tried it by hand yet: how it feels, a real steering wheel with pedals and a shifter, a real controller, and an analog keyboard.

## Publishing and deploying (started 2 January 2027)

- [x] Build number 35 and release notes
- [x] Release clients and server built from the committed files
- [x] Migration 049 tried on a copy of the live database: money the same to the cent, 28 vehicles all with 100% tyres, 44 pieces of furniture and 17 crates the same, nothing changed by the second start
- [x] Build 34 server on the changed copy, way back in [SERVER.md](SERVER.md)
- [x] Windows client reaches the login screen, calls of the admin app
- [x] Release v35 public
- [x] Server deployed and checked: money, vehicles, furniture, goods and crates the same for each owner, all 28 vehicles with new tyres
