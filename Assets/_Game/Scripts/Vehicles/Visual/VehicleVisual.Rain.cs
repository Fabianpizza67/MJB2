using CityGame.Settings;
using CityGame.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The rain on a car: drops on all its windows, and water on its paint. Every car remembers how wet it is, so it stays dry indoors and stays wet for a
    /// while when it is driven in wet. The rain is drawn over the same glass mesh, so a window that is down, broken or gone has none.
    /// Low: only a thin film, and only on the car you sit in.
    /// </summary>
    public sealed partial class VehicleVisual
    {
        private const string DropsKeyword = "_RAIN_DROPS";
        private const float RoofSeconds = 0.4f;
        /// <summary>Metres to which drops are drawn on cars you look at (Low, Medium, High, Ultra).</summary>
        private static readonly float[] DropMetres = { 0f, 12f, 25f, 40f };
        private static readonly int RainId = Shader.PropertyToID("_Rain");
        private static readonly int RunId = Shader.PropertyToID("_Run");
        private static readonly int WiperId = Shader.PropertyToID("_Wiper");
        private static readonly int WiperShapeId = Shader.PropertyToID("_WiperShape");
        private static readonly int DownId = Shader.PropertyToID("_Down");
        private static readonly int OwnWetId = Shader.PropertyToID("_OwnWet");
        private static int dropsOn = -1;

        private MeshRenderer rainRenderer;
        private MeshFilter rainFilter;
        private MaterialPropertyBlock rainBlock;
        private MaterialPropertyBlock paintBlock;
        private CarRain rain;
        private bool rainKnown;
        private bool underRoof;
        private float nextRoof;
        private bool ownPaint;

        /// <summary>How wet this car is now, for the tests.</summary>
        public CarRain Rain => rain;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRainOnPlay()
        {
            dropsOn = -1;
        }

        private void ShowRain(bool localInside, float carSpeed, int wipers, float sweep)
        {
            KeepRoomDry(localInside);
            bool raining = WeatherService.IsRaining;
            float street = WeatherService.Wetness;
            if (!raining && street <= 0f && rain.glass <= 0f && rain.paint <= 0f)
            {
                rainKnown = true;
                HideRain();
                ShowPaint(0f);
                return;
            }
            if (Time.time >= nextRoof || !rainKnown)
            {
                nextRoof = Time.time + RoofSeconds * Random.Range(0.8f, 1.2f);
                underRoof = UnderRoof();
            }
            if (!rainKnown)
            {
                rainKnown = true;
                rain = CarRain.Now(raining, street, underRoof);
            }
            rain.Step(raining, underRoof, ForPictures ? PictureSpeed : carSpeed, Time.deltaTime);
            ShowPaint(street);
            if (rain.glass <= 0f || meshes.style.Open || materials == null || materials.rain == null || !(localInside || DropsSeen()))
            {
                HideRain();
                return;
            }
            DrawRain(wipers, sweep);
        }

        private void KeepRoomDry(bool localInside)
        {
            if (localInside && RainEffect.DryRoom != transform)
            {
                VehicleStyle s = meshes.style;
                RainEffect.DryRoom = transform;
                RainEffect.DryCentre = new Vector3(0f, (s.bottomY + s.roofY) * 0.5f, (s.windshieldBottomZ + s.rearGlassBottomZ) * 0.5f);
                RainEffect.DryHalf = new Vector3(s.halfWidth, (s.roofY - s.bottomY) * 0.5f, (s.windshieldBottomZ - s.rearGlassBottomZ) * 0.5f);
            }
            else if (!localInside && RainEffect.DryRoom == transform)
            {
                RainEffect.DryRoom = null;
            }
        }

        /// <summary>In a building or under a roof of the map, or under anything else wide enough to cover both ends of the cabin (a bridge, a hall).</summary>
        private bool UnderRoof()
        {
            Vector3 middle = transform.position + Vector3.up;
            return RainRoofs.Covers(middle) || Covered(meshes.style.windshieldBottomZ) && Covered(meshes.style.rearGlassBottomZ);
        }

        private bool Covered(float z)
        {
            Vector3 from = transform.TransformPoint(new Vector3(0f, meshes.style.roofY + 0.4f, z));
            return Physics.Raycast(from, Vector3.up, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.rigidbody == null;
        }

        private bool DropsSeen()
        {
            float most = DropMetres[Mathf.Clamp((int)QualityTier.Exact, 0, DropMetres.Length - 1)];
            Camera eye = Camera.main;
            return most > 0f && bodyDetail != CarDetail.Far && eye != null && (eye.transform.position - transform.position).sqrMagnitude < most * most;
        }

        private void DrawRain(int wipers, float sweep)
        {
            if (rainRenderer == null)
            {
                rainRenderer = Part("RainOnGlass", out rainFilter, transform);
                rainRenderer.shadowCastingMode = ShadowCastingMode.Off;
                rainRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                rainRenderer.sharedMaterial = materials.rain;
                rainBlock = new MaterialPropertyBlock();
            }
            if (rainFilter.sharedMesh != glassFilter.sharedMesh)
            {
                rainFilter.sharedMesh = glassFilter.sharedMesh;
            }
            rainRenderer.enabled = true;
            int drops = QualityTier.Current == GraphicsPreset.Low ? 0 : 1;
            if (dropsOn != drops)
            {
                dropsOn = drops;
                SetKeyword(DropsKeyword, drops == 1);
            }
            rainBlock.SetVector(RainId, new Vector4(rain.glass, rain.falling, rain.without, rain.wind));
            rainBlock.SetVector(RunId, new Vector4(rain.down, rain.up, rain.side, net.NetworkObjectId % 61));
            rainBlock.SetVector(WiperId, new Vector4(wiping ? wipePhase : 2f * sweep, sweep, wipers > 0 ? WipePeriod[wipers] : 1000f, wiping ? 0f : wipeIdle));
            rainBlock.SetVector(WiperShapeId, wiperShape);
            rainBlock.SetVector(PaneAId, wholeA);
            rainBlock.SetVector(PaneBId, wholeB);
            // In the order of the panes: front left, rear left, front right, rear right.
            rainBlock.SetVector(DownId, new Vector4(windowDown[0], windowDown[2], windowDown[1], windowDown[3]));
            rainRenderer.SetPropertyBlock(rainBlock);
        }

        private void HideRain()
        {
            if (rainRenderer != null && rainRenderer.enabled)
            {
                rainRenderer.enabled = false;
            }
        }

        /// <summary>Most cars are as wet as the street and share one material; only one that was indoors gets a number of its own.</summary>
        private void ShowPaint(float street)
        {
            bool own = QualityTier.Current == GraphicsPreset.High && Mathf.Abs(rain.paint - street) > 0.03f;
            if (own)
            {
                paintBlock = paintBlock ?? new MaterialPropertyBlock();
                paintBlock.SetFloat(OwnWetId, rain.paint);
                bodyRenderer.SetPropertyBlock(paintBlock);
            }
            else if (ownPaint)
            {
                bodyRenderer.SetPropertyBlock(null);
            }
            ownPaint = own;
        }

        private void ForgetRain()
        {
            if (RainEffect.DryRoom == transform)
            {
                RainEffect.DryRoom = null;
            }
        }
    }
}
