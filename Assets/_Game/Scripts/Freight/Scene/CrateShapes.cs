using CityGame.Characters.Body;
using UnityEngine;

namespace CityGame.Freight.Scene
{
    /// <summary>The shapes of a wooden crate and of a flat carton, standing on the origin: with their planks, and as a plain box for far away.</summary>
    public static class CrateShapes
    {
        private static readonly Vector3 Wood = new Vector3(0.62f, CrateSpots.Tall, 0.48f);
        private static readonly Vector3 Carton = new Vector3(1.15f, CrateSpots.FlatTall, 0.62f);
        private static readonly Mesh[] Made = new Mesh[4];

        public static Vector3 Size(bool flat)
        {
            return flat ? Carton : Wood;
        }

        public static Mesh Of(bool flat, bool plain)
        {
            int i = (flat ? 2 : 0) + (plain ? 1 : 0);
            if (Made[i] == null)
            {
                BodyMeshKit kit = new BodyMeshKit();
                if (plain)
                {
                    Vector3 size = Size(flat);
                    kit.Box(new Vector3(0f, size.y * 0.5f, 0f), size, flat ? new Color32(186, 146, 97, 255) : new Color32(163, 121, 74, 255));
                }
                else if (flat)
                {
                    Flat(kit);
                }
                else
                {
                    Crate(kit);
                }
                Made[i] = kit.ToReadableMesh(flat ? "Flat box" : "Crate");
                Made[i].hideFlags = HideFlags.HideAndDontSave;
            }
            return Made[i];
        }

        /// <summary>Furniture in its flat box: carton with tape around it.</summary>
        private static void Flat(BodyMeshKit kit)
        {
            float h = Carton.y;
            kit.Box(new Vector3(0f, h * 0.5f, 0f), Carton, new Color32(184, 142, 92, 255));
            for (int s = -1; s <= 1; s += 2)
            {
                kit.Box(new Vector3(s * 0.34f, h * 0.5f, 0f), new Vector3(0.05f, h + 0.008f, Carton.z + 0.008f), new Color32(214, 190, 142, 255));
            }
            kit.Box(new Vector3(0f, h * 0.5f, Carton.z * 0.5f), new Vector3(0.3f, h * 0.6f, 0.01f), new Color32(236, 232, 220, 255));
        }

        private static void Crate(BodyMeshKit kit)
        {
            Color32 wood = new Color32(176, 132, 82, 255);
            Color32 dark = new Color32(132, 94, 56, 255);
            float h = Wood.y;
            kit.Box(new Vector3(0f, h * 0.5f, 0f), Wood, wood);
            for (int s = -1; s <= 1; s += 2)
            {
                kit.Box(new Vector3(0f, h * 0.5f + s * (h * 0.5f - 0.03f), 0f), new Vector3(Wood.x + 0.02f, 0.06f, Wood.z + 0.02f), dark);
                kit.Box(new Vector3(s * (Wood.x * 0.5f - 0.03f), h * 0.5f, 0f), new Vector3(0.06f, h, Wood.z + 0.02f), dark);
            }
        }
    }
}
