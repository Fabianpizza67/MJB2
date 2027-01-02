using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The gear lever and the gearbox: the brake never reverses, the rules of P R N D, shifting by hand, stalling, electric cars, the handbrake.</summary>
    public static class SelfTestsGears
    {
        private const float Dt = 1f / 60f;

        private static VehicleConfig config;

        public static void Run()
        {
            config = VehicleConfigStore.Current;
            BrakeOnlyBrakes();
            Lever();
            Automatic();
            Sequential();
            FullManual();
            Electric();
            Handbrake();
            Wire();
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "gears: " + what);
        }

        private static VehicleSimulator Sim(string model, int level = 3)
        {
            return new VehicleSimulator(VehicleConfigStore.Tuning(config.ModelIndex(model), level), new FlatVehicleWorld());
        }

        private static VehicleState Standing()
        {
            return new VehicleState(Vector3.zero, 0f);
        }

        private static void Drive(VehicleSimulator sim, ref VehicleState s, float seconds, float throttle, float brake = 0f, GearMode mode = GearMode.Automatic, float clutch = 0f,
            float steer = 0f, bool handbrake = false)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, throttle, brake, steer, handbrake, false, GearShift.None, mode, clutch));
            }
        }

        private static GearAnswer Shift(VehicleSimulator sim, ref VehicleState s, GearShift shift, GearMode mode = GearMode.Automatic, float clutch = 0f)
        {
            s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, shift, mode, clutch));
            return sim.LastShift;
        }

        private static void BrakeOnlyBrakes()
        {
            for (int m = 0; m < config.models.Length; m++)
            {
                bool still = true;
                for (int level = 1; level <= 5; level++)
                {
                    VehicleSimulator sim = Sim(config.models[m].id, level);
                    VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 14f));
                    Drive(sim, ref s, 5f, 0f, 1f);
                    float at = s.position.z;
                    Drive(sim, ref s, 1f, 0f);
                    Drive(sim, ref s, 6f, 0f, 1f);
                    still &= s.velocity == Vector2.zero && Mathf.Abs(s.position.z - at) < 0.01f && s.selector == GearSelector.Drive && s.gear > 0;
                }
                Check(still, config.models[m].id + ": holding the brake never drives backwards, also pressed again");
            }
        }

        private static void Lever()
        {
            VehicleSimulator sim = Sim("lindro_sedan");
            VehicleState s = Standing();
            Check(s.selector == GearSelector.Park && s.gear == 0, "a car starts in P");
            Drive(sim, ref s, 3f, 1f);
            Check(s.position.sqrMagnitude < 0.0001f && s.rpm > 4000f, "in P the throttle only revs the engine");
            Shift(sim, ref s, GearShift.Neutral);
            Drive(sim, ref s, 3f, 1f);
            Check(s.selector == GearSelector.Neutral && s.velocity.magnitude < 0.01f, "in N the throttle only revs the engine");
            Check(Shift(sim, ref s, GearShift.Reverse) == GearAnswer.Fine && s.gear == -1, "R is chosen without the brake");
            Drive(sim, ref s, 5f, 1f);
            float back = s.ForwardSpeed * 3.6f;
            Check(back < -20f && back > -36f, "in R the throttle drives backwards, at most about 30 km/h (" + back.ToString("0") + ")");
            Check(Shift(sim, ref s, GearShift.Drive) == GearAnswer.TooFast && s.selector == GearSelector.Reverse, "D is refused while rolling backwards");
            Check(Shift(sim, ref s, GearShift.Park) == GearAnswer.TooFast && s.selector == GearSelector.Reverse, "P is refused while moving");
            Drive(sim, ref s, 3f, 0f, 1f);
            Check(Shift(sim, ref s, GearShift.Drive) == GearAnswer.Fine && s.gear == 1, "D works once the car stands");
            Drive(sim, ref s, 5f, 1f);
            Check(s.ForwardSpeed > 12f, "in D the throttle drives forward");
            Check(Shift(sim, ref s, GearShift.Reverse) == GearAnswer.TooFast && s.gear > 0, "R is refused while driving forward");
            Check(Shift(sim, ref s, GearShift.Neutral) == GearAnswer.Fine && s.gear == 0 && s.ForwardSpeed > 12f, "N always works and the car rolls on");
            Check(Shift(sim, ref s, GearShift.Drive) == GearAnswer.Fine && s.gear > 1, "back to D at speed picks a fitting gear (" + s.gear + ")");
            Drive(sim, ref s, 5f, 0f, 1f);
            Check(Shift(sim, ref s, GearShift.Up) == GearAnswer.Fine && s.selector == GearSelector.Drive, "up from D stays D");
            Shift(sim, ref s, GearShift.Down);
            GearSelector one = s.selector;
            Shift(sim, ref s, GearShift.Down);
            GearSelector two = s.selector;
            Shift(sim, ref s, GearShift.Down);
            Check(one == GearSelector.Neutral && two == GearSelector.Reverse && s.selector == GearSelector.Park, "the paddles step through D N R P");
            s.velocity = new Vector2(0f, 8f);
            Drive(sim, ref s, 3f, 0f);
            Check(s.velocity == Vector2.zero, "P holds the car still");
            Check(GearRules.Letter(GearSelector.Park, 0, false) == 'P' && GearRules.Letter(GearSelector.Reverse, -1, true) == 'R' && GearRules.Letter(GearSelector.Neutral, 0, true) == 'N'
                && GearRules.Letter(GearSelector.Drive, 3, false) == 'D' && GearRules.Letter(GearSelector.Drive, 3, true) == '3' && GearRules.Text('3') == "3" && GearRules.Text('D') == "D", "the letters on the dials");
        }

        private static void Automatic()
        {
            VehicleSimulator sim = Sim("politie");
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f);
            int highest = 0;
            float most = 0f;
            bool steps = true;
            int before = 1;
            for (int i = 0; i < 60 * 40; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 1f, 0f, 0f, false));
                steps &= s.gear - before <= 1;
                before = s.gear;
                highest = Mathf.Max(highest, s.gear);
                most = Mathf.Max(most, s.rpm);
            }
            Check(highest == sim.Tuning.gears && steps, "the automatic uses all " + highest + " gears, one after the other");
            Check(most <= sim.Tuning.redlineRpm && most > sim.Tuning.redlineRpm * 0.8f, "the engine stays below its redline (" + most.ToString("0") + ")");
            Drive(sim, ref s, 8f, 0f, 1f);
            Check(s.gear == 1 && s.rpm <= sim.Tuning.idleRpm * 1.05f && s.rpm > 0f, "standing: first gear and idling (" + s.rpm.ToString("0") + " rpm)");
            Check(!s.stalled, "the automatic never stalls");
            for (int m = 0; m < config.models.Length; m++)
            {
                VehicleModelConfig model = config.models[m];
                float atTop = VehicleConfigStore.Tuning(m, 3).Rpm(model.top_speed_kmh / 3.6f, model.gears);
                Check(model.gear_ratios.Length == model.gears && atTop > model.redline_rpm * 0.85f && atTop <= model.redline_rpm, model.id + ": the top gear fits the top speed (" + atTop.ToString("0") + " rpm)");
            }
        }

        private static void Sequential()
        {
            VehicleSimulator sim = Sim("velcore_fulmine");
            VehicleState s = Standing();
            const GearMode mode = GearMode.Sequential;
            Shift(sim, ref s, GearShift.Up, mode);
            bool neutral = s.selector == GearSelector.Neutral;
            Shift(sim, ref s, GearShift.Up, mode);
            Check(neutral && s.gear == 1 && s.byHand, "sequential: up goes P, N, 1");
            Drive(sim, ref s, 6f, 1f, 0f, mode);
            float first = s.ForwardSpeed * 3.6f;
            Check(s.gear == 1 && first < 85f && s.rpm > sim.Tuning.redlineRpm * 0.9f, "sequential: it does not shift by itself and stops at the limiter (" + first.ToString("0") + " km/h in first)");
            Shift(sim, ref s, GearShift.Up, mode);
            Drive(sim, ref s, 4f, 1f, 0f, mode);
            Check(s.gear == 2 && s.ForwardSpeed * 3.6f > first + 10f, "sequential: second goes on");
            VehicleState down = s;
            Check(Shift(sim, ref down, GearShift.Down, mode) == GearAnswer.Fine && down.gear == 1, "sequential: a gear that is too low for the speed goes in");
            Shift(sim, ref s, GearShift.Gear1 + 4, mode);
            VehicleState high = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 12f));
            Shift(sim, ref high, GearShift.Gear1 + 6, mode);
            Drive(sim, ref high, 1.5f, 1f, 0f, mode);
            VehicleState low = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 12f));
            Shift(sim, ref low, GearShift.Gear1 + 1, mode);
            Drive(sim, ref low, 1.5f, 1f, 0f, mode);
            Check(s.gear == 5 && low.ForwardSpeed > high.ForwardSpeed + 1f, "sequential: a lower gear pulls harder");
            Drive(sim, ref s, 6f, 0f, 1f, mode);
            Drive(sim, ref s, 2f, 0f, 0f, mode);
            Check(!s.stalled && s.rpm > 0f, "sequential: stopping in fifth does not stall");
            for (int i = 0; i < 6; i++)
            {
                Shift(sim, ref s, GearShift.Down, mode);
                Drive(sim, ref s, 0.2f, 0f, 1f, mode);
            }
            Check(s.gear == -1, "sequential: down goes through N to R");
        }

        private static void FullManual()
        {
            VehicleSimulator sim = Sim("lindro_sedan");
            const GearMode mode = GearMode.Manual;
            VehicleState s = Standing();
            Shift(sim, ref s, GearShift.Neutral, mode);
            Drive(sim, ref s, 1f, 0f, 0f, mode);
            Check(Shift(sim, ref s, GearShift.Gear1, mode) == GearAnswer.NeedsClutch && s.gear == 0, "manual: no gear without the clutch");
            Check(Shift(sim, ref s, GearShift.Gear1, mode, 1f) == GearAnswer.Fine && s.gear == 1, "manual: first gear with the clutch pressed");
            VehicleState dropped = s;
            Drive(sim, ref dropped, 1.5f, 0f, 0f, mode);
            Check(dropped.stalled && dropped.velocity.magnitude < 1.5f, "manual: dropping the clutch without throttle stalls the engine");
            Drive(sim, ref dropped, 2f, 1f, 0f, mode);
            Check(dropped.velocity.magnitude < 1.5f && dropped.rpm < 1f, "manual: a stalled engine does not pull");
            sim.Condition = new VehicleCondition { power = 0f, pull = 0f, topSpeed = 1f };
            Drive(sim, ref dropped, 0.2f, 0f, 1f, mode, 1f);
            sim.Condition = new VehicleCondition { power = 1f, pull = 0f, topSpeed = 1f };
            Drive(sim, ref dropped, 1.5f, 0f, 0f, mode, 1f);
            Check(!dropped.stalled && dropped.rpm > sim.Tuning.idleRpm * 0.9f, "manual: started again with the clutch pressed it idles");
            Drive(sim, ref s, 0.6f, 0.5f, 0f, mode, 1f);
            for (float clutch = 1f; clutch > 0f; clutch -= 1.7f * Dt)
            {
                Drive(sim, ref s, Dt, 0.5f, 0f, mode, clutch);
            }
            Drive(sim, ref s, 2f, 0.6f, 0f, mode);
            Check(!s.stalled && s.ForwardSpeed > 4f, "manual: letting the clutch up with some throttle drives off (" + (s.ForwardSpeed * 3.6f).ToString("0") + " km/h)");
            float rolling = s.ForwardSpeed;
            Drive(sim, ref s, 1f, 1f, 0f, mode, 1f);
            Check(s.ForwardSpeed <= rolling && s.rpm > 5000f, "manual: with the clutch pressed the engine revs and the car rolls");
            Shift(sim, ref s, GearShift.Up, mode, 1f);
            Drive(sim, ref s, 3f, 1f, 0f, mode);
            Check(s.gear == 2 && s.ForwardSpeed > rolling, "manual: second gear pulls on");
            Drive(sim, ref s, 6f, 0f, 1f, mode);
            Check(s.stalled, "manual: braking to a stop without the clutch stalls");
        }

        private static void Electric()
        {
            foreach (string id in new[] { "orvik_e", "corvane_eq" })
            {
                VehicleSimulator sim = Sim(id);
                VehicleState s = Standing();
                foreach (GearMode mode in new[] { GearMode.Sequential, GearMode.Manual })
                {
                    s = Standing();
                    Shift(sim, ref s, GearShift.Drive, mode);
                    Shift(sim, ref s, GearShift.Gear1 + 3, mode);
                    Drive(sim, ref s, 4f, 1f, 0f, mode, 1f);
                    Check(s.gear == 1 && !s.byHand && s.ForwardSpeed > 8f && !s.stalled, id + ": " + mode + " changes nothing, one gear and no clutch");
                    Drive(sim, ref s, 6f, 0f, 1f, mode);
                    Check(s.velocity == Vector2.zero && !s.stalled && s.rpm < 1f, id + ": stands silently in D");
                }
                Shift(sim, ref s, GearShift.Down, GearMode.Sequential);
                Shift(sim, ref s, GearShift.Down, GearMode.Sequential);
                Check(s.selector == GearSelector.Reverse, id + ": the paddles still step through D N R P");
            }
        }

        private static void Handbrake()
        {
            for (int level = 1; level <= 5; level++)
            {
                VehicleSimulator sim = Sim("lindro_sedan", level);
                VehicleState free = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 60f / 3.6f));
                VehicleState pulled = free;
                float freeSlide = 0f;
                float slide = 0f;
                for (int i = 0; i < 75; i++)
                {
                    free = sim.Step(free, new VehicleCommand(0, Dt, 0f, 0f, 0.6f, false));
                    freeSlide = Mathf.Max(freeSlide, Slide(free));
                    pulled = sim.Step(pulled, new VehicleCommand(0, Dt, 0f, 0f, 0.6f, i < 60));
                    slide = Mathf.Max(slide, Slide(pulled));
                }
                Check(slide > 12f && slide > freeSlide * 1.8f, "the handbrake slides the rear out at level " + level + " (" + slide.ToString("0") + " deg, without " + freeSlide.ToString("0") + ")");
                VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 10f));
                Drive(sim, ref s, 8f, 0f, 0f, GearMode.Automatic, 0f, 0f, true);
                Vector3 at = s.position;
                Drive(sim, ref s, 5f, 0f, 0f, GearMode.Automatic, 0f, 0f, true);
                Check(s.velocity == Vector2.zero && s.position == at, "the handbrake stops and holds the car at level " + level);
            }
        }

        private static float Slide(in VehicleState s)
        {
            return s.velocity.magnitude < 2f ? 0f : Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(s.velocity.x, s.velocity.y) * Mathf.Rad2Deg, s.yaw));
        }

        private static void Wire()
        {
            VehicleCommand c = new VehicleCommand(7, 0.02f, 1f, 0f, 0f, true, true, GearShift.Gear9, GearMode.Manual, 0.5f);
            Check(c.IsValid && c.Handbrake && c.Direct && c.Mode == GearMode.Manual && c.Shift == GearShift.Gear9 && Mathf.Abs(c.Clutch - 0.5f) < 0.01f, "the lever and the clutch travel in a command");
            Check(!new VehicleCommand(7, 0.02f, 1f, 0f, 0f, false, false, (GearShift)16).IsValid && !new VehicleCommand(7, 0.02f, 1f, 0f, 0f, false, false, GearShift.None, (GearMode)3).IsValid,
                "unknown lever positions are refused");
            VehicleSimulator own = Sim("lindro_sedan");
            VehicleSimulator server = Sim("lindro_sedan");
            VehiclePredictor predictor = new VehiclePredictor(own, Standing(), 0);
            VehicleAuthority authority = new VehicleAuthority(server, Standing());
            // A press in a frame much shorter than a command must not get lost, and must not count twice.
            for (int i = 0; i < 400; i++)
            {
                predictor.Advance(0.005f, new DrivingInput { throttle = 0.4f, mode = GearMode.Sequential, shift = i == 101 ? GearShift.Drive : i == 250 ? GearShift.Up : GearShift.None });
            }
            for (uint i = 1; i <= predictor.Newest; i++)
            {
                authority.Elapse(0.02f, true);
                authority.Handle(predictor.Get(i));
            }
            Check(predictor.Current.gear == 2 && authority.State.gear == 2 && authority.Refused == 0, "a press between two commands counts once, on the server too");
            VehicleSnapshot shown = VehicleSnapshot.From(authority.State, authority.Last, 0f, 0.5f);
            VehicleSnapshot other = new VehicleOtherState(1d, shown, 0).Snapshot;
            Check(shown.GearLetter == '2' && other.GearLetter == '2' && Mathf.Abs(other.load - 0.5f) < 0.01f, "others see the gear and how hard the engine works");
            authority.Park();
            Check(VehicleSnapshot.From(authority.State, authority.Last, 0f, 0f).GearLetter == 'P', "without a driver the car is in P");
        }
    }
}
