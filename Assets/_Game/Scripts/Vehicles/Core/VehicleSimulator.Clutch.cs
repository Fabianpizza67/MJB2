using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The clutch of a car with full manual gears: two plates that rub until they turn equally fast. The engine keeps itself at idle with a part
    /// of its strength, so letting the clutch up slowly in first makes the car creep off without throttle; letting it up at once asks more than
    /// that and the engine dies. A higher gear drags much more on the engine while the car does not roll yet: second takes care, third is hard,
    /// and the highest gears always stall. How much it takes follows from the gear, the weight (cargo and trailer too) and the slope.
    /// Strengths are shares of the engine's best torque.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        /// <summary>What the engine does by itself to stay at idle.</summary>
        private const float IdleTorque = 0.42f;
        /// <summary>What the clutch can pass on with the pedal released: more than the engine has.</summary>
        private const float ClutchHolds = 1.5f;
        /// <summary>The engine's own drag above the speed the throttle asks for.</summary>
        private const float EngineDrag = 0.3f;
        private const float StallBelow = 0.55f;
        private const float StallGrip = 0.05f;
        /// <summary>The pedal bites between these two, so the first and the last bit of its way do nothing.</summary>
        private const float BiteStarts = 0.85f;
        private const float BiteWay = 0.7f;
        private const float RpmPerRadian = 60f / (2f * Mathf.PI);
        /// <summary>Below this share of the weight the clutch does not get a car going.</summary>
        private const float Budges = 0.004f;
        /// <summary>How much harder a gear drags on the engine while driving off: first gear's ratio through this one's, to this power.</summary>
        private const float DragPower = 2f;
        /// <summary>The clutch counts as closed when both sides turn this alike (share of the redline).</summary>
        private const float ClosedWithin = 0.008f;

        /// <summary>Newton at the wheels through the clutch, in the direction of the gear; negative when the wheels drag the engine along.</summary>
        private float clutchForce;
        private bool ownClutch;
        /// <summary>The plates turn as one: the engine has to spin up with the wheels.</summary>
        private bool clutchClosed;

        /// <summary>0 = pedal down, nothing passes; 1 = pedal up.</summary>
        public static float Grip(float pedal)
        {
            return Mathf.Clamp01((BiteStarts - pedal) / BiteWay);
        }

        /// <summary>1 in first and reverse or once the wheels keep up with an idling engine; more in a higher gear while driving off.</summary>
        private float GearDrag(float ratio, float wheelsRpm)
        {
            VehicleTuning t = Tuning;
            float drag = Mathf.Pow(Mathf.Max(1f, t.ratios[1] / ratio), DragPower);
            return Mathf.Lerp(drag, 1f, Mathf.Clamp01(wheelsRpm / t.idleRpm));
        }

        /// <summary>
        /// One step of engine, clutch and wheels. While the plates rub they pass on what the pedal lets them; once both sides turn equally fast
        /// the clutch is closed and the engine turns as one with the wheels. Works out the engine speed and what reaches the wheels, and lets
        /// the engine die.
        /// </summary>
        private void Clutch(ref VehicleState s, float wheels, float ratio, float throttle, float dt)
        {
            VehicleTuning t = Tuning;
            float free = t.idleRpm + throttle * (t.redlineRpm - t.idleRpm);
            float band = t.redlineRpm * 0.04f;
            float atWheels = t.torque * Condition.power * ratio / t.wheelRadius;
            float drag = GearDrag(ratio, wheels);
            float most = ClutchHolds * clutchGrip * clutchGrip;
            float idle = IdleTorque * Mathf.Clamp01((t.idleRpm - s.rpm) / (t.idleRpm * 0.1f));
            float engine = Mathf.Min(1f, idle + throttle * EnginePull(s.rpm, s.rpm));
            float held = EngineDrag * Mathf.Clamp01((s.rpm - free) / band);

            clutchClosed = Mathf.Abs(s.rpm - wheels) < t.redlineRpm * ClosedWithin && most > engine;
            if (clutchClosed)
            {
                // With the wheels behind it the throttle gives strength instead of asking for an engine speed.
                float gives = engine - held * (1f - throttle);
                clutchForce = gives * atWheels / (gives > 0f ? drag : 1f);
                s.rpm = Mathf.Clamp(wheels, 0f, t.redlineRpm * 1.02f);
            }
            else
            {
                engine = Mathf.Min(1f, idle + throttle * Mathf.Clamp01((free - s.rpm) / band) * EnginePull(s.rpm, s.rpm)) - held;
                // How fast one share of torque changes the speed of the engine, and of the wheels as the engine sees them.
                float spin = t.redlineRpm * RevUp;
                float roll = atWheels / Moved(s) / t.wheelRadius * ratio * RpmPerRadian;
                float needed = (s.rpm - wheels) / dt + engine * spin;
                float passed = Mathf.Clamp(needed / (needed > 0f ? spin * drag + roll : spin + roll), -most, most);
                s.rpm = Mathf.Clamp(s.rpm + (engine - passed * (passed > 0f ? drag : 1f)) * spin * dt, 0f, t.redlineRpm * 1.02f);
                clutchForce = passed * atWheels;
            }
            // Wheels that roll fast enough turn a slow engine over instead of killing it.
            if (clutchGrip > StallGrip && Mathf.Max(s.rpm, wheels) < t.idleRpm * StallBelow)
            {
                s.stalled = true;
                clutchForce = 0f;
            }
        }

        /// <summary>What the clutch has to get moving: the whole car, or only its wheels once those spin on the road.</summary>
        private float Moved(in VehicleState s)
        {
            VehicleTuning t = Tuning;
            float all = t.mass + Rig.load + (Rig.coupled ? Rig.trailerMass : 0f);
            float spinning = Mathf.Abs(DrivenSpin(s)) / (Mathf.Max(Mathf.Abs(s.ForwardSpeed), SlipSpeedFloor) * t.peakLong) - 1f;
            return Mathf.Lerp(all, t.wheelMass, Mathf.Clamp01(spinning));
        }

        /// <summary>The clutch pulls hard enough to get the car going, also without throttle.</summary>
        private bool ClutchPulls => clutchForce > Tuning.mass * VehicleTuning.Gravity * Budges;
    }
}
