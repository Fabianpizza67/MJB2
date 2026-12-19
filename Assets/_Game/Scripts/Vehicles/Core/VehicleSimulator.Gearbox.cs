using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The engine speed, the automatic gearbox and shifting by hand. The brake pedal only ever brakes: forward and backward are chosen with
    /// the lever (<see cref="GearRules"/>). By hand, the pull depends on the engine speed in the chosen gear; with a clutch pedal the engine
    /// can stall.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        /// <summary>Engine speeds climb and fall in about this many redlines per second while nothing is connected.</summary>
        private const float RevUp = 2.2f;
        private const float RevDown = 1.3f;
        private const float RevConnected = 4f;
        /// <summary>The clutch pulls the engine toward the wheels this fast (redlines per second): slow enough to catch it with the throttle.</summary>
        private const float ClutchBite = 2.6f;
        private const float StallBelow = 0.55f;
        private const float StallGrip = 0.6f;
        private const float CarriesFrom = 0.3f;
        /// <summary>Share of the redline from which the engine gives its full power; below it less and less.</summary>
        private const float FullPowerFrom = 0.5f;
        /// <summary>With an automatic clutch the engine never pulls from lower than this share of the redline.</summary>
        private const float SlippingClutch = 0.24f;
        private const float LimiterFrom = 0.985f;

        /// <summary>What became of the last shift that was asked for (the driver's computer tells the driver).</summary>
        public GearAnswer LastShift { get; private set; }

        /// <summary>0..1: how hard the engine works now (for the sound).</summary>
        public float EngineLoad { get; private set; }

        private float clutchGrip = 1f;

        private bool ByHand(in VehicleCommand c)
        {
            return c.Mode != GearMode.Automatic && Tuning.gears > 1;
        }

        /// <summary>Once per command, before it runs: the lever moves.</summary>
        private void Shift(ref VehicleState s, in VehicleCommand c)
        {
            s.byHand = ByHand(c);
            if (c.Shift != GearShift.None)
            {
                LastShift = GearRules.Apply(ref s, Tuning, c.Shift, c.Mode, c.Clutch, s.ForwardSpeed * 3.6f);
            }
        }

        /// <summary>Throttle and brake as the car feels them, the automatic's own shifts, and the engine speed.</summary>
        private void Gearbox(ref VehicleState s, in VehicleCommand c, float vz, float dt, out float throttle, out float brake)
        {
            VehicleTuning t = Tuning;
            bool running = Condition.power > 0f && !s.stalled;
            throttle = running ? c.Throttle : 0f;
            brake = c.Brake;
            if (Condition.power <= 0f)
            {
                // The server switched the engine off after the stall: the next start is a fresh one.
                s.stalled = false;
            }
            if (s.selector == GearSelector.Park)
            {
                // A pin in the gearbox: nothing turns.
                brake = 1f;
            }
            bool connected = s.selector == GearSelector.Drive || s.selector == GearSelector.Reverse;
            if (s.selector == GearSelector.Drive && s.gear < 1)
            {
                s.gear = 1;
            }
            s.shiftTimer = Mathf.Max(0f, s.shiftTimer - dt);
            if (connected && !s.byHand && s.gear > 0 && t.gears > 1 && s.shiftTimer <= 0f)
            {
                float rpm = t.Rpm(vz, s.gear);
                if (rpm > t.redlineRpm * 0.9f && s.gear < t.gears)
                {
                    s.gear++;
                    s.shiftTimer = t.shiftTime;
                }
                else if (s.gear > 1 && rpm < t.redlineRpm * (throttle > 0.6f ? 0.5f : 0.35f))
                {
                    s.gear--;
                    s.shiftTimer = t.shiftTime * 0.5f;
                }
            }
            bool ownClutch = s.byHand && c.Mode == GearMode.Manual;
            clutchGrip = !connected ? 0f : ownClutch ? Mathf.Clamp01((0.85f - c.Clutch) / 0.7f) : 1f;
            EngineSpeed(ref s, vz, throttle, running, connected, ownClutch, dt);
            EngineLoad = running ? Mathf.Clamp01(throttle * (connected ? Mathf.Lerp(0.25f, 1f, clutchGrip) : 0.25f)) : 0f;
        }

        private void EngineSpeed(ref VehicleState s, float vz, float throttle, bool running, bool connected, bool ownClutch, float dt)
        {
            VehicleTuning t = Tuning;
            if (!running && !t.electric)
            {
                s.rpm = Mathf.MoveTowards(s.rpm, 0f, t.redlineRpm * 2f * dt);
                return;
            }
            float wheels = connected ? t.Rpm(vz, s.gear) : 0f;
            if (t.electric)
            {
                s.rpm = Mathf.MoveTowards(s.rpm, Mathf.Min(wheels, t.redlineRpm), t.redlineRpm * RevConnected * dt);
                return;
            }
            float free = t.idleRpm + throttle * (t.redlineRpm - t.idleRpm);
            if (!connected || ownClutch && clutchGrip < 0.02f)
            {
                s.rpm = Mathf.MoveTowards(s.rpm, free, t.redlineRpm * (free > s.rpm ? RevUp : RevDown) * dt);
                return;
            }
            if (ownClutch)
            {
                // Enough throttle keeps the engine turning while the car gets going; without it, it has to come from the wheels.
                float carried = t.idleRpm * Mathf.Clamp01(throttle / CarriesFrom);
                float toward = Mathf.Min(Mathf.Max(Mathf.Lerp(free, wheels, clutchGrip), carried), t.redlineRpm);
                s.rpm = Mathf.MoveTowards(s.rpm, toward, t.redlineRpm * ClutchBite * Mathf.Lerp(0.4f, 1f, clutchGrip) * dt);
                if (clutchGrip > StallGrip && s.rpm < t.idleRpm * StallBelow)
                {
                    s.stalled = true;
                }
                return;
            }
            float launch = s.gear == 1 || s.gear < 0 ? t.idleRpm + throttle * (t.redlineRpm * 0.45f - t.idleRpm) : t.idleRpm;
            float target = Mathf.Clamp(Mathf.Max(wheels, launch), t.idleRpm, t.redlineRpm);
            s.rpm = Mathf.MoveTowards(s.rpm, target, t.redlineRpm * RevConnected * dt);
        }

        /// <summary>Newton at the wheels, negative backward. Constant power, at most what the tyres can take at very low speed, fading out at the top speed.</summary>
        private float Drive(in VehicleState s, float throttle, float vz, float load)
        {
            VehicleTuning t = Tuning;
            if (Condition.power <= 0f || throttle <= 0f || s.gear == 0 || clutchGrip <= 0f)
            {
                return 0f;
            }
            bool reverse = s.gear < 0;
            float limit = reverse ? VehicleTuning.ReverseTopSpeed : t.topSpeed * Mathf.Clamp01(Condition.topSpeed);
            float along = reverse ? -vz : vz;
            if (along >= limit)
            {
                return 0f;
            }
            float power = throttle * Condition.power * t.power * (s.shiftTimer > 0f ? 0.25f : 1f);
            float pull = throttle * load * MostPull;
            if (s.byHand)
            {
                float revs = Mathf.Max(0f, along) / t.wheelRadius * (reverse ? t.reverseRatio : t.ratios[s.gear]) * (60f / (2f * Mathf.PI)) / t.redlineRpm;
                power *= Mathf.Min(1f, Mathf.Max(revs, SlippingClutch) / FullPowerFrom) * Mathf.Clamp01((1.01f - revs) / (1.01f - LimiterFrom)) * clutchGrip;
                pull *= (reverse ? 1f : t.ratios[s.gear] / t.ratios[1]) * clutchGrip;
            }
            float drive = Mathf.Min(power / Mathf.Max(Mathf.Abs(vz), 4f), pull);
            // Fade out just below the limit so the speed settles instead of bouncing on it.
            drive *= Mathf.Clamp01((limit - along) / 1.5f);
            return reverse ? -drive : drive;
        }

        /// <summary>The engine holds the car back when the throttle is released; by hand more so in a low gear, and not at all without a connection.</summary>
        private float EngineBrake(in VehicleState s, float throttle, float speed)
        {
            VehicleTuning t = Tuning;
            if (throttle >= 0.05f || speed <= 1f || clutchGrip <= 0f)
            {
                return 0f;
            }
            float gear = s.byHand && s.gear > 0 ? Mathf.Clamp(t.ratios[s.gear] / t.ratios[t.gears], 1f, 2.5f) : 1f;
            return t.mass * (t.electric ? 0.9f : 0.6f) * gear * clutchGrip;
        }
    }
}
