using System.Collections.Generic;
using System.IO;
using CityGame.Companies.Scene;
using CityGame.Life;
using CityGame.World.Expansion;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Batch mode with graphics: pictures of the market in the city and of rented rooms with everything that can stand in them, in Logs/company-*.png.</summary>
    public static class CompanyPictures
    {
        public static void Take()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Neighbourhood.unity");
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            if (expansion != null && expansion.Generated == null)
            {
                expansion.Build(true);
            }
            Shader.SetGlobalFloat("_CityLines", 1f);
            Shader.SetGlobalFloat("_CityNight", 0f);
            Shader.SetGlobalFloat("_CityFlicker", 1f);
            Camera eye = new GameObject("Eye").AddComponent<Camera>();
            eye.nearClipPlane = 0.05f;
            eye.farClipPlane = 700f;
            eye.backgroundColor = new Color(0.62f, 0.76f, 0.9f);
            eye.clearFlags = CameraClearFlags.SolidColor;
            Market(eye);
            Rooms(eye);
        }

        private static void Market(Camera eye)
        {
            string[][] goods =
            {
                new[] { "apple", "pear", "carrot", "potato", "tomato", "onion", "egg", "milk" }, new[] { "bread", "bread_roll", "croissant", "apple_pie", "carrot_cake", "pear_tart", "coffee", "cheese" },
                new string[8], new[] { "cheese", null, "butter", "ham", null, "egg", "milk", null }, new string[8], new[] { "tomato_soup", "fries", "hutspot", "omelette", "pancake", "meal_box", "soda", "water" }, new[] { "flour", "wheat", "sugar", null, "apple", null, null, null }
            };
            string[] names = { "Anns Hoeve", "Bakkerij De Molen", null, "Kaas van Cor", null, "Eethuis Zuid", "Meel en Meer" };
            for (int i = 0; i < MarketPlan.Count; i++)
            {
                StallLook look = new StallLook
                {
                    stall = (byte)i, rented = names[i] != null, name = names[i] ?? string.Empty, icon = (byte)i, colour = (byte)(i + 1), colourB = (byte)(i % 2 == 0 ? 9 : 8), items = new short[8], amounts = new short[8], prices = new int[8]
                };
                for (int p = 0; look.rented && p < 8; p++)
                {
                    ItemDef def = Items.Find(goods[i][p]);
                    look.items[p] = (short)(def != null ? def.index + 1 : 0);
                    look.amounts[p] = (short)(p == 6 ? 0 : 3 + p * 4);
                    look.prices[p] = 45 + p * 60;
                }
                MarketScene.Set(look);
            }
            MarketScene.Make();
            for (int i = 0; i < MarketPlan.Count; i++)
            {
                MarketScene.Tick();
            }
            Shot(eye, "market", new Vector3(613f, 5.5f, -122f), new Vector3(599f, 0.5f, -139f), 60f);
            Shot(eye, "market-walk", new Vector3(603f, 1.85f, -128f), new Vector3(596f, 1.2f, -140f), 65f);
            Shot(eye, "market-front", MarketPlan.Front(0, 2.6f) + Vector3.up * 1.6f, MarketPlan.At(0) + Vector3.up * 1.25f, 65f);
            Shot(eye, "market-close", MarketPlan.Front(1, 1.3f, 0.3f) + Vector3.up * 1.65f, MarketPlan.At(1) + Vector3.up * 0.9f, 65f);
            Shot(eye, "market-behind", MarketPlan.Front(5, -1.7f) + Vector3.up * 1.65f, MarketPlan.At(5) + Vector3.up * 1f, 70f);
            Shot(eye, "market-free", MarketPlan.Front(4, 3f) + Vector3.up * 1.6f, MarketPlan.At(4) + Vector3.up * 1.2f, 65f);
        }

        // ---------------------------------------------------------------- rooms

        private static void Rooms(Camera eye)
        {
            FittingKind[] kitchen =
            {
                FittingKind.Register, FittingKind.Shelf, FittingKind.Worktop, FittingKind.Oven, FittingKind.Stove, FittingKind.Fridge, FittingKind.Mixer, FittingKind.Crate, FittingKind.Table, FittingKind.Table, FittingKind.Table
            };
            Room(eye, "restaurant", 290, kitchen, new[] { "tomato_soup", "omelette", "apple_pie", "fries", "bread", "coffee", "soda", "pancake" });
            FittingKind[] hall =
            {
                FittingKind.Register, FittingKind.Showroom, FittingKind.Showroom, FittingKind.Showroom, FittingKind.Workbench, FittingKind.Crate
            };
            Room(eye, "furniture", 290, hall, new[] { "f_lamp", "f_sofa", "f_bed.3", "f_wardrobe.2" });
        }

        private static void Room(Camera eye, string name, int building, FittingKind[] kinds, string[] goods)
        {
            IslandBuilding b = ShopFloor.Of(building);
            RentedRooms.Set(b, true);
            GameObject root = new GameObject("Room");
            for (int i = 0; i < InteriorPlans.Parts.Count; i++)
            {
                InteriorPart part = InteriorPlans.Parts[i];
                if (part.building == b && part.number == 0)
                {
                    CityMesh room = InteriorPlans.Build(part, new List<DeskSpec>(), false);
                    Draw(root.transform, room);
                    for (int l = 0; l < Mathf.Min(3, room.lamps.Count); l++)
                    {
                        Light light = new GameObject("Lamp").AddComponent<Light>();
                        light.transform.SetParent(root.transform);
                        light.transform.position = room.lamps[l];
                        light.range = 7f;
                        light.intensity = 5f;
                        light.color = new Color(1f, 0.88f, 0.72f);
                    }
                }
            }
            List<Fitting> fittings = new List<Fitting>();
            for (int i = 0; i < kinds.Length; i++)
            {
                bool table = kinds[i] == FittingKind.Table;
                float x = table ? 0f : 2f;
                float z = table ? -2.5f : -7f;
                if (!ShopFloor.Find(b, fittings, kinds[i], ref x, ref z, 0))
                {
                    Debug.Log("PICTURE no room for a " + kinds[i]);
                    continue;
                }
                Fitting f = new Fitting { id = i + 1, kind = kinds[i], x = x, z = z, placed = true, places = new StockPlace[ShopFloor.PlacesOf(kinds[i])] };
                for (int p = 0; p < f.places.Length; p++)
                {
                    f.places[p] = new StockPlace { item = goods[(p + (kinds[i] == FittingKind.Showroom ? i : 0)) % goods.Length], amount = 2 + p, price = 150 + p * 35 };
                }
                f.guest = table ? 1 : 0;
                f.served = table;
                f.dish = table ? goods[i % goods.Length] : null;
                fittings.Add(f);
            }
            CityMesh mesh = new CityMesh();
            WorkRooms.Fittings(mesh, b, fittings);
            Draw(root.transform, mesh);
            Shot(eye, name, b.World(new Vector3(b.door, 1.75f, -0.8f)), b.World(new Vector3(0f, 0.8f, -6f)), 70f);
            Fitting first = fittings.Find(f => f.kind == FittingKind.Table);
            if (first != null)
            {
                Shot(eye, name + "-table", b.World(new Vector3(first.x - 0.9f, 1.6f, first.z + 1.3f)), b.World(new Vector3(first.x - 0.1f, 0.7f, first.z)), 60f);
            }
            Object.DestroyImmediate(root);
            RentedRooms.Set(b, false);
        }

        private static void Draw(Transform root, CityMesh mesh)
        {
            IslandWorld.MeshObject(root, "Seen", mesh.ToMesh("Room"), IslandWorld.Material, false);
            SignTexts texts = new SignTexts(mesh.texts);
            texts.Step(mesh.texts.Count);
            texts.ToObject(root);
        }

        private static void Shot(Camera eye, string name, Vector3 from, Vector3 at, float angle)
        {
            RenderTexture target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            eye.targetTexture = target;
            eye.fieldOfView = angle;
            eye.transform.position = from;
            eye.transform.LookAt(at);
            eye.Render();
            RenderTexture.active = target;
            Texture2D picture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            picture.Apply();
            string file = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "company-" + name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, picture.EncodeToPNG());
            RenderTexture.active = null;
            eye.targetTexture = null;
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(target);
            Debug.Log("PICTURE " + file);
        }
    }
}
