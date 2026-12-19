using CityGame.Settings;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Draws one car from shared code-built meshes: body, interior, glass, four turning wheels, a turning steering wheel, number
    /// plates, lamps (off/on material swap), dents, broken glass and lights, engine smoke, and mirrors for the local rider. Details are
    /// switched off with distance, so a car far away costs two draw calls. Nothing here allocates per frame.
    /// </summary>
    public sealed partial class VehicleVisual : MonoBehaviour
    {
        private const float DetailDistance = 35f;
        private const float WheelDistance = 160f;
        private const float MaxWheelTurns = 1.25f;
        private const float SteeringRatio = 14f;

        private VehicleNet net;
        private VehicleModelMeshes meshes;
        private VehicleMaterials materials;
        private int builtPaint = -1;
        private string builtPlate;
        private int builtGeneration = -1;

        private MeshRenderer bodyRenderer;
        private MeshFilter bodyFilter;
        private MeshRenderer glassRenderer;
        private MeshFilter glassFilter;
        private readonly Transform[] wheels = new Transform[4];
        private readonly MeshRenderer[] wheelRenderers = new MeshRenderer[4];
        private Transform steeringWheel;
        private MeshRenderer steeringRenderer;
        private MeshRenderer plateRenderer;
        private MeshFilter plateFilter;
        private readonly MeshRenderer[] lampRenderers = new MeshRenderer[VehicleModelMeshes.LampGroups];
        private readonly sbyte[] lampState = new sbyte[VehicleModelMeshes.LampGroups];
        private Light headlight;
        private VehicleMirrors mirrors;
        private float wheelAngle;
        private int detailLevel = -1;

        public int DrawCalls { get; private set; }
        public int Triangles => meshes != null ? meshes.triangles : 0;

        public void Build(VehicleNet owner)
        {
            net = owner;
            materials = VehicleMaterials.Get();
            Rebuild();
        }

        private void Rebuild()
        {
            meshes = VehicleModelMeshes.Get(net.ModelIndex, net.Paint);
            builtPaint = net.Paint;
            builtGeneration = VehicleConfigStore.Generation;
            if (bodyRenderer == null)
            {
                bodyRenderer = Part("Body", out bodyFilter, transform);
                glassRenderer = Part("Glass", out glassFilter, transform);
                glassRenderer.shadowCastingMode = ShadowCastingMode.Off;
                for (int i = 0; i < 4; i++)
                {
                    wheelRenderers[i] = Part(i < 2 ? "WheelFront" : "WheelRear", out _, transform);
                    wheels[i] = wheelRenderers[i].transform;
                }
                interiorRenderer = Part("Interior", out interiorFilter, transform);
                interiorRenderer.shadowCastingMode = ShadowCastingMode.Off;
                steeringRenderer = Part("SteeringWheel", out _, transform);
                steeringRenderer.shadowCastingMode = ShadowCastingMode.Off;
                steeringWheel = steeringRenderer.transform;
                plateRenderer = Part("Plates", out plateFilter, transform);
                plateRenderer.shadowCastingMode = ShadowCastingMode.Off;
                for (int g = 0; g < VehicleModelMeshes.LampGroups; g++)
                {
                    lampRenderers[g] = Part("Lamp" + (LampGroup)g, out _, transform);
                    lampRenderers[g].shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            VehicleStyle s = meshes.style;
            bodyFilter.sharedMesh = meshes.body;
            bodyRenderer.sharedMaterial = materials != null ? materials.body : null;
            glassFilter.sharedMesh = meshes.glass;
            glassRenderer.sharedMaterial = materials != null ? materials.glass : null;
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                bool left = (i & 1) == 0;
                wheels[i].localPosition = new Vector3(left ? -s.wheelX : s.wheelX, s.wheelRadius, front ? s.frontAxleZ : s.rearAxleZ);
                wheelRenderers[i].GetComponent<MeshFilter>().sharedMesh = meshes.wheel;
                wheelRenderers[i].sharedMaterial = materials != null ? materials.body : null;
            }
            ForgetInterior();
            BuildWipers();
            RebuildPlate();
            for (int g = 0; g < VehicleModelMeshes.LampGroups; g++)
            {
                lampRenderers[g].GetComponent<MeshFilter>().sharedMesh = meshes.lamps[g];
                lampRenderers[g].enabled = meshes.lamps[g] != null;
                lampState[g] = -1;
            }
            ForgetDamage();
            detailLevel = -1;
        }

        private void RebuildPlate()
        {
            builtPlate = net.Plate;
            if (plateFilter.sharedMesh != null)
            {
                Destroy(plateFilter.sharedMesh);
            }
            plateFilter.sharedMesh = VehiclePlateMesh.Build(builtPlate, meshes.style, shownMissing);
            plateRenderer.sharedMaterial = materials != null ? materials.body : null;
        }

        private MeshRenderer Part(string name, out MeshFilter filter, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            filter = go.AddComponent<MeshFilter>();
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            return r;
        }

        private void OnDestroy()
        {
            ForgetDamage();
            ForgetInterior();
            ForgetRain();
            if (plateFilter != null && plateFilter.sharedMesh != null)
            {
                Destroy(plateFilter.sharedMesh);
            }
        }

        /// <summary>Called by the car every frame after it moved.</summary>
        public void Show(in VehicleSnapshot shown, ushort lamps, VehicleStatus status, bool localDriver)
        {
            if (net == null)
            {
                return;
            }
            if (builtPaint != net.Paint || builtGeneration != VehicleConfigStore.Generation)
            {
                Rebuild();
            }
            else if (builtPlate != net.Plate)
            {
                RebuildPlate();
            }
            bool localInside = net.HasLocalPlayer;
            UpdateDetail(localInside);
            ShowInterior(localInside);
            VehicleModelConfig model = net.Model;
            VehicleStyle s = meshes.style;

            // Wheels: spin with the speed, the front ones steer.
            float dt = Time.deltaTime;
            wheelAngle = Mathf.Repeat(wheelAngle + shown.speed / Mathf.Max(0.1f, s.wheelRadius) * Mathf.Rad2Deg * dt, 360f);
            float steerDeg = shown.steer * model.max_steer_deg;
            for (int i = 0; i < 4; i++)
            {
                bool left = (i & 1) == 0;
                float yaw = (i < 2 ? steerDeg : 0f) + (left ? 180f : 0f);
                float spin = left ? -wheelAngle : wheelAngle;
                wheels[i].localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(spin, 0f, 0f);
            }
            if (steeringRenderer.enabled)
            {
                // With a steering wheel the drawn one stands exactly like the real one; otherwise it follows the front wheels.
                float real = localDriver ? VehicleInputProcessing.WheelAngle : float.NaN;
                float turn = !float.IsNaN(real) ? real : Mathf.Clamp(steerDeg * SteeringRatio, -360f * MaxWheelTurns, 360f * MaxWheelTurns);
                WheelTurn = Quaternion.Euler(0f, 0f, -turn);
                steeringWheel.localRotation = cabin.wheelRotation * WheelTurn;
            }

            ShowLamps(shown, lamps, status, localDriver);
            ShowOpenings();
            ShowDamage(status, shown);
            ShowWipers(localInside);
            ShowMirrors(localInside);
        }

        /// <summary>Close: everything. Middle: no steering wheel, plates or lamps that are off. Far: body and glass only.</summary>
        private void UpdateDetail(bool localInside)
        {
            int level = 0;
            if (!localInside)
            {
                Camera cam = Camera.main;
                float d = cam != null ? (cam.transform.position - transform.position).magnitude : 0f;
                float scale = QualityTier.Current == GraphicsPreset.Low ? 0.6f : 1f;
                level = d < DetailDistance * scale ? 0 : d < WheelDistance * scale ? 1 : 2;
            }
            if (level == detailLevel)
            {
                return;
            }
            detailLevel = level;
            steeringRenderer.enabled = level == 0;
            interiorRenderer.enabled = level <= 1;
            plateRenderer.enabled = level <= 1;
            for (int i = 0; i < 4; i++)
            {
                wheelRenderers[i].enabled = level <= 1;
            }
            bodyRenderer.shadowCastingMode = level <= 1 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            for (int g = 0; g < lampState.Length; g++)
            {
                lampState[g] = -1;
            }
        }

        private void ShowLamps(in VehicleSnapshot shown, ushort lamps, VehicleStatus status, bool localDriver)
        {
            bool broken = status.Part(VehicleParts.Lights) == 0;
            bool head = (lamps & VehicleLamps.Headlights) != 0;
            double serverTime = NetworkManager.Singleton != null ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;
            bool blink = VehicleLamps.BlinkOn(serverTime);
            bool hazards = (lamps & VehicleLamps.Hazards) != 0;
            bool left = blink && (hazards || (lamps & VehicleLamps.IndicatorLeft) != 0);
            bool right = blink && (hazards || (lamps & VehicleLamps.IndicatorRight) != 0);
            bool beacon = hazards && meshes.style.lightBar;
            bool beaconPhase = serverTime % 0.5d < 0.25d;
            SetLamp(LampGroup.Head, head, broken, materials.headOn);
            SetLamp(LampGroup.Tail, head, broken, materials.tailOn);
            SetLamp(LampGroup.Brake, shown.Braking, broken, materials.brakeOn);
            SetLamp(LampGroup.Reverse, shown.gear < 0, broken, materials.reverseOn);
            SetLamp(LampGroup.IndicatorLeft, left, false, materials.indicatorOn);
            SetLamp(LampGroup.IndicatorRight, right, false, materials.indicatorOn);
            SetLamp(LampGroup.BeaconLeft, beacon && beaconPhase, false, materials.beaconOn);
            SetLamp(LampGroup.BeaconRight, beacon && !beaconPhase, false, materials.beaconOn);

            // One real (shadowless) headlight beam, only for the local driver's own car and not on Low.
            bool wantLight = localDriver && head && !broken && QualityTier.Current != GraphicsPreset.Low;
            if (wantLight && headlight == null)
            {
                GameObject go = new GameObject("Headlight");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = meshes.headlightPoint;
                go.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                headlight = go.AddComponent<Light>();
                headlight.type = LightType.Spot;
                headlight.shadows = LightShadows.None;
                headlight.spotAngle = 70f;
                headlight.innerSpotAngle = 35f;
                headlight.color = new Color(1f, 0.96f, 0.88f);
            }
            if (headlight != null)
            {
                headlight.enabled = wantLight;
                bool high = (lamps & VehicleLamps.HighBeam) != 0;
                headlight.range = high ? 70f : 38f;
                headlight.intensity = high ? 9f : 5f;
            }
        }

        private void SetLamp(LampGroup group, bool on, bool broken, Material onMaterial)
        {
            int g = (int)group;
            MeshRenderer r = lampRenderers[g];
            if (meshes.lamps[g] == null || materials == null)
            {
                return;
            }
            sbyte state = (sbyte)(broken ? 2 : on ? 1 : 0);
            if (lampState[g] == state)
            {
                return;
            }
            lampState[g] = state;
            // From the middle distance on, lamps that are off are not drawn at all.
            r.enabled = state == 1 || detailLevel == 0;
            r.sharedMaterial = state == 1 ? onMaterial : state == 2 ? materials.lampDead : materials.lampOff;
        }

        private void ShowMirrors(bool localInside)
        {
            bool want = localInside && materials != null && materials.mirror != null;
            MirrorQuality quality = VehicleClientSettings.Mirrors;
            if (want && mirrors != null && mirrors.Quality != quality)
            {
                mirrors.Release();
                mirrors = null;
            }
            if (want && mirrors == null)
            {
                mirrors = VehicleMirrors.Create(transform, meshes, materials.mirror, shownMissing, quality);
            }
            else if (!want && mirrors != null)
            {
                mirrors.Release();
                mirrors = null;
            }
        }

        /// <summary>Draw calls this car costs right now (for the performance notes and tests).</summary>
        public int CountDrawCalls()
        {
            int n = 0;
            MeshRenderer[] all = GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].enabled && all[i].gameObject.activeInHierarchy)
                {
                    n++;
                }
            }
            DrawCalls = n;
            return n;
        }
    }
}
