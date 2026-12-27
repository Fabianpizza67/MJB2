using System.Collections.Generic;
using CityGame.Core;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.Characters;
using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Freight.Scene
{
    /// <summary>One press picks a crate up. The server asks first when it is of somebody else.</summary>
    public sealed class CrateUse : Interactable
    {
        private long id;
        private bool box;

        public override string Prompt => CargoPrompts.Carries ? "You already carry something" : box ? "E: Pick up the box" : "E: Pick up the crate";

        public void Set(long crate, bool flat)
        {
            id = crate;
            box = flat;
        }

        public override void Interact(bool repeat)
        {
            if (!repeat && !CargoPrompts.Carries)
            {
                LifeNet.Instance?.Ask(LifeAsk.Crate, id);
            }
        }
    }

    /// <summary>The wooden crates on the ground, on every computer with a picture. One mesh and one material for all of them.</summary>
    public static class CrateScene
    {
        private static readonly Dictionary<long, GameObject> Shown = new Dictionary<long, GameObject>();
        private static readonly Vector3 Size = new Vector3(0.62f, 0.46f, 0.48f);
        private static readonly Vector3 FlatSize = new Vector3(1.15f, 0.16f, 0.62f);
        private static Mesh mesh;
        private static Mesh flatMesh;

        public static int Count => Shown.Count;

        public static void Set(long id, bool stands, Vector3 at, float yaw, bool flat = false)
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
                Shown[id] = go = Make(id, flat);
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

        private static GameObject Make(long id, bool flat)
        {
            GameObject go = new GameObject("Crate " + id);
            go.AddComponent<MeshFilter>().sharedMesh = flat ? Flat() : Shape();
            MeshRenderer look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = CharacterMeshCache.WorldMaterial;
            look.shadowCastingMode = ShadowCastingMode.Off;
            BoxCollider box = go.AddComponent<BoxCollider>();
            // A little bigger than what is seen, and never in the way: crates are only on this computer, the server knows them by number.
            box.isTrigger = true;
            Vector3 size = flat ? FlatSize : Size;
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size + new Vector3(0.3f, 0.3f, 0.3f);
            go.AddComponent<CrateUse>().Set(id, flat);
            return go;
        }

        /// <summary>Furniture in its flat box: carton with tape around it.</summary>
        private static Mesh Flat()
        {
            if (flatMesh != null)
            {
                return flatMesh;
            }
            BodyMeshKit kit = new BodyMeshKit();
            float h = FlatSize.y;
            kit.Box(new Vector3(0f, h * 0.5f, 0f), FlatSize, new Color32(184, 142, 92, 255));
            for (int s = -1; s <= 1; s += 2)
            {
                kit.Box(new Vector3(s * 0.34f, h * 0.5f, 0f), new Vector3(0.05f, h + 0.008f, FlatSize.z + 0.008f), new Color32(214, 190, 142, 255));
            }
            kit.Box(new Vector3(0f, h * 0.5f, FlatSize.z * 0.5f), new Vector3(0.3f, h * 0.6f, 0.01f), new Color32(236, 232, 220, 255));
            flatMesh = kit.ToMesh("Flat box");
            flatMesh.hideFlags = HideFlags.HideAndDontSave;
            return flatMesh;
        }

        /// <summary>One crate, standing on the origin.</summary>
        public static Mesh CrateMesh => Shape();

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
