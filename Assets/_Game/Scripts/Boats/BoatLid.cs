using System;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Boats
{
    /// <summary>A lid nobody sees across the inside of a hull: the water behind it is not drawn, so the sea never stands in a boat.</summary>
    public static class BoatLid
    {
        /// <summary>After everything solid; the water comes just after it.</summary>
        public const int Queue = 2450;

        private static Material material;

        public static GameObject Make(Transform root, string name, Func<float, float> halfAt, float from, float to, float height)
        {
            if (material == null)
            {
                material = Resources.Load<Material>("World/WaterLid");
            }
            const int pieces = 14;
            Vector3[] corners = new Vector3[(pieces + 1) * 2];
            int[] triangles = new int[pieces * 6];
            for (int i = 0; i <= pieces; i++)
            {
                float z = Mathf.Lerp(from, to, i / (float)pieces);
                float half = Mathf.Max(0f, halfAt(z));
                corners[i * 2] = new Vector3(-half, height, z);
                corners[i * 2 + 1] = new Vector3(half, height, z);
                if (i < pieces)
                {
                    int t = i * 6;
                    int c = i * 2;
                    triangles[t] = c;
                    triangles[t + 1] = c + 2;
                    triangles[t + 2] = c + 1;
                    triangles[t + 3] = c + 1;
                    triangles[t + 4] = c + 2;
                    triangles[t + 5] = c + 3;
                }
            }
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, vertices = corners, triangles = triangles };
            mesh.RecalculateBounds();
            GameObject lid = IslandWorld.MeshObject(root, name, mesh, material, false);
            lid.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return lid;
        }
    }
}
