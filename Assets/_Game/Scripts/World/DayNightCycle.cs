using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace CityGame.World
{
    /// <summary>
    /// Server-owned clock: the server reads real UTC time, converts it to Amsterdam time and syncs the
    /// time of day to clients through a NetworkVariable. Every machine then drives the one directional
    /// light (the only shadow caster), ambient light and the streetlight emission from that time.
    /// Admins move the clock (settime) or stop it (freezetime); a frozen clock is synced as a flag so clients stop
    /// running it on too. A storm darkens the sun and ambient light, switches the streetlights on and flashes now
    /// and then (each machine on its own: the flashes are only decoration).
    /// Before connecting it simply runs on the local clock so the menu shows the right light.
    /// </summary>
    public class DayNightCycle : NetworkBehaviour
    {
        private const float ServerSyncInterval = 5f;
        private const float DebugSkipHours = 3f;
        private const float DisplayCatchUpHoursPerSecond = 6f;

        /// <summary>How much of the sun and the ambient light a full storm takes away, and how far it turns the lamps on.</summary>
        public const float StormSunCut = 0.7f;
        public const float StormAmbientCut = 0.45f;
        public const float StormLampFactor = 0.8f;
        private const float FlashSeconds = 0.12f;

        [SerializeField] private Light sun;
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private Material lampMaterial;
        [SerializeField] private Material glowMaterial;

        [Header("Sun path (December, rough)")]
        [SerializeField] private float sunriseHour = 8f;
        [SerializeField] private float sunsetHour = 17f;
        [SerializeField] private float maxElevation = 20f;

        [Header("Light")]
        [SerializeField] private float noonIntensity = 1.3f;
        [SerializeField] private Color noonColor = new Color(1f, 0.95f, 0.86f);
        [SerializeField] private Color horizonColor = new Color(1f, 0.58f, 0.32f);
        [SerializeField] private Color ambientDay = new Color(0.45f, 0.47f, 0.52f);
        [SerializeField] private Color ambientTwilight = new Color(0.26f, 0.22f, 0.25f);
        [SerializeField] private Color ambientNight = new Color(0.08f, 0.09f, 0.14f);

        [Header("Streetlights")]
        [SerializeField, ColorUsage(false, true)] private Color lampEmission = new Color(2.4f, 1.9f, 1.2f);
        [SerializeField] private Color glowColor = new Color(0.30f, 0.23f, 0.12f);

        private readonly NetworkVariable<float> syncedHours = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> frozen = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly List<Renderer> glowRenderers = new List<Renderer>();
        private Material lampInstance;
        private Material glowInstance;
        private InputAction skipAction;
        private LightShadows sunShadows;

        private float serverOffsetHours;
        private float restoredOffsetHours;
        private float localOffsetHours;
        private float nextServerSync;
        private float receivedAt;
        private float displayHours;
        private bool hasDisplay;
        private float appliedLampFactor = -1f;
        private bool glowVisible;
        private bool restoredFrozen;
        private float frozenHours;
        private float nextFlash;
        private float flashUntil;
        private readonly System.Random flashRandom = new System.Random();

        /// <summary>The time of day currently shown, in hours.</summary>
        public float DisplayHours => displayHours;

        /// <summary>Sun height above the horizon in degrees for the shown time (negative at night).</summary>
        public float SunElevation { get; private set; }

        /// <summary>0 by day, 1 at night: how far the streetlights are on.</summary>
        public float LampFactor { get; private set; }

        public static DayNightCycle Instance { get; private set; }

        /// <summary>Server: hours this game's clock runs ahead of real Amsterdam time (debug skips).</summary>
        public float ServerOffsetHours => serverOffsetHours;

        /// <summary>Server: the current time of day in hours.</summary>
        public float ServerHours => syncedHours.Value;

        /// <summary>Server (or offline): the time of day the clock shows right now, frozen or running.</summary>
        public float ClockHours => CurrentServerHours();

        /// <summary>True while an admin has stopped the clock (synced to everybody).</summary>
        public bool Frozen => IsSpawned ? frozen.Value : restoredFrozen;

        /// <summary>Server: number of game days since the world was first started (starts at 1).</summary>
        public int DayCount { get; private set; } = 1;

        /// <summary>
        /// Server, before the network starts: continues the saved clock. The clock follows real time, so the offset
        /// is what counts; midnights that passed while the server was off are added to the day count.
        /// </summary>
        public void ServerRestore(float offsetHours, int dayCount, float savedHours, DateTime savedAtUtc, bool savedFrozen = false)
        {
            restoredOffsetHours = Mathf.Repeat(offsetHours, 24f);
            restoredFrozen = savedFrozen;
            frozenHours = Mathf.Repeat(savedHours, 24f);
            if (savedFrozen)
            {
                // A frozen clock did not run while the server was off, so no days passed either.
                DayCount = Mathf.Max(1, dayCount);
                return;
            }
            double hoursOff = Math.Max(0d, (DateTime.UtcNow - savedAtUtc).TotalHours);
            DayCount = Mathf.Max(1, dayCount) + (int)Math.Floor((savedHours + hoursOff) / 24d);
        }

        /// <summary>The offset that makes the clock show <paramref name="hours"/> at real Amsterdam time <paramref name="amsterdamHours"/>.</summary>
        public static float OffsetFor(float hours, float amsterdamHours)
        {
            return Mathf.Repeat(hours - amsterdamHours, 24f);
        }

        /// <summary>Server only: moves the clock to a time of day (a frozen clock stays frozen, at the new time).</summary>
        public bool ServerSetHours(float hours)
        {
            if (IsSpawned && !IsServer)
            {
                return false;
            }
            hours = Mathf.Repeat(hours, 24f);
            if (Frozen)
            {
                frozenHours = hours;
            }
            else
            {
                serverOffsetHours = OffsetFor(hours, SunMath.AmsterdamHours(DateTime.UtcNow));
                localOffsetHours = serverOffsetHours;
            }
            if (IsSpawned)
            {
                PushServerTime();
            }
            return true;
        }

        /// <summary>Server only: stops the clock where it is, or lets it run on from there.</summary>
        public bool ServerFreeze(bool value)
        {
            if (IsSpawned && !IsServer)
            {
                return false;
            }
            if (value == Frozen)
            {
                return true;
            }
            float now = CurrentServerHours();
            if (value)
            {
                frozenHours = now;
            }
            else
            {
                serverOffsetHours = OffsetFor(frozenHours, SunMath.AmsterdamHours(DateTime.UtcNow));
                localOffsetHours = serverOffsetHours;
            }
            restoredFrozen = value;
            if (IsSpawned)
            {
                frozen.Value = value;
                PushServerTime();
            }
            return true;
        }

        private float CurrentServerHours()
        {
            if (Frozen)
            {
                return frozenHours;
            }
            float offset = IsSpawned ? serverOffsetHours : localOffsetHours;
            return Mathf.Repeat(SunMath.AmsterdamHours(DateTime.UtcNow) + offset, 24f);
        }

        private void Awake()
        {
            Instance = this;
            if (sun != null)
            {
                sunShadows = sun.shadows == LightShadows.None ? LightShadows.Soft : sun.shadows;
                RenderSettings.sun = sun;
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            PrepareStreetlights();

            if (controls != null)
            {
                skipAction = controls.FindAction("System/DebugSkipTime", false);
            }
        }

        private void OnEnable()
        {
            if (skipAction != null && Debug.isDebugBuild)
            {
                skipAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (skipAction != null)
            {
                skipAction.Disable();
            }
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            if (lampInstance != null)
            {
                Destroy(lampInstance);
            }
            if (glowInstance != null)
            {
                Destroy(glowInstance);
            }
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            syncedHours.OnValueChanged += OnHoursSynced;
            if (IsServer)
            {
                serverOffsetHours = restoredOffsetHours;
                frozen.Value = restoredFrozen;
                syncedHours.Value = CurrentServerHours();
                PushServerTime();
            }
            receivedAt = Time.unscaledTime;
        }

        public override void OnNetworkDespawn()
        {
            syncedHours.OnValueChanged -= OnHoursSynced;
        }

        private void Update()
        {
            if (skipAction != null && Debug.isDebugBuild && skipAction.WasPressedThisFrame())
            {
                if (IsSpawned)
                {
                    RequestTimeSkipRpc();
                }
                else
                {
                    localOffsetHours = Mathf.Repeat(localOffsetHours + DebugSkipHours, 24f);
                }
            }

            if (IsSpawned && IsServer && Time.unscaledTime >= nextServerSync)
            {
                PushServerTime();
            }

            float target = IsSpawned
                ? (frozen.Value ? syncedHours.Value : Mathf.Repeat(syncedHours.Value + (Time.unscaledTime - receivedAt) / 3600f, 24f))
                : CurrentServerHours();

            if (!hasDisplay)
            {
                displayHours = target;
                hasDisplay = true;
            }
            else
            {
                // Glide towards the target so a jump (F5) or a late sync never pops the lighting.
                float delta = SunMath.DeltaHours(displayHours, target);
                float maxStep = DisplayCatchUpHoursPerSecond * Time.unscaledDeltaTime;
                displayHours = Mathf.Repeat(displayHours + Mathf.Clamp(delta, -maxStep, maxStep), 24f);
            }

            if (!CityGame.Core.HeadlessMode.Active && !Application.isBatchMode)
            {
                ApplyLighting(displayHours);
            }
        }

        /// <summary>Debug only: any client may ask, but the server itself refuses unless it is a development build.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestTimeSkipRpc()
        {
            if (!Debug.isDebugBuild)
            {
                return;
            }
            ServerSetHours(CurrentServerHours() + DebugSkipHours);
        }

        private void PushServerTime()
        {
            nextServerSync = Time.unscaledTime + ServerSyncInterval;
            float hours = CurrentServerHours();
            if (hours < syncedHours.Value - 12f)
            {
                DayCount++;
            }
            syncedHours.Value = hours;
            receivedAt = Time.unscaledTime;
        }

        private void OnHoursSynced(float previous, float current)
        {
            receivedAt = Time.unscaledTime;
        }

        /// <summary>Sets sun, ambient and streetlights for a time of day. Public so tests can drive it.</summary>
        public void ApplyLighting(float hours)
        {
            float elevation = SunMath.Elevation(hours, sunriseHour, sunsetHour, maxElevation);
            float azimuth = SunMath.Azimuth(hours, sunriseHour, sunsetHour);
            SunElevation = elevation;
            float storm = WeatherService.StormBlend;
            LampFactor = Mathf.Max(SunMath.LampFactor(elevation), storm * StormLampFactor);
            float flash = Flash(storm);

            if (sun != null)
            {
                sun.transform.rotation = SunMath.LightRotation(elevation, azimuth);
                float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2f, 10f, elevation));
                sun.intensity = noonIntensity * daylight * (1f - StormSunCut * storm);
                sun.color = Color.Lerp(horizonColor, noonColor, Mathf.InverseLerp(0f, 18f, elevation));
                // Below the horizon the light gives nothing, so skip its shadow pass entirely.
                sun.shadows = daylight > 0.001f ? sunShadows : LightShadows.None;
            }

            Color ambient = elevation < 0f
                ? Color.Lerp(ambientNight, ambientTwilight, Mathf.InverseLerp(-12f, 0f, elevation))
                : Color.Lerp(ambientTwilight, ambientDay, Mathf.InverseLerp(0f, 15f, elevation));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient * (1f - StormAmbientCut * storm) + new Color(0.55f, 0.58f, 0.7f) * flash;
            CityAtmosphere.Plain(sun != null ? sun.intensity : 0f, RenderSettings.ambientLight);

            SetLampFactor(LampFactor);
        }

        /// <summary>0 or a short bright flash every 6 to 20 seconds during a full storm (no light is added, only ambient).</summary>
        private float Flash(float storm)
        {
            float now = Time.unscaledTime;
            if (storm < 0.9f)
            {
                nextFlash = now + 4f;
                return 0f;
            }
            if (now >= nextFlash)
            {
                flashUntil = now + FlashSeconds;
                nextFlash = now + 6f + (float)flashRandom.NextDouble() * 14f;
            }
            return now < flashUntil ? 1f : 0f;
        }

        private void SetLampFactor(float factor)
        {
            if (Mathf.Abs(factor - appliedLampFactor) < 0.005f)
            {
                return;
            }
            appliedLampFactor = factor;

            if (lampInstance != null)
            {
                lampInstance.SetColor("_EmissionColor", lampEmission * factor);
            }
            if (glowInstance != null)
            {
                glowInstance.SetColor("_BaseColor", glowColor * factor);
            }

            bool visible = factor > 0.01f;
            if (visible != glowVisible)
            {
                glowVisible = visible;
                for (int i = 0; i < glowRenderers.Count; i++)
                {
                    glowRenderers[i].enabled = visible;
                }
            }
        }

        /// <summary>
        /// Swaps the shared lamp and glow assets for runtime copies on every renderer that uses them,
        /// so changing emission never modifies the material assets (and all lamps still share one material).
        /// </summary>
        private void PrepareStreetlights()
        {
            if (lampMaterial != null)
            {
                lampInstance = new Material(lampMaterial) { name = lampMaterial.name + " (Runtime)" };
                lampInstance.EnableKeyword("_EMISSION");
            }
            if (glowMaterial != null)
            {
                glowInstance = new Material(glowMaterial) { name = glowMaterial.name + " (Runtime)" };
            }

            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material shared = renderers[i].sharedMaterial;
                if (shared == null)
                {
                    continue;
                }
                if (shared == lampMaterial && lampInstance != null)
                {
                    renderers[i].sharedMaterial = lampInstance;
                }
                else if (shared == glowMaterial && glowInstance != null)
                {
                    renderers[i].sharedMaterial = glowInstance;
                    renderers[i].enabled = false;
                    glowRenderers.Add(renderers[i]);
                }
            }
        }
    }
}
