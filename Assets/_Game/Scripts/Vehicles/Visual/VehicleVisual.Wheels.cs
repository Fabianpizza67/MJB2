using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>The level of detail of a drawn car, and its wheels: they roll, steer and move on their springs inside the arches.</summary>
    public sealed partial class VehicleVisual
    {
        private const float LeanSpeed = 7f;
        private const float MostAcceleration = 14f;

        private readonly Transform[] wheels = new Transform[4];
        private readonly MeshRenderer[] wheelRenderers = new MeshRenderer[4];
        private readonly MeshFilter[] wheelFilters = new MeshFilter[4];
        private readonly MeshRenderer[] brakeRenderers = new MeshRenderer[4];
        private CarDetail bodyDetail = CarDetail.Simple;
        private float wheelAngle;
        private float rearAngle;
        private Vector2 lean;
        private float lastSpeed;
        private float lastYaw;

        public CarDetail BodyDetail => bodyDetail;

        /// <summary>The four drawn wheels (for the tests): front left, front right, rear left, rear right.</summary>
        public Transform WheelTransform(int wheel)
        {
            return wheels[wheel];
        }

        private void MakeWheels()
        {
            for (int i = 0; i < 4; i++)
            {
                wheelRenderers[i] = Part(i < 2 ? "WheelFront" : "WheelRear", out wheelFilters[i], transform);
                wheels[i] = wheelRenderers[i].transform;
                brakeRenderers[i] = Part("Brake", out _, transform);
                brakeRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                brakeRenderers[i].enabled = false;
            }
        }

        /// <summary>How much of the car is drawn: by distance and quality, and everything for who sits in it.</summary>
        private void UpdateDetail(bool localInside)
        {
            CarDetail wanted;
            if (localInside)
            {
                wanted = CarDrawRules.Detail(QualityTier.Current, 0f);
            }
            else
            {
                Camera cam = Camera.main;
                float distance = cam != null ? (cam.transform.position - transform.position).magnitude : 0f;
                wanted = detailLevel < 0 ? CarDrawRules.Detail(QualityTier.Current, distance) : CarDrawRules.Detail(QualityTier.Current, distance, bodyDetail);
            }
            if (detailLevel >= 0 && wanted == bodyDetail)
            {
                return;
            }
            detailLevel = 0;
            bodyDetail = wanted;
            bool near = wanted != CarDetail.Far;
            Material material = materials != null ? materials.body : null;
            for (int i = 0; i < 4; i++)
            {
                wheelRenderers[i].enabled = near;
                brakeRenderers[i].enabled = wanted == CarDetail.High && !meshes.style.Open;
                if (near)
                {
                    wheelFilters[i].sharedMesh = i < 2 ? meshes.Wheel(wanted) : meshes.RearWheel(wanted);
                    wheelRenderers[i].sharedMaterial = material;
                }
                if (wanted == CarDetail.High)
                {
                    brakeRenderers[i].GetComponent<MeshFilter>().sharedMesh = meshes.Brake();
                    brakeRenderers[i].sharedMaterial = material;
                }
            }
            steeringRenderer.enabled = near;
            interiorRenderer.enabled = near && !meshes.style.Open;
            beltRenderer.enabled = near && !meshes.style.Open;
            plateRenderer.enabled = near;
            bodyRenderer.shadowCastingMode = near ? ShadowCastingMode.On : ShadowCastingMode.Off;
            // The body itself is put in place by the damage, which works on this level of detail from now on.
            appliedDamage = ulong.MaxValue;
            ForgetLamps();
        }

        private void ShowWheels(in VehicleSnapshot shown, VehicleModelConfig model)
        {
            VehicleStyle s = meshes.style;
            float dt = Time.deltaTime;
            float yaw = transform.eulerAngles.y;
            if (dt > 0f)
            {
                wheelAngle = Mathf.Repeat(wheelAngle + shown.speed / Mathf.Max(0.1f, s.wheelRadius) * Mathf.Rad2Deg * dt, 360f);
                rearAngle = Mathf.Repeat(rearAngle + shown.speed / Mathf.Max(0.1f, s.rearRadius) * Mathf.Rad2Deg * dt, 360f);
                float forward = Mathf.Clamp((shown.speed - lastSpeed) / dt, -MostAcceleration, MostAcceleration);
                float side = Mathf.Clamp(shown.speed * Mathf.DeltaAngle(lastYaw, yaw) * Mathf.Deg2Rad / dt, -MostAcceleration, MostAcceleration);
                lean = Vector2.Lerp(lean, CarDrawRules.Lean(forward, side), 1f - Mathf.Exp(-LeanSpeed * dt));
            }
            lastSpeed = shown.speed;
            lastYaw = yaw;
            if (bodyDetail == CarDetail.Far)
            {
                return;
            }
            float steer = CarDrawRules.SteerDegrees(shown.steer, model.max_steer_deg);
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = CarDrawRules.WheelAt(s, i, steer, CarDrawRules.TravelOf(s, i, lean));
                Quaternion turn = CarDrawRules.WheelTurn(i, steer);
                float angle = i < 2 ? wheelAngle : rearAngle;
                wheels[i].SetLocalPositionAndRotation(at, turn * Quaternion.Euler((i & 1) == 0 ? -angle : angle, 0f, 0f));
                if (bodyDetail == CarDetail.High)
                {
                    brakeRenderers[i].transform.SetLocalPositionAndRotation(at, turn);
                }
            }
        }
    }
}
