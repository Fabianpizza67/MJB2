using System.Collections.Generic;
using System.IO;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Life;
using CityGame.Pictures;
using CityGame.Pictures.Scene;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Takes pictures of all furniture, twelve pieces together, so that every design can be looked at without starting the game. The pictures and the number of
    /// triangles of every piece go to Logs/furniture. With "-from f_lamp" behind the command it starts there, with "-pieces a,b" only those.
    /// </summary>
    public static class FurniturePictures
    {
        private const int Across = 4;
        private const int PerSheet = 12;
        private const int Width = 1600;
        private const int Height = 1000;
        private const long TestPicture = 900000001L;

        [MenuItem("City/Take Furniture Pictures")]
        public static void Take()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "furniture");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(0.6f, 0.65f, 0.7f);
            Shader.SetGlobalFloat("_CityLines", 1f);
            Shader.SetGlobalFloat("_CityNight", 0f);
            PictureClient.Put(TestPicture, PictureFile.Make(CityGame.Pictures.EditorTools.SelfTestsPictures.Draw(256, 256, 3)));
            string[] args = System.Environment.GetCommandLineArgs();
            string only = After(args, "-pieces");
            string from = After(args, "-from");
            List<FurnitureDesign> list = new List<FurnitureDesign>();
            bool started = from == null;
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                started |= d.id == from;
                if (started && (only == null || System.Array.IndexOf(only.Split(','), d.id) >= 0))
                {
                    list.Add(d);
                }
            }
            Camera camera = new GameObject("Camera").AddComponent<Camera>();
            camera.backgroundColor = new Color(0.55f, 0.6f, 0.66f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 24f;
            RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            Texture2D shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            List<string> sizes = new List<string>();
            for (int first = 0; first < list.Count; first += PerSheet)
            {
                GameObject root = Sheet(list, first, sizes);
                camera.transform.SetPositionAndRotation(new Vector3(0f, 9.5f, 15.5f), Quaternion.LookRotation(new Vector3(0f, -8.9f, -16.2f)));
                camera.Render();
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                shot.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, "sheet" + (first / PerSheet).ToString("00") + ".png"), shot.EncodeToPNG());
                Object.DestroyImmediate(root);
            }
            File.WriteAllLines(Path.Combine(folder, "sizes.txt"), sizes);
            Debug.Log("[Furniture] " + list.Count + " pieces are in " + folder);
        }

        private static string After(string[] args, string name)
        {
            int at = System.Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        /// <summary>Three rows of four, every piece with its name in front of it.</summary>
        private static GameObject Sheet(List<FurnitureDesign> list, int first, List<string> sizes)
        {
            IslandBuilding floor = new IslandBuilding { kind = "sheet" };
            CityMesh mesh = new CityMesh();
            RoomKit k = new RoomKit(mesh, floor, 0.7f);
            k.LightFrom(new Vector3(-3f, 3.6f, 3f), 0.8f, false);
            k.LightFrom(new Vector3(3f, 3.6f, 0f), 0.8f, false);
            k.Box(-9f, 9f, -0.05f, 0f, -7f, 7f, new Look(206, 200, 190));
            for (int i = 0; i < PerSheet && first + i < list.Count; i++)
            {
                FurnitureDesign d = list[first + i];
                float x = (1.5f - i % Across) * 3f;
                float z = 3.4f - i / Across * 3.5f;
                int before = mesh.triangles.Count;
                HomePiece piece = new HomePiece { id = i + 1, item = d.id, x = x, z = z, state = PieceState.Placed, tune = 1, picture = TestPicture, on = true };
                piece.things = new CityGame.Companies.StockPlace[d.SlotsFor(1)];
                k.Begin(x, 0f, z, -18f);
                FurnitureLooks.Draw(k, d, 1, piece);
                k.End();
                mesh.texts.Add(new SignText { text = d.name, position = new Vector3(x, 0.02f, z + Mathf.Max(0.75f, d.depth * 0.5f + 0.35f)), yaw = 180f, size = new Vector2(2.6f, 0.26f), colour = new Color32(40, 40, 44, 255) });
                sizes.Add(d.id + "\t" + d.name + "\t" + (mesh.triangles.Count - before) / 3 + " triangles");
            }
            GameObject root = new GameObject("Sheet");
            IslandWorld.MeshObject(root.transform, "Furniture", mesh.ToMesh("Furniture"), IslandWorld.Material, false);
            SignTexts texts = new SignTexts(mesh.texts);
            texts.Step(mesh.texts.Count);
            texts.ToObject(root.transform);
            PictureHangers.Show(root.transform, mesh.pictures);
            return root;
        }
    }
}
