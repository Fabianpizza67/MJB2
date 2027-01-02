using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The wheels of one axle turn at a speed of their own. The engine and the brakes work on the wheel, the road works back with what the tyre
    /// can give, and the difference makes the wheel spin up or lock. ABS lets go of the brake and traction control takes throttle away just
    /// before that happens.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        private const int Tries = 10;
        /// <summary>Of the corner ABS and traction control keep at least this much.</summary>
        private const float KeepsSide = 0.85f;
        /// <summary>Traction control works a little under the best grip, so the car stays quiet.</summary>
        private const float TractionShare = 0.9f;
        /// <summary>From this share of the best slip a tyre rubs instead of rolling, and wears.</summary>
        private const float RubsFrom = 1.05f;

        /// <summary>The two wheels of an axle for one step.</summary>
        private struct Wheel
        {
            /// <summary>Speed of the ground past the tyre, in the direction it points and sideways (m/s).</summary>
            public float along;
            public float across;
            /// <summary>The most the tyres can hold sideways, newton.</summary>
            public float grip;
            /// <summary>Slip angle of the best grip, radians.</summary>
            public float peak;
            public float drive;
            public float brake;
            public float handbrake;
            /// <summary>How much more than <see cref="grip"/> the tyres can pull with.</summary>
            public float pullGrip;

            public float forceAlong;
            public float forceAcross;
            /// <summary>Slip in every direction together, as a share of the best (above 1 it slides).</summary>
            public float slip;
            /// <summary>0..1 how far the wheel is from rolling along while braking.</summary>
            public float locked;
            /// <summary>Metres of rubber per second that are rubbed off on the road.</summary>
            public float slid;
            public float Use => Mathf.Sqrt(forceAlong * forceAlong + forceAcross * forceAcross) / Mathf.Max(1f, grip);
        }

        /// <summary>Metres the tyres slid instead of rolled in the last step, per axle (wear).</summary>
        public float WearFront { get; private set; }
        public float WearRear { get; private set; }

        /// <summary>The driving aids worked in the last step, or are switched off by the driver (for the small lamps).</summary>
        public bool AbsActive { get; private set; }
        public bool TractionActive { get; private set; }
        public bool AidsOff { get; private set; }

        /// <summary>Which aids this car has now: those of the car itself, or of an easy handling level; the driver of some cars can switch them off.</summary>
        private void AidsOf(in VehicleCommand c, out bool abs, out bool traction)
        {
            AidsOff = c.AidsOff && Tuning.aidsSwitch;
            abs = Tuning.abs && !AidsOff;
            traction = Tuning.tractionControl && !AidsOff;
        }

        /// <summary>Moves the wheel speed of an axle on and works out what its tyres do. <paramref name="spin"/>: how much faster than the road the wheel turns.</summary>
        private void Turn(ref Wheel w, ref float spin, float driven, bool abs, bool traction, float dt)
        {
            VehicleTuning t = Tuning;
            float speed = Mathf.Max(Mathf.Abs(w.along), SlipSpeedFloor);
            float unit = speed * t.peakLong;
            float sideSlip = Mathf.Abs(Mathf.Atan2(w.across, speed)) / w.peak;
            float way = w.along >= 0f ? 1f : -1f;
            float mass = t.wheelMass + ((ownClutch || dragged) && !clutchClosed ? 0f : driven * GearedMass());
            float turning = w.along + spin;
            float brakeWay = turning > 0.001f ? 1f : turning < -0.001f ? -1f : way;
            float brake = w.brake + w.handbrake;

            float before = spin;
            spin = Solve(w, before, unit, sideSlip, w.drive - brakeWay * brake, dt / mass);
            if (brake > 0f && (w.along + spin) * brakeWay <= 0f && Mathf.Abs(w.drive) <= brake)
            {
                // A brake stops a wheel, it never turns it the other way.
                spin = -w.along;
            }

            // The aids keep the tyre where it grips best, and leave room for the corner.
            float room = Mathf.Sqrt(1f - Mathf.Pow(Mathf.Min(sideSlip, KeepsSide), 2f));
            if (abs && w.handbrake <= 0f && w.brake > 0f && spin * way < -unit * room)
            {
                spin = -way * unit * room;
                AbsActive |= speed > SlipSpeedFloor;
            }
            if (traction && w.drive != 0f && spin * w.drive > 0f && Mathf.Abs(spin) > unit * room * TractionShare)
            {
                spin = Mathf.Sign(w.drive) * unit * room * TractionShare;
                TractionActive = true;
            }

            float lengthways = spin / unit;
            w.slip = Mathf.Sqrt(lengthways * lengthways + sideSlip * sideSlip);
            w.forceAlong = Along(w, spin, unit, sideSlip);
            float across = w.slip > 0.0001f ? w.grip * Curve(w.slip, t.slideGrip) * sideSlip / w.slip : 0f;
            // The easy levels always leave something for the corner.
            float least = w.grip * Curve(sideSlip, t.slideGrip) * (w.handbrake > 0f ? t.handbrakeGrip : t.leastSide);
            w.forceAcross = -Mathf.Sign(w.across) * Mathf.Max(across, least);
            w.locked = w.along * way > 1f ? Mathf.Clamp01((-spin * way / unit - 1f) / 2f) : 0f;
            w.slid = Mathf.Sqrt(spin * spin + w.across * w.across) * Mathf.Clamp01((w.slip - RubsFrom) / 0.5f);
        }

        /// <summary>What the engine adds to the weight of the driven wheels in this gear (kg at the tread): it has to spin up with them.</summary>
        private float GearedMass()
        {
            VehicleTuning t = Tuning;
            float perMetre = gearRatio / t.wheelRadius;
            return t.electric ? t.wheelMass * 0.5f : t.engineInertia * perMetre * perMetre;
        }

        /// <summary>The force of the tyres along the wheel at a wheel speed.</summary>
        private float Along(in Wheel w, float spin, float unit, float sideSlip)
        {
            VehicleTuning t = Tuning;
            float lengthways = spin / unit;
            float slip = Mathf.Sqrt(lengthways * lengthways + sideSlip * sideSlip);
            if (slip < 0.0001f)
            {
                return 0f;
            }
            bool braking = spin * w.along < 0f;
            float share = Mathf.Abs(lengthways) / slip;
            float most = w.grip * (braking ? t.brakeGrip : w.pullGrip);
            return most * Curve(slip, Mathf.Lerp(t.slideGrip, t.lockGrip, share)) * lengthways / slip;
        }

        /// <summary>
        /// The wheel speed after a step under this force. Worked out with the force of the road at the end of the step, so it never swings, however
        /// light the wheel is.
        /// </summary>
        private float Solve(in Wheel w, float from, float unit, float sideSlip, float force, float perNewton)
        {
            float first = from - from - perNewton * (force - Along(w, from, unit, sideSlip));
            if (Mathf.Abs(first) < 1e-5f)
            {
                return from;
            }
            float a = from;
            float fa = first;
            float b = from - Mathf.Sign(first) * perNewton * (Mathf.Abs(force) + w.grip * Mathf.Max(w.pullGrip, Tuning.brakeGrip));
            float fb = b - from - perNewton * (force - Along(w, b, unit, sideSlip));
            float x = b;
            for (int i = 0; i < Tries && Mathf.Abs(fb - fa) > 1e-7f; i++)
            {
                x = Mathf.Abs(i % 3) == 2 ? (a + b) * 0.5f : b - fb * (b - a) / (fb - fa);
                float fx = x - from - perNewton * (force - Along(w, x, unit, sideSlip));
                if (Mathf.Abs(fx) < 1e-4f)
                {
                    break;
                }
                if (fx * fa > 0f)
                {
                    a = x;
                    fa = fx;
                }
                else
                {
                    b = x;
                    fb = fx;
                }
            }
            return x;
        }
    }
}
