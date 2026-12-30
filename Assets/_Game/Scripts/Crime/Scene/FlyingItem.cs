using CityGame.Characters.Body;
using CityGame.Life;
using CityGame.Life.Scene;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Crime.Scene
{
    /// <summary>Something that was thrown, on its way through the air. Where it lands is known already; it shows itself there when this is over.</summary>
    public sealed class FlyingItem : MonoBehaviour
    {
        private const float Weight = 14f;

        private long drop;
        private Vector3 from;
        private Vector3 speed;
        private float seconds;
        private float started;

        public static void Show(long drop, ItemDef def, Vector3 from, Vector3 speed, float seconds)
        {
            if (def == null || seconds < 0.05f)
            {
                return;
            }
            GameObject go = new GameObject("Flying_" + def.id);
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 1.2f;
            go.AddComponent<MeshFilter>().sharedMesh = HeldModel.MeshOf(def);
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CharacterMeshCache.WorldMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            FlyingItem f = go.AddComponent<FlyingItem>();
            f.drop = drop;
            f.from = from;
            f.speed = speed;
            f.seconds = seconds;
            f.started = Time.time;
            DroppedItems.Seen(drop, false);
        }

        private void Update()
        {
            float t = Time.time - started;
            if (t >= seconds)
            {
                Destroy(gameObject);
                return;
            }
            transform.SetPositionAndRotation(from + speed * t + Vector3.down * (0.5f * Weight * t * t), Quaternion.Euler(t * 640f, t * 210f, 0f));
        }

        private void OnDestroy()
        {
            DroppedItems.Seen(drop, true);
        }
    }
}
