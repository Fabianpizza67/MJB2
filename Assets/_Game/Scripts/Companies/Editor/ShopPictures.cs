using System.Collections.Generic;
using System.IO;
using CityGame.Characters;
using CityGame.Companies.Scene;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Pictures of a clothing shop and a grocery shop without starting the game. They go to Logs/shops.</summary>
    public static class ShopPictures
    {
        private const int Building = 290;

        [MenuItem("City/Take Shop Pictures")]
        public static void Take()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "shops");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(0.6f, 0.65f, 0.7f);
            Shader.SetGlobalFloat("_CityLines", 1f);
            Shader.SetGlobalFloat("_CityNight", 0f);
            Shader.SetGlobalFloat("_CityFlicker", 1f);
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.backgroundColor = new Color(0.6f, 0.75f, 0.9f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            Picture(camera, Clothes(), folder, "clothes");
            Picture(camera, Groceries(), folder, "grocery");
        }

        private static Fitting Make(List<Fitting> list, FittingKind kind, float x, float z, int turn)
        {
            Fitting f = new Fitting { id = list.Count + 1, kind = kind, x = x, z = z, turn = turn, placed = true, places = new StockPlace[ShopFloor.PlacesOf(kind)] };
            list.Add(f);
            return f;
        }

        private static StockPlace Piece(ClothesSlot slot, int number, int colour, int amount)
        {
            ClothesKind kind = ClothesCatalog.At(slot, number);
            return new StockPlace { item = ClothesCatalog.ItemOf(kind, kind.colours[colour % kind.colours.Length]), amount = amount, price = kind.cents };
        }

        private static List<Fitting> Clothes()
        {
            Rect room = ShopFloor.Room(ShopFloor.Of(Building));
            List<Fitting> list = new List<Fitting>();
            float back = ShopFloor.Snap(room.yMin + 0.5f);
            Fitting tops = Make(list, FittingKind.ClothesRack, -2.5f, back, 0);
            Fitting jackets = Make(list, FittingKind.ClothesRack, -0.75f, back, 0);
            Fitting rest = Make(list, FittingKind.ClothesRack, 1f, back, 0);
            for (int i = 0; i < 8; i++)
            {
                tops.places[i] = Piece(ClothesSlot.Top, i + 1, i * 3 + 1, 3);
                jackets.places[i] = i < 4 ? Piece(ClothesSlot.Jacket, i * 2 + 1, i * 2, 3) : Piece(ClothesSlot.Bottom, new[] { 2, 5, 7, 8 }[i - 4], i * 2, 3);
                rest.places[i] = Piece(new[] { ClothesSlot.Hat, ClothesSlot.Hat, ClothesSlot.Hat, ClothesSlot.Bag, ClothesSlot.Shoes, ClothesSlot.Shoes, ClothesSlot.Glasses, ClothesSlot.Jewellery }[i], new[] { 1, 4, 8, 6, 2, 4, 5, 1 }[i], i, 3);
            }
            Fitting man = Make(list, FittingKind.MannequinMan, 2.5f, back + 1f, 330);
            man.places[(int)ClothesSlot.Top] = Piece(ClothesSlot.Top, 3, 0, 1);
            man.places[(int)ClothesSlot.Jacket] = Piece(ClothesSlot.Jacket, 4, 3, 1);
            man.places[(int)ClothesSlot.Bottom] = Piece(ClothesSlot.Bottom, 1, 4, 1);
            man.places[(int)ClothesSlot.Shoes] = Piece(ClothesSlot.Shoes, 1, 0, 1);
            man.places[(int)ClothesSlot.Hat] = Piece(ClothesSlot.Hat, 8, 0, 1);
            Fitting woman = Make(list, FittingKind.MannequinWoman, 3.25f, back + 2f, 330);
            woman.places[(int)ClothesSlot.Top] = Piece(ClothesSlot.Top, 9, 6, 1);
            woman.places[(int)ClothesSlot.Bottom] = Piece(ClothesSlot.Bottom, 7, 2, 1);
            woman.places[(int)ClothesSlot.Shoes] = Piece(ClothesSlot.Shoes, 4, 1, 1);
            Make(list, FittingKind.FittingRoom, -3.25f, back + 2f, 90);
            Make(list, FittingKind.SelfCheckout, 3.5f, back + 3.25f, 270);
            return list;
        }

        private static List<Fitting> Groceries()
        {
            Rect room = ShopFloor.Room(ShopFloor.Of(Building));
            List<Fitting> list = new List<Fitting>();
            float back = ShopFloor.Snap(room.yMin + 0.5f);
            int at = 0;
            for (int s = 0; s < 3; s++)
            {
                Fitting shelf = Make(list, FittingKind.Shelf, -2.5f + s * 1.75f, back, 0);
                for (int p = 0; p < shelf.places.Length; at++)
                {
                    ItemDef def = Items.All[at];
                    if (def.star == 1 && !def.big && !def.police && !def.illegal && !def.contraband && def.clothes == null && (def.Eatable || def.icon == "sack" || def.icon == "root"))
                    {
                        shelf.places[p++] = new StockPlace { item = def.id, amount = 6, price = 120 };
                    }
                }
            }
            Make(list, FittingKind.Register, 2.75f, back + 2f, 0);
            Make(list, FittingKind.SelfCheckout, 1f, back + 2.25f, 0);
            Make(list, FittingKind.SelfCheckout, 0f, back + 2.25f, 0);
            return list;
        }

        private static void Picture(Camera camera, List<Fitting> fittings, string folder, string name)
        {
            IslandBuilding b = ShopFloor.Of(Building);
            RentedRooms.Set(b, true);
            InteriorPart part = null;
            for (int i = 0; i < InteriorPlans.Parts.Count && part == null; i++)
            {
                part = InteriorPlans.Parts[i].building == b && InteriorPlans.Parts[i].number == 0 ? InteriorPlans.Parts[i] : null;
            }
            GameObject root = new GameObject("Room");
            CityMesh walls = InteriorPlans.Build(part, new List<DeskSpec>(), false);
            CityMesh things = new CityMesh();
            WorkRooms.Fittings(things, b, fittings);
            foreach (CityMesh mesh in new[] { walls, things })
            {
                IslandWorld.MeshObject(root.transform, "Seen", mesh.ToMesh("Room"), IslandWorld.Material, false);
                SignTexts texts = new SignTexts(mesh.texts);
                texts.Step(mesh.texts.Count);
                texts.ToObject(root.transform);
            }
            ShopMannequins dolls = new ShopMannequins();
            dolls.Show(root.transform, b, fittings);
            Rect room = ShopFloor.Room(b);
            Shot(camera, b, new Vector3(0.3f, 1.65f, room.yMin + 4.6f), new Vector3(-0.2f, 0.95f, room.yMin), 62f, Path.Combine(folder, name + "_wide.png"));
            Shot(camera, b, new Vector3(-1.6f, 1.5f, room.yMin + 2.3f), new Vector3(-1.6f, 0.95f, room.yMin), 62f, Path.Combine(folder, name + "_left.png"));
            Shot(camera, b, new Vector3(1.4f, 1.5f, room.yMin + 2.3f), new Vector3(1.4f, 0.95f, room.yMin), 62f, Path.Combine(folder, name + "_right.png"));
            Shot(camera, b, new Vector3(0f, 1.6f, room.yMin + 2.9f), new Vector3(3.4f, 0.9f, room.yMin + 2.2f), 62f, Path.Combine(folder, name + "_side.png"));
            File.WriteAllText(Path.Combine(folder, name + ".txt"), things.vertices.Count + " corners, " + things.triangles.Count / 3 + " triangles, " + dolls.Count + " mannequins\n");
            dolls.Clear();
            Object.DestroyImmediate(root);
            RentedRooms.Set(b, false);
        }

        private static void Shot(Camera camera, IslandBuilding b, Vector3 eye, Vector3 at, float view, string file)
        {
            RenderTexture target = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            camera.targetTexture = target;
            camera.fieldOfView = view;
            camera.transform.position = b.World(eye);
            camera.transform.rotation = Quaternion.LookRotation(b.World(at) - b.World(eye));
            camera.Render();
            RenderTexture.active = target;
            Texture2D picture = new Texture2D(960, 540, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            picture.Apply();
            File.WriteAllBytes(file, picture.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(picture);
        }
    }
}
