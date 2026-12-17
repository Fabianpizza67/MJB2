using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Getting in and out, lamps, the lock and the handling level. Clients only ask; <see cref="VehicleService"/> on the server checks
    /// distance, the lock, keys and free seats and answers with a message when something is refused.
    /// </summary>
    public sealed partial class VehicleNet
    {
        // ---------------------------------------------------------------- requests from the local player

        /// <summary>E on the car: get in at the nearest free seat (no pop-up; a locked car refuses).</summary>
        public void RequestEnter()
        {
            if (IsSpawned)
            {
                EnterRpc((byte)VehicleClientSettings.HandlingLevel);
            }
        }

        public void RequestExit()
        {
            if (IsSpawned)
            {
                ExitRpc();
            }
        }

        public void RequestToggleLock()
        {
            if (IsSpawned)
            {
                LockRpc();
            }
        }

        /// <summary>The local player picked another handling level in the settings while driving.</summary>
        public void RequestHandling(int level)
        {
            if (IsSpawned && IsLocalDriver)
            {
                HandlingRpc((byte)Mathf.Clamp(level, VehicleConfig.MinLevel, VehicleConfig.MaxLevel));
            }
        }

        // ---------------------------------------------------------------- server

        [Rpc(SendTo.Server)]
        private void EnterRpc(byte level, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            Tell(sender, VehicleService.Current.TryEnter(this, sender, level));
        }

        [Rpc(SendTo.Server)]
        private void ExitRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            Tell(sender, VehicleService.Current.TryExit(this, sender, false));
        }

        [Rpc(SendTo.Server)]
        private void LockRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            Tell(sender, VehicleService.Current.TryToggleLock(this, sender));
        }

        [Rpc(SendTo.Server)]
        private void LampsRpc(ushort wanted, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != Driver || !RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            if ((wanted & ~VehicleLamps.All) != 0)
            {
                RpcGuard.Invalid(sender, "lamps");
                return;
            }
            // Hazards and indicators work without power; the rest needs a working electric system (the lights part).
            if (status.Value.Part(VehicleParts.Lights) == 0)
            {
                wanted &= VehicleLamps.Horn | VehicleLamps.Hazards | VehicleLamps.IndicatorLeft | VehicleLamps.IndicatorRight;
            }
            lamps.Value = wanted;
        }

        [Rpc(SendTo.Server)]
        private void HandlingRpc(byte level, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != Driver || !RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            VehicleService.Current.SetDriverLevel(this, level);
        }

        private static void Tell(ulong clientId, string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                PlayerMessages.Send(clientId, text);
            }
        }

        // ---------------------------------------------------------------- server state changes (VehicleService calls these)

        public void ServerSetSeats(VehicleSeats value)
        {
            if (IsServer)
            {
                seats.Value = value;
                ApplySeats(value);
            }
        }

        public void ServerSetLocked(bool value)
        {
            if (IsServer)
            {
                locked.Value = value;
            }
        }

        public void ServerSetStatus(VehicleStatus value)
        {
            if (IsServer && !status.Value.Equals(value))
            {
                status.Value = value;
                RefreshTuning(false);
            }
        }

        public void ServerSetPaint(int value)
        {
            if (IsServer)
            {
                paint.Value = (byte)Mathf.Clamp(value, 0, 255);
            }
        }

        public void ServerSetPlate(string value)
        {
            if (IsServer)
            {
                plate.Value = new Unity.Collections.FixedString32Bytes(value ?? string.Empty);
            }
        }

        public void ServerSetLamps(ushort value)
        {
            if (IsServer)
            {
                lamps.Value = value;
            }
        }
    }
}
