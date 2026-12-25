using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>One boat as the server knows it. Rented boats have a number below zero and are not stored.</summary>
    public sealed class BoatEntry
    {
        public long id;
        public string model;
        public int paint;
        public long owner;
        public float fuel;
        public BoatPose pose;
        public bool locked;

        /// <summary>On the bottom, until its owner pays to get it back.</summary>
        public bool sunk;
        public long cents;
        public DateTime bought;
        public readonly HashSet<long> keys = new HashSet<long>();
        public BoatCrew crew = BoatCrew.None;
        public BoatNet net;

        /// <summary>Only a boat with an anchor of its own: it does not move until somebody raises it.</summary>
        public bool anchored;
        public BoatPose storedPose;
        public float storedFuel;
        public float stormSeconds;
        public float goneIn = -1f;

        public BoatSpec Spec => BoatSpec.Of(model);
        public bool Rented => id < 0;
        public Vector3 At => new Vector3(pose.x, MapLayout.WaterLevel, pose.z);
    }

    public sealed class BoatRental
    {
        public long owner;
        public BoatEntry boat;
        public string model;
        public long minuteCents;
        public DateTime paidUntil;
        public float awaySeconds;
    }

    /// <summary>
    /// Server only: owned and rented boats, their places in the harbour, keys, petrol, storms and getting a lost boat back. Money and rows are one stored
    /// change. This file: loading, storing, places and what happens every second. Clients only ask.
    /// </summary>
    public sealed partial class BoatWorld
    {
        public const float MarinaReach = 75f;
        private const float DockReach = 6f;
        private const float StoreSeconds = 60f;
        private const float SunkSeconds = 25f;
        private const float StormGrace = 60f;
        private const float RenterAway = 300f;

        private readonly LifeWorld life;
        private readonly Dictionary<long, BoatEntry> boats = new Dictionary<long, BoatEntry>();
        private readonly Dictionary<long, BoatRental> rentals = new Dictionary<long, BoatRental>();
        private readonly List<BoatRental> refunds = new List<BoatRental>();
        private readonly List<BoatEntry> scratch = new List<BoatEntry>();
        private long nextBoat = 1;
        private long nextRented = -1;
        private float storeIn = StoreSeconds;

        // Replaceable for the self-tests.
        public Func<BoatEntry, BoatNet> Spawner = BoatSpawning.Spawn;
        public Func<float> Storm = () => WeatherService.Current != null ? WeatherService.Current.StormBlend : 0f;

        public BoatWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(LifeTables.Boats))
            {
                BoatEntry b = new BoatEntry
                {
                    id = r.Long(0), owner = r.Long(1), model = r.Text(2), paint = Mathf.Clamp(r.Int(3), 0, BoatPaints.Names.Length - 1), fuel = r.Float(4),
                    pose = new BoatPose { x = r.Float(5), z = r.Float(6), yaw = r.Float(7) }, locked = r.Bool(8), sunk = r.Bool(9), cents = r.Long(10), bought = r.Time(11) ?? DateTime.UtcNow
                };
                nextBoat = Math.Max(nextBoat, b.id + 1);
                if (b.Spec == null)
                {
                    LifeWorld.Log("WARNING: boat " + b.id + " has an unknown model \"" + b.model + "\" and stays away.");
                    continue;
                }
                b.storedPose = b.pose;
                b.storedFuel = b.fuel;
                boats.Add(b.id, b);
            }
            foreach (LifeRow r in data.Rows(LifeTables.BoatKeys))
            {
                if (boats.TryGetValue(r.Long(0), out BoatEntry b))
                {
                    b.keys.Add(r.Long(1));
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.BoatRentals))
            {
                // The server stopped during a rental: what was paid for the time after it goes back.
                refunds.Add(new BoatRental { owner = r.Long(0), model = r.Text(1), minuteCents = r.Long(2), paidUntil = r.Time(3) ?? DateTime.UtcNow });
            }
            LoadBeds(data);
            AddMenus();
        }

        private WaterRules Rules => life.config.water;

        public IEnumerable<BoatEntry> All => boats.Values;

        public BoatEntry Find(long id)
        {
            return boats.TryGetValue(id, out BoatEntry b) ? b : null;
        }

        public BoatRental RentalOf(long owner)
        {
            return rentals.TryGetValue(owner, out BoatRental r) ? r : null;
        }

        public List<BoatEntry> OwnedBy(long owner)
        {
            List<BoatEntry> mine = new List<BoatEntry>();
            foreach (BoatEntry b in boats.Values)
            {
                if (!b.Rented && b.owner == owner)
                {
                    mine.Add(b);
                }
            }
            return mine;
        }

        // ---------------------------------------------------------------- places

        private static float Flat(Vector3 a, float x, float z)
        {
            return new Vector2(a.x - x, a.z - z).magnitude;
        }

        /// <summary>The dock a boat lies at, or -1.</summary>
        public static int DockAt(BoatPose pose, float reach)
        {
            float[] d = CoastData.Current.docks;
            int best = -1;
            float near = reach;
            for (int i = 0; i + 5 <= d.Length; i += 5)
            {
                float far = new Vector2(d[i] - pose.x, d[i + 1] - pose.z).magnitude;
                if (far < near)
                {
                    near = far;
                    best = i;
                }
            }
            return best;
        }

        public static bool Moored(BoatEntry b)
        {
            return DockAt(b.pose, 1.5f) >= 0;
        }

        private bool DockFree(int dock, BoatEntry except)
        {
            float[] d = CoastData.Current.docks;
            foreach (BoatEntry b in boats.Values)
            {
                if (b != except && !b.sunk && Flat(b.At, d[dock], d[dock + 1]) < 4f)
                {
                    return false;
                }
            }
            return true;
        }

        private static BoatPose DockPose(int dock)
        {
            float[] d = CoastData.Current.docks;
            return new BoatPose { x = d[dock], z = d[dock + 1], yaw = d[dock + 2] };
        }

        /// <summary>A free place in the marina. Small boats take the small places first.</summary>
        public bool FreeBerth(BoatSpec spec, BoatEntry except, out BoatPose pose)
        {
            float[] d = CoastData.Current.docks;
            int found = -1;
            for (int i = 0; i + 5 <= d.Length; i += 5)
            {
                if (d[i + 4] > 0.5f && d[i + 3] >= spec.length && (found < 0 || d[i + 3] < d[found + 3]) && DockFree(i, except))
                {
                    found = i;
                }
            }
            pose = found >= 0 ? DockPose(found) : default;
            return found >= 0;
        }

        public static bool AtMarina(BoatEntry b)
        {
            NearMarina(b.At, out float far);
            return far <= MarinaReach;
        }

        private static void NearMarina(Vector3 at, out float far)
        {
            far = Flat(at, BoatPlaces.Marina.x, BoatPlaces.Marina.z);
        }

        // ---------------------------------------------------------------- storing

        private void Write(LifeChange change, BoatEntry b)
        {
            if (b.Rented)
            {
                return;
            }
            b.storedPose = b.pose;
            b.storedFuel = b.fuel;
            change.Write(LifeTables.Boats, b.id, b.owner, b.model, b.paint, b.fuel, b.pose.x, b.pose.z, b.pose.yaw, b.locked, b.sunk, b.cents, b.bought);
        }

        private void Store(BoatEntry b)
        {
            if (!b.Rented)
            {
                LifeChange change = new LifeChange();
                Write(change, b);
                life.Store(change);
            }
        }

        private static bool Move(string from, string to, long cents, string reason, LifeChange change)
        {
            return CompanyWorld.Move(from, MoneyKind.Bank, to, MoneyKind.Bank, cents, reason, change);
        }

        private string Pay(LifePlayer player, long cents, string reason, LifeChange change)
        {
            return life.Companies.PlayerPays(player, cents, player.payCash, WalletAccounts.External, reason, change, out _);
        }

        // ---------------------------------------------------------------- every second

        public void Second()
        {
            PayRefunds();
            RentSecond();
            float storm = Storm();
            scratch.Clear();
            scratch.AddRange(boats.Values);
            for (int i = 0; i < scratch.Count; i++)
            {
                BoatEntry b = scratch[i];
                if (b.sunk)
                {
                    if ((b.net != null || b.Rented) && (b.goneIn -= 1f) <= 0f)
                    {
                        Gone(b);
                    }
                    continue;
                }
                if (b.net == null)
                {
                    b.net = Spawner(b);
                }
                InStorm(b, storm);
            }
            storeIn -= 1f;
            if (storeIn <= 0f)
            {
                storeIn = StoreSeconds;
                StoreMoved();
            }
        }

        public void StoreMoved()
        {
            LifeChange change = new LifeChange();
            foreach (BoatEntry b in boats.Values)
            {
                bool moved = Mathf.Abs(b.pose.x - b.storedPose.x) + Mathf.Abs(b.pose.z - b.storedPose.z) > 0.5f || Mathf.Abs(b.fuel - b.storedFuel) > 0.2f;
                if (!b.Rented && moved)
                {
                    Write(change, b);
                }
            }
            life.Store(change);
        }

        /// <summary>Small boats on the open sea in a storm: a warning, a minute to get away, and then every second a chance to go over.</summary>
        private void InStorm(BoatEntry b, float storm)
        {
            bool danger = b.Spec.capsizes && storm > 0.6f && b.crew.Count > 0 && !Moored(b) && SeaWaves.Room(b.pose.x, b.pose.z) > 0.7f && CoastData.SeaDepth(b.pose.x, b.pose.z) > 2f;
            if (!danger)
            {
                b.stormSeconds = 0f;
                return;
            }
            if (b.stormSeconds == 0f)
            {
                TellAboard(b, "The waves are too high for this boat! Go back to the harbour, or it goes over.");
            }
            b.stormSeconds += 1f;
            if (b.stormSeconds > StormGrace && life.random.NextDouble() < Rules.capsize_percent_per_minute / 6000f)
            {
                Capsize(b);
            }
        }

        public void Capsize(BoatEntry b)
        {
            TellAboard(b, "The boat went over! Swim to the shore.");
            if (b.net != null)
            {
                b.net.ServerCapsize();
            }
            EmptyBoat(b, true);
            b.sunk = true;
            b.goneIn = SunkSeconds;
            LifeWorld.Log("The " + b.model + " of " + life.Person(b.owner).username + " capsized.");
            if (b.Rented)
            {
                life.TellOwner(b.owner, "Your rented boat is lost. The rental has ended.");
                EndRental(RentalOf(b.owner), false, true);
            }
            else
            {
                life.TellOwner(b.owner, "Your " + b.Spec.name.ToLowerInvariant() + " sank. The tow service on your phone can bring it back.");
                Store(b);
            }
        }

        private void TellAboard(BoatEntry b, string text)
        {
            for (int i = 0; i < BoatCrew.Max; i++)
            {
                if (b.crew[i] != BoatCrew.Empty)
                {
                    life.Tell(b.crew[i], text);
                }
            }
        }

        private void Gone(BoatEntry b)
        {
            if (b.net != null)
            {
                if (b.net.IsSpawned)
                {
                    b.net.NetworkObject.Despawn(true);
                }
                b.net = null;
            }
            if (b.Rented)
            {
                boats.Remove(b.id);
            }
        }

        public void Leave(LifePlayer player)
        {
            KeepBed(player);
            Exit(player.client, true);
        }

        public void FillTask(LifePlayer player, TaskView view)
        {
            BoatEntry b = AboardOf(player.client, out int seat);
            string line = null;
            if (b != null && seat == 0 && b.Spec.UsesFuel)
            {
                line = "Fuel: " + b.fuel.ToString("0") + " of " + b.Spec.fuelLitres.ToString("0") + " L" + (b.fuel <= 0f ? ". Paddle back to the harbour." : string.Empty);
            }
            BoatRental r = RentalOf(player.owner);
            if (r != null)
            {
                int minutes = Mathf.Max(0, Mathf.CeilToInt((float)(r.paidUntil - life.Now()).TotalMinutes));
                line = (line != null ? line + "\n" : string.Empty) + "Rented boat: paid for " + minutes + " more minute(s), then " + Money.Format(r.minuteCents) + " a minute. Bring it back to the marina.";
            }
            if (line != null)
            {
                view.text += (view.text.Length > 0 ? "\n" : string.Empty) + line;
            }
        }
    }
}
