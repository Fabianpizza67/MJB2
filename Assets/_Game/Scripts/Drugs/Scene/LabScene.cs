using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Core;
using CityGame.Life;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Drugs.Scene
{
    /// <summary>One press opens the page of a tent or table.</summary>
    public sealed class LabUse : Interactable
    {
        private string page;
        private bool tent;

        public override string Prompt => tent ? "E: Look in the tent" : "E: Lab table";

        public void Set(long id, bool isTent)
        {
            page = "lab:" + id;
            tent = isTent;
        }

        public override void Interact(bool repeat)
        {
            if (!repeat)
            {
                LifeNet.Instance?.OpenPage(page);
            }
        }
    }

    /// <summary>The tents and tables close to this player. The server only tells about the ones nearby, so nobody can look them up from far away.</summary>
    public static class LabScene
    {
        private static readonly Dictionary<long, GameObject> Shown = new Dictionary<long, GameObject>();

        public static int Count => Shown.Count;

        public static void Set(long id, byte look, Vector3 at, float yaw)
        {
            if (!Shown.TryGetValue(id, out GameObject go) || go == null)
            {
                Shown[id] = go = Make(id, look);
            }
            go.GetComponent<MeshFilter>().sharedMesh = LabShapes.Of(look);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        }

        public static void Remove(long id)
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

        /// <summary>The thing itself. Also for the pictures of the editor.</summary>
        public static GameObject Make(long id, byte look)
        {
            GameObject go = new GameObject("Lab " + id);
            go.AddComponent<MeshFilter>().sharedMesh = LabShapes.Of(look);
            MeshRenderer picture = go.AddComponent<MeshRenderer>();
            picture.sharedMaterial = CharacterMeshCache.WorldMaterial;
            picture.shadowCastingMode = ShadowCastingMode.Off;
            // Never in the way: these are only on this computer, and the server does not know them as a wall.
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            Vector3 size = LabShapes.Size(look);
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size;
            go.AddComponent<LabUse>().Set(id, LabShapes.IsTent(look));
            return go;
        }
    }
}
