using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Lamps. They only look lit: the light itself is given with LightFrom.</summary>
    public sealed partial class RoomKit
    {
        private static readonly Look Bulb = new Look(255, 238, 200);

        public void Pendant(float x, float ceiling, float z, float drop, Look shade)
        {
            float y = ceiling - drop;
            Round(x, ceiling - 0.03f, z, 0.05f, 0.05f, 0.03f, Black, 6, false);
            Box(x - 0.006f, x + 0.006f, y, ceiling, z - 0.006f, z + 0.006f, Black, false, Faces.Top | Faces.Bottom);
            Round(x, y - 0.17f, z, 0.21f, 0.06f, 0.18f, shade, 12, true, false, true);
            Round(x, y - 0.16f, z, 0.05f, 0.03f, 0.1f, Bulb, 6, true, true);
            Under(x, y - 0.155f, z, 0.17f);
        }

        /// <summary>A round disc of light that looks down.</summary>
        private void Under(float x, float y, float z, float r)
        {
            mesh.Kind = SurfaceKind.Lit;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                float b = a + Mathf.PI / 4f;
                mesh.Triangle(new Vector3(x, y, z), new Vector3(x + Mathf.Cos(a) * r, y, z + Mathf.Sin(a) * r), new Vector3(x + Mathf.Cos(b) * r, y, z + Mathf.Sin(b) * r), Vector3.down, Bulb.colour);
            }
            mesh.Kind = Surface;
        }

        /// <summary>A flat office light in a thin frame.</summary>
        public void Panel(float x, float ceiling, float z, float width, float length)
        {
            float w = width * 0.5f;
            float l = length * 0.5f;
            Box(x - w - 0.03f, x + w + 0.03f, ceiling - 0.045f, ceiling, z - l - 0.03f, z + l + 0.03f, Chrome, false, Faces.Top);
            Glow(x - w, x + w, ceiling - 0.05f, ceiling - 0.04f, z - l, z + l, new Look(255, 250, 235));
        }

        /// <summary>A round lamp against the ceiling.</summary>
        public void CeilingLamp(float x, float ceiling, float z, float radius = 0.2f)
        {
            Round(x, ceiling - 0.04f, z, radius + 0.02f, radius + 0.02f, 0.04f, Brass, 12, false);
            Round(x, ceiling - 0.1f, z, radius * 0.75f, radius, 0.08f, Bulb, 12, false, true);
            Under(x, ceiling - 0.1f, z, radius * 0.75f);
        }

        public void FloorLamp(float x, float y, float z, Look shade)
        {
            Shadow3(x, y, z, 0.14f);
            Round(x, y + 0.01f, z, 0.15f, 0.13f, 0.025f, Black, 10);
            Round(x, y + 0.03f, z, 0.013f, 0.013f, 1.4f, Black, 5, false);
            Round(x, y + 1.38f, z, 0.2f, 0.13f, 0.26f, shade, 12, false, true, true);
            Block3(x, y, z, 0.12f, 1.5f);
        }

        public void TableLamp(float x, float y, float z, Look foot, Look shade)
        {
            Round(x, y, z, 0.07f, 0.03f, 0.16f, foot, 8, false);
            Round(x, y + 0.16f, z, 0.012f, 0.012f, 0.08f, Brass, 5, false);
            Round(x, y + 0.2f, z, 0.12f, 0.08f, 0.15f, shade, 10, false, true, true);
        }

        /// <summary>A lamp on a wall; the place is on the wall and <paramref name="turn"/> is the way it looks.</summary>
        public void WallLamp(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Box(-0.05f, 0.05f, -0.09f, 0.09f, 0f, 0.02f, Brass, false, Faces.Back);
            Box(-0.01f, 0.01f, 0f, 0.02f, 0.02f, 0.1f, Brass);
            Round(0f, -0.02f, 0.11f, 0.05f, 0.09f, 0.16f, Bulb, 8, false, true, true);
            End();
        }

        private void Shadow3(float x, float y, float z, float r)
        {
            Begin(x, y, z, 0f);
            Shadow(-r * 0.6f, r * 0.6f, -r * 0.6f, r * 0.6f, r * 1.2f);
            End();
        }

        private void Block3(float x, float y, float z, float r, float height)
        {
            mesh.Solid(new Vector3(x - r, y, z - r), new Vector3(x + r, y + height, z + r));
        }
    }
}
