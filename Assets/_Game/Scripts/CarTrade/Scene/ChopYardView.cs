using CityGame.Boats;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.CarTrade.Scene
{
    /// <summary>What there is to see of the chop shop: a shut side door, a bell, and a few things that say more than a sign would. One mesh.</summary>
    public static class ChopYardView
    {
        private static readonly Color32 Rubber = new Color32(34, 34, 36, 0);
        private static readonly Color32 Rust = new Color32(122, 74, 48, 0);
        private static readonly Color32 Drum = new Color32(62, 84, 96, 0);
        private static readonly Color32 Steel = new Color32(96, 100, 104, 0);
        private static readonly Color32 Dark = new Color32(44, 46, 50, 0);
        private static readonly Color32 Panel = new Color32(134, 38, 34, 0);
        private static readonly Color32 Button = new Color32(196, 176, 92, 0);

        private static GameObject root;

        public static void Make()
        {
            if (root != null)
            {
                return;
            }
            root = new GameObject("SideDoor");
            float y = MapLayout.SidewalkTop;
            float x = ChopYard.WallX;
            float door = ChopYard.DoorZ;
            CityMesh m = new CityMesh();
            // A steel door with a frame and a small lamp above it.
            m.Box(new Vector3(x, 0f, door - 0.62f), new Vector3(x + 0.08f, y + 2.25f, door + 0.62f), Dark);
            m.Box(new Vector3(x + 0.08f, y, door - 0.52f), new Vector3(x + 0.12f, y + 2.12f, door + 0.52f), Steel);
            m.Box(new Vector3(x + 0.12f, y + 1.0f, door + 0.34f), new Vector3(x + 0.19f, y + 1.06f, door + 0.46f), Button);
            m.Box(new Vector3(x, y + 2.42f, door - 0.12f), new Vector3(x + 0.22f, y + 2.52f, door + 0.12f), Dark);
            // The bell.
            Vector3 b = ChopYard.Bell;
            m.Box(new Vector3(x, b.y - 0.11f, b.z - 0.07f), new Vector3(x + 0.06f, b.y + 0.11f, b.z + 0.07f), Dark);
            m.Box(new Vector3(x + 0.06f, b.y - 0.03f, b.z - 0.03f), new Vector3(x + 0.085f, b.y + 0.03f, b.z + 0.03f), Button);
            // Tyres, oil drums and a few body panels against the wall.
            for (int i = 0; i < 4; i++)
            {
                m.Post(new Vector3(x + 0.55f + (i & 1) * 0.05f, i * 0.21f, -310.9f), 0.33f, 0.19f, Rubber, 12);
                m.Post(new Vector3(x + 0.6f, i * 0.21f, -310.1f - (i & 1) * 0.04f), 0.33f, 0.19f, Rubber, 12, i < 3);
            }
            m.Post(new Vector3(x + 1.3f, 0f, -310.5f), 0.33f, 0.19f, Rubber, 12);
            m.Post(new Vector3(x + 0.5f, 0f, -317.6f), 0.29f, 0.9f, Drum, 12);
            m.Post(new Vector3(x + 0.55f, 0f, -318.3f), 0.29f, 0.9f, Rust, 12);
            m.Box(new Vector3(x + 0.05f, 0f, -308.6f), new Vector3(x + 0.12f, 0.95f, -307.4f), Panel);
            m.Box(new Vector3(x + 0.14f, 0f, -308.2f), new Vector3(x + 0.2f, 0.7f, -306.9f), Steel);
            IslandWorld.MeshObject(root.transform, "SideDoor", m.ToMesh("SideDoor"), IslandWorld.Material, true);
            GameObject use = new GameObject("chop");
            use.transform.SetParent(root.transform, false);
            use.transform.position = new Vector3(x + 0.15f, y + 1.1f, (door + b.z) * 0.5f);
            BoxCollider box = use.AddComponent<BoxCollider>();
            box.size = new Vector3(0.4f, 2.2f, 3.2f);
            box.isTrigger = true;
            use.AddComponent<PageUse>().Set("chop", "E: Ring the bell");
        }

        public static void Clear()
        {
            if (root != null)
            {
                Object.Destroy(root);
                root = null;
            }
        }
    }
}
