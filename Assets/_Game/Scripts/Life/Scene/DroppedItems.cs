using System.Collections.Generic;
using CityGame.Characters.Body;
using CityGame.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Life.Scene
{
    /// <summary>Things on the ground as this player sees them: a small shape and a box to aim at. Only drawn when near.</summary>
    public static class DroppedItems
    {
        private static readonly Dictionary<long, GameObject> Shown = new Dictionary<long, GameObject>();

        public static int Count => Shown.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Shown.Clear();
        }

        public static void Show(long id, ItemDef def, int count, Vector3 position)
        {
            Hide(id);
            GameObject go = new GameObject("Dropped_" + def.id);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, id * 77f % 360f, 0f));
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.14f, 0f);
            box.size = new Vector3(0.36f, 0.3f, 0.36f);
            GameObject shape = new GameObject("Shape");
            shape.transform.SetParent(go.transform, false);
            Mesh mesh = HeldModel.MeshOf(def);
            float size = def.icon == "backpack" ? 2.6f : Items.IsCart(def) ? 1f : 1.35f;
            shape.transform.localScale = Vector3.one * size;
            shape.transform.localPosition = new Vector3(0f, -mesh.bounds.min.y * size + 0.005f, 0f);
            shape.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = shape.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CharacterMeshCache.WorldMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            LODGroup far = go.AddComponent<LODGroup>();
            far.SetLODs(new[] { new LOD(0.006f, new Renderer[] { renderer }) });
            far.RecalculateBounds();
            go.AddComponent<DroppedItemUse>().Set(id, "E: Pick up " + ItemService.Amount(def.id, count));
            Shown[id] = go;
        }

        /// <summary>A thing that is still in the air lies there already, but is not to be seen yet.</summary>
        public static void Seen(long id, bool on)
        {
            if (Shown.TryGetValue(id, out GameObject go) && go != null && go.activeSelf != on)
            {
                go.SetActive(on);
            }
        }

        public static void Hide(long id)
        {
            if (Shown.TryGetValue(id, out GameObject go))
            {
                Shown.Remove(id);
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }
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
    }

    public sealed class DroppedItemUse : Interactable
    {
        private long id;
        private string prompt;

        public override string Prompt => prompt;

        public void Set(long drop, string text)
        {
            id = drop;
            prompt = text;
        }

        public override void Interact(bool repeat)
        {
            LifeNet.Instance?.Ask(LifeAsk.Take, id);
        }
    }
}
