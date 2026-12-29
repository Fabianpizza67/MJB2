using CityGame.Health;
using CityGame.Phones;
using CityGame.Settings;
using CityGame.Vehicles.Screens;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Leaving a car: the engine keeps running, the handbrake is a switch that stays, an empty car is a real car (holds, rolls, creeps),
    /// and what jumping out at speed does.
    /// </summary>
    public static class SelfTestsParking
    {
        private const float Dt = 0.02f;

        public static void Run()
        {
            Switch();
            EmptyCars();
            Slope();
            Manual();
            Exit();
            Screen();
            Radio();
        }

        private static void Screen()
        {
            CarScreenShare start = default;
            Check(start.Page == -1 && start.Station == -1 && !start.hasGoal && start.volume == 0, "a new car screen shows the home screen with nothing playing");
            CarScreenShare a = CarScreenShare.From(start, 1, 3, 55, true, 120f, -40f, "Town hall", 8);
            Check(a.Page == 1 && a.Station == 3 && a.volume == 55 && a.hasGoal && a.goalX == 120f && a.goalZ == -40f && a.GoalName == "Town hall", "a request becomes the shared state");
            CarScreenShare copy = a;
            Check(copy.Equals(a) && !a.Equals(start), "two computers that read the same state see the same");
            Check(CarScreenShare.From(a, 1, -2, 55, true, 120f, -40f, "Town hall", 8).Station == 3, "a personal link in the car does not change the shared station");
            Check(CarScreenShare.From(a, 1, -1, 55, true, 120f, -40f, "Town hall", 8).Station == -1, "stopping the radio is shared");
            Check(CarScreenShare.From(a, 99, 500, 250, true, float.NaN, 0f, "x", 8).Page == CarScreenShare.Apps - 1, "a page that does not exist is cut to the last one");
            CarScreenShare bad = CarScreenShare.From(a, 1, 500, 250, true, float.NaN, 0f, "x", 8);
            Check(bad.Station == -1 && bad.volume == 100 && !bad.hasGoal && bad.goalX == 0f, "a station that is not in the list, a volume above 100 and a goal that is not a place are cleaned up");
            Check(!CarScreenShare.From(a, 1, 1, 50, true, 1e9f, 0f, "x", 8).hasGoal, "a goal far outside the world is refused");
            CarScreenShare named = CarScreenShare.From(a, 1, 1, 50, true, 1f, 1f, "A\nB" + new string('z', 100), 8);
            Check(named.GoalName.Length <= CarScreenShare.MaxNameLength && !named.GoalName.Contains("\n"), "the name of the goal is cut and has no line breaks");
            Check(CarScreenController.CanUseScreen(0) && CarScreenController.CanUseScreen(1) && !CarScreenController.CanUseScreen(2) && !CarScreenController.CanUseScreen(-1), "the driver and the front passenger both work the screen, the back seats only look");
        }

        private static void Radio()
        {
            Check(VehicleAudio.RadioHeard(50, true, 10f, GraphicsPreset.Medium, 0), "a radio is heard from outside through an open window nearby");
            Check(!VehicleAudio.RadioHeard(50, false, 3f, GraphicsPreset.High, 0), "not with the windows shut");
            Check(!VehicleAudio.RadioHeard(50, true, 16f, GraphicsPreset.High, 0), "not from farther than 15 metres");
            Check(!VehicleAudio.RadioHeard(50, true, 5f, GraphicsPreset.Low, 0), "never on Low");
            Check(!VehicleAudio.RadioHeard(50, true, 5f, GraphicsPreset.High, 2) && VehicleAudio.RadioHeard(50, true, 5f, GraphicsPreset.High, 1), "at most two radios at once");
            Check(!VehicleAudio.RadioHeard(0, true, 5f, GraphicsPreset.High, 0), "a radio that is off is not heard");
        }

        private static void Check(bool ok, string what)
        {
            CityGame.Core.EditorTools.SelfTests.Check(ok, "parking: " + what);
        }

        private static VehicleSimulator Sim(IVehicleWorld world = null)
        {
            return new VehicleSimulator(VehicleConfigStore.Tuning(VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 3), world ?? new FlatVehicleWorld());
        }

        /// <summary>A car as the server has it when the driver just left: <paramref name="kmh"/> forward, in a gear selector.</summary>
        private static VehicleAuthority Left(VehicleSimulator sim, float kmh, GearSelector selector, bool byHand = false)
        {
            VehicleState s = VehicleState.InDrive(new Vector3(0f, 0f, 0f), 0f, new Vector2(0f, kmh / 3.6f));
            s.selector = selector;
            s.byHand = byHand;
            s.gear = (sbyte)(selector == GearSelector.Reverse ? -1 : selector == GearSelector.Neutral || selector == GearSelector.Park ? 0 : 1);
            VehicleAuthority authority = new VehicleAuthority(sim, s);
            if (byHand)
            {
                // The driver was shifting with a clutch pedal: the last command says so.
                authority.RunOwn(new VehicleCommand(1, 0.02f, 0f, 0f, 0f, false, false, GearShift.None, GearMode.Manual, 1f));
            }
            authority.Unattend(false);
            return authority;
        }

        private static void Roll(VehicleAuthority authority, float seconds, bool handbrake, bool engineOn)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                authority.Elapse(Dt, false, handbrake, engineOn);
            }
        }

        // ---------------------------------------------------------------- the switch

        private static void Switch()
        {
            VehicleCabin cabin = default;
            CabinFacts car = new CabinFacts { hasKey = true, hasEnergy = true, engineWorks = true, onWheels = true, windows = 2, topSpeedKmh = 200f };
            Check(!cabin.Handbrake, "a new car has the handbrake released");
            Check(CabinRules.Apply(ref cabin, CabinAction.Handbrake, 2, 0, car) == null && cabin.Handbrake, "one press sets the handbrake");
            Check(CabinRules.Apply(ref cabin, CabinAction.Handbrake, 2, 0, car) == null && !cabin.Handbrake, "the next press releases it");
            Check(CabinRules.Apply(ref cabin, CabinAction.Handbrake, 2, 1, car) != null && !cabin.Handbrake, "a passenger cannot use the driver's handbrake");
            CabinRules.Apply(ref cabin, CabinAction.Handbrake, 1, 0, car);
            CabinRules.Apply(ref cabin, CabinAction.Engine, 1, 0, car);
            CabinRules.Apply(ref cabin, CabinAction.Belt, 0, 0, car);
            CabinRules.LeftSeat(ref cabin, 0, true);
            Check(cabin.Handbrake && cabin.EngineOn && !cabin.Belted(0), "the driver leaving: the handbrake stays set and the engine keeps running");
            VehicleCabin copy = cabin;
            Check(copy.Equals(cabin) && !copy.Equals(default(VehicleCabin)), "the handbrake is part of what is synced to everybody");
            VehicleCabin other = cabin;
            other.Handbrake = false;
            Check(!other.Equals(cabin), "a change of the handbrake alone is a change");
            Check(((int)CarWarnings(cabin) & 4096) != 0, "the dashboard has a lamp for it");
            VehicleCabin released = cabin;
            released.Handbrake = false;
            Check(((int)CarWarnings(released) & 4096) == 0, "the lamp goes off when it is released");
        }

        private static Screens.CarWarning CarWarnings(in VehicleCabin cabin)
        {
            return Screens.CarWarnings.Of(cabin, default, 0, 0, false, true, false, 0, false);
        }

        // ---------------------------------------------------------------- empty cars

        private static void EmptyCars()
        {
            VehicleSimulator sim = Sim();
            VehicleAuthority held = Left(sim, 40f, GearSelector.Drive);
            Roll(held, 10f, true, true);
            Check(held.State.SpeedKmh < 0.5f, "an empty car with the handbrake set comes to a stop");
            Vector3 at = held.State.position;
            Roll(held, 20f, true, true);
            Check((held.State.position - at).magnitude < 0.05f, "and stays still, also with the engine running");

            VehicleAuthority rolling = Left(sim, 30f, GearSelector.Neutral);
            Roll(rolling, 3f, false, true);
            Check(rolling.State.SpeedKmh > 20f && rolling.State.position.z > 20f, "without the handbrake an empty car in N keeps rolling (" + rolling.State.SpeedKmh.ToString("0") + " km/h)");
            VehicleAuthority off = Left(Sim(), 30f, GearSelector.Neutral);
            Roll(off, 3f, false, false);
            Check(off.State.SpeedKmh > 20f, "also with the engine off");
            Roll(rolling, 90f, false, true);
            Check(rolling.State.SpeedKmh < 1f, "and it slows down by itself on the flat");

            VehicleAuthority creep = Left(Sim(), 0f, GearSelector.Drive);
            Roll(creep, 6f, false, true);
            float kmh = creep.State.SpeedKmh;
            Check(kmh > 2f && kmh <= VehicleAuthority.CreepKmh + 2.5f && creep.State.position.z > 4f, "an automatic in D with the engine running creeps ahead (" + kmh.ToString("0.0") + " km/h, " + creep.State.position.z.ToString("0.0") + " m)");
            VehicleAuthority reverse = Left(Sim(), 0f, GearSelector.Reverse);
            Roll(reverse, 6f, false, true);
            Check(reverse.State.position.z < -3f && reverse.State.SpeedKmh <= VehicleAuthority.CreepKmh + 2.5f, "and backwards in R");
            VehicleAuthority engineOff = Left(Sim(), 0f, GearSelector.Drive);
            Roll(engineOff, 6f, false, false);
            Check(engineOff.State.position.magnitude < 0.2f, "without the engine it does not creep");
            VehicleAuthority heldCreep = Left(Sim(), 0f, GearSelector.Drive);
            Roll(heldCreep, 6f, true, true);
            Check(heldCreep.State.position.magnitude < 0.2f, "with the handbrake set it does not creep either");
            VehicleAuthority parked = Left(Sim(), 0f, GearSelector.Park);
            Roll(parked, 6f, false, true);
            Check(parked.State.position.magnitude < 0.05f && parked.State.selector == GearSelector.Park, "in P it stays, and nothing changed the lever");
            VehicleAuthority stillHeld = Left(Sim(), 0f, GearSelector.Neutral);
            Roll(stillHeld, 2f, true, true);
            Check(stillHeld.Last.Handbrake, "the lamps and the sound see the handbrake of an empty car");
            VehicleAuthority driverHandbrake = new VehicleAuthority(Sim(), new VehicleState(Vector3.zero, 0f));
            driverHandbrake.Handle(new VehicleCommand(1, 0.02f, 0f, 0f, 0f, true));
            Check(driverHandbrake.HasDriverCommand && driverHandbrake.DriverHandbrake, "the server learns the handbrake from the driver's commands");
            driverHandbrake.StartDriver(0);
            Check(!driverHandbrake.HasDriverCommand, "a new driver starts without a command");
        }

        // ---------------------------------------------------------------- a slope

        /// <summary>Ground that rises towards +Z by <see cref="rise"/> metres per metre.</summary>
        private sealed class Hill : IVehicleWorld
        {
            public float rise = -0.08f;

            public bool ProbeGround(Vector3 from, float length, out float distance, out Vector3 normal, out int surface)
            {
                float ground = from.z * rise;
                distance = from.y - ground;
                normal = new Vector3(0f, 1f, -rise).normalized;
                surface = 0;
                return distance >= 0f && distance <= length;
            }

            public int Overlap(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts)
            {
                return 0;
            }
        }

        private static void Slope()
        {
            Hill hill = new Hill();
            VehicleSimulator sim = Sim(hill);
            VehicleState s = new VehicleState(new Vector3(0f, 0f, 0f), 0f) { selector = GearSelector.Neutral };
            VehicleAuthority free = new VehicleAuthority(sim, s);
            free.Unattend(false);
            Roll(free, 8f, false, false);
            Check(free.State.position.z > 3f, "on a downhill slope an empty car without handbrake rolls away (" + free.State.position.z.ToString("0.0") + " m)");
            VehicleAuthority holding = new VehicleAuthority(Sim(hill), s);
            holding.Unattend(true);
            Roll(holding, 8f, true, false);
            Check(holding.State.position.magnitude < 0.3f, "with the handbrake it stays on the slope (" + holding.State.position.magnitude.ToString("0.00") + " m)");
            VehicleState inP = s;
            inP.selector = GearSelector.Park;
            VehicleAuthority parked = new VehicleAuthority(Sim(hill), inP);
            parked.Unattend(false);
            Roll(parked, 8f, false, false);
            Check(parked.State.position.magnitude < 0.3f, "in P it stays on the slope too");
            foreach (string id in new[] { "trailer_box", "trailer_flat", "trailer_fridge", "trailer_tank" })
            {
                // As the server leaves it when the plate opens: out of gear, and its own brake always on (VehicleNet.ServerUpdate).
                VehicleSimulator loose = new VehicleSimulator(VehicleConfigStore.Tuning(VehicleConfigStore.Current.ModelIndex(id), 3), hill);
                VehicleAuthority trailer = new VehicleAuthority(loose, s);
                Roll(trailer, 20f, true, false);
                Check(trailer.State.position.magnitude < 0.3f && trailer.State.velocity.magnitude < 0.05f, id + ": uncoupled on a slope it stays (" + trailer.State.position.magnitude.ToString("0.00") + " m)");
                trailer.Push(new Vector2(0.4f, 1.5f));
                Roll(trailer, 6f, true, false);
                Vector3 pushed = trailer.State.position;
                Roll(trailer, 10f, true, false);
                Check(pushed.magnitude < 2f && (trailer.State.position - pushed).magnitude < 0.05f, id + ": after a push it stops again (" + pushed.magnitude.ToString("0.00") + " m)");
            }
        }

        private static void Manual()
        {
            VehicleSimulator sim = Sim();
            VehicleAuthority manual = Left(sim, 0f, GearSelector.Drive, true);
            Roll(manual, 6f, false, true);
            Check(!manual.State.stalled && manual.State.position.magnitude < 0.5f, "a manual car with nobody in it does not stall and does not creep (stalled " + manual.State.stalled + ", " + manual.State.position.magnitude.ToString("0.00") + " m, rpm " + manual.State.rpm.ToString("0") + ")");
            VehicleAuthority moving = Left(Sim(), 30f, GearSelector.Drive, true);
            Roll(moving, 3f, false, true);
            Check(!moving.State.stalled && moving.State.SpeedKmh > 15f, "a manual car that rolls on with nobody in it rolls freely (clutch in) and does not stall");
        }

        // ---------------------------------------------------------------- getting out

        private static void Exit()
        {
            Check(CabinRules.Exit(0f, false) == ExitKind.Normal && CabinRules.Exit(4.9f, true) == ExitKind.Normal, "up to walking pace getting out is normal, with or without the belt");
            Check(CabinRules.Exit(10f, false) == ExitKind.Jump && CabinRules.Exit(80f, false) == ExitKind.Jump, "faster than that the player jumps out");
            Check(CabinRules.Exit(10f, true) == ExitKind.Unbuckle && CabinRules.Exit(80f, true) == ExitKind.Unbuckle, "with the belt on and faster than walking pace the belt has to come off first");
            HealthConfig h = new HealthConfig();
            Check(HealthRules.JumpOut(h, 6f) == 0f && HealthRules.JumpOut(h, 14.9f) == 0f, "jumping out slowly (below 15 km/h) does no damage");
            float d20 = HealthRules.JumpOut(h, 20f);
            float d40 = HealthRules.JumpOut(h, 40f);
            float d59 = HealthRules.JumpOut(h, 59f);
            Check(d20 > 0f && d40 > d20 && d59 > d40, "more speed, more damage (" + d20.ToString("0") + ", " + d40.ToString("0") + ", " + d59.ToString("0") + ")");
            Check(d59 < h.max_health && HealthRules.JumpOut(h, 60f) < h.max_health, "a healthy player does not die from it below about 60 km/h");
            Check(HealthRules.JumpOut(h, 80f) >= h.max_health && HealthRules.JumpOut(h, 120f) >= h.max_health, "at high speed it can be deadly");
            HealthConfig harsh = new HealthConfig { jump_out_per_kmh = 20.0 };
            Check(HealthRules.JumpOut(harsh, 50f) <= harsh.max_health - 1f, "even with harsh settings nobody dies below the safe speed");
            Check(h.jump_out_speed_share > 0f && h.jump_out_speed_share <= 1f, "the player takes part of the car's speed along");
            PlayerConfig valid = new PlayerConfig();
            bool good = true;
            bool refused = false;
            try
            {
                PlayerConfig.Parse(JsonUtility.ToJson(valid));
                valid.health.jump_out_speed_share = 2f;
                PlayerConfig.Parse(JsonUtility.ToJson(valid));
            }
            catch (System.FormatException)
            {
                refused = true;
            }
            Check(good && refused, "the new settings are valid, and a share above 1 is refused");
        }
    }
}
