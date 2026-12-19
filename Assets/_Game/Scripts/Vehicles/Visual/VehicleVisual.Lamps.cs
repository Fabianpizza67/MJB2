using CityGame.Settings;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>The lamps of a drawn car. A lamp that is off is only its lens in the body; one that shines is a small mesh of its own.</summary>
    public sealed partial class VehicleVisual
    {
        private readonly MeshRenderer[] lampRenderers = new MeshRenderer[VehicleModelMeshes.LampGroups];
        private readonly sbyte[] lampState = new sbyte[VehicleModelMeshes.LampGroups];
        private readonly MeshRenderer[] glowRenderers = new MeshRenderer[VehicleModelMeshes.LampGroups];
        private MeshRenderer roadRenderer;
        /// <summary>The light stands a little over the lamps, so it falls on the road instead of skimming over it.</summary>
        private const float BeamLift = 0.45f;
        private Light headlight;

        /// <summary>The own car of this player: the first to get a real light.</summary>
        public bool IsOwn => net != null && net.HasLocalPlayer;

        /// <summary>The head lamps shine (they are on and not broken).</summary>
        public bool HeadlightsOn { get; private set; }

        /// <summary>This car may have a real light now, see <see cref="CarBeams"/>.</summary>
        public bool HasBeam { get; set; }

        private void MakeLamps()
        {
            for (int g = 0; g < VehicleModelMeshes.LampGroups; g++)
            {
                lampRenderers[g] = Part("Lamp" + (LampGroup)g, out _, transform);
                lampRenderers[g].shadowCastingMode = ShadowCastingMode.Off;
                glowRenderers[g] = Glow("Glow" + (LampGroup)g);
            }
            roadRenderer = Glow("RoadLight");
            roadRenderer.GetComponent<MeshFilter>().sharedMesh = CarGlowMeshes.Road();
        }

        private MeshRenderer Glow(string name)
        {
            MeshRenderer r = Part(name, out _, transform);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.sharedMaterial = materials != null ? materials.glow : null;
            r.enabled = false;
            return r;
        }

        private void SetLampMeshes()
        {
            for (int g = 0; g < VehicleModelMeshes.LampGroups; g++)
            {
                lampRenderers[g].GetComponent<MeshFilter>().sharedMesh = meshes.lamps[g];
                lampRenderers[g].enabled = false;
                glowRenderers[g].GetComponent<MeshFilter>().sharedMesh = meshes.glows[g];
                glowRenderers[g].enabled = false;
            }
            roadRenderer.transform.localPosition = new Vector3(0f, 0f, meshes.style.halfLength);
            ForgetLamps();
        }

        private void ForgetLamps()
        {
            for (int g = 0; g < lampState.Length; g++)
            {
                lampState[g] = -1;
            }
        }

        private void ShowLamps(in VehicleSnapshot shown, ushort lamps, VehicleStatus status)
        {
            bool broken = status.Part(VehicleParts.Lights) == 0;
            bool head = (lamps & VehicleLamps.Headlights) != 0;
            double serverTime = NetworkManager.Singleton != null ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;
            bool blink = VehicleLamps.BlinkOn(serverTime);
            bool hazards = (lamps & VehicleLamps.Hazards) != 0;
            bool left = blink && (hazards || (lamps & VehicleLamps.IndicatorLeft) != 0);
            bool right = blink && (hazards || (lamps & VehicleLamps.IndicatorRight) != 0);
            bool beacon = meshes.style.lightBar && (lamps & (VehicleLamps.Hazards | VehicleLamps.AnySiren)) != 0;
            bool beaconPhase = VehicleLamps.BeaconLeft(serverTime);
            SetLamp(LampGroup.Head, head, broken, materials.headOn);
            SetLamp(LampGroup.Tail, head, broken, materials.tailOn);
            SetLamp(LampGroup.Brake, shown.Braking, broken, materials.brakeOn);
            SetLamp(LampGroup.Reverse, shown.gear < 0, broken, materials.reverseOn);
            SetLamp(LampGroup.IndicatorLeft, left, false, materials.indicatorOn);
            SetLamp(LampGroup.IndicatorRight, right, false, materials.indicatorOn);
            SetLamp(LampGroup.BeaconLeft, beacon && beaconPhase, false, materials.beaconOn);
            SetLamp(LampGroup.BeaconRight, beacon && !beaconPhase, false, materials.beaconOn);

            if (HeadlightsOn != (head && !broken))
            {
                HeadlightsOn = head && !broken;
                CarBeams.Choose();
            }
            CarBeams.Tick();
            Beam((lamps & VehicleLamps.HighBeam) != 0);
        }

        /// <summary>The light on the road: a real spot light for the few cars that may have one, a soft patch for the others.</summary>
        private void Beam(bool high)
        {
            bool real = HasBeam && HeadlightsOn;
            bool patch = HeadlightsOn && !real && bodyDetail != CarDetail.Far && Night > CarBeams.NightFrom;
            if (roadRenderer.enabled != patch)
            {
                roadRenderer.enabled = patch;
            }
            if (patch)
            {
                roadRenderer.transform.localScale = new Vector3(1f, 1f, high ? 1.7f : 1f);
            }
            if (real && headlight == null)
            {
                MakeBeam();
            }
            if (headlight == null)
            {
                return;
            }
            if (headlight.enabled != real)
            {
                headlight.enabled = real;
            }
            if (real)
            {
                headlight.range = high ? 70f : 38f;
                headlight.intensity = (high ? 75f : 42f) * Mathf.Lerp(0.3f, 1f, Night);
                // Dipped lights look down at the road; the high beam looks ahead.
                headlight.transform.localRotation = Quaternion.Euler(high ? 9f : 14f, 0f, 0f);
            }
        }

        private void MakeBeam()
        {
            GameObject go = new GameObject("Headlight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = meshes.headlightPoint + new Vector3(0f, BeamLift, 0f);
            headlight = go.AddComponent<Light>();
            headlight.type = LightType.Spot;
            headlight.shadows = LightShadows.None;
            headlight.spotAngle = 70f;
            headlight.innerSpotAngle = 35f;
            headlight.color = new Color(1f, 0.96f, 0.88f);
        }

        private void SetLamp(LampGroup group, bool on, bool broken, Material onMaterial)
        {
            int g = (int)group;
            if (meshes.lamps[g] == null || materials == null)
            {
                return;
            }
            sbyte state = (sbyte)(broken ? 2 : on ? 1 : 0);
            // The glow round a lamp: not on Low, and far away only for the head lamps.
            bool glow = state == 1 && QualityTier.Current != GraphicsPreset.Low && (bodyDetail != CarDetail.Far || group == LampGroup.Head);
            if (glowRenderers[g].enabled != glow)
            {
                glowRenderers[g].enabled = glow;
            }
            if (lampState[g] == state)
            {
                return;
            }
            lampState[g] = state;
            MeshRenderer r = lampRenderers[g];
            // Broken glass is only worth a draw call close by.
            r.enabled = state == 1 || state == 2 && bodyDetail != CarDetail.Far;
            r.sharedMaterial = state == 2 ? materials.lampDead : onMaterial;
        }
    }
}
