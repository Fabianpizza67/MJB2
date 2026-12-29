using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>One kind of load that the harbour sends out.</summary>
    [Serializable]
    public sealed class HaulCargo
    {
        public string id;
        public string name;

        /// <summary>The trailer it needs: box, fridge, flat or tank.</summary>
        public string body;

        /// <summary>What it looks like: 1 pallets, 2 food, 3 container, 4 machine, 5 liquid.</summary>
        public int look;
        public int units;
        public float unit_kg;

        /// <summary>On top of the start and the kilometres.</summary>
        public int extra_cents;

        /// <summary>Percent of the quality that is lost with every point of damage to the truck or the trailer.</summary>
        public float fragile;
    }

    /// <summary>Trucks, trailers and freight jobs from the harbour: the "haul" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class HaulRules
    {
        public HaulCargo[] cargos =
        {
            new HaulCargo { id = "groceries", name = "dry groceries", body = "box", look = 1, units = 6, unit_kg = 1100f, extra_cents = 1500, fragile = 0.8f },
            new HaulCargo { id = "furniture", name = "flat-pack furniture", body = "box", look = 1, units = 8, unit_kg = 700f, extra_cents = 2000, fragile = 1.2f },
            new HaulCargo { id = "bottles", name = "drinks in glass bottles", body = "box", look = 1, units = 6, unit_kg = 1900f, extra_cents = 2800, fragile = 2f },
            new HaulCargo { id = "vegetables", name = "fresh vegetables", body = "fridge", look = 2, units = 6, unit_kg = 900f, extra_cents = 2500, fragile = 1f },
            new HaulCargo { id = "frozen", name = "frozen fish", body = "fridge", look = 2, units = 8, unit_kg = 1000f, extra_cents = 3200, fragile = 0.8f },
            new HaulCargo { id = "container", name = "a sea container", body = "flat", look = 3, units = 1, unit_kg = 12500f, extra_cents = 2800, fragile = 0.6f },
            new HaulCargo { id = "machine", name = "a heavy pump set", body = "flat", look = 4, units = 1, unit_kg = 9000f, extra_cents = 3500, fragile = 1.8f },
            new HaulCargo { id = "fuel", name = "fuel for a petrol station", body = "tank", look = 5, units = 1, unit_kg = 13000f, extra_cents = 4000, fragile = 1f }
        };

        /// <summary>Jobs that hang on the board at the same time.</summary>
        public int offers = 9;

        /// <summary>A job nobody takes makes room for another one after this long.</summary>
        [Rule(1d, 1440d, "Freight jobs: minutes before a job that nobody takes makes room for another")] public float offer_minutes = 40f;

        public int start_cents = 4500;
        public int per_km_cents = 3000;

        /// <summary>What one person, and one company, can earn at most on a day with jobs from the harbour.</summary>
        public int day_most_cents = 20000;
        public int company_day_most_cents = 30000;

        /// <summary>The deposit is this part of the pay. It comes back when the load arrives whole.</summary>
        [Rule(0d, 200d, "Freight jobs: the deposit, in percent of the pay")] public float deposit_percent = 50f;

        /// <summary>Hiring for one job.</summary>
        public int rent_truck_cents = 3000;
        public int rent_trailer_cents = 1200;

        /// <summary>The most that damage to hired things costs, taken from the deposit.</summary>
        public int rent_damage_most_cents = 4000;

        /// <summary>After the job a hired truck is fetched when nobody sat in it for so long.</summary>
        [Rule(0.2d, 120d, "Freight jobs: minutes before a hired truck is fetched after the job")] public float rent_wait_minutes = 3f;

        /// <summary>The time for a job. Only counts while the driver is in the city.</summary>
        [Rule(1d, 600d, "Freight jobs: minutes for a job, before the kilometres")] public float start_minutes = 16f;
        [Rule(0d, 600d, "Freight jobs: extra minutes for every kilometre")] public float minutes_per_km = 9f;
        [Rule(0d, 100d, "Freight jobs: percent of the pay lost for every minute too late")] public float late_percent_per_minute = 2f;
        [Rule(0d, 100d, "Freight jobs: percent of the pay that lateness can cost at most")] public float late_most_percent = 50f;

        /// <summary>So long after the time is up the customer does not want it any more.</summary>
        [Rule(1d, 1440d, "Freight jobs: minutes after the time is up until the customer refuses the load")] public float late_end_minutes = 60f;

        /// <summary>A load of which less than this is still good is refused.</summary>
        [Rule(0d, 100d, "Freight jobs: a load below this quality is refused")] public float refuse_below_percent = 25f;

        /// <summary>A little damage is not seen: from here on the whole pay is given.</summary>
        [Rule(0d, 100d, "Freight jobs: from this quality on the whole pay is given")] public float whole_from_percent = 95f;

        /// <summary>Food in a trailer that does not cool: first nothing happens, then this much is lost every minute.</summary>
        [Rule(0d, 600d, "Freight jobs: minutes that food stays good without cooling")] public float warm_free_minutes = 2f;
        [Rule(0d, 100d, "Freight jobs: percent of the food that goes bad every minute without cooling")] public float spoil_percent_per_minute = 4f;

        /// <summary>What the cooling of a trailer uses.</summary>
        public float cooling_litres_per_hour = 8f;

        /// <summary>Taking more than the trailer may carry: how much heavier, and what the harbour pays extra for not looking.</summary>
        public float overload_percent = 25f;
        [Rule(0d, 200d, "Freight jobs: percent more pay for an overloaded trailer")] public float overload_pay_percent = 30f;

        /// <summary>The chance that the scales in the road catch an overloaded truck during a job.</summary>
        [Rule(0d, 100d, "Freight jobs: chance that the scales in the road see an overloaded truck")] public float scales_percent = 35f;

        /// <summary>Liquid through a hose, and what one hand movement of the receiver takes.</summary>
        public float hose_kg_per_second = 260f;
        [Rule(1d, 600d, "Freight jobs: seconds that the receiver needs for one piece")] public float unload_seconds = 12f;

        /// <summary>A bad moment with the crane costs this much of the quality.</summary>
        [Rule(0d, 100d, "Freight jobs: percent of the quality that a bump with the crane costs")] public float crane_bump_percent = 10f;

        /// <summary>What a buyer who asks nothing gives for a stolen load, of its pay.</summary>
        [Rule(0d, 100d, "Theft: percent of its pay that a stolen load brings")] public float stolen_percent = 40f;

        /// <summary>The same driver is left alone for so long after a theft, and a thief can sell again after the other.</summary>
        [Rule(0d, 720d, "Theft: hours before a load of the same driver can be stolen again")] public float victim_wait_hours = 20f;
        [Rule(0d, 720d, "Theft: hours before the same thief can sell a load again")] public float thief_wait_hours = 20f;

        /// <summary>A stolen trailer can be fetched back after this long.</summary>
        [Rule(0d, 1440d, "Theft: minutes before a stolen trailer can be fetched back")] public float fetch_minutes = 10f;

        /// <summary>A job of somebody who stays away is closed after this long, with the deposit back.</summary>
        [Rule(1d, 8760d, "Freight jobs: hours before the job of somebody who stays away is closed")] public float forget_hours = 72f;

        /// <summary>The truck licence. Somebody has to have a driving licence already.</summary>
        public int course_cents = 20000;
        public int test_cents = 7500;
        public int test_minor_faults = 5;

        /// <summary>How well the trailer has to stand between the lines: metres beside the middle, metres from the end, and degrees.</summary>
        public float park_side_metres = 1.1f;
        public float park_deep_metres = 2.5f;
        public float park_degrees = 12f;

        public bool jobs_need_licence = true;

        /// <summary>What the car dealer asks for trucks and trailers, for players and for companies. Added to the lists of the dealer when they are not there.</summary>
        private static readonly (string model, int buy, int rent)[] Fleet =
        {
            ("astrel_titan", 600000, 3000), ("trailer_box", 150000, 800), ("trailer_flat", 140000, 800), ("trailer_fridge", 220000, 1200), ("trailer_tank", 250000, 1200)
        };

        /// <summary>False: the dealer has no trucks with trailers; they can only be hired for a job.</summary>
        public bool dealer_sells = true;

        public void Limit()
        {
            cargos = cargos == null || cargos.Length == 0 ? new HaulRules().cargos : cargos;
            for (int i = 0; i < cargos.Length; i++)
            {
                HaulCargo c = cargos[i];
                c.look = Mathf.Clamp(c.look, 1, 5);
                c.units = c.look >= 3 ? 1 : Mathf.Clamp(c.units, 1, 14);
                c.unit_kg = Mathf.Clamp(c.unit_kg, 10f, 40000f);
                c.extra_cents = Mathf.Clamp(c.extra_cents, 0, 10000000);
                c.fragile = Mathf.Clamp(c.fragile, 0f, 100f);
            }
            offers = Mathf.Clamp(offers, 1, 30);
            offer_minutes = Mathf.Clamp(offer_minutes, 1f, 1440f);
            start_cents = Mathf.Clamp(start_cents, 0, 10000000);
            per_km_cents = Mathf.Clamp(per_km_cents, 0, 10000000);
            day_most_cents = Mathf.Clamp(day_most_cents, 0, 100000000);
            company_day_most_cents = Mathf.Clamp(company_day_most_cents, 0, 100000000);
            deposit_percent = Mathf.Clamp(deposit_percent, 0f, 200f);
            rent_truck_cents = Mathf.Clamp(rent_truck_cents, 0, 10000000);
            rent_trailer_cents = Mathf.Clamp(rent_trailer_cents, 0, 10000000);
            rent_damage_most_cents = Mathf.Clamp(rent_damage_most_cents, 0, 10000000);
            rent_wait_minutes = Mathf.Clamp(rent_wait_minutes, 0.2f, 120f);
            start_minutes = Mathf.Clamp(start_minutes, 1f, 600f);
            minutes_per_km = Mathf.Clamp(minutes_per_km, 0f, 600f);
            late_percent_per_minute = Mathf.Clamp(late_percent_per_minute, 0f, 100f);
            late_most_percent = Mathf.Clamp(late_most_percent, 0f, 100f);
            late_end_minutes = Mathf.Clamp(late_end_minutes, 1f, 1440f);
            refuse_below_percent = Mathf.Clamp(refuse_below_percent, 0f, 100f);
            whole_from_percent = Mathf.Clamp(whole_from_percent, refuse_below_percent, 100f);
            warm_free_minutes = Mathf.Clamp(warm_free_minutes, 0f, 600f);
            spoil_percent_per_minute = Mathf.Clamp(spoil_percent_per_minute, 0f, 100f);
            cooling_litres_per_hour = Mathf.Clamp(cooling_litres_per_hour, 0f, 1000f);
            overload_percent = Mathf.Clamp(overload_percent, 0f, 100f);
            overload_pay_percent = Mathf.Clamp(overload_pay_percent, 0f, 200f);
            scales_percent = Mathf.Clamp(scales_percent, 0f, 100f);
            hose_kg_per_second = Mathf.Clamp(hose_kg_per_second, 1f, 100000f);
            unload_seconds = Mathf.Clamp(unload_seconds, 1f, 600f);
            crane_bump_percent = Mathf.Clamp(crane_bump_percent, 0f, 100f);
            stolen_percent = Mathf.Clamp(stolen_percent, 0f, 100f);
            victim_wait_hours = Mathf.Clamp(victim_wait_hours, 0f, 720f);
            thief_wait_hours = Mathf.Clamp(thief_wait_hours, 0f, 720f);
            fetch_minutes = Mathf.Clamp(fetch_minutes, 0f, 1440f);
            forget_hours = Mathf.Clamp(forget_hours, 1f, 8760f);
            course_cents = Mathf.Clamp(course_cents, 0, 10000000);
            test_cents = Mathf.Clamp(test_cents, 0, 10000000);
            test_minor_faults = Mathf.Clamp(test_minor_faults, 0, 50);
            park_side_metres = Mathf.Clamp(park_side_metres, 0.2f, 5f);
            park_deep_metres = Mathf.Clamp(park_deep_metres, 0.3f, 10f);
            park_degrees = Mathf.Clamp(park_degrees, 2f, 45f);
        }

        public HaulCargo Cargo(string id)
        {
            return Array.Find(cargos, c => c.id == id);
        }

        /// <summary>The lists of the dealer in a file from before build 25 miss the trucks. What somebody wrote there themselves stays as it is.</summary>
        public void AddFleet(CarTradeRules cars, CompanyRules company)
        {
            if (!dealer_sells)
            {
                return;
            }
            List<CarPrice> own = new List<CarPrice>(cars.models ?? new CarPrice[0]);
            List<WorkVehiclePrice> work = new List<WorkVehiclePrice>(company.vehicles ?? new WorkVehiclePrice[0]);
            foreach ((string model, int buy, int rent) in Fleet)
            {
                if (!own.Exists(p => p.model == model))
                {
                    own.Add(new CarPrice { model = model, cents = buy });
                }
                if (!work.Exists(p => p.model == model))
                {
                    work.Add(new WorkVehiclePrice { model = model, buy_cents = buy, rent_cents = rent });
                }
            }
            cars.models = own.ToArray();
            company.vehicles = work.ToArray();
        }

        // ---------------------------------------------------------------- the money of a job

        public long Pay(HaulCargo cargo, float km, bool overload)
        {
            double pay = start_cents + (double)per_km_cents * km + cargo.extra_cents;
            return (long)Math.Round(pay * (overload ? 1d + overload_pay_percent / 100d : 1d) / 100d) * 100;
        }

        public long Deposit(long pay)
        {
            return (long)Math.Round(pay * (double)deposit_percent / 100d);
        }

        public float Seconds(float km)
        {
            return (start_minutes + minutes_per_km * km) * 60f;
        }

        /// <summary>What a load brings: the whole pay when it is in time and whole, less for damage and lateness, nothing when it is refused.</summary>
        public long Earned(long pay, float quality, float secondsLeft)
        {
            if (quality < refuse_below_percent)
            {
                return 0;
            }
            double good = quality >= whole_from_percent ? 1d : quality / 100d;
            double late = secondsLeft >= 0f ? 0d : Math.Min(late_most_percent, late_percent_per_minute * Math.Ceiling(-secondsLeft / 60d)) / 100d;
            return (long)Math.Floor(pay * good * (1d - late));
        }

        /// <summary>The part of the deposit that comes back.</summary>
        public long Back(long deposit, float quality)
        {
            return quality >= whole_from_percent ? deposit : (long)Math.Floor(deposit * (double)Mathf.Clamp01(quality / 100f));
        }
    }

    /// <summary>Migration 040.</summary>
    public static class HaulTables
    {
        public static readonly LifeTable Jobs = new LifeTable("haul_jobs", 1, false, 0,
            "id", "account_id", "company_id", "cargo", "place", "km", "units", "unit_kg", "overload", "pay_cents", "deposit_cents", "loaded", "delivered", "quality", "seconds_left", "trailer_id",
            "cooling", "warm_seconds", "weighed", "thief_id", "stolen_at", "seen_at", "taken_at");
        public static readonly LifeTable Rents = new LifeTable("haul_rents", 1, false, 0, "vehicle_id", "account_id", "job_id", "paid_cents", "since");
        public static readonly LifeTable Days = new LifeTable("haul_days", 2, false, 0, "who", "day", "earned_cents", "jobs");
        public static readonly LifeTable Log = new LifeTable("haul_log", 1, true, 500, "id", "at", "kind", "job_id", "account_id", "company_id", "other_id", "amount_cents", "detail");
        public static readonly LifeTable Beds = new LifeTable("truck_beds", 1, false, 0, "account_id", "vehicle_id");
        public static readonly LifeTable Licences = new LifeTable("truck_licences", 1, false, 0, "account_id", "course_at", "issued_at", "revoked_at");
        public static readonly LifeTable Tests = new LifeTable("truck_tests", 1, false, 0, "vehicle_id", "trailer_id", "account_id", "paid_cents", "started_at");

        /// <summary>For the days: a person has its own number, a company the same number below zero.</summary>
        public static long Company(long id)
        {
            return -id;
        }
    }
}
