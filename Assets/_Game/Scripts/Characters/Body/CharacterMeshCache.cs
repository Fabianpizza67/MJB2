using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>
    /// One mesh per distinct look, shared by everyone who looks the same and freed when nobody uses it any more.
    /// Height, width and gender do not change the mesh (height and width are the model's scale), so they are left out of the key.
    /// All characters share two materials (<see cref="WorldMaterial"/> and <see cref="StudioMaterial"/>).
    /// </summary>
    public static class CharacterMeshCache
    {
        private sealed class Entry
        {
            public Mesh mesh;
            public int users;
            public float[] cloths;
        }

        private static readonly Dictionary<ulong, Entry> Meshes = new Dictionary<ulong, Entry>();
        private static Material world;
        private static Material studio;
        private static Material[] fades;

        /// <summary>Steps of the dithered fade between hidden and fully drawn.</summary>
        public const int FadeSteps = 6;

        public static int Count => Meshes.Count;

        public static ulong Key(CharacterLooks looks)
        {
            looks.height = 0;
            // Only the underwear depends on the gender, and work clothes hide it.
            bool bare = looks.uniform == 0 && looks.clothes.Dressed && (looks.clothes.Kind(ClothesSlot.Top) == 0 || looks.clothes.Kind(ClothesSlot.Bottom) == 0);
            looks.gender = bare ? looks.gender : (byte)0;
            return looks.PackBody() ^ ((ulong)looks.uniform << 56) ^ (looks.PackOutfit() * 0x9E3779B97F4A7C15UL) ^ looks.clothes.Hash * 0xFF51AFD7ED558CCDUL;
        }

        /// <summary>The same with how finely it is made: 0 the simple body of Low, 1 and 2 the rounded one.</summary>
        private static ulong Key(CharacterLooks looks, int step)
        {
            return Key(looks) ^ (ulong)step * 0xD6E8FEB86659FD93UL;
        }

        /// <summary>The finest body for this graphics level.</summary>
        public static int Finest
        {
            get
            {
                GraphicsPreset preset = QualityTier.Current;
                return preset == GraphicsPreset.Low ? 0 : preset == GraphicsPreset.Medium ? 1 : 2;
            }
        }

        public static bool Has(CharacterLooks looks, int step)
        {
            return Meshes.ContainsKey(Key(looks, step));
        }

        public static Mesh Acquire(CharacterLooks looks, int step)
        {
            ulong key = Key(looks, step);
            if (!Meshes.TryGetValue(key, out Entry entry))
            {
                entry = new Entry();
                DesignTextures.Prepare();
                if (looks.uniform == 0 && looks.clothes.HasDesign)
                {
                    entry.cloths = new float[WornClothes.Slots];
                    DesignTextures.Take(looks.clothes, entry.cloths);
                    entry.cloths.CopyTo(ClothUv.Cloths, 0);
                }
                entry.mesh = step == 0 ? CharacterMeshBuilder.Create(looks) : FineBody.Create(looks, step);
                System.Array.Clear(ClothUv.Cloths, 0, ClothUv.Cloths.Length);
                Meshes.Add(key, entry);
            }
            entry.users++;
            return entry.mesh;
        }

        public static void Release(CharacterLooks looks, int step)
        {
            ulong key = Key(looks, step);
            if (!Meshes.TryGetValue(key, out Entry entry))
            {
                return;
            }
            entry.users--;
            if (entry.users <= 0)
            {
                Meshes.Remove(key);
                DesignTextures.Release(entry.cloths);
                Object.Destroy(entry.mesh);
            }
        }

        /// <summary>Lit by the sun with shadows and fog, like the city.</summary>
        public static Material WorldMaterial => world != null ? world : world = Load("CharacterWorld");

        /// <summary>A fixed studio light, no shadows and no fog: the creator preview and ID portraits look the same day and night.</summary>
        public static Material StudioMaterial => studio != null ? studio : studio = Load("CharacterStudio");

        /// <summary>The world material drawn partly (dithered), step 0..FadeSteps-1. Made once, shared by everyone.</summary>
        public static Material FadeMaterial(int step)
        {
            if (fades == null)
            {
                fades = new Material[FadeSteps];
            }
            step = Mathf.Clamp(step, 0, FadeSteps - 1);
            if (fades[step] == null)
            {
                fades[step] = new Material(WorldMaterial) { name = "CharacterFade" + step };
                fades[step].SetFloat("_Fade", step / (float)FadeSteps);
            }
            return fades[step];
        }

        private static Material Load(string name)
        {
            Material material = Resources.Load<Material>(name);
            if (material == null)
            {
                Debug.LogError("Resources/" + name + ".mat is missing. Run City/Setup Character Materials.");
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            }
            return material;
        }
    }
}
