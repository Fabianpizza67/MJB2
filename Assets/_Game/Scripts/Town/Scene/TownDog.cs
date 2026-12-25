using CityGame.Audio;
using CityGame.World;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>A police dog out of boxes: it trots or gallops with the speed it has, and barks when it sees somebody.</summary>
    public sealed class TownDog : TownView
    {
        private static Mesh bodyMesh;
        private static Mesh legMesh;
        private static Mesh tailMesh;
        private static readonly Vector3[] Hips = { new Vector3(-0.1f, 0.46f, 0.27f), new Vector3(0.1f, 0.46f, 0.27f), new Vector3(-0.1f, 0.46f, -0.3f), new Vector3(0.1f, 0.46f, -0.3f) };

        private readonly Transform[] legs = new Transform[4];
        private Transform body;
        private Transform tail;
        private CarLoop bark;
        private float stride;

        public override bool MakesSound => false;
        protected override float Follow => 10f;
        protected override float IdleFrom => 130f;
        public override Vector2 Footprint => new Vector2(0.5f, 1.1f);

        protected override void Made()
        {
            if (body != null)
            {
                return;
            }
            GameObject made = IslandWorld.MeshObject(transform, "Body", BodyMesh, IslandWorld.Material, true);
            made.layer = CityLayers.Props;
            body = made.transform;
            for (int i = 0; i < legs.Length; i++)
            {
                GameObject leg = IslandWorld.MeshObject(transform, "Leg", LegMesh, IslandWorld.Material, false);
                leg.layer = CityLayers.Props;
                legs[i] = leg.transform;
                legs[i].localPosition = Hips[i];
            }
            GameObject end = IslandWorld.MeshObject(body, "Tail", TailMesh, IslandWorld.Material, false);
            end.layer = CityLayers.Props;
            tail = end.transform;
            tail.localPosition = new Vector3(0f, 0.6f, -0.42f);
            bark = new CarLoop(gameObject, 3f, 55f, 120);
        }

        protected override void Gone()
        {
            bark?.Stop();
        }

        protected override void Show(float dt)
        {
            float speed = new Vector2(Velocity.x, Velocity.z).magnitude;
            stride += speed * dt * 5.2f;
            float swing = Mathf.Min(42f, speed * 9f);
            bool gallops = speed > 5.6f;
            for (int i = 0; i < legs.Length; i++)
            {
                // A trot moves the legs crosswise, a gallop the front and the back ones together.
                float phase = gallops ? i < 2 ? 0f : 2.4f : i == 0 || i == 3 ? 0f : Mathf.PI;
                legs[i].localRotation = Quaternion.Euler(Mathf.Sin(stride + phase + (gallops ? i % 2 * 0.3f : 0f)) * swing, 0f, 0f);
            }
            body.localPosition = new Vector3(0f, gallops ? Mathf.Abs(Mathf.Sin(stride)) * 0.07f : 0f, 0f);
            body.localRotation = Quaternion.Euler(gallops ? Mathf.Sin(stride) * 5f : 0f, 0f, 0f);
            tail.localRotation = Quaternion.Euler(-35f, Mathf.Sin(Time.time * 9f) * 24f, 0f);
            if (gallops && Distance < 55f)
            {
                bark.Play(TownSounds.Bark, 0.55f * GameAudio.Gain(SoundGroup.Effects), 0.95f + Look.id % 5 * 0.03f);
            }
            else
            {
                bark.Stop();
            }
        }

        private static readonly Color32 Coat = new Color32(158, 112, 66, 0);
        private static readonly Color32 Dark = new Color32(42, 34, 28, 0);
        private static readonly Color32 Vest = new Color32(30, 44, 96, 0);
        private static readonly Color32 Stripe = new Color32(226, 224, 210, 0);

        private static CityMesh New()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            return m;
        }

        private static Mesh BodyMesh
        {
            get
            {
                if (bodyMesh == null)
                {
                    CityMesh m = New();
                    m.Box(new Vector3(-0.13f, 0.4f, -0.42f), new Vector3(0.13f, 0.66f, -0.05f), Coat);
                    m.Box(new Vector3(-0.15f, 0.38f, -0.05f), new Vector3(0.15f, 0.69f, 0.36f), Coat);
                    m.Box(new Vector3(-0.1f, 0.655f, -0.4f), new Vector3(0.1f, 0.7f, 0.1f), Dark);
                    // The vest of the police.
                    m.Box(new Vector3(-0.165f, 0.42f, -0.02f), new Vector3(0.165f, 0.715f, 0.24f), Vest);
                    m.Box(new Vector3(-0.17f, 0.54f, 0.02f), new Vector3(0.17f, 0.58f, 0.2f), Stripe);
                    // Neck, head, snout and ears.
                    m.Box(new Vector3(-0.085f, 0.58f, 0.32f), new Vector3(0.085f, 0.82f, 0.48f), Coat);
                    m.Box(new Vector3(-0.095f, 0.74f, 0.4f), new Vector3(0.095f, 0.93f, 0.62f), Coat);
                    m.Box(new Vector3(-0.055f, 0.75f, 0.62f), new Vector3(0.055f, 0.84f, 0.79f), Dark);
                    m.Box(new Vector3(-0.09f, 0.92f, 0.42f), new Vector3(-0.035f, 1.04f, 0.47f), Dark);
                    m.Box(new Vector3(0.035f, 0.92f, 0.42f), new Vector3(0.09f, 1.04f, 0.47f), Dark);
                    m.Box(new Vector3(-0.098f, 0.85f, 0.56f), new Vector3(-0.06f, 0.88f, 0.624f), Dark);
                    m.Box(new Vector3(0.06f, 0.85f, 0.56f), new Vector3(0.098f, 0.88f, 0.624f), Dark);
                    bodyMesh = m.ToMesh("PoliceDog");
                }
                return bodyMesh;
            }
        }

        private static Mesh LegMesh
        {
            get
            {
                if (legMesh == null)
                {
                    CityMesh m = New();
                    m.Box(new Vector3(-0.045f, -0.24f, -0.055f), new Vector3(0.045f, 0.02f, 0.055f), Coat);
                    m.Box(new Vector3(-0.032f, -0.43f, -0.035f), new Vector3(0.032f, -0.24f, 0.035f), Coat);
                    m.Box(new Vector3(-0.038f, -0.46f, -0.035f), new Vector3(0.038f, -0.42f, 0.07f), Dark);
                    legMesh = m.ToMesh("PoliceDogLeg");
                }
                return legMesh;
            }
        }

        private static Mesh TailMesh
        {
            get
            {
                if (tailMesh == null)
                {
                    CityMesh m = New();
                    m.Box(new Vector3(-0.03f, -0.03f, -0.34f), new Vector3(0.03f, 0.03f, 0.02f), Dark);
                    tailMesh = m.ToMesh("PoliceDogTail");
                }
                return tailMesh;
            }
        }
    }
}
