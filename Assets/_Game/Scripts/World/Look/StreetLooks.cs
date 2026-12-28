using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// How the surfaces of the old city and all streets look on Medium, High and Ultra: run-time copies of the materials in the library, with colours
    /// as bright as in daylight, and on High and Ultra with the shader for wet streets, puddles and grass. The files themselves are never changed.
    /// </summary>
    public static class StreetLooks
    {
        private const string TemplatePath = "World/Street";
        private static readonly string[] Bare = { "Kerb_Grey", "Slab_Concrete", "Stone_Light", "Concrete_Planter", "Iron_Dark", "Hedge_Green" };

        private struct Look
        {
            /// <summary>How much lighter the surface is than the flat colour of Low.</summary>
            public Color light;
            public float smooth;
            public float wet;
            public float puddles;
            public float grass;
            public float spots;
            public float bump;
        }

        private static readonly Dictionary<Material, Material> CopyOf = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> SourceOf = new Dictionary<Material, Material>();
        private static Material template;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            CopyOf.Clear();
            SourceOf.Clear();
            template = null;
        }

        /// <summary>True for the lawns of the old city and the coast, that get blades close by.</summary>
        public static bool IsLawn(Material material)
        {
            return material != null && PlainName(Original(material).name) == "Ground_GreyGreen";
        }

        /// <summary>The material of the library behind a copy, or the material itself.</summary>
        public static Material Original(Material material)
        {
            return material != null && SourceOf.TryGetValue(material, out Material source) ? source : material;
        }

        /// <summary>What to draw for a material of the library on this level. Low stays what it is.</summary>
        public static Material For(Material material, GraphicsPreset preset)
        {
            if (material == null || preset == GraphicsPreset.Low || !Application.isPlaying)
            {
                return material;
            }
            if (CopyOf.TryGetValue(material, out Material copy) && copy != null)
            {
                return copy;
            }
            copy = Make(material, preset);
            CopyOf[material] = copy;
            if (copy != material)
            {
                SourceOf[copy] = material;
            }
            return copy;
        }

        private static string PlainName(string name)
        {
            return name.EndsWith("_High") ? name.Substring(0, name.Length - 5) : name.EndsWith("_Med") ? name.Substring(0, name.Length - 4) : name;
        }

        private static Material Make(Material source, GraphicsPreset preset)
        {
            if (source.name == WindowPanes.Glass)
            {
                Material window = Resources.Load<Material>("World/Window");
                return window != null && window.shader.isSupported ? new Material(window) { name = source.name + " (seen)", hideFlags = HideFlags.DontSave } : source;
            }
            if (source.name.StartsWith("Backdrop_"))
            {
                Material far = Resources.Load<Material>("World/Skyline");
                return far != null && far.shader.isSupported ? new Material(far) { name = source.name + " (seen)", hideFlags = HideFlags.DontSave } : source;
            }
            string name = PlainName(source.name);
            // Plain stone and concrete without a texture: from High on they get wet and have spots too.
            bool bare = preset >= GraphicsPreset.High && System.Array.IndexOf(Bare, name) >= 0 && source.shader != null && source.shader.name == "Universal Render Pipeline/Lit";
            if (!bare && (name == source.name || source.shader == null || source.shader.name != "Universal Render Pipeline/Lit" || source.GetTexture("_BaseMap") == null || source.renderQueue > 2500))
            {
                return source;
            }
            Look look = LookOf(name);
            Color tint = source.GetColor("_BaseColor").linear;
            tint = new Color(Mathf.Min(1f, tint.r * look.light.r), Mathf.Min(1f, tint.g * look.light.g), Mathf.Min(1f, tint.b * look.light.b), 1f).gamma;
            if (template == null)
            {
                template = Resources.Load<Material>(TemplatePath);
            }
            bool full = preset >= GraphicsPreset.High && template != null && template.shader.isSupported;
            Material copy = full ? new Material(template) : new Material(source);
            copy.name = source.name + " (seen)";
            copy.hideFlags = HideFlags.DontSave;
            copy.SetColor("_BaseColor", tint);
            if (!full)
            {
                return copy;
            }
            CopyTexture(source, copy, "_BaseMap");
            CopyTexture(source, copy, "_BumpMap");
            CopyTexture(source, copy, "_DetailAlbedoMap");
            copy.SetFloat("_BumpScale", source.GetFloat("_BumpScale") * look.bump);
            copy.SetFloat("_Smoothness", look.smooth);
            copy.SetFloat("_Metallic", 0f);
            copy.SetFloat("_Wet", look.wet);
            copy.SetFloat("_Puddles", look.puddles);
            copy.SetFloat("_Grass", look.grass);
            copy.SetFloat("_Spots", look.spots);
            copy.SetFloat("_Cull", source.HasProperty("_Cull") ? source.GetFloat("_Cull") : 2f);
            copy.enableInstancing = true;
            return copy;
        }

        private static void CopyTexture(Material from, Material to, string name)
        {
            if (!from.HasProperty(name) || from.GetTexture(name) == null)
            {
                return;
            }
            to.SetTexture(name, from.GetTexture(name));
            to.SetTextureScale(name, from.GetTextureScale(name));
            to.SetTextureOffset(name, from.GetTextureOffset(name));
        }

        private static Look LookOf(string name)
        {
            Look look = new Look { light = Grey(1.15f), smooth = 0.18f, wet = 0.45f, bump = 1f, spots = 0.35f };
            if (name.StartsWith("Brick_"))
            {
                // A bit less orange, as old brick is.
                look.light = new Color(1.02f, 1.12f, 1.18f);
                look.bump = 1.2f;
                look.spots = 0.7f;
                return look;
            }
            if (name.StartsWith("Facade_"))
            {
                look.light = Grey(1.05f);
                look.spots = 0.45f;
                return look;
            }
            switch (name)
            {
                case "Kerb_Grey":
                case "Slab_Concrete":
                case "Concrete_Planter":
                    look = new Look { light = new Color(1.02f, 1f, 0.95f), smooth = 0.2f, wet = 1f, puddles = name == "Slab_Concrete" ? 0.6f : 0f, bump = 1f, spots = 1.1f };
                    break;
                case "Iron_Dark":
                    look = new Look { light = Grey(1.1f), smooth = 0.38f, wet = 0.6f, bump = 1f, spots = 0.8f };
                    break;
                case "Hedge_Green":
                    look = new Look { light = Grey(1.1f), smooth = 0.3f, wet = 0.5f, bump = 0f, spots = 0f, grass = 2f };
                    break;
                case "Stone_Light":
                    look = new Look { light = Grey(1f), smooth = 0.25f, wet = 0.8f, bump = 1f, spots = 0.8f };
                    break;
                case "Asphalt":
                    look = new Look { light = new Color(2.55f, 2.35f, 2.05f), smooth = 0.22f, wet = 1f, puddles = 1f, bump = 0.6f, spots = 0.75f };
                    break;
                case "BikeLane_Red":
                    look = new Look { light = new Color(1.35f, 1.75f, 1.75f), smooth = 0.2f, wet = 1f, puddles = 0.9f, bump = 0.6f, spots = 0.7f };
                    break;
                case "Cobble_Square":
                    look = new Look { light = Grey(1.7f), smooth = 0.28f, wet = 1f, puddles = 0.75f, bump = 1.1f, spots = 0.5f };
                    break;
                case "Sidewalk_LightGrey":
                case "Paving_Park":
                    look = new Look { light = new Color(1.32f, 1.28f, 1.2f), smooth = 0.2f, wet = 1f, puddles = 0.7f, bump = 1f, spots = 0.6f };
                    break;
                case "Ground_GreyGreen":
                    look = new Look { light = Grey(1.7f), smooth = 0.06f, wet = 0.5f, grass = 1f, bump = 1.2f, spots = 0f };
                    break;
                case "Stone_Quay":
                    look = new Look { light = Grey(1.6f), smooth = 0.2f, wet = 0.8f, bump = 1.2f, spots = 1f };
                    break;
                case "Roof_Anthracite":
                    look = new Look { light = Grey(1.5f), smooth = 0.34f, wet = 0.8f, bump = 1.2f, spots = 0.6f };
                    break;
                case "Wood_Bench":
                case "Boat_Wood":
                    look = new Look { light = Grey(1.25f), smooth = 0.32f, wet = 0.7f, bump = 1.2f, spots = 0.4f };
                    break;
            }
            return look;
        }

        private static Color Grey(float v)
        {
            return new Color(v, v, v);
        }
    }
}
