using CityGame.Bikes;
using CityGame.Life;
using CityGame.Town;
using CityGame.Town.Scene;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Tv.Scene
{
    /// <summary>A car, lorry or bike on television: the real shape in its own colour, with turning wheels and the lamps that matter.</summary>
    internal sealed class TvVehicle
    {
        private readonly Transform place;
        private readonly MeshRenderer[] wheels = new MeshRenderer[4];
        private readonly MeshRenderer[] lamps = new MeshRenderer[VehicleModelMeshes.LampGroups];
        private MeshRenderer bikeLamps;
        private VehicleModelMeshes meshes;
        private bool van;
        private bool town;
        private float spun;
        private float rearSpun;

        public TvVehicle(Transform parent, in TvActor actor)
        {
            place = new GameObject("Vehicle " + actor.id).transform;
            place.SetParent(parent, false);
            Build(actor);
        }

        private MeshRenderer Part(string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name) { layer = TvStage.Layer };
            go.transform.SetParent(place, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            return r;
        }

        private void Build(in TvActor actor)
        {
            if (actor.kind == ActorKind.Bike)
            {
                BikeSpec spec = BikeSpec.All[Mathf.Clamp(actor.model, 0, BikeSpec.All.Length - 1)];
                Part("Bike", BikeMesh.Of(spec, actor.paint), IslandWorld.Material);
                bikeLamps = Part("Lamps", BikeMesh.Lamps, IslandWorld.Material);
                return;
            }
            VehicleMaterials materials = VehicleMaterials.Get();
            town = actor.kind == ActorKind.TownVehicle;
            van = town && actor.town.kind == TownKind.Ambulance;
            if (van)
            {
                Part("Body", AmbulanceMesh.Shell, IslandWorld.Material);
                Part("Glass", AmbulanceMesh.Glass, materials.glass);
                Part("Inside", AmbulanceMesh.Cab, IslandWorld.Material);
            }
            else
            {
                int model = Mathf.Clamp(actor.kind == ActorKind.Vehicle ? actor.model : actor.town.variant, 0, VehicleConfigStore.Current.models.Length - 1);
                CarTuning tuning = actor.kind == ActorKind.Vehicle ? CarTuning.Unpack(actor.tuning) : default;
                meshes = VehicleModelMeshes.Get(model, actor.kind == ActorKind.Vehicle ? actor.paint : actor.town.paint, tuning);
                Part("Body", meshes.Body(CarDetail.Simple).mesh, materials.body);
                if (meshes.glass != null)
                {
                    // Dark glass: nobody has to build what is behind it.
                    Part("Glass", meshes.glass, materials.GlassOf(false, CarTuning.WindowsLight, false));
                }
            }
            for (int i = 0; i < 4; i++)
            {
                wheels[i] = Part("Wheel", van ? AmbulanceMesh.Wheel : i > 1 ? meshes.RearWheel(CarDetail.Simple) : meshes.Wheel(CarDetail.Simple), van ? IslandWorld.Material : materials.body);
            }
            for (int g = 0; g < lamps.Length; g++)
            {
                lamps[g] = Part("Lamp", van ? AmbulanceMesh.Lamp((LampGroup)g) : meshes.lamps[g], MaterialOf(materials, (LampGroup)g));
                lamps[g].enabled = false;
            }
        }

        private static Material MaterialOf(VehicleMaterials m, LampGroup group)
        {
            switch (group)
            {
                case LampGroup.Head: return m.headOn;
                case LampGroup.Tail: return m.tailOn;
                case LampGroup.Brake: return m.brakeOn;
                case LampGroup.Reverse: return m.reverseOn;
                case LampGroup.IndicatorLeft:
                case LampGroup.IndicatorRight: return m.indicatorOn;
                default: return m.beaconOn;
            }
        }

        public void Move(in TvVehicleStep a, in TvVehicleStep b, float t, Vector3 from, float dt, float seconds)
        {
            Vector3 before = place.position;
            bool jumped = (b.at - a.at).sqrMagnitude > 100f;
            place.SetPositionAndRotation(from + (jumped ? b.at : Vector3.Lerp(a.at, b.at, t)), jumped ? b.turn : Quaternion.Slerp(a.turn, b.turn, t));
            bool dark = VehicleVisual.Night > VehicleLamps.DarkFrom;
            if (bikeLamps != null)
            {
                bikeLamps.enabled = (b.lamps & TvLamps.Head) != 0;
                return;
            }
            float ahead = Vector3.Dot(place.position - before, place.forward);
            ahead = Mathf.Abs(ahead) > 20f ? 0f : ahead;
            float radius = van ? AmbulanceMesh.WheelRadius : meshes.style.wheelRadius;
            spun = Mathf.Repeat(spun + ahead / radius * Mathf.Rad2Deg, 360f);
            rearSpun = van ? spun : Mathf.Repeat(rearSpun + ahead / Mathf.Max(0.1f, meshes.style.rearRadius) * Mathf.Rad2Deg, 360f);
            for (int i = 0; i < 4; i++)
            {
                bool left = (i & 1) == 0;
                float angle = i < 2 ? spun : rearSpun;
                wheels[i].transform.localPosition = van ? new Vector3(left ? -AmbulanceMesh.WheelX : AmbulanceMesh.WheelX, radius, i < 2 ? AmbulanceMesh.FrontAxle : AmbulanceMesh.RearAxle)
                    : CarDrawRules.WheelAt(meshes.style, i, b.steer, 0f);
                wheels[i].transform.localRotation = CarDrawRules.WheelTurn(i, b.steer) * Quaternion.Euler(left ? -angle : angle, 0f, 0f);
            }
            bool blink = VehicleLamps.BlinkOn(seconds);
            bool first = VehicleLamps.BeaconLeft(seconds);
            bool blue = (b.lamps & TvLamps.Blue) != 0;
            bool lit = (b.lamps & TvLamps.Head) != 0 || town && dark;
            lamps[(int)LampGroup.Head].enabled = lit;
            lamps[(int)LampGroup.Tail].enabled = lit;
            lamps[(int)LampGroup.Brake].enabled = (b.lamps & TvLamps.Brake) != 0;
            lamps[(int)LampGroup.IndicatorLeft].enabled = blink && (b.lamps & TvLamps.Left) != 0;
            lamps[(int)LampGroup.IndicatorRight].enabled = blink && (b.lamps & TvLamps.Right) != 0;
            lamps[(int)LampGroup.BeaconLeft].enabled = blue && first;
            lamps[(int)LampGroup.BeaconRight].enabled = blue && !first;
        }

        public void Show(bool on)
        {
            if (place.gameObject.activeSelf != on)
            {
                place.gameObject.SetActive(on);
            }
        }

        public void Free()
        {
            Object.Destroy(place.gameObject);
        }
    }
}
