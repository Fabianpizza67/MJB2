using System;
using System.Collections.Generic;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Cars that rolled over: the engine stops and may break, people push the car back by holding the interact key next to it, and a broken
    /// engine waits for a garage. A tow truck can use <see cref="TryUpright"/> and the two events later.
    /// </summary>
    public sealed partial class VehicleService
    {
        /// <summary>Somebody counts as pushing for this long after the last sign of their key.</summary>
        private const float PushSignSeconds = 0.6f;
        public const float PushReach = 3.5f;

        /// <summary>Hooks for the tow truck: a car came to rest on its side or roof, and a car is on its way back onto its wheels (car id, place).</summary>
        public static event Action<long, Vector3> CarOverturned;
        public static event Action<long, Vector3> CarRighted;

        private static readonly List<ulong> StoppedPushing = new List<ulong>();

        /// <summary>The server's notes about one roll.</summary>
        public sealed class RollNotes
        {
            public bool rolling;
            public bool settled;
            public float fastestKmh;
            public float progress;
            /// <summary>Connection to the time of the last sign that they push.</summary>
            public readonly Dictionary<ulong, float> pushing = new Dictionary<ulong, float>();
        }

        /// <summary>Every frame per car.</summary>
        private void WatchRollover(VehicleEntry entry, float impact, float dt)
        {
            VehicleNet net = entry.net;
            VehicleState s = net.Authority.State;
            RollNotes roll = entry.roll;
            if (!s.tumbling)
            {
                if (roll.rolling)
                {
                    if (!roll.settled)
                    {
                        Settle(entry, false);
                    }
                    roll.rolling = false;
                    roll.progress = 0f;
                    roll.pushing.Clear();
                    net.ServerSetPush(0f, 0);
                    Save(entry);
                }
                return;
            }
            if (!roll.rolling)
            {
                roll.rolling = true;
                roll.settled = false;
                roll.fastestKmh = 0f;
                roll.progress = 0f;
            }
            if (!roll.settled)
            {
                roll.fastestKmh = Mathf.Max(roll.fastestKmh, Mathf.Max(s.SpeedKmh, impact * 3.6f));
                if (s.Overturned)
                {
                    Settle(entry, true);
                }
                return;
            }
            if (s.Overturned)
            {
                int people = CountPushing(entry);
                roll.progress = RolloverRules.Push(VehicleConfigStore.Current.rollover, roll.progress, people, dt);
                net.ServerSetPush(roll.progress, people);
                if (roll.progress >= 1f)
                {
                    TryUpright(entry);
                }
            }
        }

        /// <summary>The car came to rest, on its wheels or not: what did the roll do to it?</summary>
        private void Settle(VehicleEntry entry, bool overturned)
        {
            RollNotes roll = entry.roll;
            roll.settled = true;
            bool broke = ApplyRoll(entry, roll.fastestKmh);
            Log(entry.saved.plate + " rolled over at " + roll.fastestKmh.ToString("0") + " km/h" + (broke ? "; the engine broke." : "."));
            VehicleSeats seats = entry.net.Seats;
            for (int i = 0; i < VehicleSeats.Max; i++)
            {
                if (seats[i] == VehicleSeats.Empty)
                {
                    continue;
                }
                if (overturned)
                {
                    PlayerMessages.Send(seats[i], "The car is not on its wheels. Get out and push it back.");
                }
                if (broke)
                {
                    PlayerMessages.Send(seats[i], "The engine broke. Only a garage can repair it.");
                }
            }
            if (overturned)
            {
                CarOverturned?.Invoke(entry.saved.id, entry.net.transform.position);
            }
            Save(entry);
        }

        /// <summary>The damage of one roll. True when it broke the engine. Public for the self-tests.</summary>
        public bool ApplyRoll(VehicleEntry entry, float kmh)
        {
            RolloverConfig config = VehicleConfigStore.Current.rollover;
            byte[] parts = entry.saved.damage;
            bool breaks = !entry.saved.engineBroken && RolloverRules.BreaksEngine(config, kmh, parts[VehicleParts.Engine]);
            float points = RolloverRules.Points(config, kmh);
            Hurt(parts, VehicleParts.Left, points);
            Hurt(parts, VehicleParts.Right, points);
            Hurt(parts, VehicleParts.Windows, points);
            HurtWindows(parts, points, true, true, true, true);
            entry.saved.engineBroken |= breaks;
            AfterRepair(entry);
            return breaks;
        }

        /// <summary>Somebody holds the interact key next to the car. Clients send this a few times a second; it runs out by itself.</summary>
        public void TryPush(VehicleNet net, ulong clientId)
        {
            VehicleEntry entry = Find(net);
            if (entry != null && net.Authority.State.Overturned && MayPush(net, clientId))
            {
                entry.roll.pushing[clientId] = Time.unscaledTime;
            }
        }

        private static bool MayPush(VehicleNet net, ulong clientId)
        {
            return ServerChecks.TryGetPlayer(clientId, out NetworkObject player) && player.GetComponent<PlayerController>().Mount == null
                && !Health.PlayerHealth.IsCollapsed(clientId) && ServerChecks.CanReach(clientId, net.Box, PushReach);
        }

        private static int CountPushing(VehicleEntry entry)
        {
            StoppedPushing.Clear();
            foreach (KeyValuePair<ulong, float> person in entry.roll.pushing)
            {
                if (Time.unscaledTime - person.Value > PushSignSeconds || !MayPush(entry.net, person.Key))
                {
                    StoppedPushing.Add(person.Key);
                }
            }
            for (int i = 0; i < StoppedPushing.Count; i++)
            {
                entry.roll.pushing.Remove(StoppedPushing[i]);
            }
            return entry.roll.pushing.Count;
        }

        /// <summary>Turns a car that lies on its side or roof back onto its wheels. False when it does not lie there.</summary>
        public bool TryUpright(VehicleEntry entry)
        {
            if (entry == null || entry.net == null || !entry.net.Authority.State.Overturned)
            {
                return false;
            }
            entry.net.Authority.Upright();
            entry.net.ServerSetPush(0f, 0);
            Log(entry.saved.plate + " is put back onto its wheels.");
            CarRighted?.Invoke(entry.saved.id, entry.net.transform.position);
            return true;
        }

        /// <summary>
        /// The garage with a car that cannot come by itself: the engine of a car this player has the key of (or owns) is broken. A mechanic
        /// drives to it and repairs it where it stands, for a fee on top. Null when there is no such car.
        /// </summary>
        public string TryMechanic(ulong clientId)
        {
            long person = OwnerIdOf(clientId);
            foreach (VehicleEntry entry in byId.Values)
            {
                if (entry.saved.engineBroken && (entry.saved.ownerAccountId == person || HasKey(person, entry.saved.id)))
                {
                    return Repair(clientId, entry, VehicleConfigStore.Current.economy.mechanic_cents, true);
                }
            }
            return null;
        }

        /// <summary>Where the car touches the ground and which way it points, also when it lies on its roof: people are put beside that.</summary>
        private static Vector3 Footprint(VehicleNet net, out Quaternion heading)
        {
            heading = Quaternion.Euler(0f, net.Authority != null ? net.Authority.State.yaw : net.transform.eulerAngles.y, 0f);
            if (net.Authority == null || !net.Authority.State.tumbling)
            {
                return net.transform.position;
            }
            Physics.SyncTransforms();
            Bounds box = net.Box.bounds;
            return new Vector3(box.center.x, box.min.y, box.center.z);
        }
    }
}
