using CityGame.Audio;
using CityGame.Core;
using CityGame.Settings;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Town.Scene
{
    /// <summary>A car of the town on screen: the meshes and lamps of the cars of players, without the parts that only matter to who sits inside.</summary>
    public sealed class TownCar : TownView
    {
        /// <summary>From how close the seats and the driver are drawn: Low, Medium, High.</summary>
        private static readonly float[] InsideMetres = { 13f, 38f, 38f };
        private const float Bit = 0.0001f;

        private MeshFilter body;
        private MeshRenderer glass;
        private MeshRenderer inside;
        private MeshRenderer driver;
        private MeshRenderer road;
        private readonly MeshRenderer[] wheels = new MeshRenderer[4];
        private readonly MeshRenderer[] lamps = new MeshRenderer[VehicleModelMeshes.LampGroups];
        private readonly MeshRenderer[] glows = new MeshRenderer[VehicleModelMeshes.LampGroups];
        private Transform hull;
        private BoxCollider box;
        private CarLoop engine;
        private CarLoop siren;
        private CarLoop horn;
        private VehicleModelMeshes meshes;
        private VehicleMaterials materials;
        private EngineKind sound;
        private CarDetail detail;
        private bool van;

        /// <summary>A trailer, a tractor or a forklift has no cabin: the inside of a car would stick out of it.</summary>
        private bool open;
        private Vector2 size;
        private float wheelRadius;
        private float spun;
        private float steer;
        private float pitch;
        private float yawBefore;
        private static Mesh driverMesh;

        public override bool MakesSound => Distance < CarSoundRules.MaxDistance && Now.pose != TownPose.Down;
        protected override float Follow => 11f;
        protected override float IdleFrom => (Settings.GraphicsSettings.Instance != null ? Settings.GraphicsSettings.Instance.ViewDistance : 600f) + 25f;
        public override Vector2 Footprint => size;

        /// <summary>The body on its wheels: whoever rides along moves with it.</summary>
        public Transform Hull => hull;

        public void Shadows(bool on)
        {
            hull.GetChild(0).GetComponent<MeshRenderer>().shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private MeshRenderer Part(string name, Transform parent, bool shadows)
        {
            GameObject go = new GameObject(name) { layer = CityLayers.Props };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>();
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.enabled = false;
            return r;
        }

        private void Build()
        {
            materials = VehicleMaterials.Get();
            hull = new GameObject("Hull").transform;
            hull.SetParent(transform, false);
            MeshRenderer shell = Part("Body", hull, true);
            shell.enabled = true;
            body = shell.GetComponent<MeshFilter>();
            glass = Part("Glass", hull, false);
            inside = Part("Inside", hull, false);
            driver = Part("Driver", hull, false);
            driver.sharedMaterial = IslandWorld.Material;
            driver.GetComponent<MeshFilter>().sharedMesh = DriverMesh();
            for (int i = 0; i < 4; i++)
            {
                wheels[i] = Part("Wheel" + i, transform, false);
            }
            for (int g = 0; g < lamps.Length; g++)
            {
                lamps[g] = Part("Lamp" + (LampGroup)g, hull, false);
                glows[g] = Part("Glow" + (LampGroup)g, hull, false);
                glows[g].sharedMaterial = materials.glow;
                glows[g].receiveShadows = false;
            }
            road = Part("RoadLight", transform, false);
            road.GetComponent<MeshFilter>().sharedMesh = CarGlowMeshes.Road();
            road.sharedMaterial = materials.glow;
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                // The own car and the own feet feel it at once; the server has a box of its own.
                Rigidbody rigid = gameObject.AddComponent<Rigidbody>();
                rigid.isKinematic = true;
                box = gameObject.AddComponent<BoxCollider>();
            }
            engine = new CarLoop(gameObject, 4f, CarSoundRules.MaxDistance, 150);
            siren = new CarLoop(gameObject, 14f, CarSoundRules.SirenDistance, 90);
            horn = new CarLoop(gameObject, 6f, 90f, 130);
        }

        protected override void Made()
        {
            if (hull == null)
            {
                Build();
            }
            van = Look.kind == TownKind.Ambulance;
            meshes = van ? null : VehicleModelMeshes.Get(Look.variant, Look.paint);
            VehicleModelConfig model = VehicleConfigStore.Current.Model(Look.variant);
            open = !van && model.OpenSeat;
            sound = van ? EngineKind.SmoothPetrol : EngineVoices.KindOf(model);
            Vector3 box3 = van ? new Vector3(2f, 2.5f, 5.6f) : new Vector3(model.width, model.height, model.length);
            size = new Vector2(box3.x + 0.3f, box3.z + 0.3f);
            wheelRadius = van ? AmbulanceMesh.WheelRadius : meshes.style.wheelRadius;
            if (box != null)
            {
                box.center = new Vector3(0f, VehicleTuning.Clearance + (box3.y - VehicleTuning.Clearance) * 0.5f, 0f);
                box.size = new Vector3(box3.x - 0.04f, box3.y - VehicleTuning.Clearance, box3.z - 0.04f);
                VehiclePhysicsWorld.RegisterVehicle(box, 0);
            }
            body.GetComponent<MeshRenderer>().sharedMaterial = van ? IslandWorld.Material : materials.body;
            glass.sharedMaterial = materials.glass;
            glass.enabled = !van && !open;
            inside.sharedMaterial = van ? IslandWorld.Material : materials.interior;
            if (van)
            {
                inside.GetComponent<MeshFilter>().sharedMesh = AmbulanceMesh.Inside;
            }
            else if (!open)
            {
                glass.GetComponent<MeshFilter>().sharedMesh = meshes.glass;
                InteriorMeshes cabin = InteriorMeshes.Get(Look.variant, default, InteriorMeshes.DetailFor(false));
                inside.GetComponent<MeshFilter>().sharedMesh = cabin.body.mesh;
                driver.transform.localPosition = cabin.cabin.wheelCentre + new Vector3(0f, 0f, -0.52f);
            }
            for (int g = 0; g < lamps.Length; g++)
            {
                lamps[g].GetComponent<MeshFilter>().sharedMesh = van ? AmbulanceMesh.Lamp((LampGroup)g) : meshes.lamps[g];
                glows[g].GetComponent<MeshFilter>().sharedMesh = van ? null : meshes.glows[g];
                lamps[g].sharedMaterial = LampMaterial((LampGroup)g);
                lamps[g].enabled = glows[g].enabled = false;
            }
            road.transform.localPosition = new Vector3(0f, 0f, box3.z * 0.5f);
            road.enabled = false;
            pitch = steer = 0f;
            yawBefore = Look.IsCar ? Now.yaw : 0f;
            Draw(CarDetail.Far);
        }

        private Material LampMaterial(LampGroup group)
        {
            switch (group)
            {
                case LampGroup.Head: return materials.headOn;
                case LampGroup.Tail: return materials.tailOn;
                case LampGroup.Brake: return materials.brakeOn;
                case LampGroup.Reverse: return materials.reverseOn;
                case LampGroup.IndicatorLeft:
                case LampGroup.IndicatorRight: return materials.indicatorOn;
                default: return materials.beaconOn;
            }
        }

        protected override void Gone()
        {
            engine?.Stop();
            siren?.Stop();
            horn?.Stop();
            if (box != null)
            {
                VehiclePhysicsWorld.UnregisterVehicle(box);
            }
        }

        private void Draw(CarDetail wanted)
        {
            detail = wanted;
            body.sharedMesh = van ? AmbulanceMesh.Shell : meshes.Body(wanted).mesh;
            Mesh wheel = van ? wanted == CarDetail.Far ? null : AmbulanceMesh.Wheel : meshes.Wheel(wanted);
            Material material = van ? IslandWorld.Material : materials.body;
            for (int i = 0; i < 4; i++)
            {
                wheels[i].GetComponent<MeshFilter>().sharedMesh = wheel;
                wheels[i].sharedMaterial = material;
                wheels[i].enabled = wheel != null;
            }
        }

        protected override void Show(float dt)
        {
            CarDetail wanted = CarDrawRules.Detail(QualityTier.Current, Distance, detail);
            if (wanted != detail)
            {
                Draw(wanted);
            }
            float speed = new Vector2(Velocity.x, Velocity.z).magnitude;
            float climb = speed > 1f ? -Mathf.Atan2(Velocity.y, speed) * Mathf.Rad2Deg : pitch;
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(climb, -14f, 14f), 1f - Mathf.Exp(-6f * dt));
            hull.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            float yaw = transform.eulerAngles.y;
            float turn = dt > 0f ? Mathf.DeltaAngle(yawBefore, yaw) / dt : 0f;
            yawBefore = yaw;
            if (detail != CarDetail.Far)
            {
                Wheels(speed, turn, dt);
            }
            // The windows of the ambulance are painted: only who lies in it sees the inside.
            bool near = van ? Life.RideMount.Inside == Look.id : !open && Distance < InsideMetres[(int)QualityTier.Current];
            if (inside.enabled != near)
            {
                inside.enabled = near;
                driver.enabled = near && !van;
            }
            ShowLamps();
            Sound(speed);
        }

        private void Wheels(float speed, float turn, float dt)
        {
            float aim = speed > 0.8f ? Mathf.Clamp(Mathf.Atan2(turn * Mathf.Deg2Rad * 2.6f, speed) * Mathf.Rad2Deg, -30f, 30f) : steer;
            steer = Mathf.Lerp(steer, aim, 1f - Mathf.Exp(-8f * dt));
            spun = Mathf.Repeat(spun + speed / wheelRadius * Mathf.Rad2Deg * dt, 360f);
            for (int i = 0; i < 4; i++)
            {
                bool left = (i & 1) == 0;
                Vector3 at = van ? new Vector3(left ? -AmbulanceMesh.WheelX : AmbulanceMesh.WheelX, wheelRadius, i < 2 ? AmbulanceMesh.FrontAxle : AmbulanceMesh.RearAxle)
                    : CarDrawRules.WheelAt(meshes.style, i, steer, 0f);
                wheels[i].transform.localPosition = at;
                wheels[i].transform.localRotation = CarDrawRules.WheelTurn(i, steer) * Quaternion.Euler(left ? -spun : spun, 0f, 0f);
            }
        }

        private void Lamp(LampGroup group, bool on)
        {
            int g = (int)group;
            if (lamps[g].enabled != on)
            {
                lamps[g].enabled = on;
                glows[g].enabled = on && !van;
            }
        }

        private void ShowLamps()
        {
            byte bits = Now.extra;
            double time = NetworkManager.Singleton != null ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;
            bool blink = VehicleLamps.BlinkOn(time);
            bool hazard = (bits & TownLamps.Hazard) != 0;
            bool dark = VehicleVisual.Night > VehicleLamps.DarkFrom;
            bool blue = (bits & (TownLamps.Blue | TownLamps.Siren)) != 0;
            bool leftFlash = VehicleLamps.BeaconLeft(time);
            Lamp(LampGroup.Head, dark);
            Lamp(LampGroup.Tail, dark);
            Lamp(LampGroup.Brake, (bits & TownLamps.Brake) != 0);
            Lamp(LampGroup.IndicatorLeft, blink && (hazard || (bits & TownLamps.Left) != 0));
            Lamp(LampGroup.IndicatorRight, blink && (hazard || (bits & TownLamps.Right) != 0));
            Lamp(LampGroup.BeaconLeft, blue && leftFlash);
            Lamp(LampGroup.BeaconRight, blue && !leftFlash);
            bool patch = dark && detail != CarDetail.Far;
            if (road.enabled != patch)
            {
                road.enabled = patch;
            }
        }

        private void Sound(float speed)
        {
            float gain = GameAudio.Gain(SoundGroup.OtherEngines);
            if (Heard && CarSoundBank.Ready)
            {
                EngineVoice voice = EngineVoices.Of(sound);
                if (voice.HasEngine)
                {
                    // A calm driver with an automatic gearbox.
                    float gear = Mathf.Repeat(speed / 7.5f, 1f);
                    float rpm = speed < 0.4f ? voice.idle : Mathf.Lerp(1350f, 2500f, gear);
                    int step = 1;
                    engine.Play(CarSoundBank.Engine(sound, step, false), gain * voice.loud * (0.35f + 0.25f * Mathf.Clamp01(speed / 14f)), Mathf.Clamp(rpm / Mathf.Max(1f, CarSoundBank.EngineRpm(sound, step)), 0.4f, 2.2f));
                }
                else
                {
                    engine.Play(CarSoundBank.Get(CarSound.RoadSmooth), gain * 0.3f * Mathf.Clamp01(speed / 14f) + Bit, 0.75f + speed * 0.02f);
                }
            }
            else
            {
                engine.Stop();
            }
            if ((Now.extra & TownLamps.Siren) != 0 && Distance < CarSoundRules.SirenDistance)
            {
                siren.Play(CarSoundBank.Get(CarSound.TwoTone), 0.75f * GameAudio.Gain(SoundGroup.Effects), van ? 1.08f : 1f);
            }
            else
            {
                siren.Stop();
            }
            if ((Now.extra & TownLamps.Horn) != 0 && Distance < 90f)
            {
                horn.Play(CarSoundBank.Get(CarSound.HornMid), 0.5f * GameAudio.Gain(SoundGroup.Effects), 0.94f + (Look.id % 7) * 0.02f);
            }
            else
            {
                horn.Stop();
            }
        }

        /// <summary>Somebody behind the wheel, seen through the glass: a few boxes are enough. Zero is the steering wheel's height, half a metre behind it.</summary>
        private static Mesh DriverMesh()
        {
            if (driverMesh == null)
            {
                CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
                m.Place(Vector3.zero, 0f);
                Color32 coat = new Color32(52, 58, 72, 0);
                Color32 skin = new Color32(206, 164, 136, 0);
                Color32 hair = new Color32(70, 50, 38, 0);
                m.Box(new Vector3(-0.21f, -0.42f, -0.12f), new Vector3(0.21f, 0.12f, 0.1f), coat);
                m.Box(new Vector3(-0.06f, 0.12f, -0.06f), new Vector3(0.06f, 0.2f, 0.05f), skin);
                m.Box(new Vector3(-0.085f, 0.18f, -0.08f), new Vector3(0.085f, 0.38f, 0.1f), skin);
                m.Box(new Vector3(-0.095f, 0.28f, -0.105f), new Vector3(0.095f, 0.42f, 0.02f), hair);
                m.Box(new Vector3(-0.095f, 0.36f, -0.1f), new Vector3(0.095f, 0.42f, 0.105f), hair);
                m.Box(new Vector3(-0.27f, -0.1f, 0f), new Vector3(-0.17f, 0.02f, 0.42f), coat);
                m.Box(new Vector3(0.17f, -0.1f, 0f), new Vector3(0.27f, 0.02f, 0.42f), coat);
                driverMesh = m.ToMesh("TownDriver");
            }
            return driverMesh;
        }
    }
}
