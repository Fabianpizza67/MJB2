using CityGame.Boats;
using CityGame.Life.Scene;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Drugs.Scene
{
    /// <summary>The person at the docks who asks nothing, between a few pallets. There is no sign and no mark on the map.</summary>
    public static class DealerView
    {
        private const float Near = 70f;

        private static readonly Color32 Wood = new Color32(150, 118, 78, 0);
        private static readonly Color32 DarkWood = new Color32(112, 86, 58, 0);
        private static readonly Color32 Canvas = new Color32(72, 88, 80, 0);
        private static readonly Color32 Drum = new Color32(70, 92, 120, 0);
        private static readonly Color32 Rust = new Color32(126, 80, 52, 0);

        private static GameObject root;
        private static TownPerson person;

        /// <summary>Now and then from the clock of the city: the things are always there, the person only when somebody is near.</summary>
        public static void Make()
        {
            if (root == null)
            {
                Build();
            }
            Camera eye = Camera.main;
            bool wanted = eye != null && (eye.transform.position - DealerSpot.Place).sqrMagnitude < Near * Near;
            if (wanted && person == null)
            {
                person = TownPerson.Create(root.transform, DealerSpot.Place, DealerSpot.Yaw, DealerSpot.Seed, 0);
            }
            else if (!wanted && person != null)
            {
                Object.Destroy(person.gameObject);
                person = null;
            }
        }

        private static void Build()
        {
            root = new GameObject("DockCorner");
            CityMesh m = new CityMesh();
            m.Place(new Vector3(DealerSpot.Place.x, 0f, DealerSpot.Place.z), DealerSpot.Yaw);
            float y = DealerSpot.Place.y;
            // Pallets on both sides, one with something under a canvas. Behind the person is the wall.
            for (int side = -1; side <= 1; side += 2)
            {
                int high = side < 0 ? 5 : 2;
                for (int i = 0; i < high; i++)
                {
                    float x0 = side < 0 ? -2.5f : 1.5f;
                    m.Box(new Vector3(x0, y + i * 0.15f, -0.5f), new Vector3(x0 + 1.05f, y + i * 0.15f + 0.05f, 0.4f), DarkWood);
                    m.Box(new Vector3(x0, y + i * 0.15f + 0.05f, -0.5f), new Vector3(x0 + 1.05f, y + i * 0.15f + 0.14f, 0.4f), Wood);
                }
            }
            m.Box(new Vector3(1.55f, y + 0.3f, -0.45f), new Vector3(2.5f, y + 1.15f, 0.35f), Canvas);
            m.Post(new Vector3(-1.05f, y, -0.35f), 0.28f, 0.88f, Drum, 12);
            m.Post(new Vector3(2.95f, y, -0.3f), 0.28f, 0.88f, Rust, 12);
            IslandWorld.MeshObject(root.transform, "DockCorner", m.ToMesh("DockCorner"), IslandWorld.Material, true);
            GameObject use = new GameObject("dealer");
            use.transform.SetParent(root.transform, false);
            use.transform.position = DealerSpot.Place + Vector3.up * 1f;
            BoxCollider box = use.AddComponent<BoxCollider>();
            box.size = new Vector3(0.9f, 2f, 0.9f);
            box.isTrigger = true;
            use.AddComponent<PageUse>().Set("docks", "E: Talk quietly");
        }

        public static void Clear()
        {
            if (root != null)
            {
                Object.Destroy(root);
            }
            root = null;
            person = null;
        }
    }
}
