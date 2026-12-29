using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>
    /// Server only: freight jobs from the harbour, hired trucks and trailers, what is in a trailer, the truck licence and the bunk. Everything is decided in
    /// memory on the game thread, and every step (a pallet, the pay, a hired truck) is one stored change with its money, so nothing can exist twice after a
    /// crash. This file: loading, saving, the clock, and what is known about vehicles.
    /// </summary>
    public sealed partial class HaulWorld
    {
        public const int Spot = 1000;
        private const float SaveEvery = 20f;
        private const float StillKmh = 1.2f;

        /// <summary>What a crate of a company weighs in a trailer or truck.</summary>
        private const float CrateKg = 60f;

        private readonly LifeWorld life;
        private readonly List<HaulJob> jobs = new List<HaulJob>();
        private readonly Dictionary<long, HaulRent> rents = new Dictionary<long, HaulRent>();
        private readonly Dictionary<long, long> beds = new Dictionary<long, long>();
        private readonly Dictionary<long, long> resting = new Dictionary<long, long>();
        private long nextJob = 1;
        private long nextLine = 1;
        private float slow;

        // What the world tells about vehicles. Replaceable for the self-tests, which have no network.
        public Func<VehicleEntry, VehicleEntry> PartnerOf = DefaultPartner;
        public Func<VehicleEntry, bool> DoorsOpen = car => car.net == null || car.net.RearOpen;
        public Func<VehicleEntry, ulong, string> OpenDoors = (car, client) => car.net != null && VehicleService.Exists ? VehicleService.Current.BackDoors(car.net, client) : null;
        public Func<VehicleEntry, float> KmhOf = car => car.net != null && car.net.Authority != null ? Mathf.Abs(car.net.Authority.State.SpeedKmh) : 0f;
        public Func<VehicleEntry, ulong> DriverOf = car => car.net != null ? car.net.Driver : ulong.MaxValue;
        public Func<VehicleEntry, float> YawOf = car => car.net != null ? car.net.transform.eulerAngles.y : car.saved.yaw;
        public Func<VehicleEntry, float> HealthOf = DefaultHealth;
        public Func<ulong, long> BunkOf = client => VehicleService.Exists ? VehicleService.Current.BunkOf(client)?.saved.id ?? 0 : 0;
        public Func<ulong, bool> Seated = client => VehicleService.Exists && VehicleService.Current.SeatOf(client, out _) >= 0;

        private HaulRules Rules => life.config.haul;
        private CompanyWorld Companies => life.Companies;
        private VehicleService Cars => life.Cars.Cars();

        public IReadOnlyList<HaulJob> Jobs => jobs;
        public IEnumerable<HaulRent> Rents => rents.Values;

        public HaulWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(HaulTables.Jobs))
            {
                nextJob = Math.Max(nextJob, r.Long(0) + 1);
                HaulCargo cargo = Rules.Cargo(r.Text(3)) ?? Unknown(r.Text(3), r.Int(6), r.Float(7));
                HaulPlace place = HaulPlaces.Find(r.Text(4)) ?? HaulPlaces.All[0];
                jobs.Add(new HaulJob
                {
                    id = r.Long(0), owner = r.Long(1), company = r.Long(2), cargo = cargo, place = place, km = r.Float(5), units = Math.Max(1, r.Int(6)), unitKg = r.Float(7), overload = r.Bool(8),
                    pay = r.Long(9), deposit = r.Long(10), loaded = r.Int(11), delivered = r.Int(12), quality = r.Float(13), secondsLeft = r.Float(14), trailer = r.Long(15), cooling = r.Bool(16),
                    warm = r.Float(17), weighed = r.Bool(18), thief = r.Long(19), stolenAt = r.Time(20), seenAt = r.Time(21) ?? DateTime.UtcNow, takenAt = r.Time(22) ?? DateTime.UtcNow
                });
            }
            foreach (LifeRow r in data.Rows(HaulTables.Rents))
            {
                rents[r.Long(0)] = new HaulRent { vehicle = r.Long(0), owner = r.Long(1), job = r.Long(2), paid = r.Long(3), since = r.Time(4) ?? DateTime.UtcNow };
            }
            foreach (LifeRow r in data.Rows(HaulTables.Beds))
            {
                beds[r.Long(0)] = r.Long(1);
            }
            LoadDays(data);
            LoadThefts(data);
            LoadLicences(data);
            AddBoardMenus();
            AddTrailerMenus();
            AddLicenceMenus();
            life.Cars.LoadOf = WhyBusy;
            Func<long, string> before = Companies.VehicleBusy;
            Companies.VehicleBusy = id => before(id) ?? WhyBusy(id);
        }

        /// <summary>A kind of load that was taken out of the settings while somebody was on the way with it.</summary>
        private static HaulCargo Unknown(string id, int units, float kg)
        {
            return new HaulCargo { id = id, name = "a load", body = "box", look = 1, units = units, unit_kg = kg };
        }

        /// <summary>The server listens to couplings.</summary>
        public void Begin()
        {
            VehicleService.CoupleRule = WhyNotCouple;
            VehicleService.CouplingChanged += OnCoupling;
            VehicleService.Removed += OnVehicleGone;
            VehicleService.HitSomebody += OnHit;
            World.Roads.TrafficEvents.RedLightPassed += OnRed;
        }

        public void End()
        {
            VehicleService.CoupleRule = null;
            VehicleService.CouplingChanged -= OnCoupling;
            VehicleService.Removed -= OnVehicleGone;
            VehicleService.HitSomebody -= OnHit;
            World.Roads.TrafficEvents.RedLightPassed -= OnRed;
        }

        private static void Write(LifeChange change, HaulJob j)
        {
            change.Write(HaulTables.Jobs, j.id, j.owner, j.company, j.cargo.id, j.place.id, Math.Round(j.km, 2), j.units, Math.Round(j.unitKg, 1), j.overload, j.pay, j.deposit, j.loaded, j.delivered,
                Math.Round(j.quality, 2), Math.Round(j.secondsLeft, 1), j.trailer, j.cooling, Math.Round(j.warm, 1), j.weighed, j.thief, j.stolenAt, j.seenAt, j.takenAt);
        }

        private static void Write(LifeChange change, HaulRent r)
        {
            change.Write(HaulTables.Rents, r.vehicle, r.owner, r.job, r.paid, r.since);
        }

        private void Save(HaulJob j)
        {
            LifeChange change = new LifeChange();
            Write(change, j);
            j.saveIn = SaveEvery;
            life.Store(change);
        }

        private void Log(LifeChange change, string kind, HaulJob j, long other, long cents, string detail)
        {
            change.Write(HaulTables.Log, nextLine++, life.Now(), kind, j.id, j.owner, j.company, other, cents, detail.Length > 160 ? detail.Substring(0, 160) : detail);
            LifeWorld.Log("Freight job " + j.id + " of " + life.Person(j.owner).username + ": " + kind + ", " + detail + ".");
        }

        public HaulJob JobOf(long owner)
        {
            return jobs.Find(j => j.owner == owner);
        }

        public HaulJob JobWith(long trailer)
        {
            return trailer != 0 ? jobs.Find(j => j.trailer == trailer) : null;
        }

        public HaulRent RentOf(long vehicle)
        {
            return rents.TryGetValue(vehicle, out HaulRent r) ? r : null;
        }

        private VehicleEntry Vehicle(long id)
        {
            return id != 0 ? Cars?.FindId(id) : null;
        }

        private static VehicleModelConfig ModelOf(VehicleEntry car)
        {
            return VehicleConfigStore.Current.Model(car.modelIndex);
        }

        private static VehicleEntry DefaultPartner(VehicleEntry car)
        {
            VehicleNet other = car.net == null || !car.net.IsSpawned ? null : car.net.Model.IsTrailer ? car.net.Truck : car.net.Trailer;
            return other != null && VehicleService.Exists ? VehicleService.Current.Find(other) : null;
        }

        private static float DefaultHealth(VehicleEntry car)
        {
            float sum = 0f;
            byte[] parts = car.saved.damage;
            for (int i = 0; parts != null && i < parts.Length; i++)
            {
                sum += parts[i];
            }
            return sum;
        }

        /// <summary>Why a truck or trailer cannot be sold or given back now, or null.</summary>
        private string WhyBusy(long vehicle)
        {
            return JobWith(vehicle) != null ? "it is used for a freight job" : rents.ContainsKey(vehicle) ? "it belongs to the harbour" : IsSchool(vehicle) ? "it belongs to the driving school" : null;
        }

        public static bool InYard(Vector3 at)
        {
            return at.x > 865f && at.x < 1035f && at.z > 78f && at.z < 110f;
        }

        // ---------------------------------------------------------------- the clock

        public void Second()
        {
            RestSecond();
            TestSecond();
            if (Cars == null)
            {
                return;
            }
            OfferSecond();
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                JobSecond(jobs[i]);
            }
            RentSecond();
            slow -= 1f;
            if (slow <= 0f)
            {
                slow = 3f;
                WeighAll();
            }
        }

        /// <summary>What everybody sees in and behind the vehicles, and how heavy they drive.</summary>
        private void WeighAll()
        {
            foreach (VehicleEntry car in Cars.Entries)
            {
                VehicleModelConfig model = ModelOf(car);
                if (car.net != null && car.net.IsSpawned && (model.IsTrailer || model.crates > 0 || model.kind == "lifter"))
                {
                    ShowLoad(car);
                }
            }
        }

        private void ShowLoad(VehicleEntry car)
        {
            if (car.net == null || !car.net.IsSpawned)
            {
                return;
            }
            HaulJob lifted = jobs.Find(j => j.lifter == car.saved.id && j.lifter != 0);
            HaulJob j = JobWith(car.saved.id);
            if (lifted != null)
            {
                car.net.ServerSetLoad(lifted.unitKg, (LoadLook)lifted.cargo.look, 1, false);
                return;
            }
            bool full = j != null && j.InTrailer > 0;
            car.net.ServerSetLoad((full ? j.Kg : 0f) + life.Freight.InVehicle(car.saved.id) * CrateKg, full ? (LoadLook)j.cargo.look : LoadLook.None, full ? j.Liquid ? 1 : j.InTrailer : 0,
                j != null && j.cooling && Cold(car));
        }

        private void JobSecond(HaulJob j)
        {
            VehicleEntry trailer = Vehicle(j.trailer);
            DateTime now = life.Now();
            if (trailer == null)
            {
                Close(j, "the trailer is gone", true, 0);
                return;
            }
            ulong client = life.ClientOf(j.owner);
            if (client == ulong.MaxValue)
            {
                if (j.Stolen)
                {
                    BringBack(j, "The trailer is back on the yard: its driver left the city.");
                }
                if (j.seenAt.AddHours(Rules.forget_hours) < now)
                {
                    Close(j, "the driver did not come back", true, 0);
                }
                return;
            }
            LifePlayer player = life.Player(client);
            j.seenAt = now;
            if (!j.Stolen)
            {
                j.secondsLeft -= 1f;
                if (j.secondsLeft < -Rules.late_end_minutes * 60f)
                {
                    Close(j, "far too late", false, 0);
                    return;
                }
            }
            Damage(j, trailer);
            Food(j, trailer);
            Hands(j, player);
            Hose(j, trailer);
            Lifter(j, trailer);
            Receiver(j, trailer);
            Scales(j, trailer);
            if (!jobs.Contains(j))
            {
                return;
            }
            j.saveIn -= 1f;
            if (j.saveIn <= 0f)
            {
                Save(j);
            }
            string text = TextOf(j, trailer, player, out _, out _);
            if (text != j.told)
            {
                j.told = text;
                life.Notify(j.owner, LifeView.Task);
            }
        }

        // ---------------------------------------------------------------- the bunk

        /// <summary>When somebody leaves the city they are out of the truck before anybody can ask where they lay, so that is written down every second.</summary>
        private void RestSecond()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                long car = BunkOf(p.client);
                if (car != 0)
                {
                    resting[p.owner] = car;
                }
                else
                {
                    resting.Remove(p.owner);
                }
            }
        }

        public void Leave(LifePlayer player)
        {
            HaulJob j = JobOf(player.owner);
            if (j != null)
            {
                j.carrying = false;
                j.hose = false;
                j.crane = null;
                j.seenAt = life.Now();
                Save(j);
            }
            choices.Remove(player.owner);
            LeaveTest(player);
            if (resting.TryGetValue(player.owner, out long car) && Cars != null && Cars.HasKey(player.owner, car))
            {
                beds[player.owner] = car;
                life.Store(new LifeChange().Write(HaulTables.Beds, player.owner, car));
            }
            resting.Remove(player.owner);
        }

        /// <summary>Back in the world. The bunk counts once: from now on it is the place where they are.</summary>
        public void Join(LifePlayer player)
        {
            if (!beds.TryGetValue(player.owner, out long id))
            {
                return;
            }
            beds.Remove(player.owner);
            life.Store(new LifeChange().Delete(HaulTables.Beds, player.owner));
            VehicleEntry truck = Vehicle(id);
            if (truck != null && Cars.HasKey(player.owner, id) && life.Blocked(player.client) == null && Cars.WakeInBunk(truck, player.client))
            {
                life.Tell(player.client, "Good morning. You slept in your truck.");
            }
        }

        /// <summary>Off a leaving vehicle: the lists do not point at something that is gone.</summary>
        public void OnVehicleGone(VehicleEntry car)
        {
            if (rents.Remove(car.saved.id))
            {
                life.Store(new LifeChange().Delete(HaulTables.Rents, car.saved.id));
            }
        }
    }
}
