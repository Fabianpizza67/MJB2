using System.Collections.Generic;
using System.IO;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Housing.EditorTools;
using CityGame.Pictures.Scene;
using CityGame.Settings;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>A full house with two cameras, what those see, and a television that shows one of them. Logs/cameras; also how long one picture takes.</summary>
    public static class CameraPictures
    {
        public static void Take()
        {
            string folder = Path.GetFullPath("Logs/cameras");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(0.6f, 0.65f, 0.7f);
            Shader.SetGlobalFloat("_CityLines", 1f);
            Shader.SetGlobalFloat("_CityNight", 0f);
            Shader.SetGlobalFloat("_CityFlicker", 1f);
            List<string> sizes = new List<string>();
            HomeSpot villa = null;
            for (int i = 0; i < HomeBook.All.Count && villa == null; i++)
            {
                villa = HomeBook.All[i].type == HomeType.Detached ? HomeBook.All[i] : null;
            }
            HomeLooks.Set(villa.number, new HomeLook(true, 0, 0, 0));
            List<HomePiece> pieces = new List<HomePiece>();
            HomePiece screen = Add(villa, pieces, "f_tv_huge");
            HomePiece wall = Add(villa, pieces, "f_camera");
            HomePiece dome = Add(villa, pieces, "f_camera_dome");
            foreach (HomePiece p in HomeFill.Full(villa, 57, 1))
            {
                if (HomeFill.Find(villa, pieces, FurnitureBook.Of(p.item), out Vector3 place, out int turned))
                {
                    p.id += 10;
                    p.x = place.x;
                    p.y = place.y;
                    p.z = place.z;
                    p.turn = turned;
                    pieces.Add(p);
                }
            }
            screen.link = dome.id;
            HousingWorld.MarkLive(pieces);
            GameObject root = new GameObject("Home");
            InteriorPart part = new List<InteriorPart>(InteriorPlans.Parts).Find(p => p.building == villa.building);
            IslandWorld.MeshObject(root.transform, "Room", InteriorPlans.Build(part, new List<DeskSpec>(), false).ToMesh("Room"), IslandWorld.Material, false);
            CityMesh mesh = new CityMesh();
            FurnitureLooks.Home(mesh, pieces.ToArray(), villa.building, new List<Vector3>(HomeFloor.LampsOf(villa)).ToArray());
            IslandWorld.MeshObject(root.transform, "Furniture", mesh.ToMesh("Furniture"), IslandWorld.Material, false);
            PictureHangers.Show(root.transform, mesh.pictures);
            CameraFeeds feeds = new GameObject("Feeds").AddComponent<CameraFeeds>();
            foreach (GraphicsPreset level in new[] { GraphicsPreset.Low, GraphicsPreset.High })
            {
                CameraFeeds.Limits limits = CameraFeeds.LimitsOf(level);
                RenderTexture picture = new RenderTexture(limits.wide, limits.wide * 9 / 16, 0, RenderTextureFormat.ARGB32);
                picture.Create();
                feeds.Shoot(wall, villa, picture);
                Save(picture, Path.Combine(folder, "wall_" + level + ".png"));
                feeds.Shoot(dome, villa, picture);
                Save(picture, Path.Combine(folder, "dome_" + level + ".png"));
                const int Times = 200;
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < Times; i++)
                {
                    feeds.Shoot(i % 2 == 0 ? wall : dome, villa, picture);
                }
                double own = watch.Elapsed.TotalMilliseconds;
                Save(picture, null);
                sizes.Add(level + ": one picture of " + picture.width + " x " + picture.height + " costs " + (own / Times).ToString("0.000") + " ms of the processor, " + (watch.Elapsed.TotalMilliseconds / Times).ToString("0.000") + " ms until it is drawn");
                CameraFeeds.Hold(dome.id, new List<PicturePlace>()).mainTexture = picture;
            }
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.05f;
            RenderTexture target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            Vector3 middle = villa.building.World(new Vector3(screen.x, screen.y + 0.65f, screen.z));
            Vector3 front = Quaternion.Euler(0f, villa.building.yaw + screen.turn, 0f) * Vector3.forward;
            camera.transform.SetPositionAndRotation(middle + front * 2.2f, Quaternion.LookRotation(-front));
            camera.Render();
            Save(target, Path.Combine(folder, "television.png"));
            CameraFeeds.EyeOf(dome, villa, out Vector3 lens, out Quaternion way, out _);
            Vector3 from = lens + Quaternion.Euler(0f, way.eulerAngles.y, 0f) * new Vector3(0.1f, -0.35f, 0.7f);
            camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lens - from));
            camera.fieldOfView = 30f;
            camera.Render();
            Save(target, Path.Combine(folder, "red_light.png"));
            File.WriteAllLines(Path.Combine(folder, "sizes.txt"), sizes);
            HomeLooks.Clear();
        }

        private static HomePiece Add(HomeSpot villa, List<HomePiece> pieces, string item)
        {
            HomeFill.Find(villa, pieces, FurnitureBook.Of(item), out Vector3 at, out int turn);
            HomePiece p = new HomePiece { id = pieces.Count + 1, number = villa.number, item = item, x = at.x, y = at.y, z = at.z, turn = turn, state = PieceState.Placed, on = true };
            pieces.Add(p);
            return p;
        }

        private static void Save(RenderTexture picture, string path)
        {
            Texture2D copy = new Texture2D(picture.width, picture.height, TextureFormat.RGB24, false);
            RenderTexture.active = picture;
            copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
            copy.Apply();
            RenderTexture.active = null;
            if (path != null)
            {
                File.WriteAllBytes(path, copy.EncodeToPNG());
            }
            Object.DestroyImmediate(copy);
        }
    }
}
