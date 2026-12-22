using System.Collections.Generic;
using System.IO;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Takes a picture of every kind of room, without starting the game, so a change to the furniture can be looked at in half a minute. The
    /// pictures and the size of every mesh go to Logs/rooms.
    /// </summary>
    public static class RoomPictures
    {
        private struct Shot
        {
            public string name;
            public string kind;
            public int which;
            public int part;
            public Vector3 eye;
            public float yaw;
            public float pitch;

            public Shot(string name, string kind, int which, int part, Vector3 eye, float yaw, float pitch)
            {
                this.name = name;
                this.kind = kind;
                this.which = which;
                this.part = part;
                this.eye = eye;
                this.yaw = yaw;
                this.pitch = pitch;
            }
        }

        private static readonly Shot[] Shots =
        {
            new Shot("hall", "hall", 0, 0, new Vector3(1.8f, 1.7f, -1.0f), 235f, 8f),
            new Shot("council", "hall", 0, 0, new Vector3(4.2f, 1.8f, -1.0f), 125f, 10f),
            new Shot("bank", "bank", 0, 0, new Vector3(3.9f, 1.7f, -0.9f), 215f, 6f),
            new Shot("cafe", "cafe", 0, 0, new Vector3(-6.6f, 1.75f, -0.9f), 128f, 8f),
            new Shot("cafekitchen", "cafe", 0, 0, new Vector3(0.0f, 1.75f, -7.9f), 118f, 10f),
            new Shot("keys", "keys", 0, 0, new Vector3(-3.6f, 1.7f, -1.2f), 140f, 6f),
            new Shot("flat", "flats", 0, 2, new Vector3(5.2f, 1.65f, -5.1f), -30f, 12f),
            new Shot("flat2", "flats", 0, 2, new Vector3(4.6f, 1.7f, -0.7f), 150f, 10f),
            new Shot("stairs", "flats", 0, 0, new Vector3(1.7f, 1.7f, -1.0f), 205f, 4f)
        };

        [MenuItem("City/Take Room Pictures")]
        public static void Take()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "rooms");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(0.6f, 0.65f, 0.7f);
            Shader.SetGlobalFloat("_CityLines", 1f);
            Shader.SetGlobalFloat("_CityNight", 0f);
            Shader.SetGlobalFloat("_CityFlicker", 1f);
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.fieldOfView = 68f;
            camera.nearClipPlane = 0.05f;
            camera.backgroundColor = new Color(0.6f, 0.75f, 0.9f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            RenderTexture target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            Texture2D picture = new Texture2D(960, 540, TextureFormat.RGB24, false);
            List<string> sizes = new List<string>();
            for (int i = 0; i < Shots.Length; i++)
            {
                One(Shots[i], camera, target, picture, folder, sizes);
            }
            File.WriteAllLines(Path.Combine(folder, "sizes.txt"), sizes);
            Debug.Log("[Rooms] Pictures are in " + folder);
        }

        private static void One(Shot shot, Camera camera, RenderTexture target, Texture2D picture, string folder, List<string> sizes)
        {
            int seen = 0;
            for (int i = 0; i < InteriorPlans.Parts.Count; i++)
            {
                InteriorPart part = InteriorPlans.Parts[i];
                if (part.building.kind != shot.kind || part.number != shot.part || seen++ != shot.which)
                {
                    continue;
                }
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                CityMesh mesh = InteriorPlans.Build(part, new List<DeskSpec>(), false);
                long made = watch.ElapsedMilliseconds;
                sizes.Add(shot.name + ": " + mesh.vertices.Count + " corners, " + mesh.triangles.Count / 3 + " triangles, " + mesh.solids.Count + " solid boxes, made in " + made + " ms");
                GameObject root = new GameObject("Room");
                IslandWorld.MeshObject(root.transform, "Seen", mesh.ToMesh("Room"), IslandWorld.Material, false);
                SignTexts texts = new SignTexts(mesh.texts);
                texts.Step(mesh.texts.Count);
                texts.ToObject(root.transform);
                Vector3 eye = part.building.World(shot.eye);
                mesh.lamps.Sort((a, b) => (a - eye).sqrMagnitude.CompareTo((b - eye).sqrMagnitude));
                for (int l = 0; l < Mathf.Min(3, mesh.lamps.Count); l++)
                {
                    Light light = new GameObject("Lamp").AddComponent<Light>();
                    light.transform.SetParent(root.transform);
                    light.transform.position = mesh.lamps[l];
                    light.range = 7f;
                    light.intensity = 5f;
                    light.color = new Color(1f, 0.88f, 0.72f);
                }
                camera.transform.SetPositionAndRotation(eye, Quaternion.Euler(shot.pitch, part.building.yaw + shot.yaw, 0f));
                camera.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(folder, shot.name + ".png"), picture.EncodeToPNG());
                RenderTexture.active = null;
                Object.DestroyImmediate(root);
                return;
            }
            sizes.Add(shot.name + ": not found");
        }
    }
}
