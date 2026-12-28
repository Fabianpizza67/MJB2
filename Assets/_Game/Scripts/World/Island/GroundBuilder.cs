using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>What lies on the ground of the big part: lines around parking places, the middle line of the roads, fields, sand, concrete and boards. Runs on any thread.</summary>
    public static class GroundBuilder
    {
        private static readonly Color32 Paint = new Color32(222, 220, 212, 0);
        private const float Line = 0.1f;

        /// <summary>Lines on both sides and behind a parking place, with its number at the open end.</summary>
        public static void Spot(CityMesh m, float x, float z, float yaw, int number, float width, float ground)
        {
            m.Place(new Vector3(x, ground + 0.008f, z), yaw);
            m.Kind = SurfaceKind.Plain;
            float w = width * 0.5f;
            // The places along the kerb are longer: a car drives in from the front.
            bool kerb = number == 0;
            float l = kerb ? 3f : 2.6f;
            if (kerb)
            {
                Flat(m, -w, w, l - Line * 0.5f, l + Line * 0.5f, 0f, Paint);
                Flat(m, -w, w, -l - Line * 0.5f, -l + Line * 0.5f, 0f, Paint);
                return;
            }
            Flat(m, -w - Line * 0.5f, -w + Line * 0.5f, -l, l, 0f, Paint);
            Flat(m, w - Line * 0.5f, w + Line * 0.5f, -l, l, 0f, Paint);
            Flat(m, -w, w, -l, -l + Line, 0f, Paint);
            Number(m, number, l - 0.6f);
        }

        /// <summary>The bars of a digit: top, right top, right low, bottom, left low, left top, middle.</summary>
        private static readonly byte[] Digits = { 0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f };

        /// <summary>A painted number, to be read by somebody who drives in.</summary>
        private static void Number(CityMesh m, int number, float z)
        {
            int digits = number > 9 ? 2 : 1;
            for (int i = 0; i < digits; i++)
            {
                int digit = digits == 1 || i == 1 ? number % 10 : number / 10 % 10;
                // Driving in means looking towards the closed end, so the text runs from +x to -x.
                float x = digits == 1 ? 0f : i == 0 ? 0.26f : -0.26f;
                int bars = Digits[digit];
                const float a = 0.16f;
                const float h = 0.28f;
                const float t = 0.035f;
                if ((bars & 1) != 0) Flat(m, x - a, x + a, z - h - t, z - h + t, 0f, Paint);
                if ((bars & 2) != 0) Flat(m, x - a - t, x - a + t, z - h, z, 0f, Paint);
                if ((bars & 4) != 0) Flat(m, x - a - t, x - a + t, z, z + h, 0f, Paint);
                if ((bars & 8) != 0) Flat(m, x - a, x + a, z + h - t, z + h + t, 0f, Paint);
                if ((bars & 16) != 0) Flat(m, x + a - t, x + a + t, z, z + h, 0f, Paint);
                if ((bars & 32) != 0) Flat(m, x + a - t, x + a + t, z - h, z, 0f, Paint);
                if ((bars & 64) != 0) Flat(m, x - a, x + a, z - t, z + t, 0f, Paint);
            }
        }

        public static void Dash(CityMesh m, float x, float z, bool alongZ)
        {
            m.Place(new Vector3(x, MapLayout.RoadTop + 0.008f, z), alongZ ? 0f : 90f);
            m.Kind = SurfaceKind.Plain;
            Flat(m, -0.06f, 0.06f, -1.5f, 1.5f, 0f, Paint);
        }

        public static void Cover(CityMesh m, GroundKind kind, float x0, float x1, float z0, float z1)
        {
            m.Place(new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f), 0f);
            m.Kind = SurfaceKind.Plain;
            float w = (x1 - x0) * 0.5f;
            float d = (z1 - z0) * 0.5f;
            switch (kind)
            {
                case GroundKind.Sand:
                    m.Kind = SurfaceKind.Rough;
                    Flat(m, -w, w, -d, d, 0.03f, new Color32(226, 206, 156, 0));
                    break;
                case GroundKind.Concrete:
                    m.Kind = SurfaceKind.Rough;
                    Slabs(m, w, d);
                    break;
                case GroundKind.Meadow:
                    m.Kind = SurfaceKind.Grass;
                    Flat(m, -w, w, -d, d, 0.03f, new Color32(126, 158, 84, 0));
                    break;
                case GroundKind.Soil:
                    m.Kind = SurfaceKind.Rough;
                    Rows(m, w, d, 1.0f, 0.16f, new Color32(104, 78, 56, 0), new Color32(82, 60, 44, 0));
                    break;
                case GroundKind.Wheat:
                    m.Kind = SurfaceKind.Rough;
                    Rows(m, w, d, 1.6f, 0.75f, new Color32(214, 184, 96, 0), new Color32(180, 146, 70, 0));
                    break;
                case GroundKind.Greens:
                    m.Kind = SurfaceKind.Rough;
                    Rows(m, w, d, 1.3f, 0.4f, new Color32(86, 134, 62, 0), new Color32(108, 84, 58, 0));
                    break;
            }
        }

        /// <summary>Light and dark squares of concrete with a thin joint.</summary>
        private static void Slabs(CityMesh m, float w, float d)
        {
            Color32 a = new Color32(166, 164, 158, 0);
            Color32 b = new Color32(156, 154, 150, 0);
            const float size = 5f;
            int across = Mathf.Max(1, Mathf.RoundToInt(2f * w / size));
            int along = Mathf.Max(1, Mathf.RoundToInt(2f * d / size));
            for (int i = 0; i < across; i++)
            {
                for (int k = 0; k < along; k++)
                {
                    Flat(m, -w + 2f * w * i / across, -w + 2f * w * (i + 1) / across, -d + 2f * d * k / along, -d + 2f * d * (k + 1) / along, 0.02f, (i + k) % 2 == 0 ? a : b);
                }
            }
        }

        /// <summary>Rows of plants or furrows along z, with soil under them. They can be walked through.</summary>
        private static void Rows(CityMesh m, float w, float d, float pitch, float height, Color32 top, Color32 low)
        {
            Flat(m, -w, w, -d, d, 0.02f, low);
            int rows = Mathf.Max(1, Mathf.FloorToInt(2f * w / pitch));
            float wide = pitch * 0.33f;
            for (int i = 0; i < rows; i++)
            {
                float x = -w + (i + 0.5f) * 2f * w / rows;
                m.Face(new Vector3(x - wide, 0.02f, -d), new Vector3(x - wide, 0.02f, d), new Vector3(x - wide * 0.5f, height, d), new Vector3(x - wide * 0.5f, height, -d), Vector3.left, low);
                m.Face(new Vector3(x + wide, 0.02f, -d), new Vector3(x + wide, 0.02f, d), new Vector3(x + wide * 0.5f, height, d), new Vector3(x + wide * 0.5f, height, -d), Vector3.right, low);
                Flat(m, x - wide * 0.5f, x + wide * 0.5f, -d, d, height, top);
            }
        }

        /// <summary>A white board on two posts with a text on both sides.</summary>
        public static void Board(CityMesh m, TextBoard b)
        {
            m.Place(new Vector3(b.x, 0f, b.z), b.yaw);
            m.Kind = SurfaceKind.Plain;
            float w = Mathf.Clamp(b.text.Length * 0.075f, 0.8f, 2.6f);
            Color32 metal = new Color32(120, 126, 130, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Post(new Vector3(s * (w - 0.15f), 0f, 0f), 0.05f, 2.7f, metal, 5);
            }
            m.Solid(new Vector3(-w, 0f, -0.06f), new Vector3(w, 2.8f, 0.06f));
            bool parking = b.text.Length > 1 && b.text[0] == 'P' && char.IsDigit(b.text[1]);
            m.Box(new Vector3(-w, 1.75f, -0.04f), new Vector3(w, 2.75f, 0.04f), parking ? new Color32(24, 66, 140, 0) : new Color32(240, 238, 228, 0));
            Color32 ink = parking ? new Color32(255, 255, 255, 255) : new Color32(30, 40, 52, 255);
            m.Text(b.text, new Vector3(0f, 2.25f, 0.05f), 0f, new Vector2(2f * w - 0.2f, 0.42f), ink);
            m.Text(b.text, new Vector3(0f, 2.25f, -0.05f), 180f, new Vector2(2f * w - 0.2f, 0.42f), ink);
        }

        private static void Flat(CityMesh m, float x0, float x1, float z0, float z1, float y, Color32 colour)
        {
            m.Face(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.up, colour);
        }
    }
}
