using CityGame.Characters;
using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Medical.Scene
{
    /// <summary>A stretcher on wheels, in front of whoever pushes it. One mesh for all of them.</summary>
    public static class StretcherMesh
    {
        private static Mesh mesh;

        public static GameObject Make(Transform by, Vector3 top)
        {
            GameObject go = new GameObject("Stretcher");
            go.layer = by.gameObject.layer;
            go.transform.SetParent(by, false);
            go.transform.localPosition = new Vector3(top.x, 0f, top.z);
            go.AddComponent<MeshFilter>().sharedMesh = Shape(top.y);
            MeshRenderer look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = CharacterMeshCache.WorldMaterial;
            look.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>For the pictures and the rooms.</summary>
        public static Mesh Shape(float top)
        {
            if (mesh != null)
            {
                return mesh;
            }
            BodyMeshKit kit = new BodyMeshKit();
            Color32 steel = new Color32(172, 180, 186, 255);
            Color32 dark = new Color32(48, 52, 58, 255);
            Color32 sheet = new Color32(228, 232, 230, 255);
            Color32 orange = new Color32(232, 126, 40, 255);
            float y = top - 0.02f;
            kit.Box(new Vector3(0f, y - 0.05f, 0f), new Vector3(0.56f, 0.09f, 1.92f), orange);
            kit.Box(new Vector3(0f, y, 0.1f), new Vector3(0.53f, 0.02f, 1.68f), sheet);
            kit.Box(new Vector3(0f, y + 0.03f, -0.78f), new Vector3(0.44f, 0.07f, 0.28f), sheet);
            for (int s = -1; s <= 1; s += 2)
            {
                kit.Box(new Vector3(s * 0.3f, y - 0.07f, 0f), new Vector3(0.035f, 0.035f, 2.14f), steel);
                kit.Box(new Vector3(s * 0.31f, y + 0.09f, 0f), new Vector3(0.022f, 0.022f, 0.9f), steel);
                for (int e = -1; e <= 1; e += 2)
                {
                    kit.Box(new Vector3(s * 0.31f, y + 0.02f, e * 0.44f), new Vector3(0.02f, 0.14f, 0.02f), steel);
                    kit.Box(new Vector3(s * 0.24f, (y - 0.09f) * 0.5f + 0.06f, e * 0.42f), new Vector3(0.03f, y - 0.14f, 0.03f), Quaternion.Euler(e * 14f, 0f, 0f), steel);
                    kit.Ball(new Vector3(s * 0.24f, 0.07f, e * 0.52f), new Vector3(0.025f, 0.07f, 0.07f), 10, 6, dark);
                }
            }
            for (int e = -1; e <= 1; e += 2)
            {
                kit.Box(new Vector3(0f, 0.16f, e * 0.5f), new Vector3(0.5f, 0.03f, 0.03f), steel);
                kit.Box(new Vector3(0f, y + 0.012f, e * 0.36f), new Vector3(0.56f, 0.012f, 0.06f), dark);
            }
            mesh = kit.ToMesh("Stretcher");
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return mesh;
        }
    }
}
