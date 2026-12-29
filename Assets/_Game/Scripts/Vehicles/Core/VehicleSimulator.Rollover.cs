using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Tipping over. While the car is on its wheels the body sways after the side force; swinging it further than the level allows, a hard hit
    /// from the side or sliding sideways into a kerb makes it tip. From then on the car is a rolling body seen from behind: eight points of its
    /// outline touch the ground, until it lies still on its side or roof, or lands on its wheels again. A car that does not stand on its wheels
    /// cannot be driven.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        // About 0.8 swings per second, and it swings on for a moment: this is what a driver can build up by steering left and right.
        private const float SwayStiffness = 25f;
        private const float SwayDamping = 2.5f;
        /// <summary>From this share of the limit the body visibly leans over.</summary>
        private const float LeanFrom = 0.7f;
        private const float LeanDegrees = 7f;
        private const float CalmKmh = 45f;
        private const float WildKmh = 110f;
        private const float FastKmh = 190f;
        private const float CalmMargin = 1.5f;
        private const float FastMargin = 0.87f;

        private const float KerbStep = 0.08f;
        private const float TumbleProbeUp = 1f;
        private const float TumbleProbeLength = 5f;
        private const float SideProbe = 0.9f;
        private const int OutlinePoints = 8;
        private const int Iterations = 4;
        private const float WheelDig = 1.7f;
        private const float BodyFriction = 0.65f;
        private const float SlideOn = 0.6f;
        private const float Bounce = 0.15f;
        private const float MostRoll = 5.5f;
        /// <summary>What every roll costs: dented metal (a share per second) and rubbing that ends the last slow rocking (radians per s²).</summary>
        private const float RollLoss = 1.7f;
        private const float RollStop = 0.8f;
        /// <summary>Scraping along a wall: how fast that ends the rolling (a share per second), and from which angle the car can rest against it.</summary>
        private const float WallLoss = 9f;
        private const float LeanRest = 20f;
        private const float RightingDegrees = 170f;

        private readonly float[] outlineX = new float[OutlinePoints];
        private readonly float[] outlineY = new float[OutlinePoints];
        private readonly float[] pushed = new float[OutlinePoints];
        private readonly float[] rubbed = new float[OutlinePoints];
        private readonly float[] wanted = new float[OutlinePoints];
        private VehicleTuning outlineFor;
        private int tumbleTouching;

        /// <summary>0..1 and more: how close the car is to tipping over by its own swing (telemetry and tests).</summary>
        public float TipShare { get; private set; }

        /// <summary>The side acceleration (m/s²) at which the swing tips the car at this speed.</summary>
        private float TipLimit(float speed)
        {
            VehicleTuning t = Tuning;
            // Around town it hardly ever happens; the faster, the easier.
            float kmh = speed * 3.6f;
            float calm = kmh < WildKmh ? Mathf.Lerp(CalmMargin, 1f, Mathf.InverseLerp(CalmKmh, WildKmh, kmh)) : Mathf.Lerp(1f, FastMargin, Mathf.InverseLerp(WildKmh, FastKmh, kmh));
            return TipOfLoad() * t.tipMargin * calm * t.grip * (VehicleTuning.Gravity + t.downforceK * speed * speed / t.mass);
        }

        /// <summary>On the wheels: lets the body swing after the side force and tips the car when it swings too far or trips over a kerb.</summary>
        private void Sway(ref VehicleState s, Vector2 right, float dt)
        {
            s.swayRate += (SwayStiffness * (s.accelSide - s.sway) - SwayDamping * s.swayRate) * dt;
            s.sway += s.swayRate * dt;
            TipShare = Mathf.Abs(s.sway) / TipLimit(s.velocity.magnitude);
            if (TipShare >= 1f)
            {
                StartTumble(ref s, Mathf.Sign(s.sway), 1f);
                return;
            }
            float side = Vector2.Dot(s.velocity, right);
            if (Mathf.Abs(side) < Tuning.flipSide * 0.7f)
            {
                return;
            }
            // Sliding sideways: a step in front of the leading wheels, on ground that is flat by itself, trips the car.
            int lead = side > 0f ? 1 : 0;
            for (int axle = 0; axle < 4; axle += 2)
            {
                if (groundHit[axle + lead] && groundHit[axle + 1 - lead] && groundY[axle + lead] - groundY[axle + 1 - lead] > KerbStep && groundNormalY > 0.99f)
                {
                    StartTumble(ref s, -Mathf.Sign(side), Mathf.Abs(side) / (Tuning.flipSide * 0.7f));
                    return;
                }
            }
        }

        /// <summary>Extra lean in degrees shortly before the car tips: the warning a driver can see and feel.</summary>
        private static float Lean(float share, float sway)
        {
            return Mathf.Sign(sway) * Mathf.Clamp01((share - LeanFrom) / (1f - LeanFrom)) * LeanDegrees;
        }

        /// <summary>The car's velocity was changed at once by a hit: from the side it rocks, and hard enough it goes over.</summary>
        public void Jolt(ref VehicleState s, Vector2 change)
        {
            if (s.tumbling)
            {
                return;
            }
            float yawRad = s.yaw * Mathf.Deg2Rad;
            float side = change.x * Mathf.Cos(yawRad) - change.y * Mathf.Sin(yawRad);
            float share = Mathf.Abs(side) / Tuning.flipSide;
            if (share >= 1f && s.grounded)
            {
                StartTumble(ref s, -Mathf.Sign(side), share);
            }
            else
            {
                s.rollRate = Mathf.Clamp(s.rollRate - Mathf.Sign(side) * Mathf.Min(share, 1f) * 70f, -120f, 120f);
            }
        }

        /// <summary>Over it goes. Positive: onto the left side. <paramref name="strength"/> 1 just gets it over its balance.</summary>
        private void StartTumble(ref VehicleState s, float direction, float strength)
        {
            VehicleTuning t = Tuning;
            float reach = t.halfTrack * t.halfTrack + t.cgHeight * t.cgHeight;
            float lift = Mathf.Sqrt(reach) - t.cgHeight;
            float rate = Mathf.Sqrt(2f * VehicleTuning.Gravity * lift / (t.rollInertia + reach)) * Mathf.Clamp(strength, 1.05f, 1.6f);
            s.tumbling = true;
            s.righting = false;
            s.grounded = false;
            s.rollRate = direction * rate * Mathf.Rad2Deg;
            s.verticalVelocity = rate * t.halfTrack;
            s.sway = 0f;
            s.swayRate = 0f;
            s.accelForward = 0f;
            s.accelSide = 0f;
        }

        /// <summary>The server lets helpers (later a tow truck) put the car back: it turns onto its wheels by itself from here.</summary>
        public static void StartRighting(ref VehicleState s)
        {
            if (s.tumbling)
            {
                s.righting = true;
                s.grounded = false;
                s.velocity = Vector2.zero;
                s.yawRate = 0f;
                s.verticalVelocity = 0f;
            }
        }

        private void MakeOutline()
        {
            VehicleTuning t = Tuning;
            if (outlineFor == t)
            {
                return;
            }
            outlineFor = t;
            float half = t.width * 0.5f;
            for (int i = 0; i < OutlinePoints; i++)
            {
                float side = (i & 1) == 0 ? -1f : 1f;
                int level = i / 2;
                outlineX[i] = side * (level == 0 ? t.halfTrack : level == 3 ? half * 0.75f : half);
                outlineY[i] = (level == 0 ? 0f : level == 1 ? t.height * 0.22f : level == 2 ? t.height * 0.62f : t.height) - t.cgHeight;
            }
        }

        private void Tumble(ref VehicleState s, float dt)
        {
            if (s.grounded && s.velocity == Vector2.zero && s.rollRate == 0f)
            {
                // Lying still.
                return;
            }
            VehicleTuning t = Tuning;
            MakeOutline();
            float yawRad = s.yaw * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
            Vector2 right = new Vector2(fwd.y, -fwd.x);
            float angle = s.roll * Mathf.Deg2Rad;
            // The centre of mass: the car's own origin is under its wheels, which may be up in the air.
            Vector3 centre = s.position + new Vector3(right.x, 0f, right.y) * (-t.cgHeight * Mathf.Sin(angle)) + Vector3.up * (t.cgHeight * Mathf.Cos(angle));
            float ground = TumbleGround(centre, fwd, right, out float slope, out float pitchGround);
            if (s.righting)
            {
                TurnBack(ref s, centre, right, ground, slope, dt);
                return;
            }

            float vx = Vector2.Dot(s.velocity, right);
            float vz = Vector2.Dot(s.velocity, fwd);
            float vy = s.verticalVelocity - VehicleTuning.Gravity * dt;
            float spin = s.rollRate * Mathf.Deg2Rad;
            int touching = Touch(centre.y - ground, slope, angle, ref vx, ref vy, ref spin, out float deepest, out float carried, out bool onWheels);
            tumbleTouching = touching;
            if (touching > 0)
            {
                vz = Mathf.MoveTowards(vz, 0f, carried * SlideOn);
                spin *= Mathf.Exp(-RollLoss * dt);
                spin = touching > 1 ? Mathf.MoveTowards(spin, 0f, RollStop * dt) : spin;
                s.yawRate *= Mathf.Exp(-1.5f * dt);
            }
            spin = Mathf.Clamp(spin, -MostRoll, MostRoll);
            angle += spin * dt;
            centre.y += vy * dt + Mathf.Max(0f, deepest - 0.004f) * 0.5f;
            s.velocity = right * vx + fwd * vz;
            centre.x += s.velocity.x * dt;
            centre.z += s.velocity.y * dt;
            s.verticalVelocity = vy;
            s.rollRate = spin * Mathf.Rad2Deg;
            s.roll = Mathf.DeltaAngle(0f, angle * Mathf.Rad2Deg);
            s.yaw = Mathf.Repeat(s.yaw + s.yawRate * Mathf.Rad2Deg * dt, 360f);
            s.pitchRate += (100f * (Mathf.Clamp(pitchGround, -25f, 25f) - s.pitch) - 18f * s.pitchRate) * dt;
            s.pitch = Mathf.Clamp(s.pitch + s.pitchRate * dt, -30f, 30f);
            FromCentre(ref s, centre, right);

            float tilt = Mathf.Abs(Mathf.DeltaAngle(s.roll, Mathf.Atan(slope) * Mathf.Rad2Deg));
            if (onWheels && tilt < 9f && Mathf.Abs(spin) < 0.7f && Mathf.Abs(vy) < 1f)
            {
                LandOnWheels(ref s);
            }
            else if (touching >= 2 && !onWheels && s.velocity.sqrMagnitude < 0.04f && Mathf.Abs(spin) < 0.12f && Mathf.Abs(vy) < 0.3f)
            {
                LieStill(ref s);
            }
        }

        private static void LieStill(ref VehicleState s)
        {
            s.velocity = Vector2.zero;
            s.yawRate = 0f;
            s.rollRate = 0f;
            s.pitchRate = 0f;
            s.verticalVelocity = 0f;
            s.grounded = true;
        }

        /// <summary>A rolling car that touches a wall rubs along it, and can stay leaning against it instead of rocking on and on.</summary>
        private void LeanOnWall(ref VehicleState s, float dt)
        {
            if (s.righting || s.grounded || !s.tumbling)
            {
                return;
            }
            s.rollRate *= Mathf.Exp(-WallLoss * dt);
            s.velocity *= Mathf.Exp(-WallLoss * 0.3f * dt);
            if (tumbleTouching > 0 && Mathf.Abs(s.roll) > LeanRest && s.velocity.sqrMagnitude < 0.16f && Mathf.Abs(s.rollRate) < 25f && Mathf.Abs(s.verticalVelocity) < 0.5f)
            {
                LieStill(ref s);
            }
        }

        private void FromCentre(ref VehicleState s, Vector3 centre, Vector2 right)
        {
            float angle = s.roll * Mathf.Deg2Rad;
            float up = Tuning.cgHeight;
            s.position = centre + new Vector3(right.x, 0f, right.y) * (up * Mathf.Sin(angle)) - Vector3.up * (up * Mathf.Cos(angle));
        }

        private static void LandOnWheels(ref VehicleState s)
        {
            s.tumbling = false;
            s.righting = false;
            s.grounded = true;
            s.verticalVelocity = 0f;
            s.rollRate = 0f;
        }

        /// <summary>The ground under a rolling car: its height under the middle, the slope to the right and along the car.</summary>
        private float TumbleGround(Vector3 centre, Vector2 fwd, Vector2 right, out float slope, out float pitch)
        {
            VehicleTuning t = Tuning;
            int hits = 0;
            float sum = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector2 way = i < 2 ? right * (i == 0 ? -SideProbe : SideProbe) : fwd * (i == 2 ? t.a : -t.b);
                Vector3 from = new Vector3(centre.x + way.x, centre.y + TumbleProbeUp, centre.z + way.y);
                groundHit[i] = world.ProbeGround(from, TumbleProbeLength, out float distance, out _, out int surf) && distance > TumbleProbeUp * 0.6f;
                groundY[i] = from.y - distance;
                groundSurface[i] = surf;
                if (groundHit[i])
                {
                    hits++;
                    sum += groundY[i];
                }
            }
            slope = groundHit[0] && groundHit[1] ? Mathf.Clamp((groundY[1] - groundY[0]) / (SideProbe * 2f), -0.7f, 0.7f) : 0f;
            pitch = groundHit[2] && groundHit[3] ? Mathf.Atan2(groundY[3] - groundY[2], t.wheelbase) * Mathf.Rad2Deg : 0f;
            return hits > 0 ? sum / hits : centre.y - 10f;
        }

        /// <summary>
        /// The outline against the ground: every touching point is pushed up and rubs. Wheels that are dragged sideways dig in, which is what
        /// keeps a car rolling; sheet metal slides.
        /// </summary>
        private int Touch(float height, float slope, float angle, ref float vx, ref float vy, ref float spin, out float deepest, out float carried, out bool onWheels)
        {
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            float inertia = Tuning.rollInertia;
            int touching = 0;
            int wheels = 0;
            deepest = 0f;
            for (int i = 0; i < OutlinePoints; i++)
            {
                float rx = cos * outlineX[i] - sin * outlineY[i];
                float ry = sin * outlineX[i] + cos * outlineY[i];
                float depth = slope * rx - (height + ry);
                pushed[i] = depth > -0.003f ? 0f : -1f;
                rubbed[i] = 0f;
                if (pushed[i] < 0f)
                {
                    continue;
                }
                deepest = Mathf.Max(deepest, depth);
                touching++;
                wheels += i < 2 ? 1 : 0;
                float down = vy + spin * rx;
                wanted[i] = down < -1.5f ? -down * Bounce : 0f;
            }
            for (int pass = 0; pass < Iterations && touching > 0; pass++)
            {
                for (int i = 0; i < OutlinePoints; i++)
                {
                    if (pushed[i] < 0f)
                    {
                        continue;
                    }
                    float rx = cos * outlineX[i] - sin * outlineY[i];
                    float ry = sin * outlineX[i] + cos * outlineY[i];
                    float before = pushed[i];
                    pushed[i] = Mathf.Max(0f, before + (wanted[i] - (vy + spin * rx)) / (1f + rx * rx / inertia));
                    float push = pushed[i] - before;
                    vy += push;
                    spin += push * rx / inertia;
                    float sliding = vx - spin * ry;
                    float most = pushed[i] * (i < 2 && Mathf.Abs(sliding) > 1f ? WheelDig : BodyFriction);
                    before = rubbed[i];
                    rubbed[i] = Mathf.Clamp(before - sliding / (1f + ry * ry / inertia), -most, most);
                    float rub = rubbed[i] - before;
                    vx += rub;
                    spin -= rub * ry / inertia;
                }
            }
            carried = 0f;
            for (int i = 0; i < OutlinePoints; i++)
            {
                carried += Mathf.Max(0f, pushed[i]);
            }
            onWheels = wheels == 2;
            return touching;
        }

        /// <summary>Pushed back: turns over its lowest point until it stands on its wheels.</summary>
        private void TurnBack(ref VehicleState s, Vector3 centre, Vector2 right, float ground, float slope, float dt)
        {
            s.roll = Mathf.MoveTowards(s.roll, 0f, RightingDegrees * dt);
            s.rollRate = 0f;
            s.velocity = Vector2.zero;
            s.pitch = Mathf.MoveTowards(s.pitch, 0f, 30f * dt);
            float angle = s.roll * Mathf.Deg2Rad;
            float lowest = 0f;
            for (int i = 0; i < OutlinePoints; i++)
            {
                float rx = Mathf.Cos(angle) * outlineX[i] - Mathf.Sin(angle) * outlineY[i];
                lowest = Mathf.Max(lowest, slope * rx - (Mathf.Sin(angle) * outlineX[i] + Mathf.Cos(angle) * outlineY[i]));
            }
            centre.y = ground + lowest;
            FromCentre(ref s, centre, right);
            if (Mathf.Abs(s.roll) < 0.5f)
            {
                LandOnWheels(ref s);
            }
        }
    }
}
