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
    /// Takes pictures of all furniture, twenty pieces on a sheet, every piece with the camera close to it, so that every design can be looked at without starting
    /// the game. The sheets go to Logs/furniture, with a list of what is where and the number of triangles of every piece. With "-from f_lamp" behind the command it
    /// starts there, with "-pieces a,b" only those, with "-off" everything is switched off and shut.
    /// </summary>
    public static class FurniturePictures
    {
        private const int Across = 5;
        private const int PerSheet = 20;
        private const int Tile = 320;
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
            bool on = System.Array.IndexOf(args, "-off") < 0;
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
            camera.nearClipPlane = 0.05f;
            RenderTexture target = new RenderTexture(Tile, Tile, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            int rows = PerSheet / Across;
            List<string> sizes = new List<string>();
            for (int first = 0; first < list.Count; first += PerSheet)
            {
                Texture2D sheet = new Texture2D(Tile * Across, Tile * rows, TextureFormat.RGB24, false);
                string name = "sheet" + (first / PerSheet).ToString("00");
                for (int i = 0; i < PerSheet && first + i < list.Count; i++)
                {
                    GameObject root = One(list[first + i], on, camera.transform, out int triangles);
                    camera.Render();
                    RenderTexture.active = target;
                    sheet.ReadPixels(new Rect(0, 0, Tile, Tile), i % Across * Tile, (rows - 1 - i / Across) * Tile);
                    RenderTexture.active = null;
                    Object.DestroyImmediate(root);
                    sizes.Add(name + "\t" + (i / Across + 1) + "." + (i % Across + 1) + "\t" + list[first + i].id + "\t" + list[first + i].name + "\t" + triangles);
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), sheet.EncodeToPNG());
                Object.DestroyImmediate(sheet);
            }
            File.WriteAllLines(Path.Combine(folder, "sizes.txt"), sizes);
            Debug.Log("[Furniture] " + list.Count + " pieces are in " + folder);
        }

        private static string After(string[] args, string name)
        {
            int at = System.Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        /// <summary>One piece where it belongs: on a floor, against a wall or under a ceiling, and the camera in front of it.</summary>
        private static GameObject One(FurnitureDesign d, bool on, Transform camera, out int triangles)
        {
            CityMesh mesh = new CityMesh();
            RoomKit k = new RoomKit(mesh, new IslandBuilding { kind = "sheet" }, 0.7f);
            k.LightFrom(new Vector3(-2f, 3.6f, 3f), 0.8f, false);
            k.LightFrom(new Vector3(2f, 3.6f, 2f), 0.5f, false);
            float foot = d.OnCeiling ? 2.5f - d.height : d.OnWall ? 1.2f : 0f;
            float back = -d.depth * 0.5f;
            k.Box(-3f, 3f, -0.05f, -0.001f, -3f, 3f, new Look(206, 200, 190));
            if (d.OnWall)
            {
                k.Box(-3f, 3f, 0f, 3f, back - 0.1f, back - 0.001f, new Look(188, 196, 190));
            }
            if (d.OnCeiling)
            {
                k.Box(-1f, 1f, 2.5f, 2.55f, -1f, 1f, new Look(226, 224, 218));
            }
            int before = mesh.triangles.Count;
            HomePiece piece = new HomePiece { id = 1, item = d.id, y = foot, state = PieceState.Placed, tune = on ? 1 : 0, picture = TestPicture, on = on, live = on };
            piece.things = new CityGame.Companies.StockPlace[d.SlotsFor(1)];
            k.Begin(0f, foot, 0f, d.OnWall ? 0f : -18f);
            FurnitureLooks.Draw(k, d, 1, piece);
            k.End();
            triangles = (mesh.triangles.Count - before) / 3;
            GameObject root = new GameObject("Piece");
            IslandWorld.MeshObject(root.transform, "Furniture", mesh.ToMesh("Furniture"), IslandWorld.Material, false);
            PictureHangers.Show(root.transform, mesh.pictures);
            float size = Mathf.Max(0.3f, new Vector3(d.width, d.height, d.depth).magnitude);
            Vector3 middle = new Vector3(0f, foot + d.height * 0.5f, 0f);
            Vector3 way = new Vector3(d.OnWall ? 0.35f : 0.1f, d.OnCeiling ? -0.25f : d.Flat || d.height < 0.1f ? 1f : 0.42f, 1f).normalized;
            camera.position = middle + way * size * 2.5f;
            camera.rotation = Quaternion.LookRotation(-way);
            return root;
        }
    }
}
