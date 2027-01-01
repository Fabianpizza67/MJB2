using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>The red light on a video camera or microphone in somebody's hand. A small shape that shines by itself, no real light.</summary>
    internal static class TvRedLight
    {
        private static Mesh mesh;

        /// <summary>A light on the thing in a hand, switched off.</summary>
        public static MeshRenderer On(Transform hand)
        {
            if (mesh == null)
            {
                CityMesh m = new CityMesh { Kind = SurfaceKind.Lit };
                m.Box(new Vector3(-0.011f, -0.011f, -0.011f), new Vector3(0.011f, 0.011f, 0.011f), new Color32(255, 40, 30, 0));
                mesh = m.ToMesh("RedLight");
                mesh.hideFlags = HideFlags.DontSave;
            }
            GameObject go = IslandWorld.MeshObject(hand, "RedLight", mesh, IslandWorld.Material, false);
            go.layer = hand.gameObject.layer;
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.enabled = false;
            return r;
        }

        /// <summary>Where it sits on a thing, as its shape is made in HeldModel.</summary>
        public static Vector3 PlaceOn(string item)
        {
            return item == TvWorld.CameraItem ? new Vector3(0.05f, 0.115f, -0.03f) : new Vector3(0f, 0.022f, 0.07f);
        }
    }
}
