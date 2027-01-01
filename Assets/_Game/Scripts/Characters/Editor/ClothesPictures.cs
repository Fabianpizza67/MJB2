using System.Collections.Generic;
using System.IO;
using System.Text;
using CityGame.Characters.Body;
using CityGame.Pictures;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.Characters.EditorTools
{
    /// <summary>
    /// Takes pictures of every kind of clothing without starting the game: ten next to each other per slot, on the simple body of Low and on the rounded one,
    /// from the front and from behind. The pictures and the number of triangles go to Logs/clothes.
    /// </summary>
    public static class ClothesPictures
    {
        private const int Width = 1600;
        private const int Height = 560;

        [MenuItem("CityGame/Art/Pictures of all clothes")]
        public static void Take()
        {
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "clothes");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
            StringBuilder sizes = new StringBuilder();
            foreach (int step in new[] { 0, 2 })
            {
                string at = step == 0 ? "low_" : "fine_";
                for (int slot = 0; slot < ClothesCatalog.SlotNames.Length; slot++)
                {
                    List<CharacterLooks> row = new List<CharacterLooks>();
                    for (int number = 1; number <= 10; number++)
                    {
                        row.Add(One((ClothesSlot)slot, number, 0));
                    }
                    string name = at + ((ClothesSlot)slot).ToString().ToLowerInvariant();
                    Row(folder, name + "1", row.GetRange(0, 5), step, (ClothesSlot)slot, sizes);
                    Row(folder, name + "2", row.GetRange(5, 5), step, (ClothesSlot)slot, sizes);
                }
                List<CharacterLooks> jackets = new List<CharacterLooks>();
                for (int number = 1; number <= 10; number++)
                {
                    jackets.Add(One(ClothesSlot.Jacket, number, 0));
                }
                Row(folder, at + "collar1", jackets.GetRange(0, 5), step, ClothesSlot.Hat, sizes);
                Row(folder, at + "collar2", jackets.GetRange(5, 5), step, ClothesSlot.Hat, sizes);
                List<CharacterLooks> bare = new List<CharacterLooks>();
                List<CharacterLooks> old = new List<CharacterLooks>();
                List<CharacterLooks> town = new List<CharacterLooks>();
                List<CharacterLooks> worn = new List<CharacterLooks>();
                for (int i = 0; i < 10; i++)
                {
                    CharacterLooks looks = Person(i);
                    looks.gender = (byte)(i % 3);
                    looks.clothes = new WornClothes { Dressed = true };
                    bare.Add(looks);
                    looks.clothes = i % 2 == 0 ? default : ClothesCatalog.Old(Before(looks));
                    old.Add(Before(looks));
                    CharacterLooks person = Person(i);
                    person.clothes = TownWardrobe.Of(new System.Random(i * 77 + 5), person.gender);
                    town.Add(person);
                    worn.Add(Shabby(i));
                }
                Row(folder, at + "underwear", bare, step, ClothesSlot.Top, sizes);
                Row(folder, at + "old", old, step, ClothesSlot.Top, sizes);
                Row(folder, at + "town", town, step, ClothesSlot.Top, sizes);
                Row(folder, at + "worn", worn, step, ClothesSlot.Top, sizes);
            }
            File.WriteAllText(Path.Combine(folder, "sizes.txt"), sizes.ToString());
            Debug.Log("[Clothes] pictures are in " + folder);
        }

        /// <summary>
        /// The same with an own design on everything: a grid, and on every piece of the pattern an F and a round dot, so that it is seen at once when a piece is
        /// mirrored, turned or stretched.
        /// </summary>
        [MenuItem("CityGame/Art/Pictures of designs on clothes")]
        public static void TakeDesigns()
        {
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "designs");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            new GameObject("Sun").AddComponent<Light>().type = LightType.Directional;
            StringBuilder sizes = new StringBuilder();
            for (int slot = 0; slot < ClothesCatalog.SlotNames.Length; slot++)
            {
                PictureClient.Put(900 + slot, PictureFile.Make(Grid((ClothesSlot)slot), true));
                foreach (int step in new[] { 0, 2 })
                {
                    List<CharacterLooks> row = new List<CharacterLooks>();
                    for (int number = 1; number <= 10; number++)
                    {
                        CharacterLooks looks = One((ClothesSlot)slot, number, 0);
                        looks.clothes.SetDesign((ClothesSlot)slot, 900 + slot);
                        row.Add(looks);
                    }
                    string name = ((ClothesSlot)slot).ToString().ToLowerInvariant() + (step == 0 ? "_low" : "_fine");
                    Row(folder, name + "1", row.GetRange(0, 5), step, (ClothesSlot)slot, sizes);
                    Row(folder, name + "2", row.GetRange(5, 5), step, (ClothesSlot)slot, sizes);
                }
            }
            Debug.Log("[Clothes] pictures are in " + folder);
        }

        /// <summary>What the clothes designer makes: a line painted over the body, a repeated sticker under it, and one on the back. On a shirt and on shoes.</summary>
        [MenuItem("CityGame/Art/Pictures of the clothes designer")]
        public static void TakeDrawing()
        {
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "designs");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            new GameObject("Sun").AddComponent<Light>().type = LightType.Directional;
            foreach (ClothesSlot slot in new[] { ClothesSlot.Top, ClothesSlot.Jacket, ClothesSlot.Shoes })
            {
                CharacterLooks looks = One(slot, 1, 0);
                looks.clothes.SetDesign(slot, DesignTextures.Drawing);
                CityGame.Clothing.Drawing.ClothSurface surface = new CityGame.Clothing.Drawing.ClothSurface(CharacterMeshCache.Acquire(looks, 2));
                CityGame.Clothing.Drawing.ClothCanvas canvas = new CityGame.Clothing.Drawing.ClothCanvas(slot);
                RawPicture star = new RawPicture(64, 64);
                for (int i = 0; i < 64 * 64; i++)
                {
                    Vector2 at = new Vector2(i % 64 - 31.5f, i / 64 - 31.5f);
                    bool on = at.magnitude < 30f * (0.62f + 0.38f * Mathf.Cos(Mathf.Atan2(at.x, -at.y) * 5f));
                    star.rgba[i * 4] = 250;
                    star.rgba[i * 4 + 1] = (byte)(i / 64 * 3);
                    star.rgba[i * 4 + 2] = 40;
                    star.rgba[i * 4 + 3] = (byte)(on ? 255 : 0);
                }
                canvas.AddSticker(1, "star", star);
                canvas.Active.wide = slot == ClothesSlot.Shoes ? 0.03f : 0.07f;
                canvas.Active.repeat = true;
                canvas.AddPaint();
                canvas.Remember(true);
                Bounds room = surface.Room;
                // A wave right around the body, as somebody would draw it while turning.
                for (int i = 0; i < 400; i++)
                {
                    float turn = i / 400f * Mathf.PI * 2f;
                    Vector3 way = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                    Vector3 from = room.center + way * 2f + Vector3.up * (room.size.y * 0.12f * Mathf.Sin(turn * 6f));
                    if (surface.Ray(from, -way, out CityGame.Clothing.Drawing.ClothSurface.Hit hit))
                    {
                        canvas.DabOn(surface, hit.place, hit.normal, slot == ClothesSlot.Shoes ? 0.006f : 0.014f, new Color32(20, 60, 200, 255), 1f, 0.2f, false);
                    }
                }
                canvas.EndStroke();
                canvas.Compose();
                Texture2D cloth = new Texture2D(DesignTextures.Width, DesignTextures.Height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                cloth.SetPixels32(canvas.Result);
                cloth.Apply(true);
                DesignTextures.Draw(cloth);
                File.WriteAllBytes(Path.Combine(folder, "drawing_flat_" + slot + ".png"), cloth.EncodeToPNG());
                Row(folder, "drawing_" + slot.ToString().ToLowerInvariant(), new List<CharacterLooks> { looks }, 2, slot, new StringBuilder());
            }
            Debug.Log("[Clothes] pictures are in " + folder);
        }

        private static RawPicture Grid(ClothesSlot slot)
        {
            const int w = DesignTextures.Width;
            const int h = DesignTextures.Height;
            RawPicture p = new RawPicture(w, h);
            Color32[] colours = { new Color32(230, 90, 80, 255), new Color32(80, 140, 230, 255), new Color32(90, 190, 90, 255), new Color32(235, 180, 60, 255) };
            ClothChart[] charts = ClothUv.Charts(slot);
            Vector2 size = ClothUv.MetresPerDot(slot, w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int c = 0;
                    while (c < charts.Length - 1 && x >= charts[c].to * w)
                    {
                        c++;
                    }
                    // In dots of a large letter, from the middle of the piece; the top row is the first.
                    float across = (x - (charts[c].from + charts[c].to) * 0.5f * w) * size.x;
                    float up = (h * 0.55f - y) * size.y;
                    float one = (slot == ClothesSlot.Top || slot == ClothesSlot.Jacket ? c < 2 ? 0.14f : 0.07f : slot == ClothesSlot.Bottom ? 0.14f : slot == ClothesSlot.Bag ? 0.10f : 0.045f) / 5f;
                    int i = Mathf.FloorToInt(across / one + 2f);
                    int j = Mathf.FloorToInt(up / one + 2.5f);
                    bool letter = i >= 0 && i < 4 && j >= 0 && j < 5 && (i == 0 || j == 4 || j == 2 && i < 3);
                    bool dot = new Vector2(across, up - one * 4.5f).magnitude < one * 1.2f;
                    bool line = x % 64 == 0 || y % 64 == 0;
                    Color32 colour = letter ? new Color32(20, 20, 24, 255) : dot ? new Color32(250, 250, 250, 255) : line ? new Color32(255, 255, 255, 255) : colours[c];
                    int at = (y * w + x) * 4;
                    p.rgba[at] = colour.r;
                    p.rgba[at + 1] = colour.g;
                    p.rgba[at + 2] = colour.b;
                    p.rgba[at + 3] = 255;
                }
            }
            return p;
        }

        private static CharacterLooks Before(CharacterLooks looks)
        {
            looks.top = (byte)(looks.skinTone * 2 % 12);
            looks.bottom = (byte)(looks.skinTone % 6);
            return looks;
        }

        private static CharacterLooks Person(int i)
        {
            return new CharacterLooks
            {
                gender = (byte)(i % 2), bodyType = (byte)(i % 4), skinTone = (byte)(i % 6), faceShape = (byte)(i % 4), hairStyle = (byte)(i % 10), hairColor = (byte)(i % 6), eyeColor = (byte)(i % 4), height = 100, width = 100
            };
        }

        private static CharacterLooks One(ClothesSlot slot, int number, int state)
        {
            CharacterLooks looks = Person(number);
            looks.clothes = new WornClothes { Dressed = true };
            looks.clothes.Set(ClothesSlot.Top, slot == ClothesSlot.Jacket ? (int)Tops.Tshirt : (int)Tops.Longsleeve, 8, 0);
            looks.clothes.Set(ClothesSlot.Bottom, (int)Bottoms.Trousers, 13, 0);
            looks.clothes.Set(ClothesSlot.Shoes, (int)Footwear.Shoes, 18, 0);
            ClothesKind kind = ClothesCatalog.At(slot, number);
            looks.clothes.Set(slot, number, kind.colours[number % kind.colours.Length], state);
            return looks;
        }

        private static CharacterLooks Shabby(int i)
        {
            CharacterLooks looks = Person(i);
            int state = i < 3 ? 1 : i < 6 ? 2 : 3;
            looks.clothes = TownWardrobe.Of(new System.Random(i * 31 + 2), looks.gender);
            for (int slot = 0; slot < ClothesCatalog.SlotNames.Length; slot++)
            {
                if (looks.clothes.Kind((ClothesSlot)slot) != 0)
                {
                    looks.clothes.Set((ClothesSlot)slot, looks.clothes.Kind((ClothesSlot)slot), looks.clothes.Colour((ClothesSlot)slot), state);
                }
            }
            return looks;
        }

        private static void Row(string folder, string name, List<CharacterLooks> row, int step, ClothesSlot slot, StringBuilder sizes)
        {
            List<GameObject> made = new List<GameObject>();
            sizes.Append(name).Append(": ");
            bool head = slot == ClothesSlot.Hat || slot == ClothesSlot.Glasses || slot == ClothesSlot.Jewellery;
            bool feet = slot == ClothesSlot.Shoes;
            float apart = head ? 0.40f : feet ? 0.42f : 0.80f;
            for (int i = 0; i < row.Count; i++)
            {
                Mesh mesh = CharacterMeshCache.Acquire(row[i], step);
                sizes.Append(mesh.triangles.Length / 3).Append(' ');
                GameObject person = new GameObject(name + i);
                person.AddComponent<MeshFilter>().sharedMesh = mesh;
                person.AddComponent<MeshRenderer>().sharedMaterial = CharacterMeshCache.WorldMaterial;
                person.transform.SetPositionAndRotation(new Vector3((i - (row.Count - 1) * 0.5f) * apart, 0f, 0f), Quaternion.Euler(0f, 155f, 0f));
                made.Add(person);
            }
            sizes.AppendLine();
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.62f, 0.66f, 0.70f);
            camera.orthographic = true;
            camera.orthographicSize = head || feet ? apart * row.Count * 0.5f * Height / Width * 1.02f : 1.02f;
            float middle = head ? 1.58f : feet ? 0.32f : 0.94f;
            RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            camera.targetTexture = target;
            Texture2D picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            for (int view = 0; view < 2; view++)
            {
                camera.transform.SetPositionAndRotation(new Vector3(0f, middle + 0.4f, view == 0 ? -4f : 4f), Quaternion.Euler(5.7f, view * 180f, 0f));
                sun(view);
                camera.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + (view == 0 ? "" : "_back") + ".png"), picture.EncodeToPNG());
                RenderTexture.active = null;
            }
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(camera.gameObject);
            for (int i = 0; i < made.Count; i++)
            {
                Object.DestroyImmediate(made[i]);
                CharacterMeshCache.Release(row[i], step);
            }

            void sun(int view)
            {
                Object.FindFirstObjectByType<Light>().transform.rotation = Quaternion.Euler(38f, view * 180f + 25f, 0f);
            }
        }
    }
}
