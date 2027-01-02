# Shifting down too fast: where it stands

Done on 2 January 2027, not published and not deployed. In every hand-shifted mode a lower gear always goes in, also when the car is too fast for it. The choices are in [DECISIONS.md](DECISIONS.md), "After build 35"; the numbers in [DRIVING.md](DRIVING.md).

- [x] The rule (`Vehicles/Core/VehicleGears.cs`) no longer refuses a gear because of the revs
- [x] The engine can be turned faster than its limit by the wheels, and holds the car back then (`VehicleSimulator.Clutch.cs`, `.Gearbox.cs`, `.Wheels.cs`)
- [x] ABS and traction control soften it only in cars that have them, and at level 1 to 3 in every car
- [x] The sound stays at the limiter, no damage, no repair cost, no tyre wear
- [x] Protocol 38, Help, DECISIONS.md, DRIVING.md, UPDATES.md
- [x] Test groups: Downshift (new), Gears, Clutch, VehicleRules, Handling, Brakes, Tuning, Together, Realism, CarSound, WheelInput, VehiclePhysics, Trailer, Rollover, Haul, Force
- [x] Windows client and Linux server compile
- [x] Driven with a real server and client, 150 ms and 2 % of the packets lost: no correction from a downshift

Left for a later moment:

- [ ] Nobody has driven it with a real wheel, pedals, stick or controller, or listened to it
- [ ] A car gives one small correction (10 to 25 cm) about a third of a second after the first throttle in it. That is in the automatic too, without any shifting, so this work did not cause it
