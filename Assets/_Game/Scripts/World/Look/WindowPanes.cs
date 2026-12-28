using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// For the merged windows of the old city: writes for every corner of a pane its place in the window (0 to 1, seen from outside) and the size of
    /// the window in metres, for the shader CityGame/Window. A width below zero says that the real rooms of the town hall are behind it.
    /// </summary>
    public static class WindowPanes
    {
        /// <summary>The material of the panes, on Low also what is drawn.</summary>
        public const string Glass = "Glass_Dark";

        private const int CubeCorners = 24;

        public static void Write(Mesh merged, List<CombineInstance> parts, Matrix4x4 toWorld)
        {
            IslandBuilding hall = IslandData.Current.Find("hall");
            List<Vector4> panes = new List<Vector4>(merged.vertexCount);
            for (int i = 0; i < parts.Count; i++)
            {
                Mesh part = parts[i].mesh;
                if (part.vertexCount != CubeCorners)
                {
                    for (int v = 0; v < part.vertexCount; v++)
                    {
                        panes.Add(Vector4.zero);
                    }
                    continue;
                }
                Matrix4x4 place = toWorld * parts[i].transform;
                Vector3 size = place.lossyScale;
                bool real = hall != null && In(hall, place.MultiplyPoint3x4(Vector3.zero));
                Vector3[] corners = part.vertices;
                Vector3[] normals = part.normals;
                for (int v = 0; v < corners.Length; v++)
                {
                    Vector3 n = normals[v];
                    if (Mathf.Abs(n.y) > 0.5f)
                    {
                        panes.Add(Vector4.zero);
                        continue;
                    }
                    bool front = Mathf.Abs(n.z) > 0.5f;
                    // To the right for somebody who looks at this side, as CityRight in the shader.
                    float u = front ? -corners[v].x * Mathf.Sign(n.z) : corners[v].z * Mathf.Sign(n.x);
                    float wide = front ? size.x : size.z;
                    panes.Add(new Vector4(u + 0.5f, corners[v].y + 0.5f, real ? -wide : wide, size.y));
                }
            }
            if (panes.Count == merged.vertexCount)
            {
                merged.SetUVs(1, panes);
            }
        }

        /// <summary>The two storeys of the town hall that have rooms.</summary>
        private static bool In(IslandBuilding hall, Vector3 world)
        {
            Vector3 p = hall.Local(world);
            return Mathf.Abs(p.x) < hall.width * 0.5f && p.z < 0.4f && p.z > -2f && p.y > 0f && p.y < 7f;
        }
    }
}
