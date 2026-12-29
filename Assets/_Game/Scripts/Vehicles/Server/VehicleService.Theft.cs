using System;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What stealing cars needs from the car service: the alarm, an engine without a key, and a car that is off the street for a while.</summary>
    public sealed partial class VehicleService
    {
        /// <summary>Somebody behind the wheel has no key: what they hear, or null for the normal words. Set by the car trade.</summary>
        public static Func<ulong, VehicleEntry, string> NoKeyRule { get; set; }

        /// <summary>Is this car off the street? Then it is not put in the world at the start. Set by the car trade.</summary>
        public static Func<VehicleEntry, bool> AwayRule { get; set; }

        /// <summary>The horn and the lights, for everybody near.</summary>
        public void SoundAlarm(VehicleEntry entry)
        {
            entry.net?.ServerSignal(VehicleSignal.Alarm);
        }

        /// <summary>The engine starts for somebody who just joined the wires.</summary>
        public void StartEngine(VehicleEntry entry, ulong clientId)
        {
            if (entry.net != null)
            {
                TryCabin(entry.net, clientId, CabinAction.Engine, 1);
            }
        }

        /// <summary>Off the street: nobody sees it, but it keeps its owner, plate, key and boot.</summary>
        public void TakeAway(VehicleEntry entry)
        {
            VehicleNet net = entry.net;
            if (net != null && net.IsSpawned)
            {
                Uncouple(entry);
                EjectAll(net);
                Save(entry);
                byNetwork.Remove(net.NetworkObjectId);
                entry.net = null;
                net.NetworkObject.Despawn(true);
            }
            RaiseOwnedChanged(entry.saved.ownerAccountId);
        }

        /// <summary>Puts a car somewhere, locked and empty; one that was off the street is in the world again.</summary>
        public void BringTo(VehicleEntry entry, Vector3 at, float yaw)
        {
            if (entry.net != null && entry.net.IsSpawned)
            {
                EjectAll(entry.net);
                entry.net.ServerPlace(at, yaw);
            }
            entry.saved.x = at.x;
            entry.saved.y = at.y;
            entry.saved.z = at.z;
            entry.saved.yaw = yaw;
            entry.saved.locked = true;
            entry.net?.ServerSetLocked(true);
            if (entry.net == null && IsServerRunning())
            {
                Spawn(entry);
            }
            Save(entry);
            RaiseOwnedChanged(entry.saved.ownerAccountId);
        }
    }
}
