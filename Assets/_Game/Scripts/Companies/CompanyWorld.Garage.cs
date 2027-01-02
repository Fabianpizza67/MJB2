using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>One thing that somebody wants done to a car, and paid for. The money waits apart until it is done.</summary>
    public sealed class CarJob
    {
        public long id;

        /// <summary>The garage, 0 = the garage of the town.</summary>
        public long company;
        public long car;
        public long customer;

        /// <summary>A broken thing as the car service names it ("h5", "glass", "p3"), "w0" and "w1" for new tyres, "t0" to "t6" for a part of the tuning, or "paint".</summary>
        public string kind;

        /// <summary>The step of the tuning, or the number of the colour.</summary>
        public int value;
        public long price;

        /// <summary>When the garage of the town is ready with it.</summary>
        public DateTime due;
        public DateTime until;
    }

    /// <summary>What a garage asks.</summary>
    public sealed class GaragePrices
    {
        public long labour;
        public float repair;
        public float tuning;
        public long tow;
    }

    /// <summary>
    /// Garages. A customer parks near the building and pays for what has to be done; a mechanic at work does every job by hand, with parts from the storage
    /// crates. This file: who is at work, what is wrong with a car, prices, and paying back. Everything is in cents and only moves on the server.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        public const string PaintJob = "paint";
        public const string TownGarageRule = "town_garage_always";

        private readonly Dictionary<long, CarJob> jobs = new Dictionary<long, CarJob>();
        private readonly Dictionary<long, GaragePrices> garagePrices = new Dictionary<long, GaragePrices>();
        private readonly List<CarJob> endingJobs = new List<CarJob>();
        private readonly List<VehicleService.Broken> broken = new List<VehicleService.Broken>();
        private long nextJob = 1;
        private float garageIn;

        private GarageRules Workshop => life.config.garage;
        private VehicleService CarService => life.Cars?.Cars();

        private void AddGarage(LifeData data)
        {
            foreach (LifeRow r in data.Rows(RoadTables.Jobs))
            {
                nextJob = Math.Max(nextJob, r.Long(0) + 1);
                jobs[r.Long(0)] = new CarJob
                {
                    id = r.Long(0), company = r.Long(1), car = r.Long(2), customer = r.Long(3), kind = r.Text(4), value = r.Int(5), price = r.Long(6), due = r.Time(7) ?? DateTime.UtcNow, until = r.Time(8) ?? DateTime.UtcNow
                };
            }
            foreach (LifeRow r in data.Rows(RoadTables.GaragePrices))
            {
                garagePrices[r.Long(0)] = new GaragePrices { labour = r.Long(1), repair = r.Float(2), tuning = r.Float(3), tow = r.Long(4) };
            }
            LoadTows(data);
            life.TownRules.Add(TownGarageRule, "The garage of the town also works while a player mechanic is at work: 1 yes, 0 no", 0d, 1d, () => 0d);
            life.AddMenu("cargarage", AtGarageMenu, GaragePage, GarageAct);
            life.AddMenu("carjobs", AtGarageMenu, CarJobsPage, CarJobsAct);
            life.AddMenu("cartune", AtGarageMenu, TunePage, TuneAct);
            life.AddMenu("cogarage", ForMechanics, MechanicPage, MechanicAct);
            life.AddMenu("carwork", ForMechanics, WorkPage, WorkAct);
            life.AddMenu("cogarageprices", For(Rights.Prices), GaragePricesPage, GaragePricesAct);
            AddTowMenus();
        }

        // ---------------------------------------------------------------- who is at work

        /// <summary>At work now in this garage, and allowed to repair.</summary>
        private static bool IsMechanic(LifePlayer player, Company c)
        {
            return c.Can(Ability.Repairs) && player.duty == c.Duty && c.May(player.owner, Rights.Repair);
        }

        /// <summary>The garage is open and a mechanic is at work.</summary>
        public bool GarageWorks(Company c)
        {
            if (c == null || !c.Can(Ability.Repairs) || c.closed || !IsOpen(c))
            {
                return false;
            }
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (IsMechanic(life.Players[i], c))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A garage of players that works now, or null.</summary>
        public Company WorkingGarage()
        {
            foreach (Company c in companies.Values)
            {
                if (GarageWorks(c))
                {
                    return c;
                }
            }
            return null;
        }

        /// <summary>The garage of the town only helps when no player does, unless the town decided otherwise.</summary>
        public bool TownGarageWorks => WorkingGarage() == null || life.TownRules.On(TownGarageRule);

        /// <summary>Why the garage of the town does nothing now, or null.</summary>
        public string WhyNoTownGarage()
        {
            Company c = TownGarageWorks ? null : WorkingGarage();
            return c == null ? null : "A mechanic is at work at " + c.name + ", " + ShopFloor.Address(c.premises.building) + ". The garage of the town only helps when nobody else does.";
        }

        // ---------------------------------------------------------------- places

        private static IslandBuilding TownGarage => CityPlaces.Named(CityPlaces.Garage);

        private static IslandBuilding GarageOf(Company c)
        {
            return c == null ? TownGarage : c.premises != null ? ShopFloor.Of(c.premises.building) : null;
        }

        /// <summary>A car stands near enough to a garage (null = that of the town) to be worked on.</summary>
        private bool AtGarage(Company c, VehicleEntry car)
        {
            IslandBuilding b = GarageOf(c);
            return b != null && car != null && !life.Cars.Theft.IsAway(car.saved.id) && ShopFloor.Away(b, life.Cars.CarAt(car)) <= Workshop.reach_metres;
        }

        /// <summary>Cars near a garage that this person has a key of.</summary>
        private List<VehicleEntry> CarsAt(Company c, LifePlayer player)
        {
            List<VehicleEntry> found = new List<VehicleEntry>();
            if (CarService != null)
            {
                foreach (VehicleEntry car in CarService.Entries)
                {
                    if (AtGarage(c, car) && CarService.HasKey(player.owner, car.saved.id) && !life.Cars.IsTestCar(car))
                    {
                        found.Add(car);
                    }
                }
            }
            return found;
        }

        private static string About(VehicleEntry car)
        {
            return ModelOf(car).FullName + ", " + car.saved.plate;
        }

        // ---------------------------------------------------------------- what can be done, and what it costs

        public GaragePrices PricesOf(Company c)
        {
            if (c != null && garagePrices.TryGetValue(c.id, out GaragePrices own))
            {
                return own;
            }
            GarageRules g = Workshop;
            return c == null ? new GaragePrices { labour = g.town_labour_cents, repair = g.town_percent, tuning = g.town_percent, tow = g.town_tow_cents }
                : new GaragePrices { labour = g.labour_cents, repair = g.repair_percent, tuning = g.tuning_percent, tow = g.tow_cents };
        }

        /// <summary>The one broken thing of a car with this name, or null when it is whole.</summary>
        private VehicleService.Broken? BrokenThing(VehicleEntry car, string kind)
        {
            VehicleService.BrokenOf(car, broken);
            VehicleService.WornOf(car, broken);
            for (int i = 0; i < broken.Count; i++)
            {
                if (broken[i].kind == kind)
                {
                    return broken[i];
                }
            }
            return null;
        }

        /// <summary>The tuning part of a job, or -1.</summary>
        private static int PartOf(string kind)
        {
            return kind.Length == 2 && kind[0] == 't' && kind[1] >= '0' && kind[1] < '0' + CarTuning.Parts ? kind[1] - '0' : -1;
        }

        private static bool IsRepair(string kind)
        {
            return kind != PaintJob && PartOf(kind) < 0;
        }

        /// <summary>What a job costs at a garage now, or 0 when there is nothing to do.</summary>
        public long JobPrice(Company c, VehicleEntry car, string kind, int value)
        {
            GaragePrices p = PricesOf(c);
            if (IsRepair(kind))
            {
                VehicleService.Broken? b = BrokenThing(car, kind);
                return b.HasValue ? Math.Max(1, CompanyRules.Part(b.Value.cents, p.repair) + p.labour) : 0;
            }
            int part = PartOf(kind);
            long list = kind == PaintJob ? Workshop.paint_cents : value == 0 ? Workshop.remove_cents : Workshop.TuningCents(CarTuningRules.PartIds[part] + "_" + value);
            return Math.Max(1, CompanyRules.Part(list, p.tuning) + p.labour);
        }

        /// <summary>The garage of the town asks a fixed amount for the first job of a car.</summary>
        private long CallOut(Company c, long car)
        {
            return c != null || JobsOn(0, car).Count > 0 ? 0 : life.config.cars.garage_callout_cents;
        }

        /// <summary>Why this cannot be done to a car, or null.</summary>
        private string WhyNoJob(LifePlayer player, VehicleEntry car, string kind, int value)
        {
            if (IsRepair(kind))
            {
                return BrokenThing(car, kind).HasValue ? null : VehicleService.IsTyres(kind) ? "Those tyres are still good." : "That is whole.";
            }
            VehicleModelConfig model = ModelOf(car);
            if (car.saved.ownerAccountId != player.owner)
            {
                return "Only the owner can have that changed.";
            }
            if (!CarTuningRules.CanTune(model))
            {
                return "This car stays as it is.";
            }
            if (kind == PaintJob)
            {
                return value < 0 || value >= VehiclePaints.Count ? "There is no such colour." : value == car.saved.paint ? "It has that colour already." : null;
            }
            int part = PartOf(kind);
            return !CarTuningRules.IsAllowed(model, (TuningPart)part, value) ? "This car cannot have that." : VehicleService.TuningOf(car)[(TuningPart)part] == value ? "It has that already." : null;
        }

        private string JobName(VehicleEntry car, string kind, int value)
        {
            if (kind == PaintJob)
            {
                return "Paint it " + VehiclePaints.Name(value).ToLowerInvariant();
            }
            int part = PartOf(kind);
            if (part >= 0)
            {
                return value == 0 ? "Take off: " + CarTuningRules.PartNames[part].ToLowerInvariant() : "Fit: " + CarTuningRules.NameOf((TuningPart)part, value).ToLowerInvariant();
            }
            if (VehicleService.IsTyres(kind))
            {
                return kind == VehicleService.FrontTyres ? "Fit: new front tyres" : "Fit: new rear tyres";
            }
            VehicleService.Broken? b = BrokenThing(car, kind);
            return "Repair: " + (b.HasValue ? b.Value.name : "something that is whole now");
        }

        /// <summary>What a mechanic needs from the storage for a job. Little damage needs no part.</summary>
        private int PartsFor(VehicleEntry car, string kind, int value, out string item)
        {
            int part = PartOf(kind);
            item = kind == PaintJob ? "paint_can" : part < 0 ? null : part <= 2 ? "body_kit" : part == 3 ? "engine_kit" : part == 4 ? "exhaust" : part == 5 ? "tint_film" : "interior_kit";
            if (item != null)
            {
                return kind == PaintJob ? 2 : value == 0 ? 0 : part == 0 || part == 3 ? value : 1;
            }
            if (kind == VehicleService.GlassRepair)
            {
                item = "car_window";
                int missing = 0;
                for (int i = VehicleParts.Windows; i < VehicleParts.Count; i++)
                {
                    missing += 100 - car.saved.damage[i];
                }
                return Mathf.CeilToInt(missing / 100f);
            }
            if (VehicleService.IsTyres(kind))
            {
                item = "tyre";
                return 2;
            }
            int number = int.Parse(kind.Substring(1));
            if (kind[0] == 'p')
            {
                item = "body_panel";
                return number == VehicleLooseParts.MirrorLeft || number == VehicleLooseParts.MirrorRight ? 1 : 4;
            }
            bool engine = number == VehicleParts.Engine;
            item = engine ? "engine_parts" : number >= VehicleParts.WheelFrontLeft && number <= VehicleParts.WheelRearRight ? "tyre" : number == VehicleParts.Lights ? "lamp_set" : "body_panel";
            int most = 100 - car.saved.damage[number];
            return engine && car.saved.engineBroken ? 8 : most >= Workshop.part_from_points ? 1 : 0;
        }

        // ---------------------------------------------------------------- the list of work

        private static void Write(LifeChange change, CarJob j)
        {
            change.Write(RoadTables.Jobs, j.id, j.company, j.car, j.customer, j.kind, j.value, j.price, j.due, j.until);
        }

        /// <summary>The work that waits for a car at one garage, the oldest first.</summary>
        public List<CarJob> JobsOn(long company, long car)
        {
            List<CarJob> list = new List<CarJob>();
            foreach (CarJob j in jobs.Values)
            {
                if (j.company == company && j.car == car)
                {
                    list.Add(j);
                }
            }
            list.Sort((a, b) => a.id.CompareTo(b.id));
            return list;
        }

        private bool IsOrdered(long car, string kind)
        {
            foreach (CarJob j in jobs.Values)
            {
                if (j.car == car && j.kind == kind)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Money that waits for work.</summary>
        public long MoneyInJobs()
        {
            long sum = 0;
            foreach (CarJob j in jobs.Values)
            {
                sum += j.price;
            }
            foreach (CarTow t in tows.Values)
            {
                sum += t.price;
            }
            return sum;
        }

        /// <summary>The work is not done: the customer has all of the money for it again.</summary>
        private bool PayBack(CarJob j, string why)
        {
            LifeChange change = new LifeChange();
            Ready(Escrow);
            if (!Move(Escrow, MoneyKind.Bank, life.OpenAccount(j.customer), MoneyKind.Bank, j.price, "Garage: money back", change))
            {
                LifeWorld.Log("WARNING: the money of garage job " + j.id + " (" + j.price + " cents) could not go back. The job stays.");
                return false;
            }
            jobs.Remove(j.id);
            change.Delete(RoadTables.Jobs, j.id);
            life.Store(change);
            if (why != null)
            {
                life.TellOwner(j.customer, "Garage: " + why + ". You have " + Money.Format(j.price) + " back.");
            }
            return true;
        }

        private void PayBackAll(Predicate<CarJob> which, string why)
        {
            endingJobs.Clear();
            foreach (CarJob j in jobs.Values)
            {
                if (which(j))
                {
                    endingJobs.Add(j);
                }
            }
            for (int i = 0; i < endingJobs.Count; i++)
            {
                PayBack(endingJobs[i], why);
            }
        }

        /// <summary>The car does not exist any more: nobody pays for work on it.</summary>
        public void CarGone(long car)
        {
            PayBackAll(j => j.car == car, "the car is gone");
            TowsGone(car);
            DealerCarGone(car);
        }

        /// <summary>A company that stops gives back what was paid for work.</summary>
        private void EndGarage(Company c, LifeChange change)
        {
            PayBackAll(j => j.company == c.id, c.name + " has stopped");
            EndTows(c);
            if (garagePrices.Remove(c.id))
            {
                change.Delete(RoadTables.GaragePrices, c.id);
            }
        }

        private void GarageSecond()
        {
            TowSecond();
            garageIn -= 1f;
            if (garageIn > 0f || jobs.Count == 0 || CarService == null)
            {
                return;
            }
            garageIn = 3f;
            endingJobs.Clear();
            endingJobs.AddRange(jobs.Values);
            for (int i = 0; i < endingJobs.Count; i++)
            {
                CarJob j = endingJobs[i];
                VehicleEntry car = CarService.FindId(j.car);
                Company c = j.company != 0 ? Find(j.company) : null;
                string why = car == null ? "the car is gone" : j.company != 0 && (c == null || c.closed || c.premises == null) ? "the garage is closed" : life.Now() >= j.until ? "the work was not done in time"
                    : IsRepair(j.kind) && !BrokenThing(car, j.kind).HasValue ? car.saved.plate + " is repaired already" : !IsRepair(j.kind) && car.saved.ownerAccountId != j.customer ? car.saved.plate + " has another owner" : null;
                if (why != null)
                {
                    PayBack(j, why);
                }
                else if (j.company == 0 && life.Now() >= j.due && AtGarage(null, car) && !life.Cars.InUse(car) && VehicleService.WhyNotYet(car, j.kind) == null)
                {
                    FinishTownJob(j, car);
                }
            }
        }

        /// <summary>The garage of the town did it: the money leaves the city, like for every repair there.</summary>
        private void FinishTownJob(CarJob j, VehicleEntry car)
        {
            string what = JobName(car, j.kind, j.value);
            LifeChange change = new LifeChange();
            Ready(Escrow);
            if (!Move(Escrow, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, j.price, "Garage of the town: " + car.saved.plate, change))
            {
                return;
            }
            jobs.Remove(j.id);
            change.Delete(RoadTables.Jobs, j.id);
            life.Store(change);
            Carry(car, j);
            if (JobsOn(0, j.car).Count == 0)
            {
                life.TellOwner(j.customer, "The garage of the town is ready with " + car.saved.plate + ". The last thing: " + char.ToLowerInvariant(what[0]) + what.Substring(1) + ".");
            }
        }

        /// <summary>What was paid for really happens to the car.</summary>
        private void Carry(VehicleEntry car, CarJob j)
        {
            int part = PartOf(j.kind);
            if (j.kind == PaintJob)
            {
                CarService.SetPaint(car, j.value);
            }
            else if (part >= 0)
            {
                CarService.SetTuning(car, (TuningPart)part, j.value);
            }
            else
            {
                CarService.RepairOne(car, j.kind, 100);
            }
        }
    }
}
