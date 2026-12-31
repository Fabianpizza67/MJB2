using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The clutch of a car with full manual gears: two plates that rub until they turn equally fast. The engine keeps itself at idle with a part
    /// of its strength, so letting the clutch up slowly makes the car creep off without throttle; letting it up at once asks more than that and
    /// the engine dies. How much it takes follows from the gear, the weight (cargo and trailer too) and the slope, nothing is scripted.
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
        /// <summary>Share of the redline at which an engine has its power: gives the torque from the power.</summary>
        private const float TorqueFrom = 0.7f;
        private const float StallBelow = 0.5f;
        private const float StallGrip = 0.05f;
        /// <summary>The pedal bites between these two, so the first and the last bit of its way do nothing.</summary>
        private const float BiteStarts = 0.85f;
        private const float BiteWay = 0.7f;
        private const float RpmPerRadian = 60f / (2f * Mathf.PI);
        /// <summary>Below this share of the weight the clutch does not get a car going.</summary>
        private const float Budges = 0.004f;

        /// <summary>Newton at the wheels through a rubbing clutch or from the engine's own idling; always in the direction of the gear.</summary>
        private float clutchForce;
        /// <summary>The most the clutch can pass on now, newton at the wheels.</summary>
        private float clutchMost;
        private bool clutchSlips;
        private bool ownClutch;

        /// <summary>0 = pedal down, nothing passes; 1 = pedal up.</summary>
        public static float Grip(float pedal)
        {
            return Mathf.Clamp01((BiteStarts - pedal) / BiteWay);
        }

        /// <summary>One step of engine, clutch and wheels. Works out the engine speed and what reaches the wheels, and lets the engine die.</summary>
        private void Clutch(ref VehicleState s, float vz, float throttle, float dt)
        {
            VehicleTuning t = Tuning;
            bool reverse = s.gear < 0;
            float ratio = reverse ? t.reverseRatio : t.ratios[Mathf.Clamp(s.gear, 1, t.gears)];
            float wheels = (reverse ? -vz : vz) / t.wheelRadius * ratio * RpmPerRadian;
            float free = t.idleRpm + throttle * (t.redlineRpm - t.idleRpm);
            float band = t.redlineRpm * 0.04f;

            float engine = IdleTorque * Mathf.Clamp01((t.idleRpm - s.rpm) / (t.idleRpm * 0.1f)) + throttle * Mathf.Clamp01((free - s.rpm) / band);
            engine = Mathf.Min(1f, engine) - EngineDrag * Mathf.Clamp01((s.rpm - free) / band);

            float torque = t.power * Condition.power / (t.redlineRpm * TorqueFrom / RpmPerRadian);
            float atWheels = torque * ratio / t.wheelRadius;
            float mass = t.mass + Rig.load + (Rig.coupled ? Rig.trailerMass : 0f);
            // How fast one share of torque changes the speed of the engine, and of the wheels as the engine sees them.
            float spin = t.redlineRpm * RevUp;
            float roll = atWheels / mass / t.wheelRadius * ratio * RpmPerRadian;
            float together = ((s.rpm - wheels) / dt + engine * spin) / (spin + roll);
            float most = ClutchHolds * clutchGrip * clutchGrip;
            float passed = Mathf.Clamp(together, -most, most);

            s.rpm = Mathf.Clamp(s.rpm + (engine - passed) * spin * dt, 0f, t.redlineRpm);
            clutchSlips = together > most;
            clutchMost = most * atWheels;
            clutchForce = clutchSlips || s.rpm < t.idleRpm * 1.1f ? Mathf.Max(0f, passed) * atWheels : 0f;
            // Wheels that roll fast enough turn a slow engine over instead of killing it.
            if (clutchGrip > StallGrip && Mathf.Max(s.rpm, wheels) < t.idleRpm * StallBelow)
            {
                s.stalled = true;
                clutchForce = 0f;
            }
        }

        /// <summary>The engine brakes only from above idle: below it, it pushes.</summary>
        private float AboveIdle(in VehicleState s, float speed)
        {
            float idle = Tuning.idleRpm;
            return !ownClutch || s.stalled ? 1f : Mathf.Clamp01((Tuning.Rpm(speed, s.gear) - idle) / (idle * 0.25f));
        }

        /// <summary>The clutch pulls hard enough to get the car going, also without throttle.</summary>
        private bool ClutchPulls => clutchForce > Tuning.mass * VehicleTuning.Gravity * Budges;
    }
}
