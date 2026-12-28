using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// The wheel of a parked bike: a tyre with spokes instead of a closed disc. Same size as the cylinder it replaces (1 across, 2 high along Y)
    /// and about as many triangles, so it costs nothing extra on any level.
    /// </summary>
    public static class OpenWheel
    {
        private const int Parts = 12;
        private const int Spokes = 3;
        private const float Outer = 0.5f;
        private const float Inner = 0.435f;
        private const float SpokeHalf = 0.006f;
        private static Mesh mesh;

        /// <summary>True for the wheels that StreetDetails gives the bikes in the racks.</summary>
        public static bool Fits(MeshRenderer renderer)
        {
            return renderer.name == "Wheel" && renderer.gameObject.layer == CityLayers.Detail;
        }

        public static Mesh Shape
        {
            get
            {
                if (mesh == null)
                {
                    mesh = Make();
                }
                return mesh;
            }
        }

        private static Vector3 Round(float turn, float radius, float y)
        {
            float a = turn / Parts * 2f * Mathf.PI;
            return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
        }

        private static Mesh Make()
        {
            List<Vector3> v = new List<Vector3>();
            List<Vector3> n = new List<Vector3>();
            List<int> t = new List<int>();
            for (int i = 0; i < Parts; i++)
            {
                Vector3 outward = Round(i + 0.5f, 1f, 0f);
                Quad(v, n, t, Round(i, Outer, -1f), Round(i + 1, Outer, -1f), Round(i + 1, Outer, 1f), Round(i, Outer, 1f), outward);
                for (int s = -1; s <= 1; s += 2)
                {
                    Quad(v, n, t, Round(i, Outer, s), Round(i + 1, Outer, s), Round(i + 1, Inner, s), Round(i, Inner, s), Vector3.up * s);
                }
            }
            for (int i = 0; i < Spokes; i++)
            {
                float a = i * Mathf.PI / Spokes;
                Vector3 along = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 aside = new Vector3(-along.z, 0f, along.x) * SpokeHalf;
                for (int s = -1; s <= 1; s += 2)
                {
                    Quad(v, n, t, along * -Inner - aside, along * Inner - aside, along * Inner + aside, along * -Inner + aside, Vector3.up * s);
                }
            }
            Mesh made = new Mesh { name = "OpenWheel" };
            made.SetVertices(v);
            made.SetNormals(n);
            made.SetUVs(0, new Vector2[v.Count]);
            made.SetTriangles(t, 0);
            made.RecalculateTangents();
            made.RecalculateBounds();
            return made;
        }

        private static void Quad(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int at = v.Count;
            v.Add(a);
            v.Add(b);
            v.Add(c);
            v.Add(d);
            for (int i = 0; i < 4; i++)
            {
                n.Add(normal);
            }
            bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
            t.Add(at);
            t.Add(at + (turned ? 2 : 1));
            t.Add(at + (turned ? 1 : 2));
            t.Add(at);
            t.Add(at + (turned ? 3 : 2));
            t.Add(at + (turned ? 2 : 3));
        }
    }
}
