using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// What gives a room its character: columns, mouldings, coffers, beams, pipes, signs and posters. Things on a wall stand with their back on the given
    /// place and look the way of <c>turn</c> (0 is +z). Nothing here is solid unless it says so.
    /// </summary>
    public sealed partial class RoomKit
    {
        private static readonly Color32 SignWhite = new Color32(255, 252, 240, 255);
        private static readonly Color32 SignInk = new Color32(44, 44, 52, 255);

        /// <summary>A round column with a base and a head. Solid.</summary>
        public void Column(float x, float z, float top, float radius, Look stone, Look trim)
        {
            Box(x - radius * 1.45f, x + radius * 1.45f, 0f, 0.16f, z - radius * 1.45f, z + radius * 1.45f, trim, false, Faces.Bottom);
            Round(x, 0.16f, z, radius * 1.25f, radius * 1.05f, 0.1f, trim, 16, false);
            // In pieces, so the light changes along it.
            const int parts = 4;
            float high = top - 0.62f;
            for (int i = 0; i < parts; i++)
            {
                Round(x, 0.26f + high * i / parts, z, radius * (1f - 0.02f * i), radius * (0.98f - 0.02f * i), high / parts, stone, 16, false);
            }
            Round(x, top - 0.36f, z, radius * 0.95f, radius * 1.3f, 0.16f, trim, 16, false);
            Box(x - radius * 1.45f, x + radius * 1.45f, top - 0.2f, top, z - radius * 1.45f, z + radius * 1.45f, trim, false, Faces.Top);
            Shadow3(x, 0f, z, radius * 1.4f);
            Block(x - radius, x + radius, 0f, top, z - radius, z + radius);
        }

        /// <summary>A flat pillar against a wall.</summary>
        public void Pilaster(float x, float z, float turn, float top, float width, Look look, Look trim)
        {
            Begin(x, 0f, z, turn);
            float w = width * 0.5f;
            Box(-w, w, 0.24f, top - 0.24f, 0f, 0.07f, look, false, Faces.Back | Faces.Top | Faces.Bottom);
            Box(-w + 0.05f, w - 0.05f, 0.4f, top - 0.45f, 0.07f, 0.082f, look.Shade(0.93f), false, Faces.Back);
            Box(-w - 0.04f, w + 0.04f, 0f, 0.24f, 0f, 0.1f, trim, false, Faces.Back | Faces.Bottom);
            Box(-w - 0.04f, w + 0.04f, top - 0.24f, top - 0.1f, 0f, 0.1f, trim, false, Faces.Back | Faces.Top);
            Box(-w - 0.08f, w + 0.08f, top - 0.1f, top, 0f, 0.14f, trim, false, Faces.Back | Faces.Top);
            End();
        }

        /// <summary>A frame of moulding on a wall with another wall covering inside it.</summary>
        public void Framed(float x, float y, float z, float turn, float width, float height, Look inside, Look frame)
        {
            Begin(x, y, z, turn);
            float w = width * 0.5f;
            Box(-w, w, 0f, height, 0f, 0.006f, inside, false, Faces.Back | Faces.Left | Faces.Right | Faces.Top | Faces.Bottom);
            Edges(w, height, 0.05f, 0.022f, frame);
            End();
        }

        /// <summary>The four strips of a frame, on the wall of the current place.</summary>
        private void Edges(float w, float height, float wide, float deep, Look frame)
        {
            Box(-w - wide, w + wide, height, height + wide, 0f, deep, frame, false, Faces.Back);
            Box(-w - wide, w + wide, -wide, 0f, 0f, deep, frame, false, Faces.Back);
            Box(-w - wide, -w, 0f, height, 0f, deep, frame, false, Faces.Back | Faces.Top | Faces.Bottom);
            Box(w, w + wide, 0f, height, 0f, deep, frame, false, Faces.Back | Faces.Top | Faces.Bottom);
        }

        /// <summary>A strip around the walls of a room, for instance a painted band or a rail for paintings.</summary>
        public void Band(float x0, float x1, float z0, float z1, float y0, float y1, Look look, float deep = 0.012f)
        {
            Box(x0, x1, y0, y1, z0, z0 + deep, look, false, Faces.Back | Faces.Left | Faces.Right);
            Box(x0, x0 + deep, y0, y1, z0, z1, look, false, Faces.Left | Faces.Front | Faces.Back);
            Box(x1 - deep, x1, y0, y1, z0, z1, look, false, Faces.Right | Faces.Front | Faces.Back);
        }

        /// <summary>Beams that cross under the ceiling and make a grid of sunk squares.</summary>
        public void Coffers(float x0, float x1, float z0, float z1, float top, int across, int deep, Look beam, float drop = 0.2f)
        {
            const float w = 0.11f;
            for (int i = 0; i <= across; i++)
            {
                float x = Mathf.Lerp(x0 + w, x1 - w, (float)i / across);
                Box(x - w, x + w, top - drop, top, z0, z1, beam, false, Faces.Top | Faces.Front | Faces.Back);
                Box(x - w - 0.05f, x + w + 0.05f, top - drop * 0.35f, top, z0, z1, beam.Shade(1.06f), false, Faces.Top | Faces.Front | Faces.Back);
            }
            for (int j = 0; j <= deep; j++)
            {
                float z = Mathf.Lerp(z0 + w, z1 - w, (float)j / deep);
                Box(x0, x1, top - drop + 0.004f, top, z - w, z + w, beam, false, Faces.Top | Faces.Left | Faces.Right);
                Box(x0, x1, top - drop * 0.35f + 0.004f, top, z - w - 0.05f, z + w + 0.05f, beam.Shade(1.06f), false, Faces.Top | Faces.Left | Faces.Right);
            }
        }

        /// <summary>A ring of small lamps on a brass frame.</summary>
        public void Chandelier(float x, float ceiling, float z, float drop, float radius, int arms)
        {
            float y = ceiling - drop;
            Round(x, ceiling - 0.05f, z, 0.05f, 0.09f, 0.05f, Brass, 10, false);
            Round(x, y, z, 0.012f, 0.012f, drop, Brass, 5, false);
            Round(x, y - 0.12f, z, 0.03f, 0.08f, 0.12f, Brass, 10);
            Round(x, y, z, 0.08f, 0.03f, 0.1f, Brass, 10);
            for (int i = 0; i < arms; i++)
            {
                Begin(x, y, z, i * 360f / arms);
                Box(-0.01f, 0.01f, -0.07f, -0.045f, 0.04f, radius, Brass);
                Round(0f, -0.06f, radius, 0.012f, 0.045f, 0.05f, Brass, 8);
                Round(0f, -0.01f, radius, 0.014f, 0.014f, 0.07f, White, 6, false);
                Round(0f, 0.06f, radius, 0.026f, 0.006f, 0.075f, Bulb, 6, false, true);
                End();
            }
        }

        /// <summary>Small bulbs on a wire that hangs through between two points.</summary>
        public void StringLights(Vector3 a, Vector3 b, float sag, int bulbs)
        {
            Vector3 last = a;
            for (int i = 1; i <= bulbs; i++)
            {
                float t = (float)i / bulbs;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                Vector3 mid = (p + last) * 0.5f;
                float along = Mathf.Abs(p.x - last.x) > Mathf.Abs(p.z - last.z) ? 0f : 1f;
                Vector3 r = along < 0.5f ? new Vector3(Mathf.Abs(p.x - last.x) * 0.5f, 0.004f, 0.004f) : new Vector3(0.004f, 0.004f, Mathf.Abs(p.z - last.z) * 0.5f);
                Box(mid.x - r.x, mid.x + r.x, mid.y - r.y, mid.y + r.y, mid.z - r.z, mid.z + r.z, Black);
                if (i < bulbs)
                {
                    Round(p.x, p.y - 0.085f, p.z, 0.012f, 0.032f, 0.045f, Bulb, 6, false, true);
                    Round(p.x, p.y - 0.04f, p.z, 0.032f, 0.014f, 0.03f, Bulb, 6, false, true);
                }
                last = p;
            }
        }

        /// <summary>A board with a text that hangs from the ceiling and can be read from both sides.</summary>
        public void HangingSign(float x, float ceiling, float z, float turn, float width, string text, Look board, float drop = 0.35f)
        {
            Begin(x, 0f, z, turn);
            float y = ceiling - drop;
            float w = width * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                Box(s * w * 0.8f - 0.006f, s * w * 0.8f + 0.006f, y, ceiling, -0.006f, 0.006f, Black, false, Faces.Top | Faces.Bottom);
            }
            Box(-w, w, y - 0.3f, y, -0.02f, 0.02f, board);
            mesh.Text(text, new Vector3(0f, y - 0.15f, 0.026f), 0f, new Vector2(width * 0.86f, 0.17f), SignWhite);
            mesh.Text(text, new Vector3(0f, y - 0.15f, -0.026f), 180f, new Vector2(width * 0.86f, 0.17f), SignWhite);
            End();
        }

        /// <summary>A board on the wall with raised letters.</summary>
        public void WallSign(float x, float y, float z, float turn, float width, float height, string text, Look board, Look frame, Color32? ink = null)
        {
            Begin(x, y, z, turn);
            float w = width * 0.5f;
            Box(-w, w, 0f, height, 0f, 0.03f, board, false, Faces.Back);
            Edges(w, height, 0.03f, 0.045f, frame);
            mesh.Text(text, new Vector3(0f, height * 0.5f, 0.036f), 0f, new Vector2(width * 0.88f, height * 0.62f), ink ?? SignWhite);
            End();
        }

        /// <summary>A poster: a headline, a picture made of a few shapes, and lines of small print.</summary>
        public void Poster(float x, float y, float z, float turn, float width, float height, string title, Look paper, Look shape, int seed)
        {
            Begin(x, y, z, turn);
            float w = width * 0.5f;
            Box(-w, w, 0f, height, 0f, 0.008f, paper, false, Faces.Back);
            Box(-w, w, height * 0.8f, height * 0.985f, 0.008f, 0.01f, shape, false, Faces.Back);
            mesh.Text(title, new Vector3(0f, height * 0.89f, 0.014f), 0f, new Vector2(width * 0.88f, height * 0.12f), SignWhite);
            float s = Mathf.Abs(Mathf.Sin(seed * 12.9f));
            Box(-w * 0.8f, w * 0.8f, height * 0.36f, height * 0.75f, 0.008f, 0.01f, shape.Shade(1.45f), false, Faces.Back);
            Box(-w * 0.8f, w * (0.1f + 0.5f * s), height * 0.36f, height * (0.46f + 0.12f * s), 0.01f, 0.012f, shape.Shade(0.8f), false, Faces.Back);
            Box(-w * 0.35f + s * 0.1f, w * 0.15f + s * 0.1f, height * 0.44f, height * 0.68f, 0.01f, 0.013f, paper.Shade(0.9f), false, Faces.Back);
            for (int i = 0; i < 4; i++)
            {
                float wide = i == 3 ? 0.35f : 0.8f - 0.12f * ((seed + i) % 3);
                Box(-w * 0.8f, -w * 0.8f + width * wide, height * (0.26f - i * 0.06f), height * (0.285f - i * 0.06f), 0.008f, 0.0095f, new Look(SignInk, RoomSkin.None), false, Faces.Back);
            }
            End();
        }

        /// <summary>A pipe along x or z under the ceiling, with brackets.</summary>
        public void Pipe(Vector3 from, float length, bool alongZ, float radius, Look look)
        {
            Begin(from.x, from.y, from.z, alongZ ? 0f : 90f);
            Use(look);
            const int sides = 8;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 2f));
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                float b = (i + 1) * 2f * Mathf.PI / sides;
                Vector3 p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                Vector3 q = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f) * radius;
                for (int k = 0; k < pieces; k++)
                {
                    Vector3 z0 = Vector3.forward * (length * k / pieces);
                    Vector3 z1 = Vector3.forward * (length * (k + 1) / pieces);
                    mesh.Face(p + z0, q + z0, q + z1, p + z1, (p + q).normalized, look.colour);
                }
            }
            for (float z = 0.5f; z < length; z += 2.5f)
            {
                Box(-radius - 0.015f, radius + 0.015f, -radius - 0.015f, radius + 0.06f, z - 0.02f, z + 0.02f, look.Shade(0.75f));
            }
            End();
        }

        /// <summary>Upright steel bars with cross bars, between two points along x of the current place; solid when asked.</summary>
        public void Bars(float x0, float x1, float y0, float y1, float z, Look steel, bool solid)
        {
            int count = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 0.13f));
            for (int i = 0; i <= count; i++)
            {
                float x = Mathf.Lerp(x0, x1, (float)i / count);
                Box(x - 0.012f, x + 0.012f, y0, y1, z - 0.012f, z + 0.012f, steel, false, Faces.Top | Faces.Bottom);
            }
            Box(x0 - 0.02f, x1 + 0.02f, y0, y0 + 0.05f, z - 0.02f, z + 0.02f, steel, false, Faces.Bottom);
            Box(x0 - 0.02f, x1 + 0.02f, y1 - 0.05f, y1, z - 0.02f, z + 0.02f, steel, false, Faces.Top);
            Box(x0 - 0.02f, x1 + 0.02f, (y0 + y1) * 0.5f - 0.025f, (y0 + y1) * 0.5f + 0.025f, z - 0.02f, z + 0.02f, steel);
            if (solid)
            {
                Block(x0, x1, y0, y1, z - 0.03f, z + 0.03f);
            }
        }

        /// <summary>A line painted on the floor.</summary>
        public void FloorLine(float x0, float x1, float z0, float z1, Look paint)
        {
            Box(x0, x1, FloorLift, FloorLift + 0.004f, z0, z1, paint, false, Faces.Bottom | Faces.Sides);
        }
    }
}
