using System.Collections.Generic;
using CityGame.Life;
using CityGame.Player.Movement;
using CityGame.Rides;
using CityGame.World;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>Getting on and off, the lock, rental rides, and riding off on a bike that belongs to somebody else.</summary>
    public sealed partial class BikeWorld
    {
        private const float GetOffSpeed = 4.5f;

        private static void Seats(BikeEntry b, ulong rider, ulong friend)
        {
            bool newRider = b.rider != rider;
            bool newFriend = b.friend != friend;
            b.rider = rider;
            b.friend = friend;
            if (b.net == null)
            {
                return;
            }
            if (newRider)
            {
                b.net.ServerRider(0, rider);
            }
            if (newFriend)
            {
                b.net.ServerRider(1, friend);
            }
        }

        /// <summary>Null when it worked and there is nothing to say. The caller has checked that the player is close.</summary>
        public string Enter(ulong client, BikeEntry b)
        {
            LifePlayer player = life.Player(client);
            string no = life.Blocked(client);
            if (player == null || b == null || b.place != BikePlace.Out || no != null)
            {
                return no ?? "Not now.";
            }
            if (RiddenBy(client) != null)
            {
                return null;
            }
            if (player.crate || player.parcel)
            {
                return "Your hands are full.";
            }
            if (b.Ridden)
            {
                if (b.friend != RideNet.Nobody)
                {
                    return "There is no free place.";
                }
                Seats(b, b.rider, client);
                return "Hold on tight!";
            }
            if (b.Rental)
            {
                no = Rent(player, b);
                if (no != null)
                {
                    return no;
                }
            }
            else if (b.owner != player.owner)
            {
                if (b.locked)
                {
                    return "The bike is locked.";
                }
                b.takenFrom = b.at;
                b.theftNoted = false;
            }
            else
            {
                Back(b);
            }
            Seats(b, client, RideNet.Nobody);
            life.Notify(player.owner, LifeView.Task);
return null;
        }

        /// <summary>The owner has their bike back: the lock opens and a report is closed.</summary>
        private void Back(BikeEntry b)
        {
            bool was = b.stolen.HasValue;
            b.stolen = null;
            SetLock(b, false);
            if (was)
            {
                life.TellOwner(b.owner, "You have your bike back. The report is closed.");
            }
            Store(b);
        }

        private string Rent(LifePlayer player, BikeEntry b)
        {
            if (b.renter == player.owner)
            {
                return null;
            }
            if (b.renter != 0)
            {
                return "Somebody else rents this bike.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player, Rules.rent_cents, "Rental bike", change);
            if (no != null)
            {
                return no;
            }
            foreach (BikeEntry other in bikes.Values)
            {
                if (other.Rental && other.renter == player.owner && other != b)
                {
                    // One at a time: the one that was left somewhere goes back.
                    EndRent(other);
                    break;
                }
            }
            b.renter = player.owner;
            SetLock(b, true);
            life.Store(change);
            return null;
        }

        /// <summary>The rental bike goes to a rack: the one it stands in, or else its own.</summary>
        private void EndRent(BikeEntry b)
        {
            b.renter = 0;
            b.alone = 0f;
            SetLock(b, false);
            if (!FreeSlot(b.at, 0.4f, b, out _, out _) || b.at.y < MapLayout.WaterLevel)
            {
                PutInRack(b, BikePlaces.Racks[b.rack].at);
            }
        }

        public string Exit(ulong client, bool force)
        {
            BikeEntry b = RiddenBy(client);
            if (b == null)
            {
                return null;
            }
            if (!force && b.net != null && Mathf.Abs(b.net.Now.speed) > GetOffSpeed)
            {
                return "Slow down first.";
            }
            if (b.friend == client)
            {
                Beside(b, client, 1);
                Seats(b, b.rider, RideNet.Nobody);
                return null;
            }
            ulong friend = b.friend;
            if (friend != RideNet.Nobody)
            {
                Beside(b, friend, 1);
            }
            bool racked = Park(b);
            // Moved out first, then the seat is free.
            Beside(b, client, 0);
            Seats(b, RideNet.Nobody, RideNet.Nobody);
            Store(b);
            LifePlayer player = life.Player(client);
            if (player != null)
            {
                life.Notify(player.owner, LifeView.Task);
            }
            if (b.Rental)
            {
                if (racked)
                {
                    EndRent(b);
                    return "Thank you for riding with us!";
                }
                return "The bike waits " + Mathf.CeilToInt(Rules.rent_wait_minutes) + " minutes for you. Your ride ends at a bike rack.";
            }
            return player != null && b.owner == player.owner ? "Do not forget the lock, or somebody rides off with it." : null;
        }

        /// <summary>The bike stands still where it is, or in the rack next to it. True in a rack.</summary>
        private bool Park(BikeEntry b)
        {
            if (FreeSlot(b.at, RackReach, b, out int rack, out Vector3 slot) && Mathf.Abs(b.at.y - slot.y) < 1f)
            {
                Put(b, slot, BikePlaces.Racks[rack].yaw);
                return true;
            }
            Put(b, b.at, b.yaw);
            return false;
        }

        private void Beside(BikeEntry b, ulong client, int place)
        {
            Quaternion turn = Quaternion.Euler(0f, b.yaw, 0f);
            Vector3 spot = b.at + Vector3.up * 0.05f;
            if (b.at.y < MapLayout.WaterLevel)
            {
                spot.y = MapLayout.WaterLevel - SwimRules.FloatDepth;
                life.PutBeside(client, spot + turn * new Vector3(place == 0 ? -0.6f : 0.6f, 0f, 0f));
                return;
            }
            for (int i = 0; i < 6; i++)
            {
                // Left, right, and behind; the friend the other way around. Bikes stop nobody, so on top of it is fine too.
                float side = (i + place) % 2 == 0 ? -0.65f : 0.65f;
                if (StandSpots.Stand(b.at + turn * new Vector3(side, 0f, -0.45f * (i / 2)), out Vector3 free))
                {
                    spot = free;
                    break;
                }
            }
            life.PutBeside(client, spot);
        }

        private void Empty(BikeEntry b, string text)
        {
            ulong rider = b.rider;
            ulong friend = b.friend;
            if (friend != RideNet.Nobody)
            {
                Exit(friend, true);
                life.Tell(friend, text);
            }
            if (rider != RideNet.Nobody)
            {
                Exit(rider, true);
                life.Tell(rider, text);
            }
        }

        /// <summary>A car drove into them.</summary>
        public void Knock(BikeEntry b)
        {
            Empty(b, "Ouch! You fell off the bike. Nothing broken.");
        }

        /// <summary>Every bike with somebody on it that is in the world.</summary>
        public void FindRidden(List<BikeEntry> into)
        {
            into.Clear();
            foreach (BikeEntry b in bikes.Values)
            {
                if (b.Ridden && b.net != null)
                {
                    into.Add(b);
                }
            }
        }

        /// <summary>Somebody rides in this strip of the road: so far to both sides, and in front of and behind a point.</summary>
        public bool RiddenIn(Vector3 at, float yaw, float side, float along)
        {
            foreach (BikeEntry b in bikes.Values)
            {
                if (b.Ridden)
                {
                    Vector3 p = Quaternion.Euler(0f, -yaw, 0f) * (b.at - at);
                    if (Mathf.Abs(p.x) < side && Mathf.Abs(p.z) < along)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Parked bikes in front of a bus are put at the side of the road.</summary>
        public void ClearWay(Vector3 at, float yaw, float side, float ahead, float to)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            foreach (BikeEntry b in bikes.Values)
            {
                if (b.Ridden || b.place != BikePlace.Out || (b.at - at).sqrMagnitude > ahead * ahead)
                {
                    continue;
                }
                Vector3 p = Quaternion.Inverse(turn) * (b.at - at);
                Vector3 aside = at + turn * new Vector3(to, p.y, p.z);
                if (Mathf.Abs(p.x) < side && p.z > 4f && StandSpots.Floor(aside, 1f, 1.5f, out float ground))
                {
                    aside.y = ground;
                    Put(b, aside, b.yaw);
                    Store(b);
                }
            }
        }

        // ---------------------------------------------------------------- the lock and theft

        private static void SetLock(BikeEntry b, bool on)
        {
            b.locked = on;
            if (b.net != null)
            {
                b.net.ServerLock(on);
            }
        }

        public string ToggleLock(ulong client, BikeEntry b)
        {
            LifePlayer player = life.Player(client);
            if (player == null || b == null || b.place != BikePlace.Out)
            {
                return null;
            }
            if (b.Rental || b.owner != player.owner)
            {
                return b.Rental ? "Rental bikes lock themselves." : "You do not have the key of this bike.";
            }
            if (b.Ridden)
            {
                return b.rider == client ? "Get off first, then lock it." : "Somebody is riding your bike!";
            }
            SetLock(b, !b.locked);
            Store(b);
            return b.locked ? "Locked. Nobody can ride off with it." : "The lock is open.";
        }

        private void WatchTheft(BikeEntry b)
        {
            LifePlayer rider = life.Player(b.rider);
            if (b.Rental || b.theftNoted || rider == null || rider.owner == b.owner || Flat(b.at, b.takenFrom) < Rules.theft_metres)
            {
                return;
            }
            b.theftNoted = true;
            // The town only hears of it when the owner reports it; the log of the admins has it at once.
            life.NoteBikeTheft(b.at, rider.owner, b.owner, FrameText(b.id));
            life.Tell(b.rider, "This is not your bike. The owner can report it as stolen.");
        }
    }

    /// <summary>Server: puts a bike into the world, on the ground.</summary>
    public static class BikeSpawning
    {
        public static BikeNet Spawn(BikeEntry entry, int rentCents)
        {
            Unity.Netcode.NetworkManager manager = Unity.Netcode.NetworkManager.Singleton;
            GameObject prefab = manager != null && manager.IsServer && manager.IsListening ? Resources.Load<GameObject>(BikeNet.PrefabResource) : null;
            if (prefab == null)
            {
                return null;
            }
            if (StandSpots.Floor(entry.at, 0.6f, 1.2f, out float ground))
            {
                entry.at.y = ground;
            }
            BikeNet net = Object.Instantiate(prefab).GetComponent<BikeNet>();
            net.Prepare(entry, rentCents);
            net.NetworkObject.Spawn(true);
            return net;
        }
    }
}
