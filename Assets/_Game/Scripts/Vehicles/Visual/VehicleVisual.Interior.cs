using CityGame.Settings;
using CityGame.World;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The inside of the drawn car: which mesh (rich only for the car you sit in), its materials, the ambient light and doors that are gone or open.</summary>
    public sealed partial class VehicleVisual
    {
        private static readonly int AmbientId = Shader.PropertyToID("_Ambient");
        private static readonly int NightId = Shader.PropertyToID("_CarNight");
        private const string DetailKeyword = "_CAR_DETAIL";
        /// <summary>Reflections of the surroundings in the paint; without it the paint has a plain, cheap shine.</summary>
        private const string GlossKeyword = "_CAR_GLOSS";

        private static int sharedFrame = -1;
        private static int sharedDetail = -1;

        private MeshRenderer interiorRenderer;
        private MeshFilter interiorFilter;
        private MeshRenderer beltRenderer;
        private MeshFilter beltFilter;
        private int shownBelts = -1;
        private InteriorMeshes interior;
        private CabinLayout cabin;
        private Mesh openInterior;
        private CarInterior shownInterior;
        private InteriorDetail shownDetail;
        private bool interiorStale = true;
        private MaterialPropertyBlock ambientBlock;

        /// <summary>Where everything inside is; the same numbers the server and the tests use.</summary>
        public CabinLayout Cabin => cabin;

        /// <summary>How far the steering wheel is turned right now (around its own axis).</summary>
        public Quaternion WheelTurn { get; private set; } = Quaternion.identity;

        public InteriorMeshes Interior => interior;

        /// <summary>0 by day, 1 at night: how strongly buttons and light strips glow.</summary>
        public static float Night => DayNightCycle.Instance != null ? DayNightCycle.Instance.LampFactor : 0f;

        private void ForgetInterior()
        {
            interiorStale = true;
            shownBelts = -1;
            interior = null;
            if (openInterior != null)
            {
                Destroy(openInterior);
                openInterior = null;
            }
        }

        /// <summary>The numbers all interiors share, once per frame.</summary>
        private static void ShareInteriorSettings()
        {
            if (sharedFrame == Time.frameCount)
            {
                return;
            }
            sharedFrame = Time.frameCount;
            Shader.SetGlobalFloat(NightId, Night);
            int rich = (int)QualityTier.Current;
            if (rich == sharedDetail)
            {
                return;
            }
            sharedDetail = rich;
            SetKeyword(DetailKeyword, QualityTier.Current != GraphicsPreset.Low);
            SetKeyword(GlossKeyword, QualityTier.Current == GraphicsPreset.High);
        }

        private static void SetKeyword(string keyword, bool on)
        {
            if (on)
            {
                Shader.EnableKeyword(keyword);
            }
            else
            {
                Shader.DisableKeyword(keyword);
            }
        }

        private void ShowInterior(bool localInside)
        {
            ShareInteriorSettings();
            CarInterior wanted = net.Interior;
            InteriorDetail detail = InteriorMeshes.DetailFor(localInside);
            if (interior != null && !interiorStale && detail == shownDetail && wanted.Equals(shownInterior))
            {
                return;
            }
            interior = InteriorMeshes.Get(net.ModelIndex, wanted, detail);
            cabin = interior.cabin;
            interiorStale = false;
            shownDetail = detail;
            shownInterior = wanted;
            Material material = materials != null ? materials.interior : null;
            interiorRenderer.sharedMaterial = material;
            steeringRenderer.sharedMaterial = material;
            steeringRenderer.GetComponent<MeshFilter>().sharedMesh = interior.steeringWheel;
            steeringWheel.localPosition = cabin.wheelCentre;
            steeringWheel.localRotation = cabin.wheelRotation * WheelTurn;
            ShowInteriorDoors();

            Color ambient = InteriorMaterials.Ambient(cabin.level, wanted);
            if (ambient.maxColorComponent <= 0f)
            {
                interiorRenderer.SetPropertyBlock(null);
                return;
            }
            ambientBlock = ambientBlock ?? new MaterialPropertyBlock();
            ambientBlock.SetColor(AmbientId, ambient);
            interiorRenderer.SetPropertyBlock(ambientBlock);
        }

        /// <summary>The belts as they are worn now; everybody sees everybody's.</summary>
        private void ShowBelts()
        {
            int worn = net.Cabin.belts;
            if (!beltRenderer.enabled || worn == shownBelts)
            {
                return;
            }
            shownBelts = worn;
            beltRenderer.sharedMaterial = materials != null ? materials.interior : null;
            beltFilter.sharedMesh = SeatBelts.Get(net.ModelIndex, (byte)worn);
        }

        /// <summary>Leaves out the insides of doors that fell off or are swinging open.</summary>
        private void ShowInteriorDoors()
        {
            ushort hidden = HiddenParts;
            if (openInterior != null)
            {
                Destroy(openInterior);
                openInterior = null;
            }
            if (hidden == 0)
            {
                interiorFilter.sharedMesh = interior.body.mesh;
                return;
            }
            openInterior = Instantiate(interior.body.mesh);
            openInterior.SetTriangles(interior.body.Without(hidden), 0, false);
            interiorFilter.sharedMesh = openInterior;
        }
    }
}
