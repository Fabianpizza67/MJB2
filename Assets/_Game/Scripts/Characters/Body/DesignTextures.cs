using CityGame.Core;
using CityGame.Pictures;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>
    /// The own designs on the clothes of everybody in sight: one stack of cloths on the graphics card that all people share, so that somebody is still one mesh, one
    /// material and one draw call. A cloth comes when the first body needs it and its place is free again when the last one is gone. When all places are taken,
    /// a new design is not seen until one is free; the clothes then have their plain colour.
    /// </summary>
    public static class DesignTextures
    {
        public const int Width = 1024;
        public const int Height = 512;

        /// <summary>The number of the cloth that is being drawn in the editor, and its place for the shader.</summary>
        public const int Drawing = ClothesMark.MostDesign;
        private const float DrawingPlace = 200f;
        private const int Sizes = 7;

        private struct Place
        {
            public int design;
            public int users;
            public bool filled;
        }

        private static readonly int ArrayId = Shader.PropertyToID("_Designs");
        private static readonly int DrawingId = Shader.PropertyToID("_DesignEdit");
        private static Texture2DArray all;
        private static Texture2D blank;
        private static Place[] places = new Place[0];
        private static bool listens;

        /// <summary>Half the size on Low. Chosen once, when the first design is seen.</summary>
        public static int Side { get; private set; } = Width;

        public static int Most => places.Length;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            listens = false;
            places = new Place[0];
            all = null;
        }

        /// <summary>Before any person is drawn: the shader needs something to look at, also when nobody wears a design.</summary>
        public static void Prepare()
        {
            if (HeadlessMode.Active || Shader.GetGlobalTexture(ArrayId) != null)
            {
                return;
            }
            Texture2DArray none = new Texture2DArray(4, 4, 1, TextureFormat.RGBA32, false) { name = "DesignsNone", hideFlags = HideFlags.DontSave };
            none.SetPixels32(new Color32[16], 0);
            none.Apply(false, true);
            Shader.SetGlobalTexture(ArrayId, none);
            Shader.SetGlobalTexture(DrawingId, Texture2D.blackTexture);
        }

        public static void Draw(Texture cloth)
        {
            Shader.SetGlobalTexture(DrawingId, cloth != null ? cloth : Texture2D.blackTexture);
        }

        private static void Build()
        {
            bool low = QualityTier.Current == GraphicsPreset.Low;
            Side = low ? Width / 2 : Width;
            TextureFormat format = SystemInfo.SupportsTextureFormat(TextureFormat.DXT5) ? TextureFormat.DXT5 : TextureFormat.RGBA32;
            int number = low || SystemInfo.systemMemorySize < 9000 ? 24 : 40;
            all = new Texture2DArray(Side, Side / 2, number, format, Sizes, false) { name = "Designs", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = low ? 1 : 2 };
            all.Apply(false, true);
            blank = new Texture2D(Side, Side / 2, format, Sizes, false) { name = "DesignBlank", hideFlags = HideFlags.DontSave };
            blank.LoadRawTextureData(new byte[blank.GetRawTextureData<byte>().Length]);
            blank.Apply(false, true);
            places = new Place[number];
            for (int i = 0; i < number; i++)
            {
                Fill(i, blank);
            }
            Shader.SetGlobalTexture(ArrayId, all);
        }

        private static void Fill(int place, Texture2D from)
        {
            // A cloth that is larger than the stack gives its smaller sizes.
            int skip = 0;
            while (from.width >> skip > Side)
            {
                skip++;
            }
            if (from.width >> skip != Side || from.height >> skip != Side / 2 || from.format != all.format)
            {
                return;
            }
            for (int level = 0; level < Sizes; level++)
            {
                Graphics.CopyTexture(from, 0, level + skip, all, place, level);
            }
        }

        /// <summary>Which place every slot of these clothes has, plus one, for the shader; 0 where there is no design. Give them back with <see cref="Release"/>.</summary>
        public static void Take(WornClothes clothes, float[] into)
        {
            for (int i = 0; i < into.Length; i++)
            {
                int design = clothes.Kind((ClothesSlot)i) > 0 ? clothes.Design((ClothesSlot)i) : 0;
                into[i] = design == 0 || HeadlessMode.Active ? 0f : design == Drawing ? DrawingPlace : Take(design);
            }
        }

        private static float Take(int design)
        {
            if (all == null)
            {
                Build();
            }
            if (!listens)
            {
                listens = true;
                PictureClient.Came += OnCame;
            }
            int free = -1;
            for (int i = 0; i < places.Length; i++)
            {
                if (places[i].users > 0 && places[i].design == design)
                {
                    places[i].users++;
                    return i + 1f;
                }
                free = free < 0 && places[i].users == 0 ? i : free;
            }
            if (free < 0)
            {
                return 0f;
            }
            places[free] = new Place { design = design, users = 1 };
            Fill(free, blank);
            PictureClient.Keep(design);
            Show(free);
            return free + 1f;
        }

        /// <param name="taken">What <see cref="Take(WornClothes, float[])"/> gave.</param>
        public static void Release(float[] taken)
        {
            for (int i = 0; taken != null && i < taken.Length; i++)
            {
                int place = Mathf.RoundToInt(taken[i]) - 1;
                if (place < 0 || place >= places.Length || places[place].users == 0)
                {
                    continue;
                }
                places[place].users--;
                if (places[place].users == 0)
                {
                    PictureClient.Release(places[place].design);
                }
            }
        }

        private static void Show(int place)
        {
            Texture2D cloth = PictureClient.Loaded(places[place].design);
            if (cloth != null)
            {
                Fill(place, cloth);
                places[place].filled = true;
            }
            else if (places[place].filled)
            {
                // Reported or removed: the clothes are plain again.
                Fill(place, blank);
                places[place].filled = false;
            }
        }

        private static void OnCame(long id)
        {
            for (int i = 0; i < places.Length; i++)
            {
                if (places[i].users > 0 && places[i].design == id)
                {
                    Show(i);
                }
            }
        }
    }
}
