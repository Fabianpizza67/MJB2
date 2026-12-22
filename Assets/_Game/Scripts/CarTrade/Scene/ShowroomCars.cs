using CityGame.Core;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.CarTrade.Scene
{
    /// <summary>The cars that stand in the showroom and on the lift of the garage: only meshes, shared with the cars on the road. They come and go with the room.</summary>
    public static class ShowroomCars
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            InteriorStreamer.Changed -= OnRoom;
            if (!HeadlessMode.Active)
            {
                InteriorStreamer.Changed += OnRoom;
            }
        }

        private static void OnRoom(World.Interiors.InteriorPart part, GameObject room, bool there)
        {
            if (!there || part.number != 0 || part.building.IsHome)
            {
                return;
            }
            for (int i = 0; i < WorkRooms.ShownCars.Length; i++)
            {
                WorkRooms.ShownCar car = WorkRooms.ShownCars[i];
                if (car.building == part.building.name)
                {
                    Make(room.transform, car, part.building.World(car.at), part.building.yaw + car.yaw);
                }
            }
        }

        private static void Make(Transform parent, WorkRooms.ShownCar car, Vector3 at, float yaw)
        {
            VehicleMaterials materials = VehicleMaterials.Get();
            int model = VehicleConfigStore.Current.ModelIndex(car.model);
            if (materials == null || model < 0)
            {
                return;
            }
            VehicleModelMeshes meshes = VehicleModelMeshes.Get(model, car.paint);
            CarDetail detail = CarDrawRules.Detail(Settings.QualityTier.Current, 6f);
            Transform root = new GameObject("Shown_" + car.model).transform;
            root.SetParent(parent, true);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Part(root, "Body", meshes.Body(detail).mesh, materials.body);
            Part(root, "Glass", meshes.glass, materials.glass);
            for (int i = 0; i < 4 && detail != CarDetail.Far; i++)
            {
                Transform wheel = Part(root, "Wheel", meshes.Wheel(detail), materials.body);
                wheel.SetLocalPositionAndRotation(CarDrawRules.WheelAt(meshes.style, i, 0f, 0f), CarDrawRules.WheelTurn(i, 0f));
            }
        }

        private static Transform Part(Transform root, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            return go.transform;
        }
    }
}
