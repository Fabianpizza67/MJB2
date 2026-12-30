using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>Somebody or something of the town on screen: glides along the places the server sends, and runs on a little when one is late.</summary>
    public abstract class TownView : MonoBehaviour
    {
        private const float MostAhead = 0.7f;
        private const float Jump = 9f;

        private float sentAt;
        private float yawSpeed;
        private int lastBeat;
        private float waited;
        private const int IdleFrames = 8;

        public TownLook Look { get; private set; }
        public TownMove Now { get; private set; }

        /// <summary>Metres from the camera.</summary>
        public float Distance { get; private set; }

        /// <summary>Where the camera is.</summary>
        protected Vector3 Eye { get; private set; }

        /// <summary>One of the few that may make a sound now.</summary>
        public bool Heard { get; set; }
        public abstract bool MakesSound { get; }

        /// <summary>Metres per second as it is seen, and how fast it climbs.</summary>
        protected Vector3 Velocity { get; private set; }

        /// <summary>How fast the picture catches up with the server: people softer than cars.</summary>
        protected abstract float Follow { get; }

        public void Begin(in TownLook look, in TownMove move)
        {
            Look = look;
            Now = move;
            sentAt = Time.time;
            yawSpeed = 0f;
            lastBeat = 0;
            Velocity = Vector3.zero;
            Distance = 1000f;
            transform.SetPositionAndRotation(move.at, Quaternion.Euler(0f, move.yaw, 0f));
            Made();
        }

        /// <summary>Not needed any more; it may come back as somebody else.</summary>
        public void End()
        {
            Heard = false;
            Gone();
        }

        protected abstract void Made();
        protected abstract void Gone();
        protected abstract void Show(float dt);

        public void Moved(in TownMove move, int beat)
        {
            if (beat < lastBeat)
            {
                return;
            }
            float passed = Mathf.Max(0.05f, Time.time - sentAt);
            yawSpeed = beat > lastBeat && lastBeat > 0 && passed < 0.8f ? Mathf.Clamp(Mathf.DeltaAngle(Now.yaw, move.yaw) / passed, -90f, 90f) : 0f;
            lastBeat = beat;
            Now = move;
            sentAt = Time.time;
        }

        /// <summary>From here on it is not drawn: only now and then it is put in its place.</summary>
        protected abstract float IdleFrom { get; }

        /// <summary>The spot under it on Low: width and length in metres.</summary>
        public abstract Vector2 Footprint { get; }

        public void Frame(Vector3 eye, float dt)
        {
            waited += dt;
            if (Distance > IdleFrom && Distance < 999f && (Time.frameCount + Look.id) % IdleFrames != 0)
            {
                return;
            }
            dt = waited;
            waited = 0f;
            float ahead = Mathf.Min(Time.time - sentAt, MostAhead);
            float yaw = Now.yaw + yawSpeed * ahead * 0.8f;
            Vector3 goal = Now.at + Quaternion.Euler(0f, Now.yaw + yawSpeed * ahead * 0.4f, 0f) * Vector3.forward * (Now.speed * ahead);
            Vector3 was = transform.position;
            Vector3 off = goal - was;
            bool jumps = off.sqrMagnitude > Jump * Jump;
            float part = jumps ? 1f : 1f - Mathf.Exp(-Follow * dt);
            Vector3 next = was + off * part;
            float turned = Mathf.LerpAngle(transform.eulerAngles.y, yaw, part);
            transform.SetPositionAndRotation(next, Quaternion.Euler(0f, turned, 0f));
            if (dt > 0f)
            {
                Velocity = jumps ? Vector3.zero : Vector3.Lerp(Velocity, (next - was) / dt, 1f - Mathf.Exp(-10f * dt));
            }
            Eye = eye;
            Distance = Vector3.Distance(eye, next);
            Show(dt);
        }
    }
}
