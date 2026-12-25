using CityGame.Audio;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>The helicopter of the police: turning rotors, flashing lamps, a light on the street in the dark, and the sound of it.</summary>
    public sealed class TownHelicopter : TownView
    {
        private const float HearMetres = 260f;
        private static Mesh hullMesh;
        private static Mesh rotorMesh;
        private static Mesh tailMesh;
        private static Mesh redMesh;
        private static Mesh blueMesh;

        private Transform hull;
        private Transform rotor;
        private Transform tail;
        private MeshRenderer red;
        private MeshRenderer blue;
        private MeshRenderer beam;
        private CarLoop sound;
        private float lean;
        private float bank;
        private float yawBefore;

        public override bool MakesSound => false;
        protected override float Follow => 4f;
        protected override float IdleFrom => 2000f;
        public override Vector2 Footprint => Vector2.zero;

        protected override void Made()
        {
            if (hull == null)
            {
                hull = new GameObject("Hull").transform;
                hull.SetParent(transform, false);
                hull.localPosition = Vector3.up * TownWorld.FlyingHeight;
                IslandWorld.MeshObject(hull, "Body", HullMesh, IslandWorld.Material, true);
                rotor = IslandWorld.MeshObject(hull, "Rotor", RotorMesh, IslandWorld.Material, false).transform;
                rotor.localPosition = new Vector3(0f, 2.05f, 0f);
                tail = IslandWorld.MeshObject(hull, "TailRotor", TailMesh, IslandWorld.Material, false).transform;
                tail.localPosition = new Vector3(0.22f, 1.35f, -6.1f);
                VehicleMaterials materials = VehicleMaterials.Get();
                red = IslandWorld.MeshObject(hull, "Red", LampMesh(ref redMesh, -1f), materials.tailOn, false).GetComponent<MeshRenderer>();
                blue = IslandWorld.MeshObject(hull, "Blue", LampMesh(ref blueMesh, 1f), materials.beaconOn, false).GetComponent<MeshRenderer>();
                beam = IslandWorld.MeshObject(transform, "SearchLight", CarGlowMeshes.Road(), materials.glow, false).GetComponent<MeshRenderer>();
                beam.transform.localScale = new Vector3(2.6f, 1f, 1.5f);
                sound = new CarLoop(gameObject, 34f, HearMetres, 60);
            }
            lean = bank = 0f;
            yawBefore = Now.yaw;
        }

        protected override void Gone()
        {
            sound?.Stop();
        }

        protected override void Show(float dt)
        {
            float speed = new Vector2(Velocity.x, Velocity.z).magnitude;
            float yaw = transform.eulerAngles.y;
            float turn = dt > 0f ? Mathf.DeltaAngle(yawBefore, yaw) / dt : 0f;
            yawBefore = yaw;
            float soft = 1f - Mathf.Exp(-2f * dt);
            lean = Mathf.Lerp(lean, Mathf.Clamp(speed * 0.45f, 0f, 16f), soft);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-turn * 0.45f, -24f, 24f), soft);
            hull.localRotation = Quaternion.Euler(lean, 0f, bank);
            hull.localPosition = Vector3.up * (TownWorld.FlyingHeight + Mathf.Sin(Time.time * 0.9f) * 0.6f);
            rotor.localRotation = Quaternion.Euler(0f, Mathf.Repeat(Time.time * 1500f, 360f), 0f);
            tail.localRotation = Quaternion.Euler(Mathf.Repeat(Time.time * 2100f, 360f), 0f, 0f);
            bool left = Mathf.Repeat(Time.time, 1f) < 0.16f;
            red.enabled = left;
            blue.enabled = !left && Mathf.Repeat(Time.time, 1f) > 0.5f;
            bool dark = VehicleVisual.Night > VehicleLamps.DarkFrom;
            beam.enabled = dark;
            if (dark)
            {
                // The light swings slowly over the ground below.
                beam.transform.localPosition = new Vector3(Mathf.Sin(Time.time * 0.7f) * 7f, 0.05f, Mathf.Cos(Time.time * 0.5f) * 7f - 11f);
            }
            float far = Mathf.Sqrt(Distance * Distance);
            sound.Play(TownSounds.Rotor, (far < HearMetres ? 0.6f : 0f) * GameAudio.Gain(SoundGroup.Effects), 1f);
        }

        private static readonly Color32 White = new Color32(232, 234, 236, 0);
        private static readonly Color32 Blue = new Color32(24, 58, 150, 0);
        private static readonly Color32 Orange = new Color32(232, 92, 28, 0);
        private static readonly Color32 Glass = new Color32(34, 46, 58, 0);
        private static readonly Color32 Metal = new Color32(74, 78, 84, 0);

        private static CityMesh New()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            return m;
        }

        /// <summary>A piece of the body that gets narrower: a box with another size at each end.</summary>
        private static void Taper(CityMesh m, float z0, Vector4 back, float z1, Vector4 front, Color32 colour, Color32 top)
        {
            // x half, bottom, top, half width of the top.
            Vector3[] a = Ring(z0, back);
            Vector3[] b = Ring(z1, front);
            for (int i = 0; i < 6; i++)
            {
                int k = (i + 1) % 6;
                Vector3 out_ = (a[i] + a[k] + b[i] + b[k]) * 0.25f - new Vector3(0f, (back.y + back.z + front.y + front.z) * 0.25f, (z0 + z1) * 0.5f);
                m.Face(a[i], b[i], b[k], a[k], new Vector3(out_.x, out_.y, 0f), i == 2 || i == 1 || i == 3 ? top : colour);
            }
            m.Face(a[0], a[1], a[2], a[3], Vector3.back, colour);
            m.Face(a[0], a[3], a[4], a[5], Vector3.back, colour);
            m.Face(b[0], b[1], b[2], b[3], Vector3.forward, top);
            m.Face(b[0], b[3], b[4], b[5], Vector3.forward, top);
        }

        private static Vector3[] Ring(float z, Vector4 r)
        {
            float middle = Mathf.Lerp(r.y, r.z, 0.5f);
            return new[]
            {
                new Vector3(-r.w, r.y, z), new Vector3(-r.x, middle, z), new Vector3(-r.w, r.z, z), new Vector3(r.w, r.z, z), new Vector3(r.x, middle, z), new Vector3(r.w, r.y, z)
            };
        }

        private static Mesh HullMesh
        {
            get
            {
                if (hullMesh == null)
                {
                    CityMesh m = New();
                    Taper(m, -1.6f, new Vector4(0.8f, 0.35f, 1.75f, 0.55f), 0.9f, new Vector4(1f, 0f, 1.8f, 0.7f), White, White);
                    Taper(m, 0.9f, new Vector4(1f, 0f, 1.8f, 0.7f), 2.5f, new Vector4(0.45f, 0.15f, 0.85f, 0.3f), Blue, Glass);
                    Taper(m, -6.3f, new Vector4(0.13f, 1.15f, 1.45f, 0.1f), -1.6f, new Vector4(0.45f, 0.85f, 1.65f, 0.3f), White, Blue);
                    // Stripes, windows, the engine, the fin and the skids.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float x0 = s > 0 ? 0.93f : -1.01f;
                        float x1 = s > 0 ? 1.01f : -0.93f;
                        m.Box(new Vector3(x0, 0.72f, -1f), new Vector3(x1, 0.86f, 0.9f), Orange);
                        m.Box(new Vector3(s > 0 ? 0.8f : -0.95f, 0.95f, -0.6f), new Vector3(s > 0 ? 0.95f : -0.8f, 1.5f, 0.7f), Glass);
                        m.Box(new Vector3(s * 0.95f - 0.04f, -0.62f, -1.5f), new Vector3(s * 0.95f + 0.04f, -0.54f, 1.9f), Metal);
                        m.Box(new Vector3(s * 0.8f - 0.03f, -0.6f, -0.8f), new Vector3(s * 0.8f + 0.03f, 0.2f, -0.72f), Metal);
                        m.Box(new Vector3(s * 0.8f - 0.03f, -0.6f, 0.9f), new Vector3(s * 0.8f + 0.03f, 0.2f, 0.98f), Metal);
                    }
                    m.Box(new Vector3(-0.45f, 1.7f, -1.5f), new Vector3(0.45f, 2.02f, 0.5f), Blue);
                    m.Box(new Vector3(-0.06f, 1.9f, -0.06f), new Vector3(0.06f, 2.1f, 0.06f), Metal);
                    m.Box(new Vector3(-0.05f, 1.1f, -6.6f), new Vector3(0.05f, 2.4f, -5.9f), Blue);
                    m.Box(new Vector3(-0.9f, 1.3f, -5.3f), new Vector3(0.9f, 1.36f, -4.9f), White);
                    m.Box(new Vector3(-0.16f, -0.18f, 1.6f), new Vector3(0.16f, 0.14f, 1.95f), Metal);
                    hullMesh = m.ToMesh("PoliceHelicopter");
                }
                return hullMesh;
            }
        }

        private static Mesh RotorMesh
        {
            get
            {
                if (rotorMesh == null)
                {
                    CityMesh m = New();
                    m.Box(new Vector3(-0.09f, 0f, -4.9f), new Vector3(0.09f, 0.03f, 4.9f), Metal);
                    m.Box(new Vector3(-4.9f, 0f, -0.09f), new Vector3(4.9f, 0.03f, 0.09f), Metal);
                    m.Box(new Vector3(-0.2f, -0.03f, -0.2f), new Vector3(0.2f, 0.1f, 0.2f), Metal);
                    rotorMesh = m.ToMesh("HelicopterRotor");
                }
                return rotorMesh;
            }
        }

        private static Mesh TailMesh
        {
            get
            {
                if (tailMesh == null)
                {
                    CityMesh m = New();
                    m.Box(new Vector3(0f, -0.85f, -0.06f), new Vector3(0.03f, 0.85f, 0.06f), Metal);
                    tailMesh = m.ToMesh("HelicopterTailRotor");
                }
                return tailMesh;
            }
        }

        private static Mesh LampMesh(ref Mesh mesh, float side)
        {
            if (mesh == null)
            {
                CityMesh m = New();
                m.Box(new Vector3(side * 0.95f - 0.09f, 0.45f, 0.1f), new Vector3(side * 0.95f + 0.09f, 0.62f, 0.3f), White);
                m.Box(new Vector3(side * 0.2f - 0.1f, -0.12f, -0.6f), new Vector3(side * 0.2f + 0.1f, 0.02f, -0.4f), White);
                mesh = m.ToMesh("HelicopterLamp" + side);
            }
            return mesh;
        }
    }
}
