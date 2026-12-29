using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Draws one car from shared code-built meshes: body, interior, glass, four turning wheels, a turning steering wheel, number
    /// plates, lamps, dents, broken glass and lights, engine smoke, and mirrors for the local rider. The shapes get simpler with distance
    /// (CarDrawRules), so a car far away costs two draw calls. Nothing here allocates per frame.
    /// </summary>
    public sealed partial class VehicleVisual : MonoBehaviour
    {
        private const float MaxWheelTurns = 1.25f;
        private const float SteeringRatio = 14f;

        private VehicleNet net;
        private VehicleModelMeshes meshes;
        private VehicleMaterials materials;
        private int builtPaint = -1;
        private CarTuning builtTuning;
        private string builtPlate;
        private int builtGeneration = -1;

        private MeshRenderer bodyRenderer;
        private MeshFilter bodyFilter;
        private MeshRenderer glassRenderer;
        private MeshFilter glassFilter;
        private Transform steeringWheel;
        private MeshRenderer steeringRenderer;
        private MeshRenderer plateRenderer;
        private MeshFilter plateFilter;
        private VehicleMirrors mirrors;
        /// <summary>-1 until the level of detail was chosen for the meshes it has now.</summary>
        private int detailLevel = -1;

        public int DrawCalls { get; private set; }
        public int Triangles => meshes != null ? meshes.TrianglesAt(bodyDetail) : 0;

        public void Build(VehicleNet owner)
        {
            net = owner;
            CarBeams.Add(this);
            materials = VehicleMaterials.Get();
            Rebuild();
        }

        private void Rebuild()
        {
            meshes = VehicleModelMeshes.Get(net.ModelIndex, net.Paint, net.Tuning);
            builtPaint = net.Paint;
            builtTuning = net.Tuning;
            builtGeneration = VehicleConfigStore.Generation;
            if (bodyRenderer == null)
            {
                bodyRenderer = Part("Body", out bodyFilter, transform);
                glassRenderer = Part("Glass", out glassFilter, transform);
                glassRenderer.shadowCastingMode = ShadowCastingMode.Off;
                MakeWheels();
                interiorRenderer = Part("Interior", out interiorFilter, transform);
                interiorRenderer.shadowCastingMode = ShadowCastingMode.Off;
                beltRenderer = Part("Belts", out beltFilter, transform);
                beltRenderer.shadowCastingMode = ShadowCastingMode.Off;
                steeringRenderer = Part("SteeringWheel", out _, transform);
                steeringRenderer.shadowCastingMode = ShadowCastingMode.Off;
                steeringWheel = steeringRenderer.transform;
                plateRenderer = Part("Plates", out plateFilter, transform);
                plateRenderer.shadowCastingMode = ShadowCastingMode.Off;
                MakeLamps();
            }
            bodyRenderer.sharedMaterial = materials != null ? materials.body : null;
            glassFilter.sharedMesh = meshes.glass;
            glassRenderer.sharedMaterial = materials != null ? materials.glass : null;
            ForgetInterior();
            BuildWipers();
            RebuildPlate();
            SetLampMeshes();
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
            CarBeams.Remove(this);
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
            if (builtPaint != net.Paint || !builtTuning.Equals(net.Tuning) || builtGeneration != VehicleConfigStore.Generation)
            {
                Rebuild();
            }
            else if (builtPlate != net.Plate)
            {
                RebuildPlate();
            }
            bool localInside = net.HasLocalPlayer || ForPictures;
            UpdateDetail(localInside);
            ShowInterior(localInside);
            ShowBelts();
            VehicleModelConfig model = net.Model;

            ShowWheels(shown, model);
            if (steeringRenderer.enabled)
            {
                // With a steering wheel the drawn one stands exactly like the real one; otherwise it follows the front wheels.
                float real = localDriver ? VehicleInputProcessing.WheelAngle : float.NaN;
                float turn = !float.IsNaN(real) ? real : Mathf.Clamp(shown.steer * model.max_steer_deg * SteeringRatio, -360f * MaxWheelTurns, 360f * MaxWheelTurns);
                WheelTurn = Quaternion.Euler(0f, 0f, -turn);
                steeringWheel.localRotation = cabin.wheelRotation * WheelTurn;
            }

            ShowLamps(shown, lamps, status);
            ShowOpenings();
            ShowCargo();
            ShowHaul();
            ShowDamage(status, shown);
            ShowWipers(localInside, shown.speed);
            ShowMirrors(localInside);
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
