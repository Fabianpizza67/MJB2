using UnityEngine;

namespace CityGame.World.Expansion
{
    /// <summary>A 1 x 1 m quad in the XZ plane facing up (2 triangles), scaled per water area.</summary>
    public static class WaterQuad
    {
        private static Mesh mesh;

        public static Mesh Mesh
        {
            get
            {
                if (mesh == null)
                {
                    mesh = new Mesh { name = "WaterQuad" };
                    mesh.vertices = new[]
                    {
                        new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                        new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f)
                    };
                    mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                    mesh.tangents = new[]
                    {
                        new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f)
                    };
                    mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                    mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                    mesh.RecalculateBounds();
                }
                return mesh;
            }
        }
    }
}
