using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What trucks carry: a pallet with boxes, a pallet with food, a container and a machine in a frame. Each stands on the origin; made once.</summary>
    public static class HaulMeshes
    {
        public static readonly Vector3 ContainerSize = new Vector3(2.4f, 2.5f, 6f);
        public static readonly Vector3 MachineSize = new Vector3(2f, 1.9f, 3.2f);

        private static readonly Color32 Wood = new Color32(158, 122, 78, 10);
        private static readonly Color32 Dark = new Color32(46, 48, 52, 60);
        private static readonly Color32 Steel = new Color32(150, 154, 158, 120);
        private static readonly Mesh[] Made = new Mesh[6];

        /// <summary>One thing of this kind, or null for what cannot be seen.</summary>
        public static Mesh Of(LoadLook look)
        {
            int at = (int)look;
            if (look == LoadLook.None || look == LoadLook.Liquid || at >= Made.Length)
            {
                return null;
            }
            if (Made[at] == null)
            {
                CarMeshBuilder b = new CarMeshBuilder();
                switch (look)
                {
                    case LoadLook.Container:
                        Container(b);
                        break;
                    case LoadLook.Machine:
                        Machine(b);
                        break;
                    default:
                        Pallet(b, look == LoadLook.Food);
                        break;
                }
                Made[at] = b.ToMesh("load " + look);
                Made[at].hideFlags = HideFlags.HideAndDontSave;
            }
            return Made[at];
        }

        public static Vector3 SizeOf(LoadLook look)
        {
            return look == LoadLook.Container ? ContainerSize : look == LoadLook.Machine ? MachineSize : VanCargo.PalletSize;
        }

        private static void Pallet(CarMeshBuilder b, bool food)
        {
            for (int i = -1; i <= 1; i++)
            {
                b.Box(new Vector3(i * 0.42f - 0.05f, 0f, -0.58f), new Vector3(i * 0.42f + 0.05f, 0.1f, 0.58f), Wood);
            }
            b.Box(new Vector3(-0.48f, 0.1f, -0.58f), new Vector3(0.48f, 0.14f, 0.58f), Wood);
            Color32 one = food ? new Color32(70, 128, 74, 30) : new Color32(176, 138, 92, 15);
            Color32 two = food ? new Color32(214, 220, 222, 40) : new Color32(158, 120, 78, 15);
            for (int layer = 0; layer < 3; layer++)
            {
                float y = 0.15f + layer * 0.39f;
                for (int x = 0; x < 2; x++)
                {
                    for (int z = 0; z < 2; z++)
                    {
                        Vector3 min = new Vector3(-0.47f + x * 0.475f, y, -0.57f + z * 0.575f);
                        b.Box(min, min + new Vector3(0.465f, 0.38f, 0.565f), (x + z + layer & 1) == 0 ? one : two);
                    }
                }
            }
            if (!food)
            {
                b.Box(new Vector3(-0.03f, 0.14f, -0.58f), new Vector3(0.03f, 1.33f, 0.58f), Dark);
            }
        }

        private static void Container(CarMeshBuilder b)
        {
            Color32 paint = new Color32(44, 84, 132, 60);
            Color32 rib = CarMeshBuilder.Shade(paint, 0.84f, 60);
            Vector3 h = ContainerSize * 0.5f;
            b.Box(new Vector3(-h.x + 0.04f, 0.04f, -h.z), new Vector3(h.x - 0.04f, ContainerSize.y - 0.03f, h.z), paint);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * h.x;
                float a = x - side * 0.05f;
                for (int i = 0; i < 9; i++)
                {
                    float z = -2.7f + i * 0.675f;
                    b.Box(new Vector3(Mathf.Min(x, a), 0.16f, z - 0.1f), new Vector3(Mathf.Max(x, a), 2.34f, z + 0.1f), rib);
                }
                b.Box(new Vector3(side * 0.5f - 0.02f, 0.14f, -h.z - 0.04f), new Vector3(side * 0.5f + 0.02f, 2.36f, -h.z), Steel);
            }
            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) == 0 ? -h.x : h.x - 0.12f;
                float y = (i & 2) == 0 ? 0f : ContainerSize.y - 0.12f;
                float z = (i & 4) == 0 ? -h.z : h.z - 0.14f;
                b.Box(new Vector3(x, y, z), new Vector3(x + 0.12f, y + 0.12f, z + 0.14f), Dark);
            }
        }

        private static void Machine(CarMeshBuilder b)
        {
            Color32 yellow = new Color32(212, 164, 40, 110);
            Vector3 h = MachineSize * 0.5f;
            b.Box(new Vector3(-h.x, 0f, -h.z), new Vector3(-h.x + 0.16f, 0.16f, h.z), Wood);
            b.Box(new Vector3(h.x - 0.16f, 0f, -h.z), new Vector3(h.x, 0.16f, h.z), Wood);
            b.Box(new Vector3(-h.x + 0.05f, 0.16f, -h.z + 0.1f), new Vector3(h.x - 0.05f, 0.34f, h.z - 0.1f), Dark);
            b.Box(new Vector3(-0.72f, 0.34f, -h.z + 0.25f), new Vector3(0.72f, 1.5f, 0.3f), yellow);
            b.Box(new Vector3(-0.55f, 0.34f, 0.3f), new Vector3(0.55f, 1.15f, h.z - 0.3f), Steel);
            b.Cylinder(new Vector3(0f, 1.15f, 0.75f), 0.42f, 1.3f, 14, Steel, Dark, yellow);
            b.Box(new Vector3(0.4f, 1.5f, -0.9f), new Vector3(0.56f, 1.9f, -0.74f), Dark);
            for (int i = 0; i < 4; i++)
            {
                b.Box(new Vector3(-0.735f, 0.6f + i * 0.18f, -1.1f), new Vector3(-0.72f, 0.7f + i * 0.18f, -0.2f), Dark);
            }
        }
    }
}
