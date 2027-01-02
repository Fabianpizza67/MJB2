using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Steering for every input, stability help, standing still and speed limits.</summary>
    public sealed partial class VehicleSimulator
    {
        /// <summary>Full locks per second a steering wheel can ask for, faster than any hand turns one.</summary>
        private const float DirectSteerRate = 8f;
        private const float SteerReturn = 1.4f;
        /// <summary>Keys and sticks take twice as long to steer fully at this speed (about 215 km/h) as at a standstill.</summary>
        private const float CalmSpeed = 60f;
        private const float SlideStart = 3f * Mathf.Deg2Rad;
        private const float SlideSpeed = 6f;
        /// <summary>The least help keys and sticks get with steering into a slide, also at the highest level.</summary>
        private const float KeysCatch = 0.6f;
        /// <summary>The least stability help keys and sticks get: they steer all or nothing, which swings a sliding car from side to side.</summary>
        private const float KeysCalm = 0.25f;
        /// <summary>Steering into a slide with a key: seconds it looks ahead, how far beyond the slide it steers, and the least it steers (radians).</summary>
        private const float KeysAhead = 0.2f;
        private const float KeysOver = 0.7f;
        private const float KeysLeast = 2f * Mathf.Deg2Rad;

        /// <summary>
        /// A steering wheel moves the front wheels one to one. Keys and sticks have no angle of their own: a full press steers to about the
        /// best grip at this speed, so it never throws the car off the road at 200 km/h and still turns fully when parking. Both get the
        /// level's help with steering into a slide, which is zero while the car is not sliding.
        /// </summary>
        private void Steering(ref VehicleState s, in VehicleCommand c, float vz, float vx, float dt)
        {
            VehicleTuning t = Tuning;
            float slide = vz > 1f ? Mathf.Atan2(vx, vz) : 0f;
            float beyond = Mathf.Max(0f, Mathf.Abs(slide) - SlideStart);
            // Keys and sticks cannot feel a slide in their hands: they always get some of it.
            float assist = c.Direct ? t.steerAssist : Mathf.Max(t.steerAssist, KeysCatch);
            float help = Mathf.Sign(slide) * beyond * assist * Mathf.Clamp01(vz / SlideSpeed - 1f) / t.maxSteer;
            float pull = Condition.pull * 0.08f;
            if (c.Direct)
            {
                s.steer = Mathf.MoveTowards(s.steer, Mathf.Clamp(c.Steer + help + pull, -1f, 1f), DirectSteerRate * dt);
                return;
            }
            float speed = Mathf.Max(Mathf.Abs(vz), 1f);
            float load = 1f + t.downforceK * speed * speed / (t.mass * VehicleTuning.Gravity);
            float angle = t.wheelbase * muFront * load * VehicleTuning.Gravity / (speed * speed) + t.limitSlip + t.steerMargin;
            // How far the back is out. Not the nose: in a slow bend that always points a little inward, and that is no slide.
            float back = Mathf.Atan2(vx - t.b * s.yawRate, speed);
            if (c.Steer * slide > 0f)
            {
                // Steering into the slide: as far as the car is sideways on top. But a key has no halfway: with the back out, held to the end, it
                // would still steer while the car already comes round, and throw it to the other side. So then it is about as far as the car will
                // be sideways in a moment.
                float soon = Mathf.Max(0f, Mathf.Sign(slide) * (slide - s.yawRate * KeysAhead));
                float sliding = c.Steer * back > 0f ? Mathf.Clamp01(Mathf.Abs(back) / SlideStart - 1f) : 0f;
                angle = Mathf.Lerp(angle + Mathf.Abs(slide), Mathf.Min(angle + Mathf.Abs(slide), soon * KeysOver + KeysLeast), sliding);
            }
            float limit = Mathf.Min(1f, angle / t.maxSteer);
            float target = Mathf.Clamp(c.Steer * limit + help + pull, -1f, 1f);
            bool returning = Mathf.Abs(target) < Mathf.Abs(s.steer) || target * s.steer < 0f;
            s.steer = Mathf.MoveTowards(s.steer, target, t.steerRate * limit * (returning ? SteerReturn : 1f) / (1f + speed / CalmSpeed) * dt);
        }

        /// <summary>
        /// At walking pace the car simply goes where the wheels point (parking never slides). The stability help of the lower levels
        /// pulls the turning rate toward what the tyres give at this speed and steering angle, and a sliding car back in line.
        /// </summary>
        private void Stabilise(ref VehicleState s, bool direct, Vector2 fwd, Vector2 right, float dt)
        {
            VehicleTuning t = Tuning;
            float speed = s.velocity.magnitude;
            float vz = Vector2.Dot(s.velocity, fwd);
            float tan = Mathf.Tan(s.steer * t.maxSteer);
            if (speed < SlipSpeedFloor)
            {
                float k = 1f - speed / SlipSpeedFloor;
                s.yawRate = Mathf.Lerp(s.yawRate, vz * tan / t.wheelbase, Mathf.Min(1f, k * dt * 25f));
                float vx = Vector2.Dot(s.velocity, right);
                s.velocity -= right * (vx * (1f - Mathf.Exp(-dt * 10f * k)));
            }

            float assist = direct ? t.assist : Mathf.Max(t.assist, KeysCalm);
            if (assist <= 0f || speed <= 1f || vz <= 0f)
            {
                return;
            }
            float most = Mathf.Min(muFront, muRear) * (VehicleTuning.Gravity + t.downforceK * speed * speed / t.mass);
            float wanted = Mathf.Clamp(vz * tan / (t.wheelbase + t.understeer * VehicleTuning.Gravity / most * vz * vz), -most / speed, most / speed);
            s.yawRate = Mathf.Lerp(s.yawRate, wanted, Mathf.Min(1f, assist * dt * 3f));

            float slide = Mathf.Atan2(Vector2.Dot(s.velocity, right), vz);
            float beyond = Mathf.Max(0f, Mathf.Abs(slide) - t.peakRear);
            float turn = -Mathf.Sign(slide) * beyond * Mathf.Min(1f, assist * dt * 2.5f);
            float cos = Mathf.Cos(turn);
            float sin = Mathf.Sin(turn);
            s.velocity = new Vector2(s.velocity.x * cos + s.velocity.y * sin, -s.velocity.x * sin + s.velocity.y * cos);
        }

        /// <summary>A car that is nearly still and braked (or on flat ground without throttle) stands exactly still.</summary>
        private void HoldStill(ref VehicleState s, in VehicleCommand c, float throttle, float brake, Vector3 groundNormal)
        {
            if (s.velocity.sqrMagnitude > 0.0625f || Mathf.Abs(s.yawRate) > 0.3f)
            {
                return;
            }
            bool flat = groundNormal.y > 0.997f;
            if (brake > 0.05f || c.Handbrake || (throttle < 0.02f && flat && !ClutchPulls))
            {
                s.velocity = Vector2.zero;
                s.yawRate = 0f;
                s.spinFront = 0f;
                s.spinRear = 0f;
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
            else if (vz < -MostReverse * 1.2f)
            {
                s.velocity -= fwd * (vz + MostReverse * 1.2f);
            }
            s.yawRate = Mathf.Clamp(s.yawRate, -6f, 6f);
        }
    }
}
