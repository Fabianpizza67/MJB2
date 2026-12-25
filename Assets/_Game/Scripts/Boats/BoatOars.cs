using CityGame.World.Coast;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>
    /// The two oars of a rowing boat. Each side rows for itself: forward, back, or one each way to turn on the spot. The blade goes into the water while it
    /// pushes and through the air on the way back.
    /// </summary>
    public sealed class BoatOars
    {
        private const float StrokesPerSecond = 0.62f;
        private const float Sweep = 34f;
        private const float Level = 14.5f;
        private const float Dip = 6.5f;
        private const float Tip = 1.5f;
        private const float RestSweep = -26f;
        private const float RestLevel = 7f;

        private static Mesh oar;
        private readonly Transform[] oars = new Transform[2];
        private readonly float[] weight = new float[2];
        private readonly float[] drive = new float[2];
        private readonly bool[] wet = new bool[2];

        /// <summary>Where the stroke is, 0 to 1: 0 is the blade in front, a half is the blade behind.</summary>
        public float Phase { get; private set; }

        public static Vector3 Lock(int side)
        {
            return new Vector3(side * 0.69f, 0.43f, 0.42f);
        }

        public BoatOars(Transform boat)
        {
            oar = oar != null ? oar : Make().ToMesh("Oar");
            for (int i = 0; i < 2; i++)
            {
                oars[i] = IslandWorld.MeshObject(boat, "Oar", oar, IslandWorld.Material, false).transform;
                oars[i].localPosition = Lock(i == 0 ? -1 : 1);
                Place(i);
            }
        }

        private static CityMesh Make()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Wood };
            m.Place(Vector3.zero, 0f);
            Color32 pale = new Color32(192, 152, 100, 0);
            BoatMesh.Beam(m, new Vector3(-0.5f, 0f, 0f), new Vector3(1.22f, 0f, 0f), 0.021f, pale);
            BoatMesh.Beam(m, new Vector3(-0.62f, 0f, 0f), new Vector3(-0.5f, 0f, 0f), 0.016f, new Color32(92, 62, 40, 0));
            m.Box(new Vector3(1.22f, -0.05f, -0.014f), new Vector3(1.34f, 0.05f, 0.014f), pale);
            m.Box(new Vector3(1.34f, -0.075f, -0.009f), new Vector3(1.76f, 0.075f, 0.009f), new Color32(208, 202, 188, 0));
            return m;
        }

        /// <returns>True when a blade went into the water just now.</returns>
        public bool Move(Transform boat, float push, float turn, float dt)
        {
            bool hit = false;
            float most = 0f;
            for (int i = 0; i < 2; i++)
            {
                float want = Mathf.Clamp(push + (i == 0 ? turn : -turn) * (Mathf.Abs(push) > 0.05f ? 0.6f : 1f), -1f, 1f);
                bool rows = Mathf.Abs(want) > 0.08f;
                drive[i] = rows ? Mathf.MoveTowards(drive[i], want, dt * 4f) : drive[i];
                weight[i] = Mathf.MoveTowards(weight[i], rows ? Mathf.Clamp(Mathf.Abs(want), 0.45f, 1f) : 0f, dt * 2.5f);
                most = Mathf.Max(most, weight[i]);
            }
            if (most <= 0f && !wet[0] && !wet[1])
            {
                Phase = 0f;
                return false;
            }
            Phase = Mathf.Repeat(Phase + StrokesPerSecond * Mathf.Lerp(0.55f, 1.15f, most) * dt, 1f);
            for (int i = 0; i < 2; i++)
            {
                bool now = Place(i);
                if (now != wet[i])
                {
                    wet[i] = now;
                    hit |= now;
                    WaterEffects.Splash(boat.TransformPoint(oars[i].localPosition + oars[i].localRotation * new Vector3(Tip, 0f, 0f)), now ? 5 : 3, 0.14f, now ? 1.1f : 0.6f, 0.075f);
                }
            }
            return hit;
        }

        private bool Place(int i)
        {
            float along = Phase * 2f * Mathf.PI;
            float w = weight[i];
            float sweep = Mathf.Lerp(RestSweep, Mathf.Cos(along) * Sweep * Mathf.Lerp(0.6f, 1f, w), Mathf.Clamp01(w * 2f));
            float deep = Mathf.Sin(along) * (drive[i] < 0f ? -1f : 1f);
            float level = Mathf.Lerp(RestLevel, Level + deep * Dip, Mathf.Clamp01(w * 2f));
            oars[i].localRotation = Quaternion.Euler(0f, i == 0 ? 180f + sweep : -sweep, 0f) * Quaternion.Euler(0f, 0f, -level);
            return w > 0.2f && deep > 0.12f;
        }
    }
}
