using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// How far you can look into houses on each level, and the glass that is drawn over the windows you really look through. On Low windows stay
    /// closed, as they always were. Real rooms are made by InteriorStreamer, the others are worked out by the shader (CityWindow.hlsl).
    /// </summary>
    public static class ClearGlass
    {
        private static readonly int SeeId = Shader.PropertyToID("_CitySee");
        private static readonly List<MeshRenderer> Renderers = new List<MeshRenderer>();
        private static Material pane;
        private static bool shown;

        /// <summary>Up to here a real room is made for somebody who only looks in from outside. 0 on Low.</summary>
        public static float RealRooms
        {
            get
            {
                switch (QualityTier.Exact)
                {
                    case GraphicsPreset.Low: return 0f;
                    case GraphicsPreset.Medium: return 20f;
                    case GraphicsPreset.High: return 42f;
                    default: return 60f;
                }
            }
        }

        /// <summary>Up to here a closed window shows a made-up room. 0 on Low.</summary>
        public static float MadeUpRooms
        {
            get
            {
                switch (QualityTier.Exact)
                {
                    case GraphicsPreset.Low: return 0f;
                    case GraphicsPreset.Medium: return 30f;
                    case GraphicsPreset.High: return 140f;
                    default: return 280f;
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Renderers.Clear();
            pane = null;
            shown = false;
            Shader.SetGlobalVector(SeeId, Vector4.zero);
        }

        /// <summary>A mesh of which the second part is glass to look through.</summary>
        public static void Add(MeshRenderer renderer)
        {
            Renderers.Add(renderer);
            if (shown)
            {
                Put(renderer, true);
            }
        }

        /// <summary><paramref name="ready"/>: how far all real rooms are there now.</summary>
        public static void Set(float ready)
        {
            Shader.SetGlobalVector(SeeId, new Vector4(Mathf.Min(ready, RealRooms), MadeUpRooms, 0f, 0f));
            bool show = RealRooms > 0f;
            if (show == shown)
            {
                return;
            }
            shown = show;
            for (int i = Renderers.Count - 1; i >= 0; i--)
            {
                if (Renderers[i] == null)
                {
                    Renderers.RemoveAt(i);
                }
                else
                {
                    Put(Renderers[i], show);
                }
            }
        }

        private static void Put(MeshRenderer renderer, bool glass)
        {
            Material first = renderer.sharedMaterial;
            if (pane == null)
            {
                pane = Resources.Load<Material>("World/Pane");
            }
            renderer.sharedMaterials = glass && pane != null ? new[] { first, pane } : new[] { first };
        }

        /// <summary>Now and then: forgets the meshes that are gone.</summary>
        public static void Tidy()
        {
            for (int i = Renderers.Count - 1; i >= 0; i--)
            {
                if (Renderers[i] == null)
                {
                    Renderers.RemoveAt(i);
                }
            }
        }
    }
}
