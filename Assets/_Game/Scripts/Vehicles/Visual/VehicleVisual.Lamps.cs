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
        private Light headlight;

        private void MakeLamps()
        {
            for (int g = 0; g < VehicleModelMeshes.LampGroups; g++)
            {
                lampRenderers[g] = Part("Lamp" + (LampGroup)g, out _, transform);
                lampRenderers[g].shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void SetLampMeshes()
        {
            for (int g = 0; g < VehicleModelMeshes.LampGroups; g++)
            {
                lampRenderers[g].GetComponent<MeshFilter>().sharedMesh = meshes.lamps[g];
                lampRenderers[g].enabled = false;
            }
            ForgetLamps();
        }

        private void ForgetLamps()
        {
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
            MeshRenderer r = lampRenderers[g];
            // Broken glass is only worth a draw call close by.
            r.enabled = state == 1 || state == 2 && bodyDetail != CarDetail.Far;
            r.sharedMaterial = state == 2 ? materials.lampDead : onMaterial;
        }
    }
}
