using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Dutch-style yellow number plates front and back, drawn as quads from a 3x5 pixel font made in code (no font file, no texture).
    /// One small mesh per car, drawn with the shared body material.
    /// </summary>
    public static class VehiclePlateMesh
    {
        public const float Width = 0.52f;
        public const float Height = 0.11f;

        private static readonly Color32 Yellow = new Color32(242, 196, 24, 120);
        private static readonly Color32 Ink = new Color32(16, 16, 16, 40);
        private static readonly Color32 Band = new Color32(30, 60, 160, 60);

        // Rows top to bottom, 3 pixels each.
        private static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            { '0', "111101101101111" }, { '1', "010110010010111" }, { '2', "111001111100111" }, { '3', "111001111001111" },
            { '4', "101101111001001" }, { '5', "111100111001111" }, { '6', "111100111101111" }, { '7', "111001010010010" },
            { '8', "111101111101111" }, { '9', "111101111001111" }, { 'B', "110101110101110" }, { 'D', "110101101101110" },
            { 'F', "111100110100100" }, { 'G', "111100101101111" }, { 'H', "101101111101101" }, { 'J', "001001001101111" },
            { 'K', "101101110101101" }, { 'L', "100100100100111" }, { 'N', "111101101101101" }, { 'P', "111101111100100" },
            { 'R', "110101110101101" }, { 'S', "111100111001111" }, { 'T', "111010010010010" }, { 'V', "101101101101010" },
            { 'X', "101101010101101" }, { 'Z', "111001010100111" }, { '-', "000000111000000" }
        };

        public static Mesh Build(string plate, VehicleStyle s, ushort missing)
        {
            CarMeshBuilder b = new CarMeshBuilder();
            // Without a bumper the plate hangs on the beam behind it: every car can still be recognised.
            float frontZ = s.halfLength + 0.012f - (VehicleLooseParts.Has(missing, VehicleLooseParts.FrontBumper) ? 0.06f : 0f);
            float rearZ = -s.halfLength - 0.012f + (VehicleLooseParts.Has(missing, VehicleLooseParts.RearBumper) ? 0.06f : 0f);
            float y = s.bottomY + 0.12f;
            AddPlate(b, plate, new Vector3(0f, y, frontZ), true);
            AddPlate(b, plate, new Vector3(0f, y, rearZ), false);
            return b.ToMesh("plate " + plate);
        }

        private static void AddPlate(CarMeshBuilder b, string plate, Vector3 centre, bool front)
        {
            // Seen from outside the car: the front plate faces +Z and its reader's right is world -X; the rear plate faces -Z, right is +X.
            float dir = front ? 1f : -1f;
            float right = front ? -1f : 1f;
            float hw = Width * 0.5f;
            float hh = Height * 0.5f;
            Quad(b, centre, -hw, hw, -hh, hh, right, dir, 0f, Yellow);
            Quad(b, centre, -hw, -hw + 0.04f, -hh, hh, right, dir, 0.001f, Band);
            if (string.IsNullOrEmpty(plate))
            {
                return;
            }
            float pixel = 0.016f;
            // Narrower letters when they would run off the plate.
            float wide = Mathf.Min(pixel, (Width - 0.075f) / (plate.Length * 4f - 1f));
            float charWidth = wide * 4f;
            float textWidth = plate.Length * charWidth - wide;
            float startX = -hw + 0.05f + (Width - 0.06f - textWidth) * 0.5f;
            float top = pixel * 2.5f;
            for (int c = 0; c < plate.Length; c++)
            {
                if (!Glyphs.TryGetValue(plate[c], out string glyph))
                {
                    continue;
                }
                for (int row = 0; row < 5; row++)
                {
                    for (int col = 0; col < 3; col++)
                    {
                        if (glyph[row * 3 + col] != '1')
                        {
                            continue;
                        }
                        float x0 = startX + c * charWidth + col * wide;
                        float y1 = top - row * pixel;
                        Quad(b, centre, x0, x0 + wide, y1 - pixel, y1, right, dir, 0.002f, Ink);
                    }
                }
            }
        }

        /// <summary>A quad on the plate between plate-space corners (x to the reader's right, y up), lifted a little off the plate.</summary>
        private static void Quad(CarMeshBuilder b, Vector3 centre, float x0, float x1, float y0, float y1, float right, float dir, float lift, Color32 c)
        {
            float z = centre.z + dir * lift;
            Vector3 p00 = new Vector3(centre.x + x0 * right, centre.y + y0, z);
            Vector3 p01 = new Vector3(centre.x + x0 * right, centre.y + y1, z);
            Vector3 p11 = new Vector3(centre.x + x1 * right, centre.y + y1, z);
            Vector3 p10 = new Vector3(centre.x + x1 * right, centre.y + y0, z);
            // Wound from the reader's left edge: faces +Z at the front and -Z at the back, because "right" flips with the side.
            b.Quad(p00, p01, p11, p10, c);
        }
    }
}
