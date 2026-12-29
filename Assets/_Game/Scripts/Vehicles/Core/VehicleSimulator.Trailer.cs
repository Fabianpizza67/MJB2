using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// A trailer behind a truck. It is held at one point and its axles only roll the way they point, so it cuts corners, and in reverse it swings the other
    /// way until the driver catches it: the same sums as a real one. What the truck feels of it is its weight (slow to get going, long to stop, sooner on its
    /// side) and everything its long body bumps into. Forgiving where a real one is not: it never pushes the truck round when braking.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        /// <summary>The brakes of a trailer, m/s², and how far they keep up with a load.</summary>
        private const float TrailerBrake = 4.4f;
        private const float BrakeCarries = 0.4f;
        private const float TrailerHandbrake = 3.5f;
        private const float TrailerDrag = 1.4f;
        private const float JammedStop = 9f;
        /// <summary>With a trailer reverse goes no faster than this: at a walking pace there is time to steer.</summary>
        private const float TrailerReverse = 11f / 3.6f;
        /// <summary>A full trailer tips the truck this much sooner, and an empty one a little.</summary>
        private const float TipFull = 0.27f;
        private const float TipCoupled = 0.06f;
        private const float TipLoad = 0.16f;

        /// <summary>What it carries and pulls. Set before a step; the same on the server and for the driver.</summary>
        public VehicleRig Rig { get; set; }

        /// <summary>How the trailer stood on the ground in the last step: degrees, positive with its nose lower than its tail.</summary>
        public float TrailerPitch { get; private set; }

        /// <summary>The strongest hit of the trailer in the last step (m/s), where it came from in its own frame, and the car it hit (0 = the world).</summary>
        public float TrailerImpact { get; private set; }
        public Vector2 TrailerImpactLocal { get; private set; }
        public ulong TrailerImpactOther { get; private set; }

        /// <summary>The driving wheels: what they wanted to pull but could not without the weight on the plate.</summary>
        private float missedPull;

        private void ForgetTrailer()
        {
            TrailerImpact = 0f;
            TrailerImpactLocal = Vector2.zero;
            TrailerImpactOther = 0;
        }

        /// <summary>The change of speed per second along the truck for a force of its own wheels, with everything behind and on it to move too.</summary>
        private float Pulled(in VehicleState s, in VehicleCommand c, float force, float vz, float brake, float dt)
        {
            VehicleTuning t = Tuning;
            VehicleRig r = Rig;
            float mass = t.mass + r.load;
            if (!r.coupled)
            {
                return force / mass;
            }
            float cos = Mathf.Cos(Mathf.DeltaAngle(s.yaw, s.trailerYaw) * Mathf.Deg2Rad);
            float moving = r.trailerMass * cos * cos;
            mass += moving;
            force += missedPull;
            float speed = Mathf.Abs(vz);
            float way = vz >= 0f ? 1f : -1f;
            float braked = r.trailerEmpty + (r.trailerMass - r.trailerEmpty) * BrakeCarries;
            float grip = Mathf.Min(1f, muRear);
            float stop = Mathf.Max(brake * TrailerBrake, c.Handbrake ? TrailerHandbrake : 0f) * braked * grip;
            float roll = 0.012f * VehicleTuning.Gravity * r.trailerMass;
            force -= way * Mathf.Min(stop, moving * speed / dt) + roll * Mathf.Clamp(vz, -1f, 1f) + TrailerDrag * vz * speed;
            return force / mass;
        }

        /// <summary>The weight on the plate gives the driven wheels more to hold on to.</summary>
        private void PlateGrip(float wanted, float got)
        {
            VehicleRig r = Rig;
            missedPull = 0f;
            if (!r.coupled && r.load <= 0f || Mathf.Abs(wanted) <= Mathf.Abs(got) || wanted == 0f)
            {
                return;
            }
            float more = muRear * VehicleTuning.Gravity * (r.OnPin + r.load * 0.6f);
            missedPull = Mathf.Sign(wanted) * Mathf.Min(Mathf.Abs(wanted) - Mathf.Abs(got), more);
        }

        /// <summary>How much sooner it tips with this load.</summary>
        private float TipOfLoad()
        {
            VehicleRig r = Rig;
            float tip = 1f - TipLoad * Mathf.Clamp01(r.load / (Tuning.mass * 0.7f));
            return r.coupled ? tip * (1f - TipCoupled - TipFull * r.Fullness) : tip;
        }

        private float MostReverse => Rig.coupled ? TrailerReverse : VehicleTuning.ReverseTopSpeed;

        /// <summary>After the truck moved: the pin goes along, the axles roll after it.</summary>
        private void Trail(ref VehicleState s, float dt)
        {
            VehicleRig r = Rig;
            if (!r.coupled)
            {
                s.trailerYaw = s.yaw;
                return;
            }
            float yaw = s.yaw * Mathf.Deg2Rad;
            Vector2 right = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
            Vector2 pin = s.velocity + right * (s.yawRate * r.plate);
            float own = s.trailerYaw * Mathf.Deg2Rad;
            float across = pin.x * Mathf.Cos(own) - pin.y * Mathf.Sin(own);
            s.trailerYaw = Mathf.Repeat(s.trailerYaw + across / r.reach * Mathf.Rad2Deg * dt, 360f);
            float bend = Mathf.DeltaAngle(s.yaw, s.trailerYaw);
            if (Mathf.Abs(bend) <= TrailerShape.MostDegrees)
            {
                return;
            }
            // Folded against the cab: it goes no further. Forward pulls it straight again.
            s.trailerYaw = Mathf.Repeat(s.yaw + Mathf.Sign(bend) * TrailerShape.MostDegrees, 360f);
            if (s.ForwardSpeed < 0f)
            {
                float keep = Mathf.Exp(-JammedStop * dt);
                s.velocity *= keep;
                s.yawRate *= keep;
            }
        }

        /// <summary>Where the trailer is for a state of the truck.</summary>
        public void TrailerPose(in VehicleState s, out Vector3 position, out Quaternion rotation)
        {
            VehicleRig r = Rig;
            Vector3 pin = s.position + s.Rotation * new Vector3(0f, 0f, r.plate);
            Vector3 back = Quaternion.Euler(0f, s.trailerYaw, 0f) * Vector3.forward;
            Vector3 axle = pin - back * r.reach;
            float pitch = 0f;
            if (world.ProbeGround(axle + Vector3.up * TrailerProbeUp, TrailerProbeLength, out float distance, out _, out _))
            {
                float rise = axle.y + TrailerProbeUp - distance - pin.y;
                pitch = Mathf.Clamp(Mathf.Atan2(rise, r.reach) * Mathf.Rad2Deg, -20f, 20f);
            }
            TrailerPitch = pitch;
            rotation = Quaternion.Euler(pitch, s.trailerYaw, 0f);
            position = pin - rotation * new Vector3(0f, 0f, r.pin);
        }

        private const float TrailerProbeUp = 1.6f;
        private const float TrailerProbeLength = 5f;

        /// <summary>The long body behind bumps into something: the whole rig is pushed out and stops moving into it.</summary>
        private void CollideTrailer(ref VehicleState s)
        {
            VehicleRig r = Rig;
            if (!r.coupled || s.tumbling)
            {
                return;
            }
            TrailerPose(s, out Vector3 position, out Quaternion rotation);
            int count = world.OverlapTrailer(position + rotation * new Vector3(0f, r.boxY, 0f), rotation, r.boxHalf, contacts);
            float own = s.trailerYaw * Mathf.Deg2Rad;
            Vector2 ahead = new Vector2(Mathf.Sin(own), Mathf.Cos(own));
            Vector2 beside = new Vector2(ahead.y, -ahead.x);
            for (int i = 0; i < count; i++)
            {
                VehicleContact contact = contacts[i];
                if (contact.pedestrian)
                {
                    AddPedestrian(contact.otherId);
                    continue;
                }
                Vector2 n = contact.normal;
                s.position.x += n.x * contact.depth;
                s.position.z += n.y * contact.depth;
                float into = Vector2.Dot(s.velocity, n);
                if (into >= 0f)
                {
                    continue;
                }
                Scraping |= Mathf.Abs(n.x * s.velocity.y - n.y * s.velocity.x) > ScrapeSpeed;
                if (-into > TrailerImpact)
                {
                    TrailerImpact = -into;
                    TrailerImpactOther = contact.otherVehicle ? contact.otherId : 0;
                    TrailerImpactLocal = new Vector2(Vector2.Dot(-n, beside), Vector2.Dot(-n, ahead));
                }
                s.velocity = (s.velocity - into * n) * 0.85f + n * Mathf.Min(-into * 0.05f, 0.6f);
                s.yawRate *= 0.6f;
            }
        }
    }
}
