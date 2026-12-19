using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Tyre forces. Side force grows with the slip angle to a peak and then falls off gently, so a slide announces itself and can be
    /// caught. Braking and driving share the same grip (friction circle) without sudden steps. Load moves forward, back and
    /// sideways with the forces, and fast cars are pressed down by the air.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        private const float SlipSpeedFloor = 3f;
        private const float MinAxleShare = 0.15f;
        /// <summary>Steepness of the grip curve at zero slip, in peak grip per peak slip angle.</summary>
        public const float CurveStart = 1.5f;
        private const float FallOff = 0.8f;
        /// <summary>Grip an axle loses when all its weight is on one wheel.</summary>
        private const float SideLoadLoss = 0.12f;
        private const float MaxSideLoad = 0.95f;
        /// <summary>Without ABS the front brakes get a little more than their share, so they lock first and the car stays straight; a fully
        /// pressed pedal asks a little more than the tyres can give.</summary>
        private const float FrontBrakeBias = 1.12f;
        private const float StampedPedal = 1.1f;
        private const float PedalReleased = 0.15f;
        /// <summary>Strongest pull of any engine in first gear, in g: half throttle then asks half the grip instead of spinning a strong car's wheels.</summary>
        private const float MostPull = 1.15f;
        private const float DownforceRear = 0.55f;
        /// <summary>Share of the side grip ABS and traction control keep free, and the least that is left without them.</summary>
        private const float KeepSide = 0.8f;
        private const float LeastSide = 0.5f;
        private const float LeastSideLocked = 0.42f;
        private const float LeastSideSpinning = 0.62f;
        /// <summary>How far past the grip a wheel must be asked before it is fully locked or spinning.</summary>
        private const float LockRange = 0.35f;
        private const float SpinRange = 2.5f;

        private float muFront = 1f;
        private float muRear = 1f;

        /// <summary>When true the numbers per tyre below are worked out too (telemetry and force feedback of the own car).</summary>
        public bool Detailed { get; set; }

        /// <summary>Per tyre (front left, front right, rear left, rear right): slip angle in degrees and load in newton.</summary>
        public readonly float[] TyreSlipDeg = new float[4];
        public readonly float[] TyreLoad = new float[4];

        /// <summary>Per axle (front, rear): grip of the road and tyre, used share of it (1 = all) and slip as a share of the best slip angle.</summary>
        public readonly float[] AxleGrip = new float[2];
        public readonly float[] AxleUse = new float[2];
        public readonly float[] AxleSlip = new float[2];

        /// <summary>The turning force the front tyres give back to the steering wheel, about -1..1, positive = pushes it to the right. Weaker past the peak.</summary>
        public float AlignTorque { get; private set; }

        /// <summary>Surface under a wheel, or -1 in the air.</summary>
        public int SurfaceUnder(int wheel)
        {
            return groundHit[wheel] ? groundSurface[wheel] : -1;
        }

        /// <summary>Height of the ground under a wheel (only when <see cref="SurfaceUnder"/> is not -1).</summary>
        public float GroundUnder(int wheel)
        {
            return groundY[wheel];
        }

        /// <summary>Grip per axle as the average under its wheels, so one wheel on the grass is half as bad as two.</summary>
        private void GripUnderWheels(int surface)
        {
            muFront = AxleMu(0, surface) * Tuning.frontBalance;
            muRear = AxleMu(2, surface) * Tuning.rearBalance;
        }

        private float AxleMu(int first, int fallback)
        {
            int left = groundHit[first] ? groundSurface[first] : fallback;
            int rightSide = groundHit[first + 1] ? groundSurface[first + 1] : fallback;
            float grip = Tuning.SurfaceGrip(left, Wetness);
            return Tuning.grip * (left == rightSide ? grip : (grip + Tuning.SurfaceGrip(rightSide, Wetness)) * 0.5f);
        }

        /// <summary>Side force as a share of the peak for a slip angle as a share of the best one.</summary>
        public static float Curve(float slip, float slideGrip)
        {
            if (slip <= 1f)
            {
                return slip * (CurveStart - 0.5f * slip * slip);
            }
            float past = (slip - 1f) * FallOff;
            return slideGrip + (1f - slideGrip) / (1f + past * past);
        }

        /// <summary>Forces of both axles in the car's frame (forward, right) and the turning moment around the centre of mass.</summary>
        private void Tyres(ref VehicleState s, in VehicleCommand c, float vz, float vx, float throttle, float brake, float dt,
            out float fLong, out float fLat, out float torque)
        {
            VehicleTuning t = Tuning;
            float speedAbs = Mathf.Abs(vz);
            float weight = t.mass * VehicleTuning.Gravity;
            float down = t.downforceK * vz * vz;
            // The extra strong brakes do not lift the rear more than ordinary ones would: braking into a corner stays as calm as it was.
            float moved = s.accelForward < 0f ? s.accelForward / Mathf.Max(1f, t.brakeGrip) : s.accelForward;
            float shift = t.mass * moved * t.cgHeight / t.wheelbase * t.weightTransfer;
            float nFront = Mathf.Clamp(weight * t.b / t.wheelbase - shift, weight * MinAxleShare, weight * (1f - MinAxleShare));
            float nRear = weight - nFront + down * DownforceRear;
            nFront += down * (1f - DownforceRear);
            float total = nFront + nRear;
            float side = Mathf.Min(MaxSideLoad, Mathf.Abs(s.accelSide) * t.mass * t.cgHeight / (t.halfTrack * total) * t.weightTransfer);
            float sideLoss = 1f - SideLoadLoss * side * side;
            float limFront = muFront * nFront * sideLoss;
            float limRear = muRear * nRear * sideLoss;

            // Slip angles: where the tyres point against where they go.
            float delta = s.steer * t.maxSteer;
            float cosD = Mathf.Cos(delta);
            float sinD = Mathf.Sin(delta);
            float vxFront = vx + t.a * s.yawRate;
            float vxRear = vx - t.b * s.yawRate;
            float alphaFront = Mathf.Atan2(vxFront * cosD - vz * sinD, Mathf.Max(Mathf.Abs(vxFront * sinD + vz * cosD), SlipSpeedFloor));
            float alphaRear = Mathf.Atan2(vxRear, Mathf.Max(speedAbs, SlipSpeedFloor));
            float slipFront = Mathf.Abs(alphaFront) / t.peakFront;
            float slipRear = Mathf.Abs(alphaRear) / t.peakRear;

            float drive = Drive(s, throttle, vz, total);

            // Brakes and engine braking only ever slow the car down, never push it the other way within a step. The front and rear brakes
            // follow the load, with a little more on the front: without ABS the front locks first and the car stays straight.
            float direction = vz >= 0f ? 1f : -1f;
            float stopForce = t.mass * speedAbs / dt;
            bool abs = t.abs && s.lockSeconds >= t.lockSeconds;
            float brakeTotal = Mathf.Min(brake * t.brakeDecel * t.mass * (1f + down / weight) * (abs ? 1f : StampedPedal), stopForce);
            float handbrake = c.Handbrake ? Mathf.Min(weight * 0.7f, stopForce) : 0f;
            float engineBrake = throttle < 0.05f && speedAbs > 1f ? Mathf.Min(t.mass * (t.electric ? 0.9f : 0.6f), stopForce) : 0f;
            float frontShare = Mathf.Min(0.95f, limFront / (limFront + limRear) * (abs ? 1f : FrontBrakeBias));
            float fxFront = drive * t.frontDrive - direction * (brakeTotal * frontShare + engineBrake * t.frontDrive);
            float fxRear = drive * (1f - t.frontDrive) - direction * (brakeTotal * (1f - frontShare) + handbrake + engineBrake * (1f - t.frontDrive));

            float curveFront = Curve(slipFront, t.slideGrip);
            float curveRear = Curve(slipRear, t.slideGrip);
            float slideFront = Share(ref fxFront, limFront, drive * t.frontDrive, abs, curveFront, out float latFront);
            float slideRear = Share(ref fxRear, limRear, drive * (1f - t.frontDrive), abs, curveRear, out float latRear);
            if (brake < PedalReleased || speedAbs < 1f)
            {
                s.lockSeconds = 0f;
            }
            else if (direction * (fxFront + fxRear) < 0f && Mathf.Max(slideFront, slideRear) > 0.2f)
            {
                s.lockSeconds += dt;
            }
            if (c.Handbrake && speedAbs > 0.5f)
            {
                latRear = Mathf.Min(latRear, limRear * t.handbrakeGrip);
                slideRear = 1f;
            }
            float fyFront = -Mathf.Sign(alphaFront) * curveFront * latFront;
            float fyRear = -Mathf.Sign(alphaRear) * curveRear * latRear;

            if (s.velocity.sqrMagnitude > 9f)
            {
                float slip = Mathf.Max(Mathf.Max(slipFront, slipRear) - 1f, Mathf.Max(slideFront, slideRear));
                TyreSlip = Mathf.Max(TyreSlip, Mathf.Clamp01(slip));
            }

            fLong = fxFront * cosD - fyFront * sinD + fxRear;
            fLat = fxFront * sinD + fyFront * cosD + fyRear;
            fLong -= t.dragK * vz * speedAbs + t.rolling * Mathf.Clamp(vz, -1f, 1f);
            fLat -= t.dragK * 2f * vx * Mathf.Abs(vx);
            torque = t.a * (fxFront * sinD + fyFront * cosD) - t.b * fyRear;

            EnergyUsed += Mathf.Max(0f, drive * vz) * dt;
            EnergyRecovered += (brakeTotal * 0.35f + engineBrake) * speedAbs * dt;
            if (Detailed)
            {
                AxleUse[0] = Mathf.Sqrt(fxFront * fxFront + fyFront * fyFront) / limFront;
                AxleUse[1] = Mathf.Sqrt(fxRear * fxRear + fyRear * fyRear) / limRear;
                AxleSlip[0] = slipFront;
                AxleSlip[1] = slipRear;
                // The trail of a real tyre shrinks as it starts to slide: the wheel goes light just before the front lets go.
                float trail = Mathf.Lerp(1f, 0.2f, slipFront / 1.3f) * (1f - 0.7f * slideFront);
                AlignTorque = Mathf.Clamp(-fyFront / (weight * 0.5f) * trail * 1.6f, -1.5f, 1.5f);
                Details(s, vz, vx, delta, nFront, nRear, side * Mathf.Sign(s.accelSide));
            }
        }

        /// <summary>Engine: constant power, at most what the tyres can take at very low speed, fading out at the top speed.</summary>
        private float Drive(in VehicleState s, float throttle, float vz, float load)
        {
            VehicleTuning t = Tuning;
            if (Condition.power <= 0f || throttle <= 0f)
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
            float cut = s.shiftTimer > 0f ? 0.25f : 1f;
            float drive = Mathf.Min(throttle * Condition.power * cut * t.power / Mathf.Max(Mathf.Abs(vz), 4f), throttle * load * MostPull);
            // Fade out just below the limit so the speed settles instead of bouncing on it.
            drive *= Mathf.Clamp01((limit - along) / 1.5f);
            return reverse ? -drive : drive;
        }

        /// <summary>
        /// Divides an axle's grip between braking or driving and cornering. With ABS or traction control the force stays low enough to keep
        /// steering; without, asking too much locks or spins the wheels, more and more instead of all at once. Returns 0..1 how far they do.
        /// </summary>
        private float Share(ref float force, float limit, float drive, bool abs, float sideUse, out float side)
        {
            VehicleTuning t = Tuning;
            float wanted = Mathf.Abs(force);
            bool braking = drive == 0f || force * drive < 0f;
            float sideLimit = limit;
            // Tyres hold better lengthways while braking than they do in a corner: that is what makes these brakes strong.
            limit *= braking ? t.brakeGrip : 1f;
            if (braking ? abs : t.tractionControl)
            {
                float keep = KeepSide * sideUse;
                float most = limit * Mathf.Sqrt(1f - keep * keep);
                force = Mathf.Sign(force) * Mathf.Min(wanted, most);
            }
            float over = wanted / limit - 1f;
            float sliding = 0f;
            if (Mathf.Abs(force) > limit)
            {
                sliding = Mathf.Clamp01(over / (braking ? LockRange : SpinRange));
                force = Mathf.Sign(force) * limit * Mathf.Lerp(1f, braking ? t.lockGrip : t.slideGrip, sliding);
            }
            float share = force / limit;
            side = sideLimit * Mathf.Max(Mathf.Sqrt(Mathf.Max(0f, 1f - share * share)), Mathf.Lerp(LeastSide, braking ? LeastSideLocked : LeastSideSpinning, sliding));
            return sliding;
        }

        private void Details(in VehicleState s, float vz, float vx, float delta, float nFront, float nRear, float side)
        {
            VehicleTuning t = Tuning;
            AxleGrip[0] = muFront;
            AxleGrip[1] = muRear;
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float sign = (i & 1) == 0 ? -1f : 1f;
                float along = vz - sign * t.halfTrack * s.yawRate;
                float across = vx + (front ? t.a : -t.b) * s.yawRate;
                float angle = Mathf.Atan2(across, Mathf.Max(Mathf.Abs(along), SlipSpeedFloor)) - (front && vz >= 0f ? delta : 0f);
                TyreSlipDeg[i] = angle * Mathf.Rad2Deg;
                // Cornering to the right (positive) presses on the left wheels.
                TyreLoad[i] = (front ? nFront : nRear) * 0.5f * (1f - sign * side);
            }
        }
    }
}
