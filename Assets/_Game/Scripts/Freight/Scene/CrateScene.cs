using System.Collections.Generic;
using CityGame.Boats;
using CityGame.Characters;
using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Freight.Scene
{
    /// <summary>The wooden crates on the ground, on every computer with a picture. One mesh and one material for all of them.</summary>
    public static class CrateScene
    {
        private static readonly Dictionary<long, GameObject> Shown = new Dictionary<long, GameObject>();
        private static readonly Vector3 Size = new Vector3(0.62f, 0.46f, 0.48f);
        private static Mesh mesh;

        public static int Count => Shown.Count;

        public static void Set(long id, bool stands, Vector3 at, float yaw)
        {
            Shown.TryGetValue(id, out GameObject go);
            if (!stands)
            {
                Shown.Remove(id);
                if (go != null)
                {
                    Object.Destroy(go);
                }
                return;
            }
            if (go == null)
            {
                Shown[id] = go = Make(id);
            }
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw + id % 7 * 9f, 0f));
        }

        public static void Clear()
        {
            foreach (GameObject go in Shown.Values)
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }
            Shown.Clear();
        }

        private static GameObject Make(long id)
        {
            GameObject go = new GameObject("Crate " + id);
            go.AddComponent<MeshFilter>().sharedMesh = Shape();
            MeshRenderer look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = CharacterMeshCache.WorldMaterial;
            look.shadowCastingMode = ShadowCastingMode.Off;
            BoxCollider box = go.AddComponent<BoxCollider>();
            // A little bigger than what is seen, and never in the way: crates are only on this computer, the server knows them by number.
            box.isTrigger = true;
            box.center = new Vector3(0f, Size.y * 0.5f, 0f);
            box.size = Size + new Vector3(0.3f, 0.3f, 0.3f);
            go.AddComponent<PageUse>().Set("crate:" + id, "E: Look at the crate");
            return go;
        }

        private static Mesh Shape()
        {
            if (mesh != null)
            {
                return mesh;
            }
            BodyMeshKit kit = new BodyMeshKit();
            Color32 wood = new Color32(176, 132, 82, 255);
            Color32 dark = new Color32(132, 94, 56, 255);
            float h = Size.y;
            kit.Box(new Vector3(0f, h * 0.5f, 0f), Size, wood);
            for (int s = -1; s <= 1; s += 2)
            {
                kit.Box(new Vector3(0f, h * 0.5f + s * (h * 0.5f - 0.03f), 0f), new Vector3(Size.x + 0.02f, 0.06f, Size.z + 0.02f), dark);
                kit.Box(new Vector3(s * (Size.x * 0.5f - 0.03f), h * 0.5f, 0f), new Vector3(0.06f, h, Size.z + 0.02f), dark);
            }
            mesh = kit.ToMesh("Crate");
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return mesh;
        }
    }
}
