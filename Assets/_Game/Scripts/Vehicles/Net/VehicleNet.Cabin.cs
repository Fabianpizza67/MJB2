using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The buttons inside a car: who asks, what everybody sees, and what the running engine and the cruise control change for the driver.</summary>
    public sealed partial class VehicleNet
    {
        private const float StartWaitSeconds = 1.5f;
        /// <summary>First sit down, then start.</summary>
        private const float AutoStartDelay = 0.6f;

        private readonly NetworkVariable<VehicleCabin> cabin = new NetworkVariable<VehicleCabin>();
        private readonly CruiseControl cruise = new CruiseControl();
        private float nextAutoStart;
        private bool cruiseLetGo;

        /// <summary>Engine, windows, wipers, belts, radio and cruise control as the server decided them.</summary>
        public VehicleCabin Cabin => cabin.Value;

        public bool EngineOn => cabin.Value.EngineOn;

        /// <summary>What the simulation may do: without a running engine there is no power, everything else stays the same.</summary>
        private VehicleCondition ConditionNow
        {
            get
            {
                VehicleCondition now = status.Value.Condition;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (TestAutopilot)
                {
                    return now;
                }
#endif
                if (!cabin.Value.EngineOn)
                {
                    now.power = 0f;
                }
                return now;
            }
        }

        private void OnCabinChanged(VehicleCabin before, VehicleCabin after)
        {
            if (before.EngineOn != after.EngineOn)
            {
                RefreshTuning(false);
            }
            if (!after.CruiseOn || !before.CruiseOn || before.cruiseKmh != after.cruiseKmh)
            {
                cruiseLetGo = false;
                if (!after.CruiseOn)
                {
                    cruise.Reset();
                }
            }
        }

        /// <summary>Somebody in the car pressed a button. The server checks the seat, the key and the rules.</summary>
        public void RequestCabin(CabinAction action, int value = 0)
        {
            if (IsSpawned && HasLocalPlayer)
            {
                CabinRpc((byte)action, (byte)Mathf.Clamp(value, 0, 255));
            }
        }

        [Rpc(SendTo.Server)]
        private void CabinRpc(byte action, byte value, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            if (action >= (byte)CabinAction.Count)
            {
                RpcGuard.Invalid(sender, "car button");
                return;
            }
            Tell(sender, VehicleService.Current.TryCabin(this, sender, (CabinAction)action, value));
        }

        public void ServerSetCabin(VehicleCabin value)
        {
            if (IsServer && !cabin.Value.Equals(value))
            {
                cabin.Value = value;
            }
        }

        /// <summary>The driver's own computer: the engine that starts by itself (a setting) and the foot of the cruise control.</summary>
        private void AssistDriver(ref DrivingInput input)
        {
            VehicleCabin now = cabin.Value;
            bool wantsStart = VehicleClientSettings.AutoStart && autoStartFor != seats.Value.Driver + 1;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Automatic tests drive off without pressing buttons first.
            wantsStart |= !float.IsNaN(TestThrottle) && !TestKeepEngine;
#endif
            if (now.EngineOn)
            {
                autoStartFor = seats.Value.Driver + 1;
            }
            else if (wantsStart && Time.unscaledTime >= nextAutoStart)
            {
                nextAutoStart = Time.unscaledTime + StartWaitSeconds;
                autoStartFor = seats.Value.Driver + 1;
                CabinRpc((byte)CabinAction.Engine, 1);
            }
            if (!now.CruiseOn)
            {
                return;
            }
            if (input.brake > 0.05f || input.handbrake)
            {
                // Let go at once; the server comes to the same conclusion a moment later.
                cruiseLetGo = true;
            }
            if (!cruiseLetGo)
            {
                input.throttle = Mathf.Max(input.throttle, cruise.Throttle(now.cruiseKmh, Shown.speed, Time.deltaTime));
            }
        }

        /// <summary>The driver (connection + 1) the engine was started for by itself: once per time behind the wheel.</summary>
        private ulong autoStartFor;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Tests that check the start button itself do not want the engine to start for them.</summary>
        public static bool TestKeepEngine { get; set; }
#endif
    }
}
