using System;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What a brand's phone app can do from anywhere (find, lock, pre-heat) and opening the car when its owner walks up to it.</summary>
    public sealed partial class VehicleService
    {
        public const float FindWaitSeconds = 5f;
        public const float HeatSeconds = 60f;
        private const float AutoUnlockSeconds = 0.25f;

        private float nextAutoUnlock;

        /// <summary>An owner (account id, or a session id in host mode) got a car or lost one.</summary>
        public static event Action<long> OwnedChanged;

        private static void RaiseOwnedChanged(long ownerId)
        {
            if (ownerId != 0)
            {
                OwnedChanged?.Invoke(ownerId);
            }
        }

        public VehicleEntry FindId(long id)
        {
            return byId.TryGetValue(id, out VehicleEntry entry) ? entry : null;
        }

        /// <summary>Flashes the lights and sounds the horn once. False when it just did.</summary>
        public bool TryFind(VehicleEntry entry)
        {
            if (entry.net == null || Time.unscaledTime < entry.nextFind)
            {
                return false;
            }
            entry.nextFind = Time.unscaledTime + FindWaitSeconds;
            entry.net.ServerSignal(VehicleSignal.Find);
            return true;
        }

        public static bool IsHeating(VehicleEntry entry)
        {
            return Time.unscaledTime < entry.heatUntil;
        }

        /// <summary>Pre-heating is only for show: there is no climate in the game.</summary>
        public void SetHeating(VehicleEntry entry, bool on)
        {
            bool was = IsHeating(entry);
            entry.heatUntil = on ? Time.unscaledTime + HeatSeconds : 0f;
            if (on && !was && entry.net != null)
            {
                entry.net.ServerSignal(VehicleSignal.Heat);
            }
        }

        public void SetAutoUnlock(VehicleEntry entry, bool on)
        {
            if (entry.saved.autoUnlock == on)
            {
                return;
            }
            entry.saved.autoUnlock = on;
            entry.ownerNear = false;
            Save(entry);
        }

        /// <summary>Every frame on the server; looks a few times per second at the cars that have it on.</summary>
        public void Tick()
        {
            TickSlides(Time.unscaledDeltaTime);
            WatchTraffic();
            if (Time.unscaledTime < nextAutoUnlock)
            {
                return;
            }
            nextAutoUnlock = Time.unscaledTime + AutoUnlockSeconds;
            foreach (VehicleEntry entry in byId.Values)
            {
                if (entry.saved.autoUnlock && entry.net != null && entry.net.IsSpawned)
                {
                    AutoUnlock(entry, OwnerDistance(entry));
                }
            }
        }

        public void AutoUnlock(VehicleEntry entry, float distance)
        {
            bool occupied = entry.net != null && entry.net.Seats.Count > 0;
            AutoUnlockAction action = AutoUnlockRules.Decide(entry.saved.locked, occupied, distance, entry.ownerNear, out entry.ownerNear);
            if (action != AutoUnlockAction.None)
            {
                SetLocked(entry, action == AutoUnlockAction.Lock);
            }
        }

        /// <summary>From the owner to the side of the car over the ground, or infinity when the owner is not here.</summary>
        private static float OwnerDistance(VehicleEntry entry)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null)
            {
                return float.PositiveInfinity;
            }
            for (int i = 0; i < manager.ConnectedClientsIds.Count; i++)
            {
                ulong clientId = manager.ConnectedClientsIds[i];
                if (OwnerIdOf(clientId) != entry.saved.ownerAccountId)
                {
                    continue;
                }
                NetworkObject player = PlayerRegistry.Get(clientId);
                if (player == null)
                {
                    return float.PositiveInfinity;
                }
                Vector3 local = entry.net.transform.InverseTransformPoint(player.transform.position);
                Vector3 half = entry.net.Box.size * 0.5f;
                float dx = Mathf.Max(0f, Mathf.Abs(local.x) - half.x);
                float dz = Mathf.Max(0f, Mathf.Abs(local.z) - half.z);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }
            return float.PositiveInfinity;
        }
    }
}
