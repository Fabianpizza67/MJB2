using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Kitchens and bathrooms.</summary>
    public sealed partial class RoomKit
    {
        private static readonly Look Ceramic = new Look(240, 240, 236, RoomSkin.None);

        /// <summary>
        /// A kitchen along a wall with its back at the given place: cabinets, a sink, a hob with an oven and a hood, and cabinets above. Kitchens
        /// shorter than 1.8 m have no cabinets above the hob.
        /// </summary>
        public void Kitchen(float x, float y, float z, float turn, float width, Look fronts, Look top, Look wall)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w, w, 0f, 0.56f, 0.12f);
            Box(-w + 0.02f, w - 0.02f, 0f, 0.1f, 0f, 0.5f, Black, false, Faces.Bottom | Faces.Back | Faces.Top);
            Box(-w, w, 0.1f, 0.86f, 0f, 0.56f, fronts.Shade(0.9f), false, Faces.Back);
            Soft(-w - 0.01f, w + 0.01f, 0.86f, 0.9f, 0f, 0.62f, 0.012f, top);
            float hob = w - 0.4f;
            int units = Mathf.Max(1, Mathf.RoundToInt((width - 0.6f) / 0.55f));
            Fronts(-w, w - 0.62f, 0.11f, 0.66f, 0.56f, units, 1, true, fronts);
            Fronts(-w, w - 0.62f, 0.66f, 0.85f, 0.56f, units, 1, true, fronts);
            // The oven under the hob.
            Box(w - 0.6f, w - 0.02f, 0.12f, 0.85f, 0.56f, 0.585f, Steel, false, Faces.Back);
            Box(w - 0.55f, w - 0.07f, 0.22f, 0.62f, 0.585f, 0.59f, Black, false, Faces.Back);
            Box(w - 0.55f, w - 0.07f, 0.67f, 0.69f, 0.585f, 0.625f, Chrome, false, Faces.Back);
            for (int i = 0; i < 4; i++)
            {
                Round(hob - 0.1f + i * 0.07f, 0.76f, 0.6f, 0.014f, 0.014f, 0.03f, Black, 6);
            }
            Box(hob - 0.2f, hob + 0.3f, 0.9f, 0.908f, 0.06f, 0.54f, Black, false, Faces.Bottom);
            for (int i = 0; i < 4; i++)
            {
                Round(hob - 0.08f + i % 2 * 0.26f, 0.908f, 0.18f + i / 2 * 0.24f, 0.085f, 0.085f, 0.004f, new Look(70, 66, 66), 10);
            }
            Pan(hob - 0.08f, 0.912f, 0.18f);
            // Tiles on the wall between the cabinets.
            Box(-w, w, 0.9f, 1.42f, 0f, 0.012f, wall, false, Faces.Back | Faces.Bottom);
            Sink(-w * 0.35f, 0.9f, 0.3f);
            if (width > 1.75f)
            {
                Box(-w, w - 0.66f, 1.42f, 2.1f, 0f, 0.32f, fronts.Shade(0.9f), false, Faces.Back);
                Fronts(-w, w - 0.66f, 1.43f, 2.1f, 0.32f, units, 1, true, fronts);
                Box(hob - 0.26f, hob + 0.36f, 1.5f, 1.58f, 0f, 0.46f, Steel, false, Faces.Back);
                Box(hob - 0.09f, hob + 0.19f, 1.58f, 2.2f, 0f, 0.26f, Steel, false, Faces.Back);
                Glow(-w + 0.1f, w - 0.8f, 1.405f, 1.42f, 0.2f, 0.24f, new Look(255, 240, 205));
            }
            Bottles(-w + 0.12f, 0.9f, 0.12f, 3, 7);
            Box(w - 0.75f, w - 0.7f, 0.9f, 1.12f, 0.06f, 0.24f, Pine, false, Faces.Bottom);
            Block(-w, w, 0f, 0.9f, 0f, 0.6f);
            End();
        }

        private void Sink(float x, float y, float z)
        {
            Box(x - 0.27f, x + 0.27f, y, y + 0.012f, z - 0.21f, z + 0.21f, Chrome, false, Faces.Bottom);
            Box(x - 0.21f, x + 0.12f, y + 0.012f, y + 0.014f, z - 0.16f, z + 0.16f, new Look(92, 98, 102, RoomSkin.Metal), false, Faces.Bottom | Faces.Sides);
            Round(x, y + 0.01f, z - 0.19f, 0.018f, 0.014f, 0.24f, Chrome, 6);
            Box(x - 0.012f, x + 0.012f, y + 0.23f, y + 0.252f, z - 0.19f, z - 0.02f, Chrome);
        }

        private void Pan(float x, float y, float z)
        {
            Round(x, y, z, 0.095f, 0.1f, 0.09f, new Look(180, 62, 48), 12, false);
            Round(x, y + 0.09f, z, 0.105f, 0.03f, 0.03f, new Look(150, 48, 40), 12);
            Round(x, y + 0.12f, z, 0.014f, 0.018f, 0.02f, Black, 6);
        }

        public void Fridge(float x, float y, float z, float turn, Look look, bool magnets = true)
        {
            Begin(x, y, z, turn);
            Shadow(-0.28f, 0.28f, 0f, 0.6f, 0.12f);
            Soft(-0.3f, 0.3f, 0.03f, 1.78f, 0f, 0.58f, 0.03f, look);
            Box(-0.29f, 0.29f, 0.62f, 1.75f, 0.58f, 0.61f, look, false, Faces.Back);
            Box(-0.29f, 0.29f, 0.06f, 0.6f, 0.58f, 0.61f, look, false, Faces.Back);
            Box(0.22f, 0.245f, 0.72f, 1.2f, 0.61f, 0.645f, Chrome, false, Faces.Back);
            Box(0.22f, 0.245f, 0.34f, 0.56f, 0.61f, 0.645f, Chrome, false, Faces.Back);
            if (magnets)
            {
                Box(-0.2f, -0.06f, 1.3f, 1.48f, 0.61f, 0.613f, White, false, Faces.Back);
                Box(-0.15f, -0.12f, 1.46f, 1.49f, 0.613f, 0.62f, new Look(210, 60, 50), false, Faces.Back);
                Box(0.02f, 0.13f, 1.38f, 1.46f, 0.61f, 0.613f, new Look(120, 170, 200), false, Faces.Back);
            }
            Block(-0.3f, 0.3f, 0f, 1.8f, 0f, 0.62f);
            End();
        }

        public void Toilet(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Shadow(-0.14f, 0.14f, 0.1f, 0.55f, 0.12f, 0.36f);
            Soft(-0.19f, 0.19f, 0.36f, 0.8f, 0f, 0.17f, 0.03f, Ceramic);
            Box(-0.03f, 0.03f, 0.8f, 0.815f, 0.05f, 0.11f, Chrome);
            Round(0f, 0f, 0.4f, 0.12f, 0.18f, 0.38f, Ceramic, 12, false);
            Soft(-0.12f, 0.12f, 0f, 0.36f, 0.05f, 0.4f, 0.03f, Ceramic);
            Round(0f, 0.38f, 0.4f, 0.2f, 0.195f, 0.03f, Ceramic, 14);
            Soft(-0.18f, 0.18f, 0.39f, 0.425f, 0.16f, 0.45f, 0.02f, Ceramic);
            Round(0.32f, 0.62f, 0.22f, 0.05f, 0.05f, 0.1f, White, 8);
            Block(-0.2f, 0.2f, 0f, 0.8f, 0f, 0.6f);
            End();
        }

        /// <summary>A small basin on the wall with a tap and a mirror above it.</summary>
        public void Basin(float x, float y, float z, float turn, bool mirror = true)
        {
            Begin(x, y, z, turn);
            Soft(-0.27f, 0.27f, 0.74f, 0.86f, 0f, 0.42f, 0.05f, Ceramic);
            Box(-0.19f, 0.19f, 0.861f, 0.863f, 0.1f, 0.36f, new Look(204, 210, 210), false, Faces.Bottom | Faces.Sides);
            Round(0f, 0f, 0.16f, 0.07f, 0.09f, 0.75f, Ceramic, 10, false);
            Round(0f, 0.86f, 0.06f, 0.016f, 0.012f, 0.13f, Chrome, 6);
            Box(-0.01f, 0.01f, 0.975f, 0.995f, 0.06f, 0.18f, Chrome);
            Round(0.2f, 0.86f, 0.08f, 0.025f, 0.025f, 0.11f, new Look(120, 176, 170), 8);
            if (mirror)
            {
                Box(-0.26f, 0.26f, 1.2f, 1.85f, 0f, 0.02f, Brass, false, Faces.Back);
                Box(-0.235f, 0.235f, 1.225f, 1.825f, 0.02f, 0.023f, new Look(188, 204, 210, RoomSkin.Metal), false, Faces.Back);
                WallLamp(0f, 1.98f, 0f, 0f);
            }
            Block(-0.27f, 0.27f, 0f, 0.9f, 0f, 0.42f);
            End();
        }

        /// <summary>A shower corner: tray, glass panel and head. Its back corner is at the given place, 0.9 m wide.</summary>
        public void Shower(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Box(-0.45f, 0.45f, 0.012f, 0.08f, 0f, 0.9f, Ceramic, false, Faces.Bottom);
            Box(-0.45f, 0.45f, 0.08f, 2.1f, 0f, 0.012f, new Look(150, 190, 196, RoomSkin.Tiles), false, Faces.Back | Faces.Bottom);
            Round(-0.05f, 0.95f, 0.05f, 0.012f, 0.012f, 1.1f, Chrome, 6, false);
            Box(-0.06f, -0.04f, 2.03f, 2.05f, 0.05f, 0.34f, Chrome);
            Round(-0.05f, 1.99f, 0.33f, 0.09f, 0.03f, 0.04f, Chrome, 10);
            Box(0.42f, 0.45f, 0.08f, 1.95f, 0f, 0.03f, Chrome, false, Faces.Bottom);
            Box(0.42f, 0.45f, 0.08f, 1.95f, 0.87f, 0.9f, Chrome, false, Faces.Bottom);
            Box(0.42f, 0.45f, 1.92f, 1.95f, 0.03f, 0.87f, Chrome);
            Box(0.42f, 0.45f, 0.08f, 0.7f, 0.03f, 0.87f, new Look(186, 214, 218), false, Faces.Bottom);
            Block(0.42f, 0.46f, 0f, 1.9f, 0f, 0.9f);
            End();
        }

        public void Washer(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Shadow(-0.28f, 0.28f, 0f, 0.55f, 0.1f);
            Soft(-0.3f, 0.3f, 0.02f, 0.85f, 0f, 0.56f, 0.02f, White);
            Box(-0.29f, 0.29f, 0.72f, 0.83f, 0.56f, 0.57f, new Look(214, 214, 210), false, Faces.Back);
            Begin(0f, 0.4f, 0.56f, 0f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                float b = a + Mathf.PI / 6f;
                Use(Chrome);
                mesh.Face(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.15f + Vector3.forward * 0.03f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f) * 0.15f + Vector3.forward * 0.03f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f) * 0.2f, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.2f, Vector3.forward, Chrome.colour);
                Use(Black);
                mesh.Triangle(new Vector3(0f, 0f, 0.02f), new Vector3(Mathf.Cos(a) * 0.15f, Mathf.Sin(a) * 0.15f, 0.03f), new Vector3(Mathf.Cos(b) * 0.15f, Mathf.Sin(b) * 0.15f, 0.03f), Vector3.forward, new Color32(60, 74, 84, 0));
            }
            End();
            Block(-0.3f, 0.3f, 0f, 0.86f, 0f, 0.58f);
            End();
        }
    }
}
