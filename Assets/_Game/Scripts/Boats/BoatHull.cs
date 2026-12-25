using System;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>
    /// The outside of a hull as a smooth skin: slices along the boat, from the edge down to the keel, with a raked bow, a coloured stripe and dark paint
    /// under water. The corners share their light, so the sides look round.
    /// </summary>
    public sealed class BoatHull
    {
        public Func<float, float> half;
        public Func<float, float> rim;
        public float back;
        public float front;
        public float bottom;

        /// <summary>How far the bow leans forward from the keel to the edge.</summary>
        public float rake;

        /// <summary>The width at the water as a part of that at the edge.</summary>
        public float waist = 0.9f;
        public int slices = 22;
        public Color32 paint;
        public Color32 stripe;
        public Color32 below = new Color32(92, 34, 32, 0);

        private const int Rows = 7;

        private Vector3 At(float t, int row, out float along)
        {
            // Slices closer together towards the bow, where the sides turn quickly.
            along = Mathf.Lerp(back, front, 1f - Mathf.Pow(1f - t, 1.6f));
            float w = half(along);
            float top = rim(along);
            float bowness = Mathf.InverseLerp(Mathf.Lerp(back, front, 0.45f), front, along);
            bowness *= bowness;
            float part;
            float y;
            float pull;
            switch (row)
            {
                case 0: part = 1f; y = top; pull = 0f; break;
                case 1: part = 0.99f; y = Mathf.Lerp(top, 0.1f, 0.28f); pull = 0.12f; break;
                case 2: part = Mathf.Lerp(waist, 1f, 0.45f); y = Mathf.Lerp(top, 0.1f, 0.66f); pull = 0.3f; break;
                case 3: part = Mathf.Lerp(waist, 1f, 0.15f); y = 0.13f; pull = 0.5f; break;
                case 4: part = waist; y = 0.05f; pull = 0.55f; break;
                case 5: part = waist * 0.86f; y = bottom * 0.45f; pull = 0.75f; break;
                default: part = 0f; y = bottom; pull = 1f; break;
            }
            return new Vector3(w * part, y, along - rake * pull * bowness);
        }

        public void Build(CityMesh m)
        {
            Vector3[,] p = new Vector3[slices + 1, Rows];
            for (int i = 0; i <= slices; i++)
            {
                for (int r = 0; r < Rows; r++)
                {
                    p[i, r] = At(i / (float)slices, r, out _);
                }
            }
            for (int r = 0; r + 1 < Rows; r++)
            {
                Color32 colour = r == 3 ? stripe : r > 3 ? below : paint;
                for (int side = -1; side <= 1; side += 2)
                {
                    int first = m.vertices.Count;
                    for (int i = 0; i <= slices; i++)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            Vector3 at = p[i, r + k];
                            Vector3 along = p[Mathf.Min(i + 1, slices), r + k] - p[Mathf.Max(i - 1, 0), r + k];
                            Vector3 down = p[i, Mathf.Min(r + k + 1, Rows - 1)] - p[i, Mathf.Max(r + k - 1, 0)];
                            Vector3 normal = Vector3.Cross(down, along).normalized;
                            normal = normal.sqrMagnitude < 0.5f ? Vector3.forward : normal.x < -0.01f ? -normal : normal;
                            m.Corner(new Vector3(at.x * side, at.y, at.z), new Vector3(normal.x * side, normal.y, normal.z), colour);
                        }
                    }
                    for (int i = 0; i < slices; i++)
                    {
                        int a = first + i * 2;
                        Vector3 outward = new Vector3(side, r >= 5 ? -2f : 0f, 0.2f);
                        m.Join(a, a + 1, a + 2, outward);
                        m.Join(a + 1, a + 3, a + 2, outward);
                    }
                }
            }
            // The flat stern.
            for (int r = 0; r + 1 < Rows; r++)
            {
                Vector3 a = p[0, r];
                Vector3 b = p[0, r + 1];
                m.Face(new Vector3(-a.x, a.y, back), new Vector3(a.x, a.y, back), new Vector3(b.x, b.y, back), new Vector3(-b.x, b.y, back), Vector3.back, r == 3 ? stripe : r > 3 ? below : paint);
            }
        }

        /// <summary>The edge on top with some thickness, and the inner side down to a height, where it is "foot" times as wide.</summary>
        public void Edge(CityMesh m, float thick, Func<float, float> floor, Color32 edge, Color32 inner, float foot = 1f)
        {
            for (int i = 0; i < slices; i++)
            {
                Vector3 a = At(i / (float)slices, 0, out _);
                Vector3 b = At((i + 1) / (float)slices, 0, out _);
                Vector3 ia = Inner(a, thick);
                Vector3 ib = Inner(b, thick);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 s = new Vector3(side, 1f, 1f);
                    m.Face(Vector3.Scale(a, s), Vector3.Scale(b, s), Vector3.Scale(ib, s), Vector3.Scale(ia, s), Vector3.up, edge);
                    float fa = floor(ia.z);
                    float fb = floor(ib.z);
                    if (fa < ia.y || fb < ib.y)
                    {
                        m.Face(Vector3.Scale(ia, s), Vector3.Scale(ib, s), new Vector3(ib.x * foot * side, fb, ib.z), new Vector3(ia.x * foot * side, fa, ia.z), new Vector3(-side, 0f, -0.2f), inner);
                    }
                }
            }
        }

        private Vector3 Inner(Vector3 p, float thick)
        {
            float z = Mathf.Min(p.z, front - thick * 1.6f);
            return new Vector3(Mathf.Max(0f, Mathf.Min(p.x, half(z)) - thick), p.y, z);
        }
    }
}
