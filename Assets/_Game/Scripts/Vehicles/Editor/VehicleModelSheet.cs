using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// City/Vehicles/Render Model Sheet: draws every car model from the outside and the driver's view from the inside into
    /// Temp/VehicleModels.png and Temp/VehicleInterior.png, with more of the inside in Temp/VehicleCabin.png (in a preview scene, the open scene is not touched), and logs the
    /// triangles and draw calls of each model for docs/PERF.md.
    /// </summary>
    public static class VehicleModelSheet
    {
        private const int Cell = 480;

        [MenuItem("City/Vehicles/Render Model Sheet", priority = 41)]
        public static void Render()
        {
            VehicleConfigStore.Apply(VehicleConfigStore.DefaultsJson(), out _);
            VehicleMaterials materials = VehicleMaterials.Get();
            if (materials == null)
            {
                Debug.LogError("Run City/Vehicles/Build Vehicle Assets first.");
                return;
            }
            VehicleModelConfig[] models = VehicleConfigStore.Current.models;
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject lightObject = new GameObject("Sun");
                SceneManager.MoveGameObjectToScene(lightObject, scene);
                Light sun = lightObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.2f;
                lightObject.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

                GameObject camObject = new GameObject("Camera");
                SceneManager.MoveGameObjectToScene(camObject, scene);
                Camera cam = camObject.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f);
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.05f;
                RenderTexture rt = new RenderTexture(Cell, Cell, 24);
                cam.targetTexture = rt;

                int columns = 4;
                int rows = (models.Length + columns - 1) / columns;
                Texture2D sheet = new Texture2D(Cell * columns, Cell * rows, TextureFormat.RGB24, false);
                Texture2D inside = new Texture2D(Cell * columns, Cell * rows, TextureFormat.RGB24, false);
                // One row per car: down at the console, the driver's door, the seats seen from the mirror, and the driver's view at night.
                Texture2D cabin = new Texture2D(Cell * 4, Cell * models.Length, TextureFormat.RGB24, false);
                StringBuilder report = new StringBuilder("VEHICLE MODELS (triangles, draw calls close up):");
                for (int i = 0; i < models.Length; i++)
                {
                    VehicleModelConfig m = models[i];
                    GameObject car = BuildPreview(i, VehiclePaints.Default(m), CarDetail.High, false, materials, scene, out int triangles, out int drawCalls);
                    report.Append("\n  ").Append(m.id).Append(": ").Append(triangles).Append(" triangles, ").Append(drawCalls).Append(" draw calls");

                    cam.transform.position = new Vector3(m.length * 1.25f, m.height * 1.3f, m.length * 1.35f);
                    cam.transform.LookAt(new Vector3(0f, m.height * 0.45f, 0f));
                    if (i == 0)
                    {
                        // The first render after a domain reload can miss shaders that are still compiling.
                        Capture(cam, rt, sheet, 0, rows - 1);
                    }
                    Capture(cam, rt, sheet, i % columns, rows - 1 - i / columns);

                    VehicleLayout layout = new VehicleLayout(m);
                    cam.fieldOfView = 70f;
                    cam.transform.position = layout.eye[0];
                    cam.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
                    Capture(cam, rt, inside, i % columns, rows - 1 - i / columns);
                    int row = models.Length - 1 - i;
                    cam.transform.rotation = Quaternion.Euler(38f, 32f, 0f);
                    Capture(cam, rt, cabin, 0, row);
                    cam.transform.rotation = Quaternion.Euler(34f, -62f, 0f);
                    Capture(cam, rt, cabin, 1, row);
                    cam.transform.position = new Vector3(0f, layout.eye[0].y + 0.02f, layout.dashZ - 0.1f);
                    cam.transform.rotation = Quaternion.Euler(24f, 180f, 0f);
                    cam.fieldOfView = 88f;
                    Capture(cam, rt, cabin, 2, row);
                    cam.fieldOfView = 70f;
                    cam.transform.position = layout.eye[0];
                    cam.transform.rotation = Quaternion.Euler(16f, 18f, 0f);
                    sun.intensity = 0.03f;
                    Shader.SetGlobalFloat("_CarNight", 1f);
                    Capture(cam, rt, cabin, 3, row);
                    Shader.SetGlobalFloat("_CarNight", 0f);
                    sun.intensity = 1.2f;
                    cam.fieldOfView = 30f;
                    Object.DestroyImmediate(car);
                }
                report.Append(Outside(models, materials, scene, cam, rt));
                Directory.CreateDirectory("Temp");
                File.WriteAllBytes("Temp/VehicleModels.png", sheet.EncodeToPNG());
                File.WriteAllBytes("Temp/VehicleInterior.png", inside.EncodeToPNG());
                File.WriteAllBytes("Temp/VehicleCabin.png", cabin.EncodeToPNG());
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(sheet);
                Object.DestroyImmediate(inside);
                Object.DestroyImmediate(cabin);
                Debug.Log(report.ToString());
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static readonly Vector3[] Views =
        {
            new Vector3(0.95f, 0.75f, 1.15f), new Vector3(-0.95f, 0.75f, -1.15f), new Vector3(1.75f, 0.3f, 0f), new Vector3(0.95f, 0.75f, 1.15f), new Vector3(0.95f, 0.75f, 1.15f)
        };

        /// <summary>Temp/VehicleLods.png: one row per model with the front, the back with the lights on and the side on High, then the simple and the far shape.</summary>
        private static string Outside(VehicleModelConfig[] models, VehicleMaterials materials, Scene scene, Camera cam, RenderTexture rt)
        {
            StringBuilder report = new StringBuilder("\nOUTSIDE (triangles High / Simple / Far, without interior):");
            Texture2D sheet = new Texture2D(Cell * Views.Length, Cell * models.Length, TextureFormat.RGB24, false);
            for (int i = 0; i < models.Length; i++)
            {
                VehicleModelConfig m = models[i];
                for (int v = 0; v < Views.Length; v++)
                {
                    CarDetail detail = v < 3 ? CarDetail.High : v == 3 ? CarDetail.Simple : CarDetail.Far;
                    GameObject car = BuildPreview(i, VehiclePaints.Default(m), detail, v == 1, materials, scene, out _, out _);
                    cam.transform.position = Views[v] * (m.length * 0.5f + 2.6f) * 1.12f;
                    cam.transform.LookAt(new Vector3(0f, m.height * 0.42f, 0f));
                    Capture(cam, rt, sheet, v, models.Length - 1 - i);
                    Object.DestroyImmediate(car);
                }
                VehicleModelMeshes meshes = VehicleModelMeshes.Get(i, VehiclePaints.Default(m));
                report.Append("\n  ").Append(m.id).Append(": ").Append(meshes.TrianglesAt(CarDetail.High)).Append(" / ").Append(meshes.TrianglesAt(CarDetail.Simple)).Append(" / ")
                    .Append(meshes.TrianglesAt(CarDetail.Far));
            }
            File.WriteAllBytes("Temp/VehicleLods.png", sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return report.ToString();
        }

        private static void Capture(Camera cam, RenderTexture rt, Texture2D target, int column, int row)
        {
            cam.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            target.ReadPixels(new Rect(0, 0, Cell, Cell), column * Cell, row * Cell);
            target.Apply();
            RenderTexture.active = previous;
        }

        /// <summary>The same parts VehicleVisual makes, with every lamp on so they can be checked.</summary>
        private static GameObject BuildPreview(int model, int paint, CarDetail detail, bool lit, VehicleMaterials materials, Scene scene, out int triangles, out int drawCalls)
        {
            VehicleModelMeshes meshes = VehicleModelMeshes.Get(model, paint);
            GameObject root = new GameObject("Preview");
            SceneManager.MoveGameObjectToScene(root, scene);
            drawCalls = 0;
            Add(root.transform, meshes.Body(detail).mesh, materials.body, Vector3.zero, Quaternion.identity, ref drawCalls);
            Add(root.transform, meshes.glass, materials.glass, Vector3.zero, Quaternion.identity, ref drawCalls);
            VehicleStyle s = meshes.style;
            for (int i = 0; i < 4; i++)
            {
                bool left = (i & 1) == 0;
                Vector3 p = CarDrawRules.WheelAt(s, i, 0f, 0f);
                if (detail != CarDetail.Far)
                {
                    Add(root.transform, i < 2 ? meshes.Wheel(detail) : meshes.RearWheel(detail), materials.body, p, Quaternion.Euler(0f, left ? 180f : 0f, 0f), ref drawCalls);
                }
                if (detail == CarDetail.High)
                {
                    Add(root.transform, meshes.Brake(), materials.body, p, Quaternion.Euler(0f, left ? 180f : 0f, 0f), ref drawCalls);
                }
            }
            InteriorMeshes inside = InteriorMeshes.Get(model, CarInteriorRules.Standard(CabinLayout.LevelOf(VehicleConfigStore.Current.Model(model).Tier)), InteriorDetail.High);
            MeshRenderer cabin = Add(root.transform, s.Open ? inside.steeringWheel : inside.body.mesh, materials.interior, Vector3.zero, Quaternion.identity, ref drawCalls);
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor("_Ambient", InteriorMaterials.Ambient(inside.cabin.level, CarInteriorRules.Standard(inside.cabin.level)));
            cabin.SetPropertyBlock(block);
            Add(root.transform, inside.steeringWheel, materials.interior, inside.cabin.wheelCentre, inside.cabin.wheelRotation, ref drawCalls);
            // The belts of the right front and the left back seat are on.
            Add(root.transform, SeatBelts.Get(model, 6), materials.interior, Vector3.zero, Quaternion.identity, ref drawCalls);
            Mesh plate = VehiclePlateMesh.Build("XB-123-K", s, 0);
            Add(root.transform, plate, materials.body, Vector3.zero, Quaternion.identity, ref drawCalls);
            Material[] on = { materials.headOn, materials.tailOn, materials.brakeOn, materials.indicatorOn, materials.indicatorOn, materials.reverseOn, materials.beaconOn, materials.beaconOn };
            for (int g = 0; g < VehicleModelMeshes.LampGroups; g++)
            {
                if (lit && meshes.lamps[g] != null)
                {
                    Add(root.transform, meshes.lamps[g], on[g], Vector3.zero, Quaternion.identity, ref drawCalls);
                }
            }
            triangles = meshes.TrianglesAt(detail) + inside.Triangles + plate.triangles.Length / 3;
            return root;
        }

        private static MeshRenderer Add(Transform parent, Mesh mesh, Material material, Vector3 position, Quaternion rotation, ref int drawCalls)
        {
            GameObject go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.On;
            drawCalls++;
            return r;
        }
    }
}
