using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.Details
{
    /// <summary>
    /// Shapes for the detail pass. Details never get colliders (collision must be the same on every quality
    /// level, and Low does not draw details), always get a detail layer, and only large ones cast shadows.
    /// </summary>
    public static class DetailKit
    {
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, int layer, bool shadows = false)
        {
            return Box(parent, name, center, size, Quaternion.identity, material, layer, shadows);
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Material material,
            int layer, bool shadows = false)
        {
            GameObject go = BuildingKit.Box(parent, name, center, size, rotation, material, false);
            return Finish(go, layer, shadows);
        }

        /// <summary>Vertical cylinder standing on <paramref name="bottom"/> (local space).</summary>
        public static GameObject Cylinder(Transform parent, string name, Vector3 bottom, float radius, float height, Material material,
            int layer, bool shadows = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = bottom + new Vector3(0f, height * 0.5f, 0f);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = BuildingKit.CylinderMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return Finish(go, layer, shadows);
        }

        /// <summary>Flat disc whose face points along <paramref name="rotation"/>'s up axis.</summary>
        public static GameObject Disc(Transform parent, string name, Vector3 center, Quaternion rotation, float diameter, float thickness,
            Material material, int layer)
        {
            return Finish(PropKit.Disc(parent, name, center, rotation, diameter, thickness, material), layer, false);
        }

        /// <summary>A rounded lump (low-poly octagonal prism, 32 triangles) for shrubs, flowers and caps.</summary>
        public static GameObject Sphere(Transform parent, string name, Vector3 center, Vector3 size, Material material, int layer)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = PropKit.OctagonMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return Finish(go, layer, false);
        }

        /// <summary>Square bar from <paramref name="a"/> to <paramref name="b"/> (local space): cables, rails, frames.</summary>
        public static GameObject Bar(Transform parent, string name, Vector3 a, Vector3 b, float thickness, Material material, int layer)
        {
            Vector3 direction = b - a;
            float length = direction.magnitude;
            if (length < 0.001f)
            {
                return null;
            }
            Quaternion rotation = Quaternion.LookRotation(direction / length, Mathf.Abs(direction.y) > length * 0.99f ? Vector3.forward : Vector3.up);
            return Box(parent, name, (a + b) * 0.5f, new Vector3(thickness, thickness, length), rotation, material, layer);
        }

        private static GameObject Finish(GameObject go, int layer, bool shadows)
        {
            go.layer = layer;
            go.GetComponent<MeshRenderer>().shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Deterministic 0..1 random from a world position and a salt, so details match on every machine.</summary>
        public static float Hash(Vector3 position, int salt)
        {
            int x = Mathf.RoundToInt(position.x * 10f);
            int z = Mathf.RoundToInt(position.z * 10f);
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + salt * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
