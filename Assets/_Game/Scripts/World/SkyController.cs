using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Procedural sky that follows the day/night cycle. Low uses the plain gradient; Medium and High add the sun
    /// disc, the moon opposite the sun, stars at night and drifting clouds. The horizon colour is exactly the
    /// fog colour from QualityLighting, so the fogged city fades into the sky. Also publishes the sky colours as
    /// globals for the water's fake reflection. Works on runtime copies of the materials and only updates
    /// when the sun moves or the quality level changes.
    /// </summary>
    public class SkyController : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        public static readonly Color TopDay = new Color(0.20f, 0.42f, 0.76f);
        public static readonly Color TopDusk = new Color(0.28f, 0.30f, 0.50f);
        public static readonly Color TopNight = new Color(0.008f, 0.012f, 0.03f);
        public static readonly Color SunDay = new Color(1f, 0.95f, 0.85f);
        public static readonly Color SunDusk = new Color(1f, 0.55f, 0.30f);
        public static readonly Color CloudDay = new Color(1f, 0.98f, 0.95f);
        public static readonly Color CloudDusk = new Color(0.92f, 0.62f, 0.52f);
        public static readonly Color CloudNight = new Color(0.07f, 0.08f, 0.11f);

        private static readonly int TopId = Shader.PropertyToID("_TopColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int NightId = Shader.PropertyToID("_Night");
        private static readonly int CloudColorId = Shader.PropertyToID("_CloudColor");

        [SerializeField] private Material simpleSky;
        [SerializeField] private Material fullSky;

        private Material simpleInstance;
        private Material fullInstance;
        private bool appliedOnce;
        private float appliedElevation;
        private Vector3 appliedSunDirection;
        private GraphicsPreset appliedPreset;
        private int appliedAir;
        private CloudDome clouds;

        public Material ActiveSky { get; private set; }

        public void SetMaterials(Material simple, Material full)
        {
            simpleSky = simple;
            fullSky = full;
        }

        private void Awake()
        {
            if (simpleSky != null)
            {
                simpleInstance = new Material(simpleSky);
            }
            if (fullSky != null)
            {
                fullInstance = new Material(fullSky);
            }
        }

        private void OnDestroy()
        {
            if (simpleInstance != null)
            {
                Destroy(simpleInstance);
            }
            if (fullInstance != null)
            {
                Destroy(fullInstance);
            }
        }

        private void LateUpdate()
        {
            DayNightCycle cycle = DayNightCycle.Instance;
            float elevation = cycle != null ? cycle.SunElevation : 15f;
            Light sun = RenderSettings.sun;
            Vector3 sunDirection = sun != null ? -sun.transform.forward : new Vector3(0f, 0.5f, 0.86f);
            GraphicsPreset preset = QualityTier.Current;
            CityAtmosphere.Step(Time.deltaTime, cycle != null ? cycle.DisplayHours : 12f);
            CityAtmosphere.Light(sun, elevation, preset);
            Clouds(sunDirection, preset);
            if (appliedOnce && preset == appliedPreset && appliedAir == CityAtmosphere.Version && Mathf.Abs(elevation - appliedElevation) < 0.05f
                && (sunDirection - appliedSunDirection).sqrMagnitude < 0.00001f)
            {
                return;
            }
            Apply(elevation, sunDirection, preset);
        }

        /// <summary>For pictures: the weather and the clouds of now, at once.</summary>
        public void Jump()
        {
            CityAtmosphere.Jump();
            appliedOnce = false;
            if (clouds != null)
            {
                clouds.PaintWhole();
            }
        }

        private void Clouds(Vector3 sunDirection, GraphicsPreset preset)
        {
            bool wanted = preset == GraphicsPreset.High;
            if (clouds == null)
            {
                if (!wanted)
                {
                    return;
                }
                clouds = gameObject.AddComponent<CloudDome>();
            }
            if (clouds.enabled != wanted)
            {
                clouds.enabled = wanted;
                appliedOnce = false;
            }
            if (wanted)
            {
                bool had = CityAtmosphere.Volumetric;
                clouds.Step(sunDirection, QualityTier.Ultra);
                appliedOnce &= had == CityAtmosphere.Volumetric;
            }
        }

        /// <summary>Sets the sky for a sun elevation and direction. Public so tests and screenshots can drive it.</summary>
        public void Apply(float elevation, Vector3 sunDirection, GraphicsPreset preset)
        {
            appliedOnce = true;
            appliedElevation = elevation;
            appliedSunDirection = sunDirection;
            appliedPreset = preset;
            appliedAir = CityAtmosphere.Version;

            Vector3 w = QualityLighting.TimeWeights(elevation);
            Color horizon = CityAtmosphere.Horizon(elevation);
            Color top = CityAtmosphere.Top(elevation);
            Color ground = horizon * 0.8f;
            ground.a = 1f;
            Color sunColor = Color.Lerp(SunDusk, SunDay, Mathf.InverseLerp(2f, 20f, elevation));
            Color cloud = CloudDay * w.x + CloudDusk * w.y + CloudNight * w.z;

            cloud *= 1f - 0.35f * CityAtmosphere.Overcast;
            cloud.a = 1f;
            CityAtmosphere.Push(elevation, sunDirection, preset);

            Material sky = preset == GraphicsPreset.Low ? simpleInstance : fullInstance;
            if (sky == null)
            {
                return;
            }
            sky.SetColor(TopId, top);
            sky.SetColor(HorizonId, horizon);
            sky.SetColor(GroundId, ground);
            sky.SetVector(SunDirectionId, sunDirection);
            sky.SetColor(SunColorId, sunColor);
            sky.SetFloat(NightId, w.z);
            sky.SetColor(CloudColorId, cloud);
            if (RenderSettings.skybox != sky)
            {
                RenderSettings.skybox = sky;
            }
            ActiveSky = sky;
        }
    }
}
