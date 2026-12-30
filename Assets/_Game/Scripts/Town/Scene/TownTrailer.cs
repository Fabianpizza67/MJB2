using CityGame.Rides;
using CityGame.Settings;
using CityGame.Vehicles;
using CityGame.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Town.Scene
{
    /// <summary>
    /// The trailer behind a truck of the town. It hangs on the truck as this computer draws it, so there is never a gap between the two; how far it is turned
    /// on the server only corrects it a little.
    /// </summary>
    public sealed class TownTrailer
    {
        private const float Correct = 1.6f;
        private const float GroundSeconds = 0.12f;
        private const float MostTilt = 9f;
        private const float Jump = 4f;

        private readonly GameObject root;
        private readonly MeshFilter body;
        private readonly MeshRenderer bodyRenderer;
        private readonly MeshRenderer[] wheels = new MeshRenderer[4];
        private readonly MeshRenderer[] lamps = new MeshRenderer[VehicleModelMeshes.LampGroups];
        private readonly MeshRenderer[] glows = new MeshRenderer[VehicleModelMeshes.LampGroups];
        private readonly MeshRenderer[] load = new MeshRenderer[VanCargo.MostPallets];
        private readonly VehicleMaterials materials = VehicleMaterials.Get();
        private readonly BoxCollider box;
        private VehicleModelMeshes meshes;
        private VehicleModelConfig model;
        private SemiRig rig;
        private CarDetail detail;
        private Vector2 axle;
        private Vector2 pinWas;
        private float ground;
        private float tilt;
        private float groundIn;
        private float spun;

        public Transform Place => root.transform;
        public bool Shown => root.activeSelf;
        public Vector2 Footprint => new Vector2(model.width + 0.3f, model.length + 0.3f);

        public TownTrailer(Transform parent)
        {
            root = new GameObject("TownTrailer") { layer = CityLayers.Props };
            root.transform.SetParent(parent, false);
            bodyRenderer = Part("Body", true);
            bodyRenderer.enabled = true;
            bodyRenderer.sharedMaterial = materials.body;
            body = bodyRenderer.GetComponent<MeshFilter>();
            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i] = Part("Wheel" + i, false);
                wheels[i].sharedMaterial = materials.body;
            }
            for (int g = 0; g < lamps.Length; g++)
            {
                lamps[g] = Part("Lamp" + (LampGroup)g, false);
                glows[g] = Part("Glow" + (LampGroup)g, false);
                glows[g].sharedMaterial = materials.glow;
                glows[g].receiveShadows = false;
            }
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                Rigidbody rigid = root.AddComponent<Rigidbody>();
                rigid.isKinematic = true;
                box = root.AddComponent<BoxCollider>();
            }
            root.SetActive(false);
        }

        private MeshRenderer Part(string name, bool shadows)
        {
            GameObject go = new GameObject(name) { layer = CityLayers.Props };
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>();
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.enabled = false;
            return r;
        }

        public void Begin(in TownLook look, in TownMove now, System.Func<LampGroup, Material> lampOf)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            int index = look.trailer - 1;
            model = config.Model(index);
            rig = SemiRig.Of(config.Model(look.variant), model);
            meshes = VehicleModelMeshes.Get(index, look.paint);
            for (int g = 0; g < lamps.Length; g++)
            {
                lamps[g].GetComponent<MeshFilter>().sharedMesh = meshes.lamps[g];
                glows[g].GetComponent<MeshFilter>().sharedMesh = meshes.glows[g];
                lamps[g].sharedMaterial = lampOf((LampGroup)g);
                lamps[g].enabled = glows[g].enabled = false;
            }
            Load(look.seed);
            if (box != null)
            {
                const float low = 0.45f;
                box.center = new Vector3(0f, low + (model.height - low) * 0.5f, 0f);
                box.size = new Vector3(model.width - 0.04f, model.height - low, model.length - 0.04f);
                VehiclePhysicsWorld.RegisterVehicle(box, 0);
            }
            ground = now.at.y;
            tilt = 0f;
            groundIn = 0f;
            Straighten(new Vector2(now.at.x, now.at.z), now.yaw, now.bend);
            root.SetActive(true);
            Draw(CarDetail.Far);
            Show(new Vector2(now.at.x, now.at.z), now.at.y, now.yaw, now, 0f, 0f, new Vector3(now.at.x, now.at.y, now.at.z));
        }

        public void End()
        {
            if (box != null && root.activeSelf)
            {
                VehiclePhysicsWorld.UnregisterVehicle(box);
            }
            root.SetActive(false);
        }

        public void Shadows(bool on)
        {
            bodyRenderer.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        /// <summary>What lies on the open one: a container, a machine or pallets. In the others nobody sees it.</summary>
        private void Load(int seed)
        {
            LoadLook look = model.body != "flat" ? LoadLook.None : (seed % 4) switch { 0 => LoadLook.Container, 1 => LoadLook.Machine, 2 => LoadLook.Pallets, _ => LoadLook.None };
            Mesh mesh = HaulMeshes.Of(look);
            int most = mesh == null ? 0 : look == LoadLook.Pallets ? Mathf.Min(6 + seed / 4 % 9, load.Length) : 1;
            for (int i = 0; i < load.Length; i++)
            {
                bool on = i < most;
                if (on && load[i] == null)
                {
                    load[i] = Part("Load", true);
                    load[i].sharedMaterial = materials.body;
                }
                if (load[i] == null)
                {
                    continue;
                }
                load[i].enabled = on;
                if (on)
                {
                    load[i].GetComponent<MeshFilter>().sharedMesh = mesh;
                    load[i].transform.localPosition = look == LoadLook.Pallets ? VanCargo.PalletAt(model, i) : new Vector3(0f, TrailerShape.FloorY, 0.2f);
                }
            }
        }

        private void Straighten(Vector2 truck, float yaw, float bend)
        {
            pinWas = truck + SemiRig.Way(yaw) * rig.plate;
            axle = pinWas - SemiRig.Way(yaw + bend) * rig.reach;
        }

        private void Draw(CarDetail wanted)
        {
            detail = wanted;
            body.sharedMesh = meshes.Body(wanted).mesh;
            Mesh wheel = meshes.Wheel(wanted);
            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].GetComponent<MeshFilter>().sharedMesh = wheel;
                wheels[i].enabled = wheel != null;
            }
        }

        /// <summary>Every frame, after the truck got its place.</summary>
        public void Show(Vector2 truck, float y, float yaw, in TownMove now, float speed, float dt, Vector3 eye)
        {
            Vector2 pin = truck + SemiRig.Way(yaw) * rig.plate;
            if ((pin - pinWas).sqrMagnitude > Jump * Jump)
            {
                Straighten(truck, yaw, now.bend);
                ground = y;
            }
            pinWas = pin;
            // A little towards what the server says: after a hiccup of the line the two would stay different for the length of the trailer.
            float off = Mathf.DeltaAngle(SemiRig.YawOf(pin - axle), yaw + now.bend) * (1f - Mathf.Exp(-Correct * dt));
            if (Mathf.Abs(off) > 0.001f && speed > 0.2f)
            {
                axle = pin - SemiRig.Way(SemiRig.YawOf(pin - axle) + off) * rig.reach;
            }
            rig.Pull(truck, yaw, ref axle, out Vector2 at, out float turned);
            Tilt(y, dt);
            Quaternion turn = Quaternion.Euler(tilt, turned, 0f);
            // It hangs on the pin, also on a slope.
            Vector3 holds = new Vector3(pin.x, y, pin.y);
            root.transform.SetPositionAndRotation(holds - turn * new Vector3(0f, 0f, rig.pin), turn);
            CarDetail wanted = CarDrawRules.Detail(QualityTier.Current, Vector3.Distance(eye, new Vector3(at.x, y, at.y)) - model.length * 0.4f, detail);
            if (wanted != detail)
            {
                Draw(wanted);
            }
            if (detail != CarDetail.Far)
            {
                spun = Mathf.Repeat(spun + speed / meshes.style.wheelRadius * Mathf.Rad2Deg * dt, 360f);
                for (int i = 0; i < wheels.Length; i++)
                {
                    wheels[i].transform.localPosition = CarDrawRules.WheelAt(meshes.style, i, 0f, 0f);
                    wheels[i].transform.localRotation = CarDrawRules.WheelTurn(i, 0f) * Quaternion.Euler((i & 1) == 0 ? -spun : spun, 0f, 0f);
                }
            }
        }

        /// <summary>Its own wheels feel the ground too: on a bridge the truck is over the top before the trailer is.</summary>
        private void Tilt(float y, float dt)
        {
            if ((groundIn -= dt) <= 0f)
            {
                groundIn = GroundSeconds;
                ground = StandSpots.Floor(new Vector3(axle.x, y, axle.y), 1.6f, 3f, out float height) ? height : y;
            }
            float want = Mathf.Clamp(Mathf.Atan2(ground - y, rig.reach) * Mathf.Rad2Deg, -MostTilt, MostTilt);
            tilt = dt > 0f ? Mathf.Lerp(tilt, want, 1f - Mathf.Exp(-6f * dt)) : want;
        }

        public void Lamp(LampGroup group, bool on)
        {
            int g = (int)group;
            bool behind = group == LampGroup.Tail || group == LampGroup.Brake || group == LampGroup.IndicatorLeft || group == LampGroup.IndicatorRight;
            if (behind && lamps[g].enabled != on)
            {
                lamps[g].enabled = glows[g].enabled = on;
            }
        }
    }
}
