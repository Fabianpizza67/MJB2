using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.World
{
    /// <summary>
    /// The one weather state of the world. The server decides whether it rains and runs the wetness; both go to
    /// every client through server-written NetworkVariables, and clients only glide their local wetness towards
    /// the synced value. Offline (not spawned) it runs locally. Debug: the DebugToggleRain action (F8) toggles
    /// rain on the host; clients cannot change the weather.
    /// </summary>
    public class WeatherState : NetworkBehaviour, IWeatherService
    {
        /// <summary>The server sends wetness again after it moved this much (and always at 0 and 1).</summary>
        public const float SyncStep = 0.01f;

        [SerializeField] private InputActionAsset controls;

        private readonly NetworkVariable<bool> raining = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> syncedWetness = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private InputAction toggleAction;
        private bool localRaining;
        private float wetness;

        public static WeatherState Instance { get; private set; }

        public bool IsRaining => IsSpawned ? raining.Value : localRaining;
        public float Wetness => wetness;
        public WeatherKind State => WeatherRules.StateFor(IsRaining, wetness);
        public bool CanControl => !IsSpawned || IsServer;

        /// <summary>The value last sent by the server (what a client steers towards).</summary>
        public float SyncedWetness => syncedWetness.Value;

        /// <summary>The raining flag as synced over the network.</summary>
        public bool SyncedRaining => raining.Value;

        /// <summary>Server, before the network starts: continues the saved weather.</summary>
        public void ServerRestore(bool rain, float savedWetness)
        {
            localRaining = rain;
            wetness = Mathf.Clamp01(savedWetness);
        }

        private void Awake()
        {
            Instance = this;
            WeatherService.Current = this;
            if (controls != null)
            {
                toggleAction = controls.FindAction("System/DebugToggleRain", false);
            }
        }

        private void OnEnable()
        {
            if (toggleAction != null && Debug.isDebugBuild)
            {
                toggleAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (toggleAction != null)
            {
                toggleAction.Disable();
            }
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            if (ReferenceEquals(WeatherService.Current, this))
            {
                WeatherService.Current = null;
            }
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                raining.Value = localRaining;
                syncedWetness.Value = wetness;
            }
            else
            {
                wetness = syncedWetness.Value;
            }
        }

        private void Update()
        {
            if (toggleAction != null && Debug.isDebugBuild && toggleAction.WasPressedThisFrame())
            {
                if (!SetRaining(!IsRaining))
                {
                    Debug.Log("Only the host can change the weather.");
                }
            }
            Advance(Time.deltaTime);
        }

        /// <summary>Moves the weather on by <paramref name="seconds"/>. Public so self-tests can fast-forward.</summary>
        public void Advance(float seconds)
        {
            if (CanControl)
            {
                wetness = WeatherRules.Step(wetness, IsRaining, seconds);
                if (IsSpawned)
                {
                    float sent = syncedWetness.Value;
                    bool atEnd = (wetness <= 0f || wetness >= 1f) && sent != wetness;
                    if (atEnd || Mathf.Abs(wetness - sent) >= SyncStep)
                    {
                        syncedWetness.Value = wetness;
                    }
                }
                return;
            }

            // Client: follow the server smoothly between updates, a little faster than the server itself moves.
            float rate = (raining.Value ? 1f / WeatherRules.RiseSeconds : 1f / WeatherRules.DrySeconds) * 2f;
            wetness = Mathf.MoveTowards(wetness, syncedWetness.Value, rate * seconds);
        }

        public bool SetRaining(bool value)
        {
            if (!CanControl)
            {
                return false;
            }
            if (IsSpawned)
            {
                raining.Value = value;
            }
            localRaining = value;
            return true;
        }
    }
}
