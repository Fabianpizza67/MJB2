using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Finds the places where somebody in the street looks through a building. A face is drawn from one side only; when its wrong side can be seen from
    /// outside with nothing in between, there is a hole. Every face is looked at from eye height, close to the wall and further away, all around.
    /// </summary>
    public sealed class SeeThrough
    {
        private const float Eye = 1.7f;
        private const float Smallest = 0.003f;
        private static readonly float[] Away = { 0.12f, 0.6f, 2.5f, 8f, 20f };

        private readonly List<Vector3> corners = new List<Vector3>();
        private readonly List<bool> bothSides = new List<bool>();

        public int Count => corners.Count / 3;

        public void Add(CityMesh m)
        {
            for (int i = 0; i < m.triangles.Count; i++)
            {
                corners.Add(m.vertices[m.triangles[i]].position);
                if (i % 3 == 0)
                {
                    bothSides.Add(false);
                }
            }
        }

        /// <summary>A closed box that only takes away the view: the rooms behind doors and windows, which are made when somebody is near.</summary>
        public void Fill(Vector3 min, Vector3 max, System.Func<Vector3, Vector3> place)
        {
            CityMesh box = new CityMesh();
            box.Box(min, max, default);
            for (int i = 0; i < box.triangles.Count; i++)
            {
                corners.Add(place(box.vertices[box.triangles[i]].position));
                if (i % 3 == 0)
                {
                    bothSides.Add(true);
                }
            }
        }

        /// <summary>Everything that is drawn under an object, in the space of that object.</summary>
        public void Add(Transform root)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                MeshRenderer drawn = filter.GetComponent<MeshRenderer>();
                if (mesh == null || drawn == null || drawn.sharedMaterial == null || !mesh.isReadable || filter.GetComponent<TMPro.TextMeshPro>() != null)
                {
                    continue;
                }
                Matrix4x4 place = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                bool both = drawn.sharedMaterial.HasProperty("_Cull") && drawn.sharedMaterial.GetFloat("_Cull") < 0.5f;
                bool turned = place.determinant < 0f;
                Vector3[] points = mesh.vertices;
                int[] order = mesh.triangles;
                for (int i = 0; i + 2 < order.Length; i += 3)
                {
                    corners.Add(place.MultiplyPoint3x4(points[order[i]]));
                    corners.Add(place.MultiplyPoint3x4(points[order[turned ? i + 2 : i + 1]]));
                    corners.Add(place.MultiplyPoint3x4(points[order[turned ? i + 1 : i + 2]]));
                    bothSides.Add(both);
                }
            }
        }

        /// <summary>The middles of the faces that are seen from the wrong side, at most <paramref name="most"/> of them. The ground is at <paramref name="ground"/>;
        /// <paramref name="indoors"/> tells which places are inside the walls, where nobody looks from.</summary>
        public List<string> Find(float ground, int most, System.Func<Vector3, bool> indoors)
        {
            Vector3[] at = corners.ToArray();
            Bounds all = new Bounds(at[0], Vector3.zero);
            for (int i = 0; i < at.Length; i++)
            {
                if (at[i].y > ground + 0.6f)
                {
                    all.Encapsulate(at[i]);
                }
            }
            List<Vector3> eyes = new List<Vector3>();
            for (int d = 0; d < Away.Length; d++)
            {
                Vector3 min = all.min - Vector3.one * Away[d];
                Vector3 max = all.max + Vector3.one * Away[d];
                int around = d < 3 ? 6 : 3;
                for (int i = 0; i < around; i++)
                {
                    float t = (i + 0.5f) / around;
                    float x = Mathf.Lerp(min.x, max.x, t);
                    float z = Mathf.Lerp(min.z, max.z, t);
                    eyes.Add(new Vector3(x, ground + Eye, min.z));
                    eyes.Add(new Vector3(x, ground + Eye, max.z));
                    eyes.Add(new Vector3(min.x, ground + Eye, z));
                    eyes.Add(new Vector3(max.x, ground + Eye, z));
                }
            }
            // Somebody who stands under the edge of the roof, against the wall.
            for (int i = 0; i < 8; i++)
            {
                float t = (i + 0.5f) / 8f;
                for (int d = 1; d <= 2; d++)
                {
                    float x = Mathf.Lerp(all.min.x, all.max.x, t);
                    float z = Mathf.Lerp(all.min.z, all.max.z, t);
                    eyes.Add(new Vector3(x, ground + Eye, all.min.z + d * 0.18f));
                    eyes.Add(new Vector3(x, ground + Eye, all.max.z - d * 0.18f));
                    eyes.Add(new Vector3(all.min.x + d * 0.18f, ground + Eye, z));
                    eyes.Add(new Vector3(all.max.x - d * 0.18f, ground + Eye, z));
                }
            }
            eyes.RemoveAll(e => indoors(e) || InSomething(at, e));
            List<string> found = new List<string>();
            int count = 0;
            Parallel.For(0, Count, t =>
            {
                if (bothSides[t] || Volatile.Read(ref count) >= most)
                {
                    return;
                }
                Vector3 a = at[t * 3];
                Vector3 b = at[t * 3 + 1];
                Vector3 c = at[t * 3 + 2];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                float edge = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude));
                // Too thin to see anything through, and at the end of the map too thin to measure.
                if (normal.magnitude * 0.5f < Smallest || normal.magnitude < edge * 0.04f || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < ground + 0.6f)
                {
                    return;
                }
                normal.Normalize();
                for (int s = 0; s < 6; s++)
                {
                    // Near the corners as well: an overhang is only the edge of a large face.
                    float u = s == 0 ? 0.34f : s == 1 ? 0.96f : s < 4 ? 0.02f : 0.49f;
                    float v = s == 0 ? 0.33f : s == 2 ? 0.96f : s < 4 ? 0.02f : s == 4 ? 0.49f : 0.02f;
                    Vector3 p = a * (1f - u - v) + b * u + c * v;
                    for (int e = 0; e < eyes.Count; e++)
                    {
                        // Not along a face either: glass a few millimetres before its frame is no hole.
                        if (Vector3.Dot((eyes[e] - p).normalized, normal) < -0.06f && Free(at, eyes[e], p, t))
                        {
                            if (Interlocked.Increment(ref count) <= most)
                            {
                                lock (found)
                                {
                                    found.Add(p.ToString("F2") + " looks to " + normal.ToString("F1") + " seen from " + eyes[e].ToString("F1"));
                                }
                            }
                            return;
                        }
                    }
                }
            });
            return found;
        }

        /// <summary>Inside a closed thing (a post, a pump): more faces are seen from behind than from the front in every direction.</summary>
        private bool InSomething(Vector3[] at, Vector3 eye)
        {
            for (int k = 0; k < 3; k++)
            {
                Vector3 way = (k == 0 ? new Vector3(1f, 0.013f, 0.021f) : k == 1 ? new Vector3(-0.017f, 0.011f, 1f) : new Vector3(0.019f, 1f, 0.023f)).normalized;
                int behind = 0;
                for (int t = 0; t < Count; t++)
                {
                    if (Hit(at, t, eye, way) > 0f)
                    {
                        behind += Vector3.Dot(Vector3.Cross(at[t * 3 + 1] - at[t * 3], at[t * 3 + 2] - at[t * 3]), way) > 0f ? 1 : -1;
                    }
                }
                if (behind <= 0)
                {
                    return false;
                }
            }
            return true;
        }

        private bool Free(Vector3[] at, Vector3 eye, Vector3 p, int own)
        {
            Vector3 way = p - eye;
            float length = way.magnitude;
            way /= length;
            for (int t = 0; t < Count; t++)
            {
                if (t != own)
                {
                    float d = Hit(at, t, eye, way);
                    if (d > 0f && d < length + 0.004f)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static float Hit(Vector3[] at, int t, Vector3 from, Vector3 way)
        {
            Vector3 a = at[t * 3];
            Vector3 e1 = at[t * 3 + 1] - a;
            Vector3 e2 = at[t * 3 + 2] - a;
            Vector3 p = Vector3.Cross(way, e2);
            float det = Vector3.Dot(e1, p);
            if (det > -1e-7f && det < 1e-7f)
            {
                return -1f;
            }
            Vector3 s = from - a;
            float u = Vector3.Dot(s, p) / det;
            if (u < -0.0001f || u > 1.0001f)
            {
                return -1f;
            }
            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(way, q) / det;
            return v < -0.0001f || u + v > 1.0001f ? -1f : Vector3.Dot(e2, q) / det;
        }
    }
}
