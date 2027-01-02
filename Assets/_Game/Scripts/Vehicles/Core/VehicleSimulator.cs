using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Own raycast car: four ground probes, a two-axle tyre model with load transfer, wheels that can spin and lock, ABS and traction
    /// control, an engine with a real torque curve, drag and rolling resistance. The horizontal motion is a rigid body
    /// integrated in small fixed steps; height, pitch and roll follow the ground through springs, which keeps it stable at
    /// any frame rate and speed (no WheelCollider, no PhysX joints). The client (prediction) and the server run this same
    /// code with the same numbers. Tyres are in VehicleSimulator.Tyres.cs, the speed of the wheels in VehicleSimulator.Wheels.cs, steering and stability help in VehicleSimulator.Steering.cs,
    /// engine and gears in VehicleSimulator.Gearbox.cs, tipping over in VehicleSimulator.Rollover.cs.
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
        /// <summary>How far the wheels hang down: within this distance from the ground the tyres still hold.</summary>
        private const float GroundedSlack = 0.1f;
        /// <summary>Within that distance the springs of the wheels pull the body back down, times gravity.</summary>
        private const float SpringsPull = 2.2f;
        private const float StepSoftness = 45f;
        private const float MaxSpeed = 120f;
        private const int MaxContacts = 8;
        private const float WheelsCalm = 6f;

        private readonly IVehicleWorld world;
        private readonly VehicleContact[] contacts = new VehicleContact[MaxContacts];
        private readonly float[] groundY = new float[4];
        private readonly bool[] groundHit = new bool[4];
        private readonly int[] groundSurface = new int[4];
        private float groundNormalY = 1f;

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

        /// <summary>Slid along something in the last command (only for the sound).</summary>
        public bool Scraping { get; private set; }

        /// <summary>Runs one command from a state.</summary>
        public VehicleState Step(in VehicleState start, in VehicleCommand command)
        {
            LastImpact = 0f;
            LastImpactOther = 0;
            ForgetTrailer();
            Scraping = false;
            PedestrianCount = 0;
            TyreSlip = 0f;
            EnergyUsed = 0f;
            EnergyRecovered = 0f;
            WearFront = 0f;
            WearRear = 0f;
            AbsActive = false;
            TractionActive = false;
            VehicleState state = start;
            Shift(ref state, command);
            float left = command.Seconds;
            int steps = 0;
            while (left > 1e-6f && steps < MaxSubSteps)
            {
                float speed = state.velocity.magnitude;
                float dt = Mathf.Min(left, speed > 1f ? Mathf.Min(MaxSubStep, MaxTravelPerStep / speed) : MaxSubStep);
                dt = Mathf.Max(dt, Mathf.Min(left, 0.001f));
                VehicleState before = state;
                SubStep(ref state, command, dt);
                Float(ref state, dt);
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
                    state.spinFront = 0f;
                    state.spinRear = 0f;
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
            if (s.tumbling)
            {
                // Not on its wheels: nothing the driver does moves the car.
                Gearbox(ref s, c, 0f, dt, out _, out _);
                tumbleTouching = 0;
                Tumble(ref s, dt);
                if (Collide(ref s))
                {
                    LeanOnWall(ref s, dt);
                }
                return;
            }
            VehicleTuning t = Tuning;
            float yawRad = s.yaw * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
            Vector2 right = new Vector2(fwd.y, -fwd.x);

            int hits = ProbeWheels(s, fwd, right, out float groundHeight, out float pitchGround, out float rollGround, out int surface, out Vector3 groundNormal);
            groundNormalY = groundNormal.y;
            bool grounded = hits >= 2 && s.position.y - groundHeight <= GroundedSlack;

            float vz = Vector2.Dot(s.velocity, fwd);
            float vx = Vector2.Dot(s.velocity, right);

            Gearbox(ref s, c, vz, dt, out float throttle, out float brake);
            GripUnderWheels(surface);
            Steering(ref s, c, vz, vx, dt);

            Vector2 force = Vector2.zero;
            Vector2 slopeForce = Vector2.zero;
            float before = s.accelForward;
            float torque = 0f;
            if (grounded)
            {
                Tyres(ref s, c, vz, vx, throttle, brake, dt, out float fLong, out float fLat, out torque);
                // Gravity along the slope (bridges are arched): the part of g that lies in the ground plane.
                slopeForce = new Vector2(groundNormal.x, groundNormal.z) * (VehicleTuning.Gravity * groundNormal.y * t.mass);
                force = fwd * fLong + right * fLat + slopeForce;
                s.accelForward = Mathf.Lerp(s.accelForward, fLong / t.mass, Mathf.Min(1f, dt * 12f));
                s.accelSide = Mathf.Lerp(s.accelSide, fLat / t.mass, Mathf.Min(1f, dt * 12f));
            }
            else
            {
                s.accelForward = Mathf.Lerp(s.accelForward, 0f, Mathf.Min(1f, dt * 4f));
                s.accelSide = Mathf.Lerp(s.accelSide, 0f, Mathf.Min(1f, dt * 4f));
                // Only air drag in the air, and nothing holds the wheels.
                s.spinFront = Mathf.MoveTowards(s.spinFront, 0f, WheelsCalm * dt);
                s.spinRear = Mathf.MoveTowards(s.spinRear, 0f, WheelsCalm * dt);
                float speed = s.velocity.magnitude;
                if (speed > 0.01f)
                {
                    force = -s.velocity / speed * (t.dragK * speed * speed);
                }
            }

            if (grounded && Rig.Any)
            {
                // The load and the trailer have to come along, but the tyres carry them too: sideways nothing changes.
                float pulled = Pulled(s, c, Vector2.Dot(force - slopeForce, fwd), vz, brake, dt);
                s.velocity += (fwd * pulled + right * (Vector2.Dot(force - slopeForce, right) / t.mass) + slopeForce / t.mass) * dt;
                s.accelForward = Mathf.Lerp(before, pulled, Mathf.Min(1f, dt * 12f));
            }
            else
            {
                s.velocity += force / t.mass * dt;
            }
            s.yawRate += torque / t.inertia * dt;
            if (grounded)
            {
                Stabilise(ref s, c.Direct, fwd, right, dt);
                HoldStill(ref s, c, throttle, brake, groundNormal);
            }
            LimitSpeed(ref s, fwd);

            s.position.x += s.velocity.x * dt;
            s.position.z += s.velocity.y * dt;
            s.yaw = Mathf.Repeat(s.yaw + s.yawRate * Mathf.Rad2Deg * dt, 360f);
            Trail(ref s, dt);

            Vertical(ref s, hits, groundHeight, groundNormal, dt);
            s.grounded = grounded;
            if (grounded)
            {
                Sway(ref s, right, dt);
            }
            if (!s.tumbling)
            {
                Body(ref s, grounded, pitchGround, rollGround, dt);
                Settle(ref s, grounded, dt);
            }
            Collide(ref s);
            CollideTrailer(ref s);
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
                    // A probe that ends far above the car hit something tall (a wall edge), not the road. On a slope the front wheels of a
                    // long car belong higher than its middle: counted from there, or its nose would sink through a steep bridge.
                    float slope = Mathf.Max(0f, -Mathf.Tan(s.pitch * Mathf.Deg2Rad) * along);
                    if (groundY[i] > s.position.y + slope + StepUp)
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

        /// <summary>
        /// The ground carries the car and gives it its speed up or down the slope, so a car that drives fast over the top of a bridge comes off
        /// the ground. Small steps (kerbs) are climbed in a few hundredths of a second, not in one jump.
        /// </summary>
        private static void Vertical(ref VehicleState s, int hits, float groundHeight, Vector3 normal, float dt)
        {
            bool near = hits >= 2 && s.position.y <= groundHeight + GroundedSlack;
            s.verticalVelocity -= VehicleTuning.Gravity * (near ? SpringsPull : 1f) * dt;
            s.position.y += s.verticalVelocity * dt;
            if (hits < 2 || s.position.y > groundHeight)
            {
                return;
            }
            float climb = -(normal.x * s.velocity.x + normal.z * s.velocity.y) / normal.y;
            float below = groundHeight - s.position.y;
            s.position.y += Mathf.Min(below, Mathf.Max(climb, 0f) * dt + below * Mathf.Min(1f, StepSoftness * dt));
            s.verticalVelocity = climb;
        }

        /// <summary>Pitch and roll: the slope of the ground plus the lean from braking, accelerating and cornering, on damped springs.</summary>
        private void Body(ref VehicleState s, bool grounded, float pitchGround, float rollGround, float dt)
        {
            VehicleTuning t = Tuning;
            float lean = 0.3f + 0.7f * t.weightTransfer;
            // The brakes are far stronger than the springs of a real car are made for: the nose dips, it does not dive.
            float targetPitch = grounded ? pitchGround - s.accelForward * (s.accelForward < 0f ? 0.15f : 0.32f) * lean : s.pitch;
            float targetRoll = grounded ? rollGround + s.accelSide * 0.4f * lean + Lean(TipShare, s.sway) : s.roll;
            // About 2.4 swings per second and nearly no swinging on: firm, not floating.
            const float k = 225f;
            const float damping = 25f;
            s.pitchRate += (k * (targetPitch - s.pitch) - damping * s.pitchRate) * dt;
            s.rollRate += (k * (targetRoll - s.roll) - damping * s.rollRate) * dt;
            s.pitch = Mathf.Clamp(s.pitch + s.pitchRate * dt, -30f, 30f);
            s.roll = Mathf.Clamp(s.roll + s.rollRate * dt, -30f, 30f);
        }

        private const float ScrapeSpeed = 1.5f;

        /// <summary>Pushes the body out of walls and other cars and removes the speed into them. Walking people are only reported.</summary>
        private bool Collide(ref VehicleState s)
        {
            VehicleTuning t = Tuning;
            bool touched = false;
            // The box leans and climbs with the body, so it lies flat on a steep bridge instead of cutting into it.
            Quaternion rotation = s.Rotation;
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 centre = s.position + rotation * new Vector3(0f, t.BoxCentreY, 0f);
                int count = world.Overlap(centre, rotation, t.BoxHalf, contacts);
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
                    Scraping |= Mathf.Abs(n.x * s.velocity.y - n.y * s.velocity.x) > ScrapeSpeed;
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
                        Vector2 speedBefore = s.velocity;
                        s.velocity = tangent * 0.85f + n * Mathf.Min(-into * 0.1f, 1.5f);
                        s.yawRate *= 0.6f;
                        Jolt(ref s, s.velocity - speedBefore);
                    }
                }
                if (!pushed)
                {
                    return touched;
                }
                touched = true;
            }
            return touched;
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
