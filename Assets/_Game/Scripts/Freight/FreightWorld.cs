using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// Server only: crates with goods, orders between companies, deliveries and the trade with the harbour. Everything is decided in memory on the game
    /// thread; every step is one stored change of goods and money together. This file: loading, saving, the clock and vehicles.
    /// </summary>
    public sealed partial class FreightWorld
    {
        private const float BackReach = 2.6f;
        private const float StoreReach = 4.5f;
        public const string CourierRule = "courier_start";
        public const string HarbourRule = "harbour_buys";

        private readonly LifeWorld life;
        private readonly Dictionary<long, Crate> crates = new Dictionary<long, Crate>();
        private readonly Dictionary<long, FreightOrder> orders = new Dictionary<long, FreightOrder>();
        private readonly Dictionary<long, float> health = new Dictionary<long, float>();
        private long nextCrate = 1;
        private long nextOrder = 1;
        private float slow;

        /// <summary>A crate stands somewhere else now, or is gone (null).</summary>
        public event Action<long, Crate> CrateChanged;

        // Replaceable for the self-tests.
        public Func<LifePlayer, CargoSpace?> SpaceNear;
        public Func<long, Vector3?> VehicleAt;
        public Func<long, float> VehicleHealth;
        public Func<long, bool> Licence;

        private FreightRules Rules => life.config.freight;
        private CompanyWorld Companies => life.Companies;

        public IEnumerable<Crate> Crates => crates.Values;
        public IEnumerable<FreightOrder> Orders => orders.Values;

        public FreightWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            SpaceNear = DefaultSpace;
            VehicleAt = id => VehicleService.Exists && VehicleService.Current.FindId(id) != null ? VehicleService.PlaceOf(VehicleService.Current.FindId(id)) : (Vector3?)null;
            VehicleHealth = DefaultHealth;
            Licence = owner => life.Cars.HasLicence(owner);
            foreach (LifeRow r in data.Rows(FreightTables.Crates))
            {
                nextCrate = Math.Max(nextCrate, r.Long(0) + 1);
                if (Items.Find(r.Text(2)) == null || r.Int(3) <= 0)
                {
                    continue;
                }
                Crate c = new Crate
                {
                    id = r.Long(0), company = r.Long(1), item = r.Text(2), amount = r.Int(3), mark = r.Int(4), place = (CratePlace)r.Int(5), holder = r.Long(6),
                    at = new Vector3(r.Float(7), r.Float(8), r.Float(9)), yaw = r.Float(10), freight = r.Long(11), made = r.Time(12) ?? DateTime.UtcNow
                };
                if (c.place == CratePlace.Carried)
                {
                    // The server stopped while somebody carried it: it stands where they were.
                    c.place = CratePlace.Ground;
                    c.holder = 0;
                }
                crates[c.id] = c;
            }
            foreach (LifeRow r in data.Rows(FreightTables.Freights))
            {
                nextOrder = Math.Max(nextOrder, r.Long(0) + 1);
                orders[r.Long(0)] = new FreightOrder
                {
                    id = r.Long(0), seller = r.Long(1), buyer = r.Long(2), item = r.Text(3), amount = r.Int(4), unit = r.Long(5), state = (FreightState)r.Int(6), way = (FreightWay)r.Int(7),
                    carrier = r.Long(8), driver = r.Long(9), fee = r.Long(10), guarantee = r.Long(11), packed = r.Int(12), arrived = r.Int(13), lost = r.Int(14), mark = r.Int(15),
                    made = r.Time(16) ?? DateTime.UtcNow, due = r.Time(17) ?? DateTime.UtcNow
                };
            }
            life.TownRules.Add(CourierRule, "What the courier of the town asks to start with, in cents", 0d, 1000000d, () => Rules.courier_start_cents);
            life.TownRules.Add(HarbourRule, "How much the harbour buys a day, in percent of the normal number", 0d, 1000d, () => 100d);
            MoreTime();
            LoadTrade(data);
            AddCrateMenus();
            AddOrderMenus();
            AddRideMenus();
            AddHarbourMenus();
        }

        private static void Write(LifeChange change, Crate c)
        {
            change.Write(FreightTables.Crates, c.id, c.company, c.item, c.amount, c.mark, (int)c.place, c.holder, Math.Round(c.at.x, 2), Math.Round(c.at.y, 2), Math.Round(c.at.z, 2),
                Math.Round(c.yaw, 1), c.freight, c.made);
        }

        private static void Write(LifeChange change, FreightOrder f)
        {
            change.Write(FreightTables.Freights, f.id, f.seller, f.buyer, f.item, f.amount, f.unit, (int)f.state, (int)f.way, f.carrier, f.driver, f.fee, f.guarantee, f.packed, f.arrived,
                f.lost, f.mark, f.made, f.due);
        }

        private void Remove(LifeChange change, Crate c)
        {
            crates.Remove(c.id);
            change.Delete(FreightTables.Crates, c.id);
            CrateChanged?.Invoke(c.id, null);
        }

        public Crate Find(long id)
        {
            return crates.TryGetValue(id, out Crate c) ? c : null;
        }

        public FreightOrder Order(long id)
        {
            return orders.TryGetValue(id, out FreightOrder f) ? f : null;
        }

        /// <summary>What somebody has in their arms, or null.</summary>
        public Crate CarriedBy(long owner)
        {
            foreach (Crate c in crates.Values)
            {
                if (c.place == CratePlace.Carried && c.holder == owner)
                {
                    return c;
                }
            }
            return null;
        }

        public int InVehicle(long vehicle)
        {
            int n = 0;
            foreach (Crate c in crates.Values)
            {
                n += c.place == CratePlace.Vehicle && c.holder == vehicle ? 1 : 0;
            }
            return n;
        }

        // ---------------------------------------------------------------- the clock

        public void Second()
        {
            CarrySecond();
            slow -= 1f;
            if (slow > 0f)
            {
                HitSecond();
                return;
            }
            slow = 5f;
            HitSecond();
            GroundTidy();
            OrdersTick();
        }

        /// <summary>A vehicle that is taken away leaves its crates on the road.</summary>
        public void OnVehicleGone(VehicleEntry entry)
        {
            VehicleGone(entry.saved.id, VehicleService.PlaceOf(entry));
        }

        public void VehicleGone(long vehicle, Vector3 at)
        {
            LifeChange change = new LifeChange();
            foreach (Crate c in crates.Values)
            {
                if (c.place == CratePlace.Vehicle && c.holder == vehicle)
                {
                    c.place = CratePlace.Ground;
                    c.holder = 0;
                    c.at = at + new Vector3(0.6f * (c.id % 3 - 1), 0f, 0.6f * (c.id % 2));
                    c.made = life.Now();
                    Write(change, c);
                    CrateChanged?.Invoke(c.id, c);
                }
            }
            health.Remove(vehicle);
            life.Store(change);
        }

        private static float DefaultHealth(long vehicle)
        {
            VehicleEntry e = VehicleService.Exists ? VehicleService.Current.FindId(vehicle) : null;
            float sum = 0f;
            for (int i = 0; e != null && e.saved.damage != null && i < e.saved.damage.Length; i++)
            {
                sum += e.saved.damage[i];
            }
            return sum;
        }

        private readonly List<long> loaded = new List<long>();
        private readonly List<Crate> broken = new List<Crate>();

        /// <summary>A hard hit since the last second can break crates in that vehicle.</summary>
        private void HitSecond()
        {
            loaded.Clear();
            foreach (Crate c in crates.Values)
            {
                if (c.place == CratePlace.Vehicle && !loaded.Contains(c.holder))
                {
                    loaded.Add(c.holder);
                }
            }
            for (int i = 0; i < loaded.Count; i++)
            {
                float now = VehicleHealth(loaded[i]);
                bool hit = health.TryGetValue(loaded[i], out float before) && before - now >= Rules.break_damage;
                health[loaded[i]] = now;
                if (hit)
                {
                    Hit(loaded[i]);
                }
            }
        }

        public void Hit(long vehicle)
        {
            broken.Clear();
            foreach (Crate c in crates.Values)
            {
                if (c.place == CratePlace.Vehicle && c.holder == vehicle && OwnerOf(c) == 0 && life.random.NextDouble() * 100d < Rules.break_percent)
                {
                    broken.Add(c);
                }
            }
            for (int i = 0; i < broken.Count; i++)
            {
                Break(broken[i]);
            }
        }

        private static CargoSpace? Nothing => null;

        private CargoSpace? DefaultSpace(LifePlayer player)
        {
            Vector3? here = life.Where(player.client);
            if (!here.HasValue || !VehicleService.Exists)
            {
                return Nothing;
            }
            VehicleService cars = VehicleService.Current;
            VehicleEntry best = null;
            float nearest = BackReach * BackReach;
            foreach (VehicleEntry e in cars.Entries)
            {
                if (e.net == null)
                {
                    continue;
                }
                VehicleModelConfig m = VehicleConfigStore.Current.Model(e.modelIndex);
                Vector3 back = e.net.transform.position - e.net.transform.forward * (m.length * 0.5f + 0.5f);
                float d = (back - here.Value).sqrMagnitude;
                if (d < nearest)
                {
                    nearest = d;
                    best = e;
                }
            }
            if (best == null)
            {
                return Nothing;
            }
            VehicleModelConfig model = VehicleConfigStore.Current.Model(best.modelIndex);
            bool key = cars.HasKey(player.owner, best.saved.id) || life.HasCarKey(player.owner, best) == true;
            return new CargoSpace
            {
                vehicle = best.saved.id, name = model.FullName + " " + best.saved.plate, open = key || !best.saved.locked, hasKey = key,
                room = model.crates > 0 ? model.crates - best.net.Cargo.Count * VanCargo.CratesPerPerson : Mathf.FloorToInt(model.boot_litres / Rules.car_litres_per_crate)
            };
        }
    }
}
