using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Tyre forces, stability help, standing still and speed limits.</summary>
    public sealed partial class VehicleSimulator
    {
        private const float SlipSpeedFloor = 3f;
        private const float MinAxleShare = 0.15f;

        /// <summary>Forces of both axles in the car's frame (forward, right) and the turning moment around the centre of mass.</summary>
        private void Tyres(ref VehicleState s, in VehicleCommand c, float vz, float vx, float throttle, float brake, int surface, float dt,
            out float fLong, out float fLat, out float torque)
        {
            VehicleTuning t = Tuning;
            float mu = t.grip * t.SurfaceGrip(surface, Wetness);
            float total = t.mass * VehicleTuning.Gravity;
            float shift = t.mass * s.accelForward * t.cgHeight / t.wheelbase * t.weightTransfer;
            float nFront = Mathf.Clamp(total * t.b / t.wheelbase - shift, total * MinAxleShare, total * (1f - MinAxleShare));
            float nRear = total - nFront;
            float delta = s.steer * t.maxSteer;
            float cosD = Mathf.Cos(delta);
            float sinD = Mathf.Sin(delta);
            bool reverse = s.gear < 0;
            float speedAbs = Mathf.Abs(vz);

            // Engine: constant power, at most what the tyres can take at very low speed.
            float drive = 0f;
            if (Condition.power > 0f && throttle > 0f)
            {
                float limit = reverse ? VehicleTuning.ReverseTopSpeed : t.topSpeed * Mathf.Clamp01(Condition.topSpeed);
                float along = reverse ? -vz : vz;
                if (along < limit)
                {
                    float cut = s.shiftTimer > 0f ? 0.25f : 1f;
                    drive = throttle * Condition.power * cut * t.power / Mathf.Max(speedAbs, 4f);
                    drive = Mathf.Min(drive, total * 1.6f);
                    // Fade out just below the limit so the speed settles instead of bouncing on it.
                    drive *= Mathf.Clamp01((limit - along) / 1.5f);
                }
                if (reverse)
                {
                    drive = -drive;
                }
            }

            // Brakes and engine braking only ever slow the car down, never push it the other way within a step.
            float direction = vz >= 0f ? 1f : -1f;
            float stopForce = t.mass * speedAbs / dt;
            float brakeTotal = Mathf.Min(brake * t.brakeForce, stopForce);
            float handbrake = c.Handbrake ? Mathf.Min(total * 0.7f, stopForce) : 0f;
            float engineBrake = throttle < 0.05f && speedAbs > 1f ? Mathf.Min(t.mass * (t.electric ? 0.9f : 0.6f), stopForce) : 0f;

            float fxFront = drive * t.frontDrive - direction * (brakeTotal * 0.65f + engineBrake * t.frontDrive);
            float fxRear = drive * (1f - t.frontDrive) - direction * (brakeTotal * 0.35f + handbrake + engineBrake * (1f - t.frontDrive));
            float limFront = mu * nFront;
            float limRear = mu * nRear;
            bool frontSlide = Limit(ref fxFront, limFront, drive);
            bool rearSlide = Limit(ref fxRear, limRear, drive);
            bool rearLocked = c.Handbrake && speedAbs > 0.5f;

            // Side forces from the slip angles; less is left when the tyre already brakes or drives hard (friction circle).
            float vxFront = vx + t.a * s.yawRate;
            float vxRear = vx - t.b * s.yawRate;
            float latFront = vxFront * cosD - vz * sinD;
            float longFront = vxFront * sinD + vz * cosD;
            float alphaFront = Mathf.Atan2(latFront, Mathf.Max(Mathf.Abs(longFront), SlipSpeedFloor));
            float alphaRear = Mathf.Atan2(vxRear, Mathf.Max(speedAbs, SlipSpeedFloor));
            float stiffFront = t.cornering * nFront;
            float stiffRear = t.cornering * nRear;
            float latLimFront = Mathf.Sqrt(Mathf.Max(0f, limFront * limFront - fxFront * fxFront)) * (frontSlide ? 0.45f : 1f);
            float latLimRear = Mathf.Sqrt(Mathf.Max(0f, limRear * limRear - fxRear * fxRear));
            if (rearLocked)
            {
                latLimRear = Mathf.Min(latLimRear, limRear * t.handbrakeGrip);
            }
            else if (rearSlide)
            {
                latLimRear *= 0.55f;
            }
            float fyFront = Mathf.Clamp(-stiffFront * alphaFront, -latLimFront, latLimFront);
            float fyRear = Mathf.Clamp(-stiffRear * alphaRear, -latLimRear, latLimRear);

            if (s.velocity.sqrMagnitude > 9f)
            {
                float over = Mathf.Max(Mathf.Abs(stiffFront * alphaFront) / Mathf.Max(latLimFront, 1f), Mathf.Abs(stiffRear * alphaRear) / Mathf.Max(latLimRear, 1f)) - 1f;
                float slip = Mathf.Clamp01(over * 2f);
                if (frontSlide || rearSlide || rearLocked)
                {
                    slip = 1f;
                }
                TyreSlip = Mathf.Max(TyreSlip, slip);
            }

            fLong = fxFront * cosD - fyFront * sinD + fxRear;
            fLat = fxFront * sinD + fyFront * cosD + fyRear;
            fLong -= t.dragK * vz * speedAbs + t.rolling * Mathf.Clamp(vz, -1f, 1f);
            fLat -= t.dragK * 2f * vx * Mathf.Abs(vx);
            torque = t.a * (fxFront * sinD + fyFront * cosD) - t.b * fyRear;

            EnergyUsed += Mathf.Max(0f, drive * vz) * dt;
            EnergyRecovered += (brakeTotal * 0.35f + engineBrake) * speedAbs * dt;
        }

        /// <summary>Keeps a driving or braking force within the tyre's grip. With ABS or traction control the tyre stays just below the
        /// limit; without, it locks or spins and loses side grip. True when it slides.</summary>
        private bool Limit(ref float force, float limit, float drive)
        {
            if (Mathf.Abs(force) <= limit)
            {
                return false;
            }
            bool braking = drive == 0f || Mathf.Sign(force) != Mathf.Sign(drive);
            bool assisted = braking ? Tuning.abs : Tuning.tractionControl;
            force = Mathf.Sign(force) * limit * (assisted ? 0.97f : 0.8f);
            return !assisted;
        }

        /// <summary>
        /// At walking pace the car simply goes where the wheels point (parking never slides). The stability help of the lower levels
        /// pulls the turning rate toward that path and the movement toward the nose.
        /// </summary>
        private void Stabilise(ref VehicleState s, Vector2 fwd, Vector2 right, float dt)
        {
            VehicleTuning t = Tuning;
            float speed = s.velocity.magnitude;
            float vz = Vector2.Dot(s.velocity, fwd);
            float delta = s.steer * t.maxSteer;
            float kinematic = vz * Mathf.Tan(delta) / t.wheelbase;
            float maxRate = t.grip * 1.2f * VehicleTuning.Gravity / Mathf.Max(speed, 1f);
            kinematic = Mathf.Clamp(kinematic, -maxRate, maxRate);

            if (speed < SlipSpeedFloor)
            {
                float k = 1f - speed / SlipSpeedFloor;
                s.yawRate = Mathf.Lerp(s.yawRate, kinematic, Mathf.Min(1f, k * dt * 25f));
                float vx = Vector2.Dot(s.velocity, right);
                s.velocity -= right * (vx * (1f - Mathf.Exp(-dt * 10f * k)));
            }

            float assist = t.assist * (s.gear < 0 ? 0.5f : 1f);
            if (assist > 0f && speed > 1f && vz > 0f)
            {
                s.yawRate = Mathf.Lerp(s.yawRate, kinematic, Mathf.Min(1f, assist * dt * 3f));
                float slipAngle = Mathf.Atan2(Vector2.Dot(s.velocity, right), vz);
                float turn = -slipAngle * Mathf.Min(1f, assist * dt * 2.5f);
                float cos = Mathf.Cos(turn);
                float sin = Mathf.Sin(turn);
                s.velocity = new Vector2(s.velocity.x * cos + s.velocity.y * sin, -s.velocity.x * sin + s.velocity.y * cos);
            }
        }

        /// <summary>A car that is nearly still and braked (or on flat ground without throttle) stands exactly still.</summary>
        private static void HoldStill(ref VehicleState s, in VehicleCommand c, float throttle, float brake, Vector3 groundNormal)
        {
            if (s.velocity.sqrMagnitude > 0.0625f || Mathf.Abs(s.yawRate) > 0.3f)
            {
                return;
            }
            bool flat = groundNormal.y > 0.997f;
            if (brake > 0.05f || c.Handbrake || (throttle < 0.02f && flat))
            {
                s.velocity = Vector2.zero;
                s.yawRate = 0f;
            }
        }

        private void LimitSpeed(ref VehicleState s, Vector2 fwd)
        {
            VehicleTuning t = Tuning;
            float vz = Vector2.Dot(s.velocity, fwd);
            float max = t.topSpeed * 1.15f;
            if (vz > max)
            {
                s.velocity -= fwd * (vz - max);
            }
            else if (vz < -VehicleTuning.ReverseTopSpeed * 1.2f)
            {
                s.velocity -= fwd * (vz + VehicleTuning.ReverseTopSpeed * 1.2f);
            }
            s.yawRate = Mathf.Clamp(s.yawRate, -6f, 6f);
        }
    }
}
