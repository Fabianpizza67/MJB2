using System.Collections.Generic;
using System.IO;
using System.Text;
using CityGame.Characters.Body;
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
