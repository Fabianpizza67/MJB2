using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World;
using UnityEngine;

namespace CityGame.Bikes
{
    public enum BikePlace : byte
    {
        Out = 0,
        Shed = 1,

        /// <summary>In the water, until its owner pays to get it back.</summary>
        Lost = 2
    }

    /// <summary>One bike as the server knows it. Rental bikes have a number below zero and are not stored.</summary>
    public sealed class BikeEntry
    {
        public long id;
        public string model;
        public int paint;
        public long owner;
        public Vector3 at;
        public float yaw;
        public bool locked;
        public BikePlace place;
        public long cents;
        public DateTime bought;

        /// <summary>Reported stolen by its owner, or null.</summary>
        public DateTime? stolen;
        public BikeNet net;
        public ulong rider = Rides.RideNet.Nobody;
        public ulong friend = Rides.RideNet.Nobody;

        /// <summary>Who rides off on it without being allowed, from where.</summary>
        public Vector3 takenFrom;
        public bool theftNoted;

        // Rental bikes only.
        public int rack;
        public long renter;
        public float alone;

        public BikeSpec Spec => BikeSpec.Of(model);
        public bool Rental => id < 0;
        public bool Ridden => rider != Rides.RideNet.Nobody;
    }

    /// <summary>
    /// Server only: owned and rented bikes, racks, sheds, theft and getting a lost bike back. Money and rows are one stored change. This file: loading,
    /// storing, places and what happens every second. Clients only ask.
    /// </summary>
    public sealed partial class BikeWorld
    {
        public const float RackReach = 3f;
        private const int FirstFrame = 10000;

        private readonly LifeWorld life;
        private readonly Dictionary<long, BikeEntry> bikes = new Dictionary<long, BikeEntry>();
        private readonly List<BikeEntry> scratch = new List<BikeEntry>();
        private long nextBike = 1;
        private bool stocked;

        // Replaceable for the self-tests.
        public Func<BikeEntry, int, BikeNet> Spawner = BikeSpawning.Spawn;

        public BikeWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(LifeTables.Bikes))
            {
                BikeEntry b = new BikeEntry
                {
                    id = r.Long(0), owner = r.Long(1), model = r.Text(2), paint = Mathf.Clamp(r.Int(3), 0, BikePaints.Names.Length - 1), at = new Vector3(r.Float(4), r.Float(5), r.Float(6)), yaw = r.Float(7),
                    locked = r.Bool(8), place = (BikePlace)Mathf.Clamp(r.Int(9), 0, 2), cents = r.Long(10), bought = r.Time(11) ?? DateTime.UtcNow, stolen = r.Time(12)
                };
                nextBike = Math.Max(nextBike, b.id + 1);
                if (b.Spec == null || b.model == BikeSpec.Rental)
                {
                    LifeWorld.Log("WARNING: bike " + b.id + " has an unknown model \"" + b.model + "\" and stays away.");
                    continue;
                }
                bikes.Add(b.id, b);
            }
            AddMenus();
        }

        private BikeRules Rules => life.config.bikes;

        public IEnumerable<BikeEntry> All => bikes.Values;

        public BikeEntry Find(long id)
        {
            return bikes.TryGetValue(id, out BikeEntry b) ? b : null;
        }

        public List<BikeEntry> OwnedBy(long owner)
        {
            List<BikeEntry> mine = new List<BikeEntry>();
            foreach (BikeEntry b in bikes.Values)
            {
                if (!b.Rental && b.owner == owner)
                {
                    mine.Add(b);
                }
            }
            return mine;
        }

        public BikeEntry RiddenBy(ulong client)
        {
            foreach (BikeEntry b in bikes.Values)
            {
                if (b.rider == client || b.friend == client)
                {
                    return b;
                }
            }
            return null;
        }

        /// <summary>The number that is stamped in the frame.</summary>
        public static string FrameText(long id)
        {
            return id < 0 ? "R" + (-id).ToString("00", CultureInfo.InvariantCulture) : "CG" + (FirstFrame + id).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A bike by its frame number, with or without the letters.</summary>
        public BikeEntry FindFrame(string text)
        {
            string t = (text ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty).ToUpperInvariant();
            t = t.StartsWith("CG", StringComparison.Ordinal) ? t.Substring(2) : t;
            return long.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out long number) && number > FirstFrame ? Find(number - FirstFrame) : null;
        }

        public static string Describe(BikeEntry b)
        {
            return BikePaints.Names[b.paint].ToLowerInvariant() + " " + b.Spec.name.ToLowerInvariant();
        }

        // ---------------------------------------------------------------- racks

        private static float Flat(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        private bool SlotFree(Vector3 slot, BikeEntry except)
        {
            foreach (BikeEntry b in bikes.Values)
            {
                if (b != except && b.place == BikePlace.Out && Flat(b.at, slot) < BikePlaces.SlotWidth * 0.8f)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>The nearest free place in a rack within reach, or false.</summary>
        public bool FreeSlot(Vector3 near, float reach, BikeEntry except, out int rack, out Vector3 slot)
        {
            rack = -1;
            slot = Vector3.zero;
            float best = reach;
            for (int i = 0; i < BikePlaces.Racks.Length; i++)
            {
                for (int s = 0; s < BikePlaces.Slots; s++)
                {
                    Vector3 at = BikePlaces.Racks[i].Slot(s);
                    float far = Flat(near, at);
                    if (far < best && SlotFree(at, except))
                    {
                        best = far;
                        rack = i;
                        slot = at;
                    }
                }
            }
            return rack >= 0;
        }

        private static void Put(BikeEntry b, Vector3 at, float yaw)
        {
            b.at = at;
            b.yaw = yaw;
            if (b.net != null)
            {
                b.net.ServerPlace(Rides.RideState.At(at, yaw));
            }
        }

        /// <summary>In the world at once, not at the next round of <see cref="Second"/>: somebody is standing there waiting for it.</summary>
        private void Appear(BikeEntry b)
        {
            if (b.place == BikePlace.Out && b.net == null)
            {
                b.net = Spawner(b, Rules.rent_cents);
            }
        }

        /// <summary>Into the nearest rack with a free place, wherever that is.</summary>
        private bool PutInRack(BikeEntry b, Vector3 near)
        {
            if (!FreeSlot(near, float.MaxValue, b, out int rack, out Vector3 slot))
            {
                return false;
            }
            Put(b, slot, BikePlaces.Racks[rack].yaw);
            b.place = BikePlace.Out;
            return true;
        }

        private void Stock()
        {
            stocked = true;
            long number = -1;
            for (int i = 0; i < BikePlaces.Racks.Length; i++)
            {
                for (int n = 0; n < BikePlaces.Racks[i].rentals; n++, number--)
                {
                    BikeEntry b = new BikeEntry { id = number, model = BikeSpec.Rental, rack = i };
                    if (PutInRack(b, BikePlaces.Racks[i].Slot(n)))
                    {
                        bikes.Add(b.id, b);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- storing

        private static void Write(LifeChange change, BikeEntry b)
        {
            if (!b.Rental)
            {
                change.Write(LifeTables.Bikes, b.id, b.owner, b.model, b.paint, b.at.x, b.at.y, b.at.z, b.yaw, b.locked, (int)b.place, b.cents, b.bought, b.stolen);
            }
        }

        private void Store(BikeEntry b)
        {
            if (!b.Rental)
            {
                LifeChange change = new LifeChange();
                Write(change, b);
                life.Store(change);
            }
        }

        private string Pay(LifePlayer player, long cents, string reason, LifeChange change)
        {
            return life.Companies.PlayerPays(player, cents, player.payCash, WalletAccounts.External, reason, change, out _);
        }

        // ---------------------------------------------------------------- every second

        public void Second()
        {
            if (!stocked)
            {
                Stock();
            }
            scratch.Clear();
            scratch.AddRange(bikes.Values);
            for (int i = 0; i < scratch.Count; i++)
            {
                BikeEntry b = scratch[i];
                if (b.place != BikePlace.Out)
                {
                    continue;
                }
                Appear(b);
                if (b.at.y < MapLayout.WaterLevel - 0.25f)
                {
                    Sink(b);
                    continue;
                }
                if (b.Ridden)
                {
                    b.alone = 0f;
                    WatchTheft(b);
                }
                else if (b.renter != 0 && (b.alone += 1f) > Rules.rent_wait_minutes * 60f)
                {
                    long renter = b.renter;
                    EndRent(b);
                    life.TellOwner(renter, "Your rental bike went back to its rack.");
                }
            }
        }

        /// <summary>In the water: everybody swims, and the bike is gone until it is fetched.</summary>
        private void Sink(BikeEntry b)
        {
            Empty(b, "The bike sank! Swim to the shore.");
            if (b.Rental)
            {
                EndRent(b);
                return;
            }
            b.place = BikePlace.Lost;
            Gone(b);
            Store(b);
            life.TellOwner(b.owner, "Your " + b.Spec.name.ToLowerInvariant() + " lies in the water. The tow service on your phone can bring it back.");
        }

        private static void Gone(BikeEntry b)
        {
            if (b.net != null && b.net.IsSpawned)
            {
                b.net.NetworkObject.Despawn(true);
            }
            b.net = null;
        }

        public void Leave(LifePlayer player)
        {
            Exit(player.client, true);
        }

        public void FillTask(LifePlayer player, TaskView view)
        {
            BikeEntry b = RiddenBy(player.client);
            if (b != null && b.Rental && b.rider == player.client)
            {
                view.text += (view.text.Length > 0 ? "\n" : string.Empty) + "Rental bike: leave it at any bike rack.";
            }
        }
    }
}
