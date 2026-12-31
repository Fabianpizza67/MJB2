using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>The fronts of canal houses above the eaves, and the rims of awnings.</summary>
    public static partial class HomeBuilder
    {
        private static void Gable(CityMesh m, IslandBuilding b, float half, float h, float peak, Color32 brick)
        {
            const float thick = 0.35f;
            switch (b.gable)
            {
                case 0:
                    // Steps.
                    const int steps = 4;
                    for (int i = 0; i < steps; i++)
                    {
                        float w = half * (1f - (float)i / steps);
                        float y0 = h + peak * i / steps;
                        float y1 = h + peak * (i + 1) / steps;
                        m.Kind = SurfaceKind.Brick;
                        m.Box(new Vector3(-w, y0, -thick), new Vector3(w, y1, 0f), brick, false, Faces.Bottom);
                        m.Kind = SurfaceKind.Plain;
                        m.Box(new Vector3(-w - 0.03f, y1, -thick - 0.03f), new Vector3(w + 0.03f, y1 + 0.08f, 0.04f), White);
                    }
                    break;
                case 1:
                    // A neck with white shoulders.
                    m.Kind = SurfaceKind.Brick;
                    m.Box(new Vector3(-half * 0.45f, h, -thick), new Vector3(half * 0.45f, h + peak, 0f), brick, false, Faces.Bottom);
                    m.Kind = SurfaceKind.Plain;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Wedge(m, new Vector3(s * half * 0.45f, h, 0f), new Vector3(s * half, h, 0f), new Vector3(s * half * 0.45f, h + peak * 0.75f, 0f), new Vector3(s, 1f, 0f));
                    }
                    m.Box(new Vector3(-half * 0.52f, h + peak, -thick), new Vector3(half * 0.52f, h + peak + 0.16f, 0.08f), White);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Wedge(m, new Vector3(0f, h + peak + 0.16f, 0f), new Vector3(s * half * 0.45f, h + peak + 0.16f, 0f), new Vector3(0f, h + peak + 0.75f, 0f), new Vector3(s, 1f, 0f));
                    }
                    break;
                case 2:
                    // A plain point with white edges.
                    m.Kind = SurfaceKind.Brick;
                    m.Triangle(new Vector3(-half, h, 0f), new Vector3(half, h, 0f), new Vector3(0f, h + peak, 0f), Vector3.forward, brick);
                    m.Triangle(new Vector3(-half, h, -thick), new Vector3(half, h, -thick), new Vector3(0f, h + peak, -thick), Vector3.back, brick);
                    m.Kind = SurfaceKind.Plain;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 low = new Vector3(s * half, h, 0f);
                        Vector3 top = new Vector3(0f, h + peak, 0f);
                        Vector3 up = Vector3.up * 0.16f;
                        m.Face(low, top, top + up, low + up, Vector3.forward, White);
                        m.Face(low + up, top + up, top + up + Vector3.back * thick, low + up + Vector3.back * thick, new Vector3(s, 1f, 0f), White);
                        m.Face(low + Vector3.back * thick, top + Vector3.back * thick, top + up + Vector3.back * thick, low + up + Vector3.back * thick, Vector3.back, White);
                        m.Face(low, low + Vector3.back * thick, low + up + Vector3.back * thick, low + up, new Vector3(s, 0f, 0f), White);
                    }
                    break;
                default:
                    // Straight with a heavy cornice.
                    m.Kind = SurfaceKind.Brick;
                    m.Box(new Vector3(-half, h, -thick), new Vector3(half, h + 0.6f, 0f), brick, false, Faces.Bottom);
                    m.Kind = SurfaceKind.Plain;
                    m.Box(new Vector3(-half - 0.04f, h + 0.6f, -thick), new Vector3(half + 0.04f, h + 0.95f, 0.22f), White);
                    break;
            }
        }

        /// <summary>A white triangle as thick as the gable: its front, its back and the side that goes down from the top.</summary>
        private static void Wedge(CityMesh m, Vector3 foot, Vector3 end, Vector3 top, Vector3 outward)
        {
            Vector3 deep = Vector3.back * 0.35f;
            m.Triangle(foot, end, top, Vector3.forward, White);
            m.Triangle(foot + deep, end + deep, top + deep, Vector3.back, White);
            m.Face(end, top, top + deep, end + deep, outward, White);
        }

        /// <summary>The front and the two ends of an awning, which is two layers of cloth.</summary>
        internal static void AwningRim(CityMesh m, float x0, float width, float at, float drop, float reach, Color32 colour)
        {
            float x1 = x0 + width;
            m.Face(new Vector3(x0, at - drop - 0.02f, reach), new Vector3(x1, at - drop - 0.02f, reach), new Vector3(x1, at - drop, reach), new Vector3(x0, at - drop, reach), Vector3.forward, colour);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s < 0 ? x0 : x1;
                m.Face(new Vector3(x, at - drop - 0.02f, reach), new Vector3(x, at - 0.02f, 0.05f), new Vector3(x, at, 0.05f), new Vector3(x, at - drop, reach), new Vector3(s, 0f, 0f), colour);
            }
        }
    }
}
