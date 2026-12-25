using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>What a computer with a screen shows of a boat: the hull, and close by the inside, its light and the chain of the anchor.</summary>
    public sealed partial class BoatNet
    {
        private const float NearMetres = 40f;
        private const float LookSeconds = 0.25f;

        private static Mesh inside;
        private static Mesh chain;

        private GameObject insideObject;
        private GameObject chainObject;
        private Light cabin;
        private float lookIn;

        private void BeginView()
        {
            BoatMesh.Show(transform, Spec, paint.Value);
            if (Walkable)
            {
                inside = inside != null ? inside : YachtMesh.Inside().ToMesh("Yacht inside");
                insideObject = IslandWorld.MeshObject(transform, "Inside", inside, IslandWorld.Material, false);
                chain = chain != null ? chain : YachtMesh.Chain().ToMesh("Anchor chain");
                chainObject = IslandWorld.MeshObject(transform, "Chain", chain, IslandWorld.Material, false);
                chainObject.SetActive(anchored.Value);
            }
        }

        /// <summary>A few times per second: what is worth drawing from here.</summary>
        private void UpdateView()
        {
            if (insideObject == null || (lookIn -= Time.deltaTime) > 0f)
            {
                return;
            }
            lookIn = LookSeconds;
            bool mine = Local == this;
            Camera eye = Camera.main;
            bool near = mine || eye != null && (eye.transform.position - transform.position).sqrMagnitude < NearMetres * NearMetres;
            if (insideObject.activeSelf != near)
            {
                insideObject.SetActive(near);
            }
            if (chainObject.activeSelf != anchored.Value)
            {
                chainObject.SetActive(anchored.Value);
            }
            bool dark = DayNightCycle.Instance != null && DayNightCycle.Instance.LampFactor > 0.3f;
            if (mine && dark && cabin == null)
            {
                GameObject go = new GameObject("CabinLight");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0.1f, 2.5f, 0.2f);
                cabin = go.AddComponent<Light>();
                cabin.type = LightType.Point;
                cabin.range = 6f;
                cabin.intensity = 1.5f;
                cabin.color = new Color(1f, 0.93f, 0.8f);
                cabin.shadows = LightShadows.None;
            }
            if (cabin != null && cabin.enabled != (mine && dark))
            {
                cabin.enabled = mine && dark;
            }
        }
    }
}
