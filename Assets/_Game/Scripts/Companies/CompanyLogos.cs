using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>The pictures and colours to choose a logo from. The numbers are stored: only add at the end.</summary>
    public static class CompanyLogos
    {
        public static readonly string[] Icons = { "Circle", "Square", "Diamond", "Triangle", "Star", "Hexagon", "Cross", "Drop", "Heart", "House" };

        public static readonly string[] ColourNames = { "Red", "Orange", "Yellow", "Green", "Teal", "Blue", "Purple", "Brown", "Black", "White" };

        private static readonly Color32[] Colours =
        {
            new Color32(186, 58, 48, 255), new Color32(222, 124, 44, 255), new Color32(232, 190, 64, 255), new Color32(62, 134, 76, 255), new Color32(46, 128, 132, 255),
            new Color32(48, 88, 156, 255), new Color32(112, 74, 146, 255), new Color32(116, 78, 52, 255), new Color32(38, 40, 46, 255), new Color32(242, 240, 232, 255)
        };

        public static Color32 Colour(int i)
        {
            return Colours[Mathf.Clamp(i, 0, Colours.Length - 1)];
        }

        /// <summary>The corners of a picture, from -1 to 1, going around. Every point of the edge can be seen from the middle.</summary>
        public static Vector2[] Shape(int icon)
        {
            switch (icon)
            {
                case 1: return Ring(4, 45f, 1.1f, 1.1f);
                case 2: return Ring(4, 0f, 1f, 1f);
                case 3: return Ring(3, 90f, 1.05f, 1.05f);
                case 4: return Ring(10, 90f, 1f, 0.42f);
                case 5: return Ring(6, 0f, 1f, 1f);
                case 6: return new[] { P(-0.33f, 1f), P(-0.33f, 0.33f), P(-1f, 0.33f), P(-1f, -0.33f), P(-0.33f, -0.33f), P(-0.33f, -1f), P(0.33f, -1f), P(0.33f, -0.33f), P(1f, -0.33f), P(1f, 0.33f), P(0.33f, 0.33f), P(0.33f, 1f) };
                case 7: return new[] { P(0f, 1f), P(-0.3f, 0.45f), P(-0.6f, -0.1f), P(-0.62f, -0.5f), P(-0.36f, -0.86f), P(0f, -1f), P(0.36f, -0.86f), P(0.62f, -0.5f), P(0.6f, -0.1f), P(0.3f, 0.45f) };
                case 8: return new[] { P(0f, 0.55f), P(-0.3f, 0.86f), P(-0.7f, 0.84f), P(-0.96f, 0.5f), P(-0.86f, 0.05f), P(0f, -0.95f), P(0.86f, 0.05f), P(0.96f, 0.5f), P(0.7f, 0.84f), P(0.3f, 0.86f) };
                case 9: return new[] { P(0f, 1f), P(-1f, 0.15f), P(-0.7f, 0.15f), P(-0.7f, -0.9f), P(0.7f, -0.9f), P(0.7f, 0.15f), P(1f, 0.15f) };
                default: return Ring(18, 0f, 1f, 1f);
            }
        }

        private static Vector2 P(float x, float y) => new Vector2(x, y);

        private static Vector2[] Ring(int points, float from, float outer, float inner)
        {
            Vector2[] ring = new Vector2[points];
            for (int i = 0; i < points; i++)
            {
                float a = (from + i * 360f / points) * Mathf.Deg2Rad;
                ring[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? outer : inner);
            }
            return ring;
        }
    }
}
