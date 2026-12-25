using System;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>How it ends: found by the police, driven by its owner, or brought back for a fee. And how an owner finds out.</summary>
    public sealed partial class CarTheft
    {
        private const double TrackSeconds = 60d;

        /// <summary>What the police know about a car of this person, for their app.</summary>
        public void OwnRow(LifePlayer player, VehicleEntry car, MenuPage page)
        {
            CarGuard g = Look(car.saved.id);
            if (g == null || g.takenBy == 0 && !g.held)
            {
                if (g != null && g.lastAt.HasValue && !life.IsStolen(car.saved.id))
                {
                    page.Line(car.saved.plate + " stands at " + LifeWorld.PlaceName(life.Cars.CarAt(car)) + ".");
                }
                return;
            }
            long fee = FeeOf(car, g);
            string no = WhyNotBack(car, g);
            if (no != null)
            {
                page.Line(car.saved.plate + ": " + no);
                return;
            }
            page.Button("Have " + car.saved.plate + " brought back, " + Money.Format(fee), "back " + car.saved.id + " " + fee, true);
        }

        private long FeeOf(VehicleEntry car, CarGuard g)
        {
            return g.held ? g.fee : Rules.BackCents(life.Cars.ValueOf(car));
        }

        /// <summary>Why the police cannot bring it yet, or null. In the end they always can.</summary>
        private string WhyNotBack(VehicleEntry car, CarGuard g)
        {
            if (g.held)
            {
                return null;
            }
            DateTime? since = life.StolenSince(car.saved.id);
            if (!since.HasValue)
            {
                return "report it stolen first, then the police look for it.";
            }
            bool driven = life.Cars.InUse(car);
            DateTime from = since.Value.AddMinutes(driven ? Rules.back_driven_minutes : Rules.back_minutes);
            return from > life.Now() ? "the police are looking for it. They can bring it back from " + DutchTime.FromUtc(from).ToString("H:mm") + "." : null;
        }

        /// <summary>The owner pays the town, and the car stands in the car park near the dealer again. The money and the car are one stored change.</summary>
        public string BringBack(LifePlayer player, string arg)
        {
            string[] parts = arg.Split(' ');
            VehicleEntry car = parts.Length == 2 && long.TryParse(parts[0], out long id) ? Cars?.FindId(id) : null;
            CarGuard g = car != null && car.saved.ownerAccountId == player.owner ? Look(car.saved.id) : null;
            if (g == null || g.takenBy == 0 && !g.held || !long.TryParse(parts[1], out long seen))
            {
                return "That car is not away.";
            }
            string no = WhyNotBack(car, g);
            if (no != null)
            {
                return "Not yet: " + no;
            }
            long fee = FeeOf(car, g);
            if (fee != seen)
            {
                return "It costs " + Money.Format(fee) + " now. Have another look.";
            }
            if (!life.Cars.PlaceFor(car, out Vector4 bay))
            {
                return "There is no free parking place now. Try again soon.";
            }
            LifeChange change = new LifeChange();
            no = life.Cars.PayTown(player, fee, "stolen car", "Stolen car brought back: " + car.saved.plate, change);
            if (no != null)
            {
                return no;
            }
            long thief = g.takenBy;
            Clear(g);
            Write(change, g);
            Line(change, Back, car, thief, fee);
            life.Store(change);
            life.SetStolen(car.saved.id, false, 0);
            Cars.BringTo(car, new Vector3(bay.x, bay.y, bay.z), bay.w);
            LifeWorld.Log(life.Person(player.owner).username + " paid " + fee + " cents to get " + car.saved.plate + " back.");
            return car.saved.plate + " stands in " + LifeWorld.PlaceName(new Vector3(bay.x, 0f, bay.z)) + ", locked. Drive carefully.";
        }

        public bool IsBeside(LifePlayer player, VehicleEntry car)
        {
            Vector3? at = life.Where(player.client);
            return at.HasValue && (at.Value - life.Cars.CarAt(car)).sqrMagnitude < 15f * 15f;
        }

        private static void Clear(CarGuard g)
        {
            // Whoever took it has to begin again, and then the limits count.
            g.lastBy = 0;
            g.takenBy = 0;
            g.takenAt = null;
            g.held = false;
            g.fee = 0;
            g.failures = 0;
            g.heard = false;
            g.told = false;
        }

        /// <summary>The theft is over because the car is where it belongs, or somebody closed the report.</summary>
        public void Ended(long car)
        {
            CarGuard g = Look(car);
            if (g == null || g.takenBy == 0 || g.held)
            {
                return;
            }
            Clear(g);
            LifeChange change = new LifeChange();
            Write(change, g);
            life.Store(change);
        }

        /// <summary>The police have it: it is locked where it stands and the owner hears where. No fee: they only have to fetch it.</summary>
        public void Found(VehicleEntry car)
        {
            CarGuard g = Look(car.saved.id);
            if (g != null && g.held || !life.IsStolen(car.saved.id) && !IsTaken(car.saved.id))
            {
                return;
            }
            LifeChange change = new LifeChange();
            Line(change, FoundIt, car, g != null ? g.takenBy : 0, 0);
            life.Store(change);
            life.SetStolen(car.saved.id, false, 0);
            Ended(car.saved.id);
            Cars.SetLocked(car, true);
            life.TellOwner(car.saved.ownerAccountId, "The police found your car " + car.saved.plate + ": " + LifeWorld.PlaceName(life.Cars.CarAt(car)) + ". The Police app shows where.");
        }

        /// <summary>Every second: owners who do not know yet, and trackers that tell the police where a reported car is.</summary>
        public void Second()
        {
            foreach (CarGuard g in guards.Values)
            {
                if (g.takenBy == 0 && !g.held)
                {
                    continue;
                }
                VehicleEntry car = Cars?.FindId(g.car);
                if (car == null)
                {
                    continue;
                }
                bool tracked = g.tracker && !g.held;
                if (!g.told && life.Online(car.saved.ownerAccountId) && (g.heard || tracked || !g.takenAt.HasValue || g.takenAt.Value.AddSeconds(Rules.notice_seconds) <= life.Now()))
                {
                    g.told = true;
                    life.TellOwner(car.saved.ownerAccountId, "Your " + ModelOf(car).FullName + " " + car.saved.plate + " is stolen! "
                        + (life.IsStolen(g.car) || g.held ? "The Police app on your phone helps you to get it back." : "Report it in the Police app on your phone."));
                }
                if (tracked && life.IsStolen(g.car) && life.Clock() >= g.trackAt)
                {
                    g.trackAt = life.Clock() + TrackSeconds;
                    Vector3 at = life.Cars.CarAt(car);
                    life.TownRadio("Tracker of stolen car " + car.saved.plate + ": " + LifeWorld.PlaceName(at) + ".");
                    life.Town?.LookFor(at, g.takenBy);
                }
            }
        }
    }
}
