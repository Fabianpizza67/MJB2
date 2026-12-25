using CityGame.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Town.Scene
{
    /// <summary>Low only: a soft dark spot under everybody and every car of the town in one draw call, where the other levels have real shadows.</summary>
    public static class TownBlobs
    {
        private const int Most = 160;
        private const float Lift = 0.035f;

        private static readonly Matrix4x4[] Places = new Matrix4x4[Most];
        private static Mesh square;
        private static Material material;
        private static int count;

        public static void Begin()
        {
            count = 0;
        }

        public static void Add(Vector3 at, float yaw, float width, float length)
        {
            if (count < Most)
            {
                Places[count++] = Matrix4x4.TRS(at + Vector3.up * Lift, Quaternion.Euler(0f, yaw, 0f), new Vector3(width, 1f, length));
            }
        }

        public static void Draw()
        {
            if (count == 0)
            {
                return;
            }
            if (material == null)
            {
                material = Resources.Load<Material>("World/Blob");
                square = new Mesh { name = "Blob", hideFlags = HideFlags.DontSave };
                square.SetVertices(new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) });
                square.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            }
            RenderParams how = new RenderParams(material) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(Vector3.zero, Vector3.one * 4000f), layer = CityLayers.Props };
            Graphics.RenderMeshInstanced(how, square, 0, Places, count);
        }
    }
}
