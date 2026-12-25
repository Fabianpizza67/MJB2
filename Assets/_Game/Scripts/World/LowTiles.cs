using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World
{
    /// <summary>
    /// Cuts a combined mesh of Low into tiles. The blocks the city is merged in are 160 metres, and a weak graphics card would work out all corners of a whole
    /// block for the few metres of it that are in view or throw a shadow.
    /// </summary>
    public static class LowTiles
    {
        public const float Size = 64f;
        /// <summary>Not worth cutting.</summary>
        private const int Small = 1500;

        /// <summary>The tiles together are the same triangles. The mesh that was given is one of them or is thrown away.</summary>
        public static List<Mesh> Cut(Mesh whole)
        {
            List<Mesh> tiles = new List<Mesh>();
            int[] triangles = whole.triangles;
            if (triangles.Length / 3 < Small)
            {
                Finish(whole, triangles);
                tiles.Add(whole);
                return tiles;
            }
            Vector3[] positions = whole.vertices;
            Vector3[] normals = whole.normals;
            Color32[] colours = whole.colors32;
            Dictionary<Vector2Int, List<int>> parts = new Dictionary<Vector2Int, List<int>>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 middle = (positions[triangles[i]] + positions[triangles[i + 1]] + positions[triangles[i + 2]]) / 3f;
                Vector2Int key = new Vector2Int(Mathf.FloorToInt(middle.x / Size), Mathf.FloorToInt(middle.z / Size));
                if (!parts.TryGetValue(key, out List<int> list))
                {
                    parts[key] = list = new List<int>();
                }
                list.Add(triangles[i]);
                list.Add(triangles[i + 1]);
                list.Add(triangles[i + 2]);
            }
            int[] place = new int[positions.Length];
            foreach (KeyValuePair<Vector2Int, List<int>> part in parts)
            {
                System.Array.Clear(place, 0, place.Length);
                List<Vector3> p = new List<Vector3>();
                List<Vector3> n = new List<Vector3>();
                List<Color32> c = new List<Color32>();
                int[] own = new int[part.Value.Count];
                for (int i = 0; i < own.Length; i++)
                {
                    int old = part.Value[i];
                    if (place[old] == 0)
                    {
                        p.Add(positions[old]);
                        n.Add(normals[old]);
                        c.Add(colours[old]);
                        place[old] = p.Count;
                    }
                    own[i] = place[old] - 1;
                }
                Mesh tile = new Mesh { name = whole.name + "_" + part.Key.x + "_" + part.Key.y };
                tile.indexFormat = IndexFormat.UInt32;
                tile.SetVertices(p);
                tile.SetNormals(n);
                tile.SetColors(c);
                Finish(tile, own);
                tiles.Add(tile);
            }
            BuildingKit.DestroyObject(whole);
            return tiles;
        }

        private static void Finish(Mesh mesh, int[] triangles)
        {
            mesh.indexFormat = mesh.vertexCount < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
