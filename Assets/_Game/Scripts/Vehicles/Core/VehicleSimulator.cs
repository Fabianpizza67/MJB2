using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Own raycast car: four ground probes, a two-axle tyre model with load transfer, friction circle, ABS and traction control
    /// per handling level, a simple automatic gearbox, drag and rolling resistance. The horizontal motion is a rigid body
    /// integrated in small fixed steps; height, pitch and roll follow the ground through springs, which keeps it stable at
    /// any frame rate and speed (no WheelCollider, no PhysX joints). The client (prediction) and the server run this same
    /// code with the same numbers. Tyre maths is in VehicleSimulator.Tyres.cs.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        /// <summary>Longest internal step; fast cars take shorter steps so they never pass through thin walls.</summary>
        public const float MaxSubStep = 1f / 120f;
        private const float MaxTravelPerStep = 0.25f;
        private const int MaxSubSteps = 24;
        private const float ProbeLift = 0.9f;
        private const float ProbeLength = 2.2f;
        private const float StepUp = 0.4f;
        private const float GroundedSlack = 0.06f;
        private const float MaxSpeed = 120f;
        private const int MaxContacts = 8;
        /// <summary>Full locks per second a steering wheel can ask for, faster than any hand turns one.</summary>
        private const float DirectSteerRate = 8f;

        private readonly IVehicleWorld world;
        private readonly VehicleContact[] contacts = new VehicleContact[MaxContacts];
        private readonly float[] groundY = new float[4];
        private readonly bool[] groundHit = new bool[4];
        private readonly int[] groundSurface = new int[4];

        public VehicleSimulator(VehicleTuning tuning, IVehicleWorld world)
        {
            Tuning = tuning;
            this.world = world;
            Condition = VehicleCondition.Healthy;
        }

        public VehicleTuning Tuning { get; set; }

        /// <summary>Fuel, damage and engine state as the server decided (the same on every computer).</summary>
        public VehicleCondition Condition { get; set; }

        /// <summary>Road wetness 0..1 as the server synced it.</summary>
        public float Wetness { get; set; }

        // ---------------------------------------------------------------- results of the last Step, for sound, damage and fuel

        /// <summary>Strongest hit into the world or another car (m/s along the push-out direction).</summary>
        public float LastImpact { get; private set; }

        /// <summary>Direction of that hit in the car's frame (x right, y forward), pointing from the car to what it hit.</summary>
        public Vector2 LastImpactLocal { get; private set; }

        /// <summary>Network id of the car that was hit hardest (0 = the world).</summary>
        public ulong LastImpactOther { get; private set; }

        /// <summary>Walking players touched in the last step (their network ids).</summary>
        public int PedestrianCount { get; private set; }
        public readonly ulong[] Pedestrians = new ulong[MaxContacts];

        /// <summary>0..1: how much the tyres slide (squeal).</summary>
        public float TyreSlip { get; private set; }

        /// <summary>Energy the engine delivered in the last step, joules (fuel use).</summary>
        public float EnergyUsed { get; private set; }

        /// <summary>Energy won back by braking in the last step, joules (hybrids and electric cars).</summary>
        public float EnergyRecovered { get; private set; }

        /// <summary>Times a broken state (NaN or absurd speed) had to be thrown away. Must stay 0.</summary>
        public int Recoveries { get; private set; }

        /// <summary>Runs one command from a state.</summary>
        public VehicleState Step(in VehicleState start, in VehicleCommand command)
        {
            LastImpact = 0f;
            LastImpactOther = 0;
            PedestrianCount = 0;
            TyreSlip = 0f;
            EnergyUsed = 0f;
            EnergyRecovered = 0f;
            VehicleState state = start;
            float left = command.Seconds;
            int steps = 0;
            while (left > 1e-6f && steps < MaxSubSteps)
            {
                float speed = state.velocity.magnitude;
                float dt = Mathf.Min(left, MaxSubStep, speed > 1f ? MaxTravelPerStep / speed : MaxSubStep);
                dt = Mathf.Max(dt, Mathf.Min(left, 0.001f));
                VehicleState before = state;
                SubStep(ref state, command, dt);
                if (!state.IsFinite() || state.velocity.sqrMagnitude > MaxSpeed * MaxSpeed)
                {
                    // Never let one bad number spread: go back and stand still.
                    Recoveries++;
                    state = before;
                    state.velocity = Vector2.zero;
                    state.yawRate = 0f;
                    state.verticalVelocity = 0f;
                    state.pitchRate = 0f;
                    state.rollRate = 0f;
                    if (!state.IsFinite())
                    {
                        state = new VehicleState(start.IsFinite() ? start.position : Vector3.zero, start.IsFinite() ? start.yaw : 0f);
                    }
                }
                left -= dt;
                steps++;
            }
            return state;
        }

        private void SubStep(ref VehicleState s, in VehicleCommand c, float dt)
        {
            VehicleTuning t = Tuning;
            float yawRad = s.yaw * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
            Vector2 right = new Vector2(fwd.y, -fwd.x);

            int hits = ProbeWheels(s, fwd, right, out float groundHeight, out float pitchGround, out float rollGround, out int surface, out Vector3 groundNormal);
            bool grounded = hits >= 2 && s.position.y - groundHeight <= GroundedSlack;

            float vz = Vector2.Dot(s.velocity, fwd);
            float vx = Vector2.Dot(s.velocity, right);

            Gearbox(ref s, c, vz, dt, out float throttle, out float brake);
            Steering(ref s, c, vz, dt);

            Vector2 force = Vector2.zero;
            float torque = 0f;
            if (grounded)
            {
                Tyres(ref s, c, vz, vx, throttle, brake, surface, dt, out float fLong, out float fLat, out torque);
                // Gravity along the slope (bridges are arched): the part of g that lies in the ground plane.
                Vector2 slope = new Vector2(groundNormal.x, groundNormal.z) * (VehicleTuning.Gravity * groundNormal.y * t.mass);
                force = fwd * fLong + right * fLat + slope;
                s.accelForward = Mathf.Lerp(s.accelForward, fLong / t.mass, Mathf.Min(1f, dt * 12f));
                s.accelSide = Mathf.Lerp(s.accelSide, fLat / t.mass, Mathf.Min(1f, dt * 12f));
            }
            else
            {
                s.accelForward = Mathf.Lerp(s.accelForward, 0f, Mathf.Min(1f, dt * 4f));
                s.accelSide = Mathf.Lerp(s.accelSide, 0f, Mathf.Min(1f, dt * 4f));
                // Only air drag in the air.
                float speed = s.velocity.magnitude;
                if (speed > 0.01f)
                {
                    force = -s.velocity / speed * (t.dragK * speed * speed);
                }
            }

            s.velocity += force / t.mass * dt;
            s.yawRate += torque / t.inertia * dt;
            if (grounded)
            {
                Stabilise(ref s, fwd, right, dt);
                HoldStill(ref s, c, throttle, brake, groundNormal);
            }
            LimitSpeed(ref s, fwd);

            s.position.x += s.velocity.x * dt;
            s.position.z += s.velocity.y * dt;
            s.yaw = Mathf.Repeat(s.yaw + s.yawRate * Mathf.Rad2Deg * dt, 360f);

            Vertical(ref s, hits, groundHeight, dt);
            Body(ref s, grounded, pitchGround, rollGround, dt);
            Collide(ref s);
            s.grounded = grounded;
        }

        /// <summary>Four probes under the wheels: average height, slope as pitch and roll, the most common surface and the normal.</summary>
        private int ProbeWheels(in VehicleState s, Vector2 fwd, Vector2 right, out float height, out float pitch, out float roll, out int surface, out Vector3 normal)
        {
            VehicleTuning t = Tuning;
            int hits = 0;
            float sum = 0f;
            surface = 0;
            normal = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                float along = i < 2 ? t.a : -t.b;
                float side = (i & 1) == 0 ? -t.halfTrack : t.halfTrack;
                Vector3 point = new Vector3(s.position.x + fwd.x * along + right.x * side, s.position.y + ProbeLift, s.position.z + fwd.y * along + right.y * side);
                groundHit[i] = world.ProbeGround(point, ProbeLength, out float distance, out Vector3 n, out int surf);
                groundY[i] = point.y - distance;
                groundSurface[i] = surf;
                if (groundHit[i])
                {
                    // A probe that ends far above the car hit something tall (a wall edge), not the road.
                    if (groundY[i] > s.position.y + StepUp)
                    {
                        groundHit[i] = false;
                        continue;
                    }
                    hits++;
                    sum += groundY[i];
                    normal += n;
                    surface = surf;
                }
            }
            height = hits > 0 ? sum / hits : s.position.y - 10f;
            normal = hits > 0 ? normal.normalized : Vector3.up;
            if (normal.y < 0.5f)
            {
                normal = Vector3.up;
            }
            pitch = 0f;
            roll = 0f;
            if (hits >= 3)
            {
                float front = Avg(0, 1, height);
                float rear = Avg(2, 3, height);
                float leftSide = Avg(0, 2, height);
                float rightSide = Avg(1, 3, height);
                pitch = Mathf.Atan2(rear - front, t.wheelbase) * Mathf.Rad2Deg;
                roll = Mathf.Atan2(rightSide - leftSide, t.halfTrack * 2f) * Mathf.Rad2Deg;
            }
            return hits;
        }

        private float Avg(int i, int j, float fallback)
        {
            if (groundHit[i] && groundHit[j])
            {
                return (groundY[i] + groundY[j]) * 0.5f;
            }
            return groundHit[i] ? groundY[i] : groundHit[j] ? groundY[j] : fallback;
        }

        /// <summary>Automatic gearbox and reverse: holding the brake while standing still selects reverse, throttle selects drive again.</summary>
        private void Gearbox(ref VehicleState s, in VehicleCommand c, float vz, float dt, out float throttle, out float brake)
        {
            VehicleTuning t = Tuning;
            throttle = c.Throttle;
            brake = c.Brake;
            if (s.gear < 0)
            {
                throttle = c.Brake;
                brake = c.Throttle;
                bool wantsForward = c.Throttle > 0.5f && c.Brake < 0.1f && vz > -0.8f;
                s.reverseHold = wantsForward ? s.reverseHold + dt : 0f;
                if (s.reverseHold > 0.2f)
                {
                    s.gear = 1;
                    s.reverseHold = 0f;
                }
            }
            else
            {
                bool wantsReverse = c.Brake > 0.5f && c.Throttle < 0.1f && vz < 0.8f;
                s.reverseHold = wantsReverse ? s.reverseHold + dt : 0f;
                if (s.reverseHold > 0.25f)
                {
                    s.gear = -1;
                    s.reverseHold = 0f;
                }
            }
            if (s.gear == 0)
            {
                s.gear = 1;
            }

            s.shiftTimer = Mathf.Max(0f, s.shiftTimer - dt);
            if (s.gear > 0 && t.gears > 1 && s.shiftTimer <= 0f)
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

            float wheelRpm = t.Rpm(vz, s.gear);
            float launch = t.electric ? 0f : t.idleRpm + throttle * Condition.power * (t.redlineRpm * 0.45f - t.idleRpm);
            float target = Mathf.Clamp(Mathf.Max(wheelRpm, s.gear == 1 || s.gear < 0 ? launch : t.idleRpm), t.idleRpm, t.redlineRpm);
            if (Condition.power <= 0f && !t.electric)
            {
                target = 0f;
            }
            s.rpm = Mathf.MoveTowards(s.rpm, target, t.redlineRpm * 4f * dt);
        }

        /// <summary>The wheels follow the stick at the level's speed; less angle is allowed as the car goes faster.</summary>
        private void Steering(ref VehicleState s, in VehicleCommand c, float vz, float dt)
        {
            VehicleTuning t = Tuning;
            if (c.Direct)
            {
                // A steering wheel: the front wheels follow it one to one, only as fast as a real steering rack can move.
                s.steer = Mathf.MoveTowards(s.steer, Mathf.Clamp(c.Steer + Condition.pull * 0.08f, -1f, 1f), DirectSteerRate * dt);
                return;
            }
            float speedFactor = Mathf.Abs(vz) / 27.78f;
            float limit = 1f / (1f + (1f / t.steerAt100 - 1f) * speedFactor);
            float target = Mathf.Clamp(c.Steer * limit + Condition.pull * 0.08f, -1f, 1f);
            s.steer = Mathf.MoveTowards(s.steer, target, t.steerRate * dt);
        }

        /// <summary>The ground carries the car; off the ground it falls. Small steps (kerbs) are climbed at once.</summary>
        private static void Vertical(ref VehicleState s, int hits, float groundHeight, float dt)
        {
            if (hits >= 2 && s.position.y <= groundHeight + GroundedSlack)
            {
                s.position.y = groundHeight;
                s.verticalVelocity = 0f;
                return;
            }
            s.verticalVelocity -= VehicleTuning.Gravity * dt;
            s.position.y += s.verticalVelocity * dt;
            if (hits >= 2 && s.position.y < groundHeight)
            {
                s.position.y = groundHeight;
                s.verticalVelocity = 0f;
            }
        }

        /// <summary>Pitch and roll: the slope of the ground plus the lean from braking, accelerating and cornering, on damped springs.</summary>
        private void Body(ref VehicleState s, bool grounded, float pitchGround, float rollGround, float dt)
        {
            VehicleTuning t = Tuning;
            float lean = 0.3f + 0.7f * t.weightTransfer;
            float targetPitch = grounded ? pitchGround - s.accelForward * 0.32f * lean : s.pitch;
            float targetRoll = grounded ? rollGround + s.accelSide * 0.4f * lean : s.roll;
            const float k = 140f;
            const float damping = 15f;
            s.pitchRate += (k * (targetPitch - s.pitch) - damping * s.pitchRate) * dt;
            s.rollRate += (k * (targetRoll - s.roll) - damping * s.rollRate) * dt;
            s.pitch = Mathf.Clamp(s.pitch + s.pitchRate * dt, -30f, 30f);
            s.roll = Mathf.Clamp(s.roll + s.rollRate * dt, -30f, 30f);
        }

        /// <summary>Pushes the body out of walls and other cars and removes the speed into them. Walking people are only reported.</summary>
        private void Collide(ref VehicleState s)
        {
            VehicleTuning t = Tuning;
            Quaternion yawOnly = Quaternion.Euler(0f, s.yaw, 0f);
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 centre = s.position + Vector3.up * t.BoxCentreY;
                int count = world.Overlap(centre, yawOnly, t.BoxHalf, contacts);
                bool pushed = false;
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
                    pushed = true;
                    float into = Vector2.Dot(s.velocity, n);
                    if (into < 0f)
                    {
                        if (-into > LastImpact)
                        {
                            LastImpact = -into;
                            LastImpactOther = contact.otherVehicle ? contact.otherId : 0;
                            float yawRad = s.yaw * Mathf.Deg2Rad;
                            Vector2 fwd = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
                            Vector2 rightDir = new Vector2(fwd.y, -fwd.x);
                            LastImpactLocal = new Vector2(Vector2.Dot(-n, rightDir), Vector2.Dot(-n, fwd));
                        }
                        Vector2 tangent = s.velocity - into * n;
                        s.velocity = tangent * 0.85f + n * Mathf.Min(-into * 0.1f, 1.5f);
                        s.yawRate *= 0.6f;
                    }
                }
                if (!pushed)
                {
                    return;
                }
            }
        }

        private void AddPedestrian(ulong id)
        {
            for (int i = 0; i < PedestrianCount; i++)
            {
                if (Pedestrians[i] == id)
                {
                    return;
                }
            }
            if (PedestrianCount < Pedestrians.Length)
            {
                Pedestrians[PedestrianCount++] = id;
            }
        }
    }
}
