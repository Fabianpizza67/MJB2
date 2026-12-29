using CityGame.Boats.EditorTools;
using CityGame.World.Island;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using View = CityGame.Boats.EditorTools.BoatModelSheet.View;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>Pictures of the trucks, trailers and the forklift without starting the game: Sheet-trucks.png, -trailers.png and -cab.png.</summary>
    public static class TruckSheet
    {
        [MenuItem("City/Vehicles/Render Trucks and Trailers", priority = 43)]
        public static void Render()
        {
            VehicleConfigStore.Apply(VehicleConfigStore.DefaultsJson(), out _);
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Light sun = BoatModelSheet.In<Light>(scene, "Sun");
                sun.type = LightType.Directional;
                sun.intensity = 1.2f;
                sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
                Camera cam = BoatModelSheet.In<Camera>(scene, "Camera");
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.42f, 0.56f, 0.66f);
                cam.nearClipPlane = 0.05f;

                Transform truck = Model(scene, "astrel_titan", 3, CarDetail.High, Vector3.zero, 0f, false);
                float plate = TrailerShape.Plate(4.2f);
                Model(scene, "trailer_box", 3, CarDetail.High, TrailerShape.Behind(new Vector3(0f, 0f, plate), 12f, 10f), 12f, false);
                Model(scene, "astrel_titan", 1, CarDetail.High, new Vector3(30f, 0f, 0f), 0f, false);
                Model(scene, "astrel_kolos", 2, CarDetail.High, new Vector3(60f, 0f, 0f), 0f, true);
                Model(scene, "yard_lifter", 4, CarDetail.High, new Vector3(90f, 0f, 0f), 0f, false);
                IslandWorld.MeshObject(BoatModelSheet.Root(scene, "PalletTruck").transform, "Mesh", CityGame.Life.HeldModel.PalletTruck(), VehicleMaterials.Get().body, false).transform.position = new Vector3(120f, 0f, 0f);
                BoatModelSheet.Sheet(cam, "trucks", new View(9f, 3.4f, 9f, 0f, 1.6f, -3f, 50f), new View(-10f, 4f, -13f, 0f, 1.4f, -4f, 50f), new View(13f, 1.8f, -4f, 0f, 1.6f, -4f, 60f),
                    new View(34.5f, 2.6f, 5.5f, 30f, 1.6f, 0f, 45f), new View(25.5f, 3.4f, -5.5f, 30f, 1.3f, 0f, 45f), new View(36.5f, 1.7f, 0f, 30f, 1.7f, 0f, 50f),
                    new View(55f, 2.6f, -6.5f, 60f, 1.6f, 0f, 45f), new View(60f, 2.8f, -6.5f, 60f, 2f, 0f, 50f), new View(94f, 2f, 3.5f, 90f, 1f, 0f, 45f), new View(122.4f, 1.9f, -0.6f, 120f, 0.6f, 1f, 45f));

                Model(scene, "trailer_box", 3, CarDetail.High, new Vector3(0f, 0f, 60f), 0f, true);
                Model(scene, "trailer_fridge", 5, CarDetail.High, new Vector3(30f, 0f, 60f), 0f, true);
                Transform flat = Model(scene, "trailer_flat", 3, CarDetail.High, new Vector3(60f, 0f, 60f), 0f, false);
                Transform pallets = Model(scene, "trailer_flat", 3, CarDetail.High, new Vector3(120f, 0f, 60f), 0f, false);
                Model(scene, "trailer_tank", 6, CarDetail.High, new Vector3(90f, 0f, 60f), 0f, false);
                VehicleMaterials materials = VehicleMaterials.Get();
                IslandWorld.MeshObject(flat, "Load", HaulMeshes.Of(LoadLook.Container), materials.body, false).transform.localPosition = new Vector3(0f, TrailerShape.FloorY, 0.2f);
                VehicleModelConfig model = VehicleConfigStore.Current.Model(VehicleConfigStore.Current.ModelIndex("trailer_flat"));
                for (int i = 0; i < 8; i++)
                {
                    IslandWorld.MeshObject(pallets, "Load", HaulMeshes.Of(i < 4 ? LoadLook.Pallets : LoadLook.Food), materials.body, false).transform.localPosition = VanCargo.PalletAt(model, i);
                }
                IslandWorld.MeshObject(pallets, "Load", HaulMeshes.Of(LoadLook.Machine), materials.body, false).transform.localPosition = new Vector3(0f, TrailerShape.FloorY, -3f);
                BoatModelSheet.Sheet(cam, "trailers", new View(-7f, 3f, 51f, 0f, 1.6f, 59f, 50f), new View(0f, 2.9f, 54.6f, 0f, 2.2f, 63f, 65f), new View(36f, 3.4f, 69f, 30f, 2f, 61f, 50f),
                    new View(30f, 2.9f, 54.6f, 30f, 2.3f, 63f, 65f), new View(67f, 3.6f, 67f, 60f, 1.6f, 60f, 50f), new View(127f, 4f, 53f, 120f, 1.6f, 60f, 50f),
                    new View(98f, 3f, 67f, 90f, 1.7f, 60f, 50f), new View(84f, 3.6f, 52f, 90f, 1.7f, 59f, 50f), new View(8f, 1.2f, 60f, 0f, 1.2f, 60f, 60f));

                int titan = VehicleConfigStore.Current.ModelIndex("astrel_titan");
                InteriorMeshes inside = InteriorMeshes.Get(titan, default, InteriorDetail.High);
                IslandWorld.MeshObject(truck, "Inside", inside.body.mesh, materials.interior, false);
                Transform wheel = IslandWorld.MeshObject(truck, "Wheel", inside.steeringWheel, materials.interior, false).transform;
                wheel.localPosition = inside.cabin.wheelCentre;
                wheel.localRotation = inside.cabin.wheelRotation;
                Vector3 eye = inside.cabin.seats.eye[0];
                BoatModelSheet.Sheet(cam, "cab", new View(eye.x, eye.y, eye.z, eye.x, eye.y - 0.35f, eye.z + 1f, 75f), new View(eye.x, eye.y, eye.z, eye.x + 0.8f, eye.y - 0.4f, eye.z + 0.7f, 75f),
                    new View(eye.x, eye.y, eye.z, eye.x - 1f, eye.y - 0.1f, eye.z + 0.7f, 75f), new View(0f, eye.y + 0.1f, eye.z + 0.5f, 0f, eye.y - 0.5f, eye.z - 1.2f, 85f),
                    new View(0f, eye.y + 0.05f, eye.z + 0.5f, 0.8f, eye.y - 0.4f, eye.z - 1.2f, 75f), new View(eye.x, eye.y, eye.z, 1.3f, eye.y - 0.1f, eye.z + 0.7f, 60f));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static Transform Model(Scene scene, string id, int paint, CarDetail detail, Vector3 at, float yaw, bool open)
        {
            int index = VehicleConfigStore.Current.ModelIndex(id);
            VehicleModelConfig model = VehicleConfigStore.Current.Model(index);
            VehicleMaterials materials = VehicleMaterials.Get();
            VehicleModelMeshes meshes = VehicleModelMeshes.Get(index, paint);
            VehicleStyle s = meshes.style;
            Transform root = BoatModelSheet.Root(scene, id).transform;
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Mesh body = meshes.Body(detail).mesh;
            if (open)
            {
                body = Object.Instantiate(body);
                body.SetTriangles(meshes.BodyWithout(1 << VehicleLooseParts.Boot, detail), 0);
                CargoRoom room = CargoRoom.Of(model);
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    Transform leaf = IslandWorld.MeshObject(root, "Leaf", meshes.BackDoor(i, detail), materials.body, false).transform;
                    leaf.localPosition = new Vector3(side * room.doorHalf, 0f, room.rear);
                    leaf.localRotation = Quaternion.Euler(0f, -side * 112f, 0f);
                }
            }
            IslandWorld.MeshObject(root, "Body", body, materials.body, false);
            IslandWorld.MeshObject(root, "Glass", meshes.glass, materials.glass, false);
            for (int i = 0; i < 4; i++)
            {
                Transform wheel = IslandWorld.MeshObject(root, "Wheel", meshes.Wheel(detail), materials.body, false).transform;
                wheel.localPosition = CarDrawRules.WheelAt(s, i, 0f, 0f);
                wheel.localRotation = CarDrawRules.WheelTurn(i, 0f);
            }
            if (model.IsTrailer && yaw == 0f)
            {
                IslandWorld.MeshObject(root, "Legs", TrailerBodies.Legs(s), materials.body, false);
            }
            if (model.kind == "lifter")
            {
                IslandWorld.MeshObject(root, "Forks", LifterBody.Forks(s), materials.body, false).transform.localPosition = new Vector3(0f, 0.55f, 0f);
                IslandWorld.MeshObject(root, "Load", HaulMeshes.Of(LoadLook.Pallets), materials.body, false).transform.localPosition = new Vector3(0f, 0.6f, LifterBody.MastZ(s) + 0.75f);
            }
            return root;
        }
    }
}
