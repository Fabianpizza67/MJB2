using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The engine, the automatic gearbox and shifting by hand. The brake pedal only ever brakes: forward and backward are chosen with
    /// the lever (<see cref="GearRules"/>). What the engine gives depends on its speed (<see cref="EngineCurve"/>) and the gear; with a clutch
    /// pedal it can stall. The engine turns with the driven wheels, so wheels that spin make it rev.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        /// <summary>Engine speeds climb and fall in about this many redlines per second while nothing is connected.</summary>
        public const float RevUp = 2.2f;
        private const float RevDown = 1.3f;
        private const float RevConnected = 4f;
        /// <summary>An automatic, and a clutch that works by itself, lets the engine rev to this share of the redline when driving off.</summary>
        private const float LaunchRevs = 0.45f;
        private const float LimiterFrom = 0.985f;
        /// <summary>The oil in an automatic gearbox makes the engine this much stronger from a standstill, until the wheels nearly keep up.</summary>
        private const float ConverterGain = 2f;
        private const float ConverterClosed = 0.85f;
        /// <summary>An engine that turns too slowly for its gear shakes and loses up to this share of what it has.</summary>
        private const float StrugglesLoss = 0.65f;
        private const float StrugglesFrom = 1.9f;
        private const float StrugglesFromDiesel = 1.7f;
        private const float StrugglesMost = 0.8f;

        /// <summary>What became of the last shift that was asked for (the driver's computer tells the driver).</summary>
        public GearAnswer LastShift { get; private set; }

        /// <summary>0..1: how hard the engine works now (for the sound).</summary>
        public float EngineLoad { get; private set; }

        private float clutchGrip = 1f;
        /// <summary>Newton at the wheels from the engine, in the direction of the gear. Negative: the clutch lets the wheels drag the engine along.</summary>
        private float enginePull;
        /// <summary>The whole ratio between engine and wheels, 0 without a connection.</summary>
        private float gearRatio;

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

        /// <summary>Throttle and brake as the car feels them, the automatic's own shifts, the engine speed and what the engine gives.</summary>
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
                ShiftsItself(ref s, vz, throttle);
            }
            ownClutch = s.byHand && c.Mode == GearMode.Manual && !t.electric;
            clutchGrip = !connected ? 0f : ownClutch ? Grip(c.Clutch) : 1f;
            clutchForce = 0f;
            clutchClosed = false;
            overRevs = false;
            dragged = false;
            enginePull = 0f;
            EngineSpeed(ref s, vz, throttle, running, connected, dt);
            if (s.stalled)
            {
                throttle = 0f;
                enginePull = 0f;
            }
            EngineLoad = running ? Mathf.Clamp01(throttle * (connected ? Mathf.Lerp(0.25f, 1f, clutchGrip) : 0.25f)) : 0f;
            if (running && s.rpm > t.redlineRpm * OverRevs)
            {
                EngineLoad = Mathf.Max(EngineLoad, OverRevLoad);
            }
        }

        /// <summary>The automatic: the harder the throttle is pressed, the longer it stays in a gear and the sooner it takes a lower one.</summary>
        private static void ShiftsItself(ref VehicleState s, VehicleTuning t, float revs, float throttle)
        {
            if (revs > Mathf.Lerp(0.42f, 0.92f, throttle) && s.gear < t.gears)
            {
                s.gear++;
                s.shiftTimer = t.shiftTime;
            }
            else if (s.gear > 1 && revs < Mathf.Lerp(0.2f, 0.52f, throttle))
            {
                s.gear--;
                s.shiftTimer = t.shiftTime * 0.5f;
            }
        }

        /// <summary>It looks at the road speed, so wheels that spin for a moment do not make it shift up.</summary>
        private void ShiftsItself(ref VehicleState s, float vz, float throttle)
        {
            ShiftsItself(ref s, Tuning, Tuning.Rpm(vz, s.gear) / Tuning.redlineRpm, throttle);
        }

        /// <summary>How much faster the driven wheels turn than the road goes by (m/s).</summary>
        private float DrivenSpin(in VehicleState s)
        {
            return s.spinFront * Tuning.frontDrive + s.spinRear * (1f - Tuning.frontDrive);
        }

        private void EngineSpeed(ref VehicleState s, float vz, float throttle, bool running, bool connected, float dt)
        {
            VehicleTuning t = Tuning;
            gearRatio = 0f;
            if (!running && !t.electric)
            {
                s.rpm = Mathf.MoveTowards(s.rpm, 0f, t.redlineRpm * 2f * dt);
                return;
            }
            bool reverse = s.gear < 0;
            gearRatio = !connected ? 0f : reverse ? t.reverseRatio : t.ratios[Mathf.Clamp(s.gear, 1, t.gears)];
            float turning = vz + DrivenSpin(s);
            if (t.electric)
            {
                float motor = connected ? t.Rpm(turning, s.gear) : 0f;
                s.rpm = Mathf.MoveTowards(s.rpm, Mathf.Min(motor, t.redlineRpm), t.redlineRpm * RevConnected * dt);
                enginePull = connected ? throttle * Condition.power * t.power / Mathf.Max(Mathf.Abs(turning), 4f) : 0f;
                return;
            }
            float free = t.idleRpm + throttle * (t.redlineRpm - t.idleRpm);
            if (!connected || ownClutch && clutchGrip <= 0f)
            {
                s.rpm = Mathf.MoveTowards(s.rpm, free, t.redlineRpm * (free > s.rpm ? RevUp : RevDown * Mathf.Max(1f, 4f * s.rpm / t.redlineRpm - 3f)) * dt);
                return;
            }
            float ratio = gearRatio;
            float wheels = (reverse ? -turning : turning) / t.wheelRadius * ratio * RpmPerRadian;
            // The speed of the road counts, not of the wheels: those may be skidding just because of this.
            float road = s.byHand && (reverse ? -vz : vz) > 0f ? t.Rpm(vz, s.gear) / t.redlineRpm - OverRevs : 0f;
            overRevs = road > 0f;
            dragged = overRevs && !ownClutch;
            if (ownClutch || dragged)
            {
                Clutch(ref s, wheels, ratio, throttle, dragged ? OwnClutchFirm : Mathf.Lerp(ClutchHolds, ClutchGrabs, road / GrabsFully) * clutchGrip * clutchGrip, dt);
                enginePull = clutchForce;
                return;
            }
            // By itself: oil in an automatic, a clutch that a computer works when the driver only picks the gears. A gear that is too high for
            // driving off gets little of the engine: it crawls until the wheels keep up, but never stalls.
            float drag = s.byHand ? GearDrag(ratio, wheels) : 1f;
            float launch = t.idleRpm + throttle * (t.redlineRpm * LaunchRevs - t.idleRpm) / Mathf.Sqrt(drag);
            float target = Mathf.Clamp(Mathf.Max(wheels, launch), t.idleRpm, t.redlineRpm);
            s.rpm = Mathf.MoveTowards(s.rpm, target, t.redlineRpm * RevConnected * dt);
            float gain = s.byHand ? 1f / drag : Mathf.Lerp(ConverterGain, 1f, wheels / (target * ConverterClosed));
            enginePull = throttle * EnginePull(target, s.byHand ? wheels : target) * gain * (s.shiftTimer > 0f ? 0.25f : 1f) * t.torque * Condition.power * ratio / t.wheelRadius;
            if (wheels > t.redlineRpm)
            {
                enginePull *= Mathf.Clamp01((1.02f - wheels / t.redlineRpm) / 0.02f);
            }
        }

        /// <summary>The share of its best torque an engine has at this speed: its curve, the limiter, and the struggling when it turns too slowly.</summary>
        private float EnginePull(float rpm, float wheels)
        {
            VehicleTuning t = Tuning;
            float revs = rpm / t.redlineRpm;
            return EngineCurve.Torque(t.engine, revs) * Mathf.Clamp01((1.01f - revs) / (1.01f - LimiterFrom)) * (1f - StrugglesLoss * Struggles(t, wheels));
        }

        /// <summary>0..1: how much too slowly an engine turns to pull cleanly. The car shakes then (see VehicleNet.Struggle).</summary>
        public static float Struggles(VehicleTuning t, float rpm)
        {
            float from = t.idleRpm * (t.engine == TorqueKind.Diesel ? StrugglesFromDiesel : StrugglesFrom);
            return t.electric ? 0f : Mathf.Clamp01((from - rpm) / (from - t.idleRpm * StrugglesMost));
        }

        /// <summary>Newton at the wheels, negative backward. Fades out at the top speed; never more than the level lets a car pull.</summary>
        private float Drive(in VehicleState s, float throttle, float vz, float load)
        {
            VehicleTuning t = Tuning;
            if (Condition.power <= 0f || s.gear == 0 || clutchGrip <= 0f || enginePull <= 0f)
            {
                return 0f;
            }
            bool reverse = s.gear < 0;
            float limit = reverse ? MostReverse : t.topSpeed * Mathf.Clamp01(Condition.topSpeed);
            float along = reverse ? -vz : vz;
            if (along >= limit)
            {
                return 0f;
            }
            // Fade out just below the limit so the speed settles instead of bouncing on it.
            float drive = Mathf.Min(enginePull, load * t.mostPull * (ownClutch ? 1f : throttle)) * Mathf.Clamp01((limit - along) / 1.5f);
            return reverse ? -drive : drive;
        }

        /// <summary>The engine holds the car back when the throttle is released; by hand more so in a low gear, and not at all without a connection.</summary>
        private float EngineBrake(in VehicleState s, float throttle, float speed)
        {
            VehicleTuning t = Tuning;
            if (ownClutch || dragged)
            {
                // The clutch has worked it out: a low gear at speed holds hard, and can even lock the driven wheels for a moment.
                return Mathf.Max(0f, -enginePull);
            }
            if (throttle >= 0.05f || speed <= 1f || clutchGrip <= 0f)
            {
                return 0f;
            }
            float gear = s.byHand && s.gear > 0 ? Mathf.Clamp(t.ratios[s.gear] / t.ratios[t.gears], 1f, 2.5f) : 1f;
            return t.mass * (t.electric ? 0.9f : 0.6f) * gear;
        }
    }
}
