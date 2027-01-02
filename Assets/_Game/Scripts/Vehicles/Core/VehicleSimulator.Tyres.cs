using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Tyre forces per axle. A tyre has one amount of grip for everything: what braking or accelerating takes is not there for the corner. Its
    /// force grows with how much it slips, to a peak, and then falls off gently, so a slide announces itself and can be caught. The wheels have
    /// a speed of their own (VehicleSimulator.Wheels.cs): they can spin and lock. Load moves forward, back and sideways with the forces, and
    /// fast cars are pressed down by the air.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        private const float SlipSpeedFloor = 3f;
        private const float MinAxleShare = 0.1f;
        /// <summary>Steepness of the grip curve at zero slip, in peak grip per peak slip angle.</summary>
        public const float CurveStart = 1.5f;
        private const float FallOff = 0.8f;
        /// <summary>Grip an axle loses when all its weight is on one wheel.</summary>
        private const float SideLoadLoss = 0.12f;
        private const float MaxSideLoad = 0.95f;
        /// <summary>Without ABS the front brakes get a little more than their share, so they lock first and the car stays straight; a fully
        /// pressed pedal asks a little more than the tyres can give.</summary>
        private const float FrontBrakeBias = 1.08f;
        private const float StampedPedal = 1.06f;
        private const float PedalReleased = 0.15f;
        private const float DownforceRear = 0.55f;
        /// <summary>The handbrake, as a share of the car's weight, and how much of the load on a vehicle presses on its rear wheels.</summary>
        private const float HandbrakeForce = 0.7f;
        private const float LoadOnRear = 0.6f;

        private float muFront = 1f;
        private float muRear = 1f;

        /// <summary>When true the numbers per tyre below are worked out too (telemetry and force feedback of the own car).</summary>
        public bool Detailed { get; set; }

        /// <summary>Per tyre (front left, front right, rear left, rear right): slip angle in degrees and load in newton.</summary>
        public readonly float[] TyreSlipDeg = new float[4];
        public readonly float[] TyreLoad = new float[4];

        /// <summary>Per axle (front, rear): grip of the road and tyre, used share of it (1 = all) and slip as a share of the best slip.</summary>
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

        /// <summary>Grip per axle as the average under its wheels, so one wheel on the grass is half as bad as two. Worn tyres have less, above all in the wet.</summary>
        private void GripUnderWheels(int surface)
        {
            muFront = AxleMu(0, surface) * Tuning.frontBalance * Tuning.TyreGrip(Condition.wornFront, Wetness);
            muRear = AxleMu(2, surface) * Tuning.rearBalance * Tuning.TyreGrip(Condition.wornRear, Wetness);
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

            // Where the tyres point against where they go.
            float delta = s.steer * t.maxSteer;
            float cosD = Mathf.Cos(delta);
            float sinD = Mathf.Sin(delta);
            float vxFront = vx + t.a * s.yawRate;
            float vxRear = vx - t.b * s.yawRate;
            Wheel front = new Wheel { along = vxFront * sinD + vz * cosD, across = vxFront * cosD - vz * sinD, grip = limFront, peak = t.peakFront };
            Wheel rear = new Wheel { along = vz, across = vxRear, grip = limRear, peak = t.peakRear };

            // The brakes follow the load, with a little more on the front: without ABS the front locks first and the car stays straight.
            AidsOf(c, out bool hasAbs, out bool hasTraction);
            // Both also keep the engine from dragging the wheels into a skid after shifting down; they do not wait for a brake pedal then.
            bool abs = brake < PedalReleased ? hasAbs || hasTraction : hasAbs && s.lockSeconds >= t.lockSeconds;
            float brakeTotal = brake * t.brakeDecel * t.mass * (1f + down / weight) * StampedPedal;
            float frontShare = Mathf.Min(0.95f, limFront / (limFront + limRear) * (hasAbs ? 1f : FrontBrakeBias));
            float engineBrake = EngineBrake(s, throttle, speedAbs);
            float drive = Drive(s, throttle, vz, total);
            front.drive = drive * t.frontDrive;
            front.brake = brakeTotal * frontShare + engineBrake * t.frontDrive;
            rear.drive = drive * (1f - t.frontDrive);
            rear.brake = brakeTotal * (1f - frontShare) + engineBrake * (1f - t.frontDrive);
            rear.handbrake = c.Handbrake ? weight * HandbrakeForce : 0f;
            // What lies on the vehicle or on its plate gives the driven rear wheels more to hold on to.
            front.pullGrip = 1f;
            rear.pullGrip = 1f + muRear * VehicleTuning.Gravity * ((Rig.coupled ? Rig.OnPin : 0f) + Rig.load * LoadOnRear) / limRear;

            Turn(ref front, ref s.spinFront, t.frontDrive, abs, hasTraction, dt);
            Turn(ref rear, ref s.spinRear, 1f - t.frontDrive, abs, hasTraction, dt);

            if (brake < PedalReleased || speedAbs < 1f)
            {
                s.lockSeconds = 0f;
            }
            else if (Mathf.Max(front.locked, rear.locked) > 0.2f)
            {
                s.lockSeconds += dt;
            }
            if (s.velocity.sqrMagnitude > 9f || Mathf.Max(s.spinFront, s.spinRear) > 2f)
            {
                TyreSlip = Mathf.Max(TyreSlip, Mathf.Clamp01(Mathf.Max(front.slip, rear.slip) - 1f));
            }
            // A wet or loose road rubs off less than dry asphalt.
            if (!overRevs || brake >= PedalReleased || c.Handbrake)
            {
                // A skid from shifting down too far costs nothing: no damage, and no tyres either.
                WearFront += front.slid * Mathf.Min(1f, muFront / t.grip) * dt;
                WearRear += rear.slid * Mathf.Min(1f, muRear / t.grip) * dt;
            }

            fLong = front.forceAlong * cosD - front.forceAcross * sinD + rear.forceAlong;
            fLat = front.forceAlong * sinD + front.forceAcross * cosD + rear.forceAcross;
            fLong -= t.dragK * vz * speedAbs + t.rolling * Mathf.Clamp(vz, -1f, 1f);
            fLat -= t.dragK * 2f * vx * Mathf.Abs(vx);
            torque = t.a * (front.forceAlong * sinD + front.forceAcross * cosD) - t.b * rear.forceAcross;

            EnergyUsed += Mathf.Max(0f, drive * (vz + DrivenSpin(s))) * dt;
            EnergyRecovered += (Mathf.Min(brakeTotal, limFront + limRear) * 0.35f + (overRevs ? 0f : engineBrake)) * speedAbs * dt;
            if (Detailed)
            {
                AxleUse[0] = front.Use;
                AxleUse[1] = rear.Use;
                AxleSlip[0] = front.slip;
                AxleSlip[1] = rear.slip;
                // The trail of a real tyre shrinks as it starts to slide: the wheel goes light just before the front lets go.
                float trail = Mathf.Lerp(1f, 0.2f, front.slip / 1.3f) * (1f - 0.7f * front.locked);
                AlignTorque = Mathf.Clamp(-front.forceAcross / (weight * 0.5f) * trail * 1.6f, -1.5f, 1.5f);
                Details(s, vz, vx, delta, nFront, nRear, side * Mathf.Sign(s.accelSide));
            }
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
