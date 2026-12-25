using CityGame.World;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>How a boat lies in the water, worked out on every computer: it follows the server, the waves, its own speed and its turns.</summary>
    public sealed partial class BoatNet
    {
        private const float TopPitch = 12f;

        private float roll;
        private float pitch;
        private float height;
        private bool lies;

        private void Follow(in BoatPose at, float dt)
        {
            Vector3 f = at.Forward;
            Vector3 lead = (f * at.speed + new Vector3(f.z, 0f, -f.x) * at.slip) * SmoothSeconds;
            if (Mathf.Abs(shown.x - at.x) + Mathf.Abs(shown.z - at.z) > 12f)
            {
                shown = at;
                smoothing = default;
                lies = false;
                return;
            }
            shown.x = Mathf.SmoothDamp(shown.x, at.x + lead.x, ref smoothing.x, SmoothSeconds, 100f, dt);
            shown.z = Mathf.SmoothDamp(shown.z, at.z + lead.z, ref smoothing.z, SmoothSeconds, 100f, dt);
            shown.yaw = Mathf.SmoothDampAngle(shown.yaw, at.yaw, ref smoothing.yaw, SmoothSeconds, 400f, dt);
            shown.speed = Mathf.SmoothDamp(shown.speed, at.speed, ref smoothing.speed, SmoothSeconds, 100f, dt);
            shown.turning = Mathf.SmoothDamp(shown.turning, at.turning, ref smoothing.turning, SmoothSeconds, 400f, dt);
            shown.slip = at.slip;
            if (at.speed == 0f && Mathf.Abs(shown.speed) < 0.01f)
            {
                shown.speed = 0f;
            }
        }

        /// <summary>On the waves: the height in the middle, the slope from bow to stern and from side to side.</summary>
        private void Float(float dt)
        {
            BoatSpec spec = Spec;
            float clock = SeaWaves.Clock;
            Vector3 f = shown.Forward * (spec.length * 0.4f);
            Vector3 r = new Vector3(shown.Forward.z, 0f, -shown.Forward.x) * (spec.width * 0.8f);
            float bow = SeaWaves.At(shown.x + f.x, shown.z + f.z, clock);
            float stern = SeaWaves.At(shown.x - f.x, shown.z - f.z, clock);
            float right = SeaWaves.At(shown.x + r.x, shown.z + r.z, clock);
            float left = SeaWaves.At(shown.x - r.x, shown.z - r.z, clock);
            float part = Mathf.Clamp01(Mathf.Abs(shown.speed) / spec.topSpeed);
            float toPitch = Mathf.Atan2(stern - bow, spec.length * 0.8f) * Mathf.Rad2Deg - Trim(spec, shown.speed);
            float toRoll = Mathf.Atan2(right - left, spec.width * 1.6f) * Mathf.Rad2Deg - shown.turning * part * spec.lean;
            float toHeight = (bow + stern) * 0.5f + (spec.climbs > 0f ? 0.1f * Mathf.InverseLerp(spec.climbs, spec.topSpeed, shown.speed) : 0f);
            float follow = lies ? 1f - Mathf.Exp(-spec.lively * dt) : 1f;
            lies = true;
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(toPitch, -TopPitch, TopPitch), follow);
            height = Mathf.Lerp(height, toHeight, Mathf.Max(follow, 1f - Mathf.Exp(-6f * dt)));
            roll = capsized.Value ? Mathf.MoveTowards(roll, 172f, CapsizeSpeed * dt) : Mathf.Lerp(roll, toRoll, follow);
            transform.SetPositionAndRotation(new Vector3(shown.x, MapLayout.WaterLevel + height, shown.z), Quaternion.Euler(pitch, shown.yaw, roll));
        }

        /// <summary>How far the bow comes up, in degrees: most while a fast boat climbs over its own wave, then it lies almost flat again.</summary>
        public static float Trim(BoatSpec spec, float speed)
        {
            float part = Mathf.Clamp01(speed / spec.topSpeed);
            if (spec.climbs <= 0f)
            {
                return part * (spec.UsesFuel ? 1.4f : 0.6f);
            }
            float over = (speed - spec.climbs) / (spec.climbs * 0.5f);
            return Mathf.Clamp01(speed) * (5.5f * Mathf.Exp(-over * over) + 2.2f * part);
        }
    }
}
