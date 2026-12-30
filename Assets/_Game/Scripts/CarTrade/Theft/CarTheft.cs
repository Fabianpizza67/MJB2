using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>What protects a car, and what happened to it. A car that never had anything has none.</summary>
    public sealed class CarGuard
    {
        public long car;
        public bool alarm;
        public bool immobiliser;
        public bool tracker;

        /// <summary>The last time somebody went for it, and who.</summary>
        public DateTime? lastAt;
        public long lastBy;

        /// <summary>Who drives it without the key (0 = nobody), and since when.</summary>
        public long takenBy;
        public DateTime? takenAt;

        /// <summary>The chop shop has it: it is not in the world until its owner pays this.</summary>
        public bool held;
        public long fee;

        // Not stored.
        public int failures;
        public bool heard;
        public bool told;
        public double trackAt;
    }

    /// <summary>A line of what happened to cars: who may steal what, and how much the chop shop still buys, are counted from these.</summary>
    public sealed class TheftLine
    {
        public long id;
        public DateTime at;
        public string kind;
        public long car;
        public long owner;
        public long thief;
        public long cents;
    }

    /// <summary>
    /// Server only: stealing cars. Break a window, reach in, join the right wires, and hope that the engine starts. Alarms, immobilisers and trackers from the
    /// garage help, a locked garage at home helps more, nothing keeps everybody out. The car always stays the car of its owner: whatever happens to it, they
    /// can get it back. This file: what is stored, and who may go for which car.
    /// </summary>
    public sealed partial class CarTheft
    {
        private const string Tried = "tried";
        private const string Taken = "taken";
        private const string Sold = "chopped";
        private const string Back = "back";
        private const string FoundIt = "found";
        private const int LinesKept = 1000;

        private readonly LifeWorld life;
        private readonly Dictionary<long, CarGuard> guards = new Dictionary<long, CarGuard>();
        private readonly List<TheftLine> lines = new List<TheftLine>();
        private long nextLine = 1;

        // Replaceable for the self-tests.
        public Func<ulong, VehicleEntry> CarNear = LifeAim.CarNear;
        public Func<ulong, VehicleEntry> CarOf = client => VehicleService.Exists && VehicleService.Current.SeatOf(client, out VehicleEntry car) == 0 ? car : null;
        public Func<double> Roll;

        public CarTheft(LifeWorld life, LifeData data)
        {
            this.life = life;
            Roll = life.random.NextDouble;
            foreach (LifeRow r in data.Rows(LifeTables.CarGuards))
            {
                guards[r.Long(0)] = new CarGuard
                {
                    car = r.Long(0), alarm = r.Bool(1), immobiliser = r.Bool(2), tracker = r.Bool(3), lastAt = r.Time(4), lastBy = r.Long(5), takenBy = r.Long(6), takenAt = r.Time(7),
                    held = r.Bool(8), fee = r.Long(9), heard = true
                };
            }
            foreach (LifeRow r in data.Rows(LifeTables.CarThefts))
            {
                nextLine = Math.Max(nextLine, r.Long(0) + 1);
                lines.Add(new TheftLine { id = r.Long(0), at = r.Time(1) ?? DateTime.UtcNow, kind = r.Text(2), car = r.Long(3), owner = r.Long(4), thief = r.Long(5), cents = r.Long(6) });
            }
            lines.Sort((a, b) => a.id.CompareTo(b.id));
            AddBreakMenus();
            AddChopMenus();
        }

        private TheftRules Rules => life.config.theft;

        private VehicleService Cars => life.Cars.Cars();

        /// <summary>Null for a car that nothing was ever done to.</summary>
        public CarGuard Look(long car)
        {
            return guards.TryGetValue(car, out CarGuard guard) ? guard : null;
        }

        private CarGuard Of(long car)
        {
            if (!guards.TryGetValue(car, out CarGuard guard))
            {
                guards[car] = guard = new CarGuard { car = car };
            }
            return guard;
        }

        private static void Write(LifeChange change, CarGuard g)
        {
            change.Write(LifeTables.CarGuards, g.car, g.alarm, g.immobiliser, g.tracker, g.lastAt, g.lastBy, g.takenBy, g.takenAt, g.held, g.fee);
        }

        private void Line(LifeChange change, string kind, VehicleEntry car, long thief, long cents)
        {
            TheftLine line = new TheftLine { id = nextLine++, at = life.Now(), kind = kind, car = car.saved.id, owner = car.saved.ownerAccountId, thief = thief, cents = cents };
            lines.Add(line);
            if (lines.Count > LinesKept)
            {
                lines.RemoveRange(0, 100);
            }
            change.Write(LifeTables.CarThefts, line.id, line.at, kind, line.car, line.owner, thief, cents);
        }

        // ---------------------------------------------------------------- what others ask

        /// <summary>The chop shop has it: nobody can reach it, drive it or sell it.</summary>
        public bool IsAway(long car)
        {
            return guards.TryGetValue(car, out CarGuard g) && g.held;
        }

        public bool IsTaken(long car)
        {
            return guards.TryGetValue(car, out CarGuard g) && g.takenBy != 0;
        }

        /// <summary>Did this person start the car without its key?</summary>
        public bool MayDrive(long person, long car)
        {
            return guards.TryGetValue(car, out CarGuard g) && !g.held && g.takenBy != 0 && g.takenBy == person;
        }

        public bool HasTracker(long car)
        {
            return guards.TryGetValue(car, out CarGuard g) && g.tracker;
        }

        /// <summary>Was this bought at the garage: alarm, immobiliser or tracker?</summary>
        public bool Has(long car, string what)
        {
            CarGuard g = Look(car);
            return g != null && (what == "alarm" ? g.alarm : what == "immobiliser" ? g.immobiliser : g.tracker);
        }

        public void Fit(long car, string what, LifeChange change)
        {
            CarGuard g = Of(car);
            g.alarm |= what == "alarm";
            g.immobiliser |= what == "immobiliser";
            g.tracker |= what == "tracker";
            Write(change, g);
        }

        /// <summary>The car does not exist any more.</summary>
        public void CarGone(long car)
        {
            if (guards.Remove(car))
            {
                life.Store(new LifeChange().Delete(LifeTables.CarGuards, car));
            }
        }

        // ---------------------------------------------------------------- who may go for which car

        private static VehicleModelConfig ModelOf(VehicleEntry car)
        {
            return VehicleConfigStore.Current.Model(car.modelIndex);
        }

        private static float DearOf(VehicleEntry car)
        {
            VehicleModelConfig model = ModelOf(car);
            return TheftRules.Class(model.tier, model.price_cents);
        }

        /// <summary>Why somebody has nothing to look for in this car, or null. The same for breaking in and for the wires.</summary>
        /// <summary>Why nobody may break the windows of this car, or null. A car of somebody who is away is left alone.</summary>
        public string WhyNotHarm(LifePlayer player, VehicleEntry car)
        {
            long owner = car.saved.ownerAccountId;
            return life.IsNewHere(player.owner) ? "You are new here. Look around first." : owner == 0 || owner == player.owner ? null : life.IsNewHere(owner) ? "The owner is new here. Leave it alone."
                : !life.Online(owner) || life.Crime.IsSafe(owner) ? "The owner had enough trouble. Leave it alone." : null;
        }

        public string WhyNot(LifePlayer player, VehicleEntry car)
        {
            long owner = car.saved.ownerAccountId;
            if (owner == 0 || owner == player.owner || Cars.HasKey(player.owner, car.saved.id) || life.Cars.IsTestCar(car) || IsAway(car.saved.id))
            {
                return "There is nothing to break into.";
            }
            if (player.duty.Length > 0)
            {
                return "Not while you are at work.";
            }
            if (life.IsNewHere(player.owner) || life.IsNewHere(owner))
            {
                return life.IsNewHere(player.owner) ? "You are new here. Look around first." : "The owner is new here. Leave it alone.";
            }
            CarGuard g = Look(car.saved.id);
            if (g != null && g.takenBy != 0)
            {
                // Somebody has stolen it already; who comes next can only take it from where it stands.
                return g.takenBy == player.owner ? null : Garage(player, car);
            }
            bool busy = g != null && g.lastBy == player.owner && g.lastAt.HasValue && g.lastAt.Value.AddMinutes(Rules.busy_minutes) > life.Now();
            return Garage(player, car) ?? (busy ? null : Limits(owner, car.saved.id));
        }

        /// <summary>Nobody ever comes back to find everything gone: one car, then a long time nothing, and on most days nothing at all while they are away.</summary>
        private string Limits(long owner, long car)
        {
            bool online = life.Online(owner);
            DateTime since = life.Now().AddHours(online ? -Rules.owner_wait_hours : -Rules.away_wait_hours);
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (lines[i].at > since && lines[i].owner == owner && (lines[i].kind == Tried || lines[i].kind == Taken))
                {
                    return "Somebody was at the cars of this owner before you. The neighbours keep an eye on them now.";
                }
            }
            foreach (CarGuard g in guards.Values)
            {
                if ((g.takenBy != 0 || g.held) && g.car != car && Cars.FindId(g.car)?.saved.ownerAccountId == owner)
                {
                    return "This owner has lost a car already. The neighbours keep an eye on the others now.";
                }
            }
            bool weak = TheftRules.Hash(DutchTime.Day(life.Now()) + "/car/" + car) % 10000 < Rules.away_percent * 100f;
            return online || weak ? null : "The owner is away, this car is safe today";
        }

        /// <summary>A car inside a home is only for who got into that home.</summary>
        private string Garage(LifePlayer player, VehicleEntry car)
        {
            int number = HomeBook.At(life.Cars.CarAt(car));
            Vector3? at = number != 0 ? life.Where(player.client) : null;
            return number == 0 || at.HasValue && HomeBook.At(at.Value) == number ? null : "It stands behind a locked garage door. You would have to get into the house first.";
        }
    }
}
