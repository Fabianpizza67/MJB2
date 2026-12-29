using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>Trucks and trailers that the harbour hires out for one job, and the forklift that stands on the yard for everybody.</summary>
    public sealed partial class HaulWorld
    {
        private const string LifterModel = "yard_lifter";
        private const float LifterWait = 180f;
        private readonly List<HaulRent> done = new List<HaulRent>();

        /// <summary>Something this person hired for a job that is over, and that was not fetched yet: it can go along on the next one.</summary>
        private HaulRent WaitingRent(long owner, Predicate<VehicleModelConfig> fits)
        {
            foreach (HaulRent r in rents.Values)
            {
                VehicleEntry car = r.owner == owner && r.job == 0 ? Vehicle(r.vehicle) : null;
                if (car != null && fits(ModelOf(car)))
                {
                    return r;
                }
            }
            return null;
        }

        private VehicleEntry Hire(HaulJob j, string model, HaulRent old, Vector4 at, long cents, LifeChange change)
        {
            VehicleEntry car = old != null ? Vehicle(old.vehicle) : null;
            if (car == null)
            {
                int index = VehicleConfigStore.Current.ModelIndex(model);
                car = Cars.Create(0, string.Empty, index, VehiclePaints.Default(VehicleConfigStore.Current.Model(index)), new Vector3(at.x, at.y, at.z), at.w, true);
                Cars.GiveKey(car.saved.id, j.owner);
            }
            HaulRent r = new HaulRent { vehicle = car.saved.id, owner = j.owner, job = j.id, paid = cents, since = life.Now() };
            rents[r.vehicle] = r;
            Write(change, r);
            return car;
        }

        /// <summary>What the damage to hired things of a job costs; they are as good as new again. Never more than the deposit.</summary>
        private long HiredDamage(HaulJob j)
        {
            long cents = 0;
            foreach (HaulRent r in rents.Values)
            {
                VehicleEntry car = r.job == j.id ? Vehicle(r.vehicle) : null;
                if (car != null)
                {
                    cents += Cars.RepairCost(car);
                    Cars.RepairAll(car);
                }
            }
            return Math.Min(cents, Math.Min(j.deposit, Rules.rent_damage_most_cents));
        }

        /// <summary>The job is over: the driver can use what they hired for the next one, or it is fetched.</summary>
        private void EndRents(HaulJob j, LifeChange change)
        {
            foreach (HaulRent r in rents.Values)
            {
                if (r.job == j.id)
                {
                    r.job = 0;
                    r.idle = 0f;
                    Write(change, r);
                }
            }
        }

        private void RentSecond()
        {
            HaulRent lifter = null;
            done.Clear();
            foreach (HaulRent r in rents.Values)
            {
                VehicleEntry car = Vehicle(r.vehicle);
                if (car == null)
                {
                    done.Add(r);
                    continue;
                }
                bool empty = !life.Cars.InUse(car);
                r.idle = empty ? r.idle + 1f : 0f;
                if (r.owner == 0)
                {
                    lifter = r;
                    LifterHome(r, car);
                    continue;
                }
                VehicleEntry partner = PartnerOf(car);
                if (r.job == 0 && r.idle >= Rules.rent_wait_minutes * 60f && (partner == null || !life.Cars.InUse(partner)))
                {
                    done.Add(r);
                }
            }
            for (int i = 0; i < done.Count; i++)
            {
                VehicleEntry car = Vehicle(done[i].vehicle);
                rents.Remove(done[i].vehicle);
                life.Store(new LifeChange().Delete(HaulTables.Rents, done[i].vehicle));
                if (car != null)
                {
                    Cars.Remove(car);
                    life.TellOwner(done[i].owner, "The harbour fetched the hired " + (ModelOf(car).IsTrailer ? "trailer " : "truck ") + car.saved.plate + ".");
                }
            }
            if (lifter == null)
            {
                MakeLifter();
            }
        }

        private void MakeLifter()
        {
            int model = VehicleConfigStore.Current.ModelIndex(LifterModel);
            if (model < 0)
            {
                return;
            }
            Vector3 at = TruckYard.Lifter;
            VehicleEntry car = Cars.Create(0, string.Empty, model, VehiclePaints.Default(VehicleConfigStore.Current.Model(model)), new Vector3(at.x, MapLayoutTop, at.y), at.z, false);
            HaulRent r = new HaulRent { vehicle = car.saved.id, since = life.Now() };
            rents[r.vehicle] = r;
            LifeChange change = new LifeChange();
            Write(change, r);
            life.Store(change);
        }

        private const float MapLayoutTop = World.MapLayout.SidewalkTop + 0.05f;

        /// <summary>The forklift is of the yard: left alone it goes back to its place, charged and whole.</summary>
        private void LifterHome(HaulRent r, VehicleEntry car)
        {
            Vector3 home = new Vector3(TruckYard.Lifter.x, MapLayoutTop, TruckYard.Lifter.y);
            Vector3 at = life.Cars.CarAt(car);
            bool away = new Vector2(at.x - home.x, at.z - home.z).magnitude > 6f;
            bool lost = !InYard(at) && !life.Cars.InUse(car);
            if (r.idle < (lost ? 20f : LifterWait) || !away && !car.saved.locked && VehicleService.Room(car, true) < 1f)
            {
                return;
            }
            r.idle = 0f;
            HaulJob holds = jobs.Find(j => j.lifter == car.saved.id);
            if (holds != null)
            {
                holds.lifter = 0;
                holds.busy = 0f;
            }
            Cars.RepairAll(car);
            Cars.Fill(car, true, 1000f);
            if (away)
            {
                Cars.BringTo(car, home, TruckYard.Lifter.z);
            }
            Cars.SetLocked(car, false);
        }
    }
}
