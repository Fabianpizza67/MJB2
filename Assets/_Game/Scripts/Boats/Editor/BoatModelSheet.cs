using System.IO;
using CityGame.Transit;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CityGame.Boats.EditorTools
{
    /// <summary>Pictures of what one can walk around in, without starting the game: Sheet-yacht.png, -boats.png, -van.png and -bus.png in Temp, or in SHEET_FOLDER (Unity
    /// empties Temp when it closes).</summary>
    public static class BoatModelSheet
    {
        private const int Wide = 640;
        private const int High = 400;

        internal struct View
        {
            public Vector3 from;
            public Vector3 to;
            public float fov;

            public View(float x, float y, float z, float tx, float ty, float tz, float fov = 70f)
            {
                from = new Vector3(x, y, z);
                to = new Vector3(tx, ty, tz);
                this.fov = fov;
            }
        }

        [MenuItem("City/Vehicles/Render Boats and Decks", priority = 42)]
        public static void Render()
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Light sun = In<Light>(scene, "Sun");
                sun.type = LightType.Directional;
                sun.intensity = 1.2f;
                sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
                Camera cam = In<Camera>(scene, "Camera");
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.42f, 0.56f, 0.66f);
                cam.nearClipPlane = 0.05f;

                GameObject yacht = Root(scene, "Yacht");
                BoatMesh.Show(yacht.transform, BoatSpec.Of("yacht"), 0);
                IslandWorld.MeshObject(yacht.transform, "Inside", YachtMesh.Inside().ToMesh("Inside"), IslandWorld.Material, false);
                new BoatDash(yacht.transform, BoatSpec.Of("yacht")).Sample();
                Sheet(cam, "yacht", new View(11f, 4.5f, 9f, 0f, 0.9f, 0f, 45f), new View(-9f, 4f, -11f, 0f, 0.9f, 0f, 45f), new View(12f, 1.2f, 0f, 0f, 1f, 0f, 55f),
                    new View(0.4f, 2.4f, -4.6f, 0f, 1.6f, 0f), new View(0.1f, 2.45f, -2.3f, -0.4f, 1.5f, 1.5f, 75f), new View(0.1f, 2.45f, 0.8f, 0.5f, 1.6f, -2.5f, 75f),
                    new View(-0.75f, 2.18f, 0.94f, -0.75f, 1.75f, 3f, 75f), new View(0.85f, 1.9f, 1f, 0.6f, 0.3f, 3f, 75f), new View(0.6f, 1.2f, 2.4f, -0.3f, 0.1f, 4.6f, 80f), new View(-0.75f, 2.18f, 0.94f, -0.75f, 1.8f, 1.84f, 55f));
                Object.DestroyImmediate(yacht);

                GameObject small = Root(scene, "Small");
                GameObject row = Root(scene, "Row");
                BoatMesh.Show(small.transform, BoatSpec.Of("motorboat"), 1);
                BoatMesh.Show(row.transform, BoatSpec.Of("rowboat"), 0);
                new BoatDash(small.transform, BoatSpec.Of("motorboat")).Sample();
                IslandWorld.MeshObject(small.transform, "Engine", SmallBoatMesh.Outboard().ToMesh("Outboard"), IslandWorld.Material, false).transform.localPosition = SmallBoatMesh.Engine;
                BoatOars oars = new BoatOars(row.transform);
                for (int i = 0; i < 30; i++)
                {
                    oars.Move(row.transform, 1f, 0f, 0.02f);
                }
                row.transform.position = new Vector3(60f, 0f, 0f);
                Sheet(cam, "boats", new View(5f, 2.4f, 5f, 0f, 0.3f, 0f, 45f), new View(-4.5f, 2.6f, -5f, 0f, 0.3f, 0f, 45f), new View(-0.45f, 1.2f, 0.18f, -0.45f, 0.75f, 2f),
                    new View(63.5f, 1.8f, 3.2f, 60f, 0.1f, 0f, 45f), new View(57f, 2f, -3f, 60f, 0.1f, 0f, 45f), new View(60f, 1.08f, 0.13f, 60f, 0.4f, 2f), new View(-0.45f, 1.2f, 0.18f, -0.42f, 0.8f, 0.78f, 55f));
                Object.DestroyImmediate(small);
                Object.DestroyImmediate(row);

                Van(scene, cam);
                GameObject bus = Root(scene, "Bus");
                foreach (Mesh part in new[] { BusMesh.Shell, BusMesh.Inside, BusMesh.Lamps, BusMesh.FrontDoor, BusMesh.MiddleDoor })
                {
                    IslandWorld.MeshObject(bus.transform, "Part", part, IslandWorld.Material, false);
                }
                BusDash dash = new BusDash(bus.transform);
                BusScreens screens = new BusScreens(bus.transform);
                dash.Sample();
                screens.Sample();
                Sheet(cam, "bus", new View(8f, 3f, 9f, 0f, 1.4f, 0f, 45f), new View(0f, 2f, -3.6f, 0f, 1.5f, 3f, 75f), new View(0f, 2f, 2f, 0f, 1.4f, -4f, 75f),
                    new View(BusBody.Driver.x, BusBody.Driver.y + 1.2f, BusBody.Driver.z + 0.08f, BusBody.Driver.x, 1.4f, 6f, 75f), new View(0.6f, 2f, 3f, -0.6f, 1.3f, 4.2f, 70f), new View(BusBody.Driver.x, BusBody.Driver.y + 1.2f, BusBody.Driver.z + 0.08f, -0.5f, 1.3f, 4.1f, 45f), new View(0f, 2f, 0.9f, 0f, 2.45f, 2.5f, 50f));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Van(Scene scene, Camera cam)
        {
            VehicleConfigStore.Apply(VehicleConfigStore.DefaultsJson(), out _);
            VehicleMaterials materials = VehicleMaterials.Get();
            VehicleModelConfig[] models = VehicleConfigStore.Current.models;
            int index = System.Array.FindIndex(models, m => m.kind == "van");
            if (materials == null || index < 0)
            {
                return;
            }
            VehicleModelMeshes meshes = VehicleModelMeshes.Get(index, 6);
            GameObject shut = Root(scene, "Shut");
            IslandWorld.MeshObject(shut.transform, "Body", meshes.Body(CarDetail.High).mesh, materials.body, false);
            GameObject open = Root(scene, "Open");
            open.transform.position = new Vector3(20f, 0f, 0f);
            Mesh body = Object.Instantiate(meshes.Body(CarDetail.High).mesh);
            body.SetTriangles(meshes.BodyWithout(1 << VehicleLooseParts.Boot, CarDetail.High), 0);
            IslandWorld.MeshObject(open.transform, "Body", body, materials.body, false);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform leaf = IslandWorld.MeshObject(open.transform, "Leaf", meshes.BackDoor(i, CarDetail.High), materials.body, false).transform;
                leaf.localPosition = new Vector3(side * VanCargo.DoorHalf, 0f, VanCargo.Rear(models[index]));
                leaf.localRotation = Quaternion.Euler(0f, side * 112f, 0f);
            }
            Sheet(cam, "van", new View(-4f, 2.2f, -6f, 0f, 1.1f, -1f, 45f), new View(4.5f, 2f, 5f, 0f, 1.1f, 0f, 45f), new View(5f, 1.5f, 0f, 0f, 1.1f, 0f, 60f),
                new View(16.5f, 2.2f, -6.5f, 20f, 1.1f, -1.5f, 45f), new View(20f, 1.6f, -4.6f, 20f, 1.4f, 0f, 55f), new View(20f, 2.02f, -0.2f, 20f, 1.4f, -3f, 80f));
            Object.DestroyImmediate(shut);
            Object.DestroyImmediate(open);
        }

        internal static GameObject Root(Scene scene, string name)
        {
            GameObject go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }

        internal static T In<T>(Scene scene, string name) where T : Component
        {
            return Root(scene, name).AddComponent<T>();
        }

        internal static void Sheet(Camera cam, string name, params View[] views)
        {
            const int columns = 3;
            int rows = (views.Length + columns - 1) / columns;
            RenderTexture target = new RenderTexture(Wide, High, 24);
            Texture2D sheet = new Texture2D(Wide * columns, High * rows, TextureFormat.RGB24, false);
            cam.targetTexture = target;
            for (int i = -1; i < views.Length; i++)
            {
                // The first picture can miss shaders that are still being made: once more.
                View v = views[Mathf.Max(i, 0)];
                cam.transform.position = v.from;
                cam.transform.LookAt(v.to);
                cam.fieldOfView = v.fov;
                cam.Render();
                RenderTexture.active = target;
                int k = Mathf.Max(i, 0);
                sheet.ReadPixels(new Rect(0f, 0f, Wide, High), k % columns * Wide, (rows - 1 - k / columns) * High);
                RenderTexture.active = null;
            }
            sheet.Apply();
            string folder = System.Environment.GetEnvironmentVariable("SHEET_FOLDER") ?? "Temp";
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "Sheet-" + name + ".png"), sheet.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(sheet);
        }
    }
}
