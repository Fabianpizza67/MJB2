using System;
using UnityEngine;

namespace CityGame.Life
{
    [Serializable]
    public sealed class ItemRules
    {
        /// <summary>Something on the ground is gone after this long.</summary>
        public float drop_minutes = 30f;
        public int max_drops = 300;
    }

    [Serializable]
    public sealed class NeedRules
    {
        /// <summary>Minutes of playing in which somebody goes from full to empty.</summary>
        public float hunger_minutes = 240f;
        public float thirst_minutes = 180f;

        /// <summary>From here on (0 to 100) the player is warned.</summary>
        public float warn_below = 25f;

        /// <summary>Health lost per minute with nothing left of one of the two; double with both.</summary>
        public float hurt_per_minute = 1f;
    }

    /// <summary>What something costs, in cents.</summary>
    [Serializable]
    public sealed class PriceEntry
    {
        public string item;
        public int cents;
    }

    [Serializable]
    public sealed class ShopRulesConfig
    {
        public PriceEntry[] cafe =
        {
            new PriceEntry { item = "coffee", cents = 220 }, new PriceEntry { item = "soda", cents = 200 }, new PriceEntry { item = "water", cents = 120 },
            new PriceEntry { item = "sandwich", cents = 380 }, new PriceEntry { item = "bread_roll", cents = 140 }, new PriceEntry { item = "apple_pie", cents = 320 }
        };

        public PriceEntry[] supermarket =
        {
            new PriceEntry { item = "bread_roll", cents = 60 }, new PriceEntry { item = "sandwich", cents = 260 }, new PriceEntry { item = "apple", cents = 45 },
            new PriceEntry { item = "cheese", cents = 240 }, new PriceEntry { item = "water", cents = 65 }, new PriceEntry { item = "soda", cents = 110 },
            new PriceEntry { item = "milk", cents = 125 }, new PriceEntry { item = "backpack", cents = 1500 },
            new PriceEntry { item = "hammer", cents = 1200 }, new PriceEntry { item = "crowbar", cents = 1900 }, new PriceEntry { item = "bat", cents = 2200 },
            new PriceEntry { item = "rope", cents = 600 }, new PriceEntry { item = "gloves", cents = 900 },
            new PriceEntry { item = "video_camera", cents = 24900 }, new PriceEntry { item = "microphone", cents = 6900 }
        };

        /// <summary>What a list in a file from before build 28 misses. Take one off the shelf with a price of 0.</summary>
        public static readonly string[] NewTools = { "hammer", "crowbar", "bat", "rope", "gloves", "video_camera", "microphone" };

        public int max_per_purchase = 10;

        /// <summary>
        /// What the supermarket of the town asks for food, drinks and ingredients, in percent of the list above. Its other goods cost what the list says. The
        /// list itself stays what the town finds things worth, so this changes nothing for shops of players.
        /// </summary>
        [Rule(100d, 2000d, "Supermarket of the town: what food and drinks cost, in percent of the normal price")] public float supermarket_food_percent = 300f;

        /// <summary>Somebody with less cash and bank money together than this may take free meals.</summary>
        public long food_bank_below_cents = 60000;
        [Rule(0d, 20d, "Food bank: free meals for one person on a day")] public int food_bank_meals_per_day = 3;
        public string food_bank_food = "meal_box";
        public string food_bank_drink = "water";
    }

    [Serializable]
    public sealed class OffenceEntry
    {
        public string id;
        public string name;
        public int cents;

        /// <summary>May lead to a detention.</summary>
        public bool serious;
    }

    [Serializable]
    public sealed class LawRules
    {
        /// <summary>People in the back of a van.</summary>
        public const string CargoRide = "cargo_ride";
        public const string Overloaded = "overloaded";
        public const string NoTruckLicence = "no_truck_licence";
        public const string NoFreightPapers = "no_freight_papers";

        public OffenceEntry[] offences =
        {
            new OffenceEntry { id = "speeding", name = "Speeding", cents = 6000 },
            new OffenceEntry { id = "red_light", name = "Driving through a red light", cents = 8000 },
            new OffenceEntry { id = "reckless", name = "Dangerous driving", cents = 12000 },
            new OffenceEntry { id = "wrong_side", name = "Driving on the wrong side", cents = 6000 },
            new OffenceEntry { id = "no_licence", name = "Driving without a licence", cents = 15000 },
            new OffenceEntry { id = "no_lights", name = "Driving without lights", cents = 3000 },
            new OffenceEntry { id = CargoRide, name = "Riding in the cargo space of a van", cents = 7500 },
            new OffenceEntry { id = "nuisance", name = "Causing a nuisance", cents = 4000 },
            new OffenceEntry { id = "disobeying", name = "Not following orders", cents = 7500 },
            new OffenceEntry { id = "pickpocketing", name = "Pickpocketing", cents = 10000, serious = true },
            new OffenceEntry { id = "car_theft", name = "Car theft", cents = 20000, serious = true },
            new OffenceEntry { id = "bike_theft", name = "Bike theft", cents = 5000 },
            new OffenceEntry { id = "robbery", name = "Robbery", cents = 25000, serious = true },
            new OffenceEntry { id = "burglary", name = "Burglary", cents = 22500, serious = true },
            new OffenceEntry { id = "weapon", name = "Carrying a weapon", cents = 20000, serious = true },
            new OffenceEntry { id = "assault", name = "Assault", cents = 15000, serious = true },
            new OffenceEntry { id = "drugs", name = "Having drugs", cents = 9000 },
            new OffenceEntry { id = "drug_use", name = "Being under the influence in public", cents = 5000 },
            new OffenceEntry { id = "drug_dealing", name = "Selling drugs", cents = 22500, serious = true },
            new OffenceEntry { id = "drug_lab", name = "Having a drug lab", cents = 35000, serious = true },
            new OffenceEntry { id = "loud_exhaust", name = "Too loud an exhaust", cents = 9000 },
            new OffenceEntry { id = "dark_windows", name = "Too dark car windows", cents = 7500 },
            new OffenceEntry { id = Overloaded, name = "Driving with too heavy a load", cents = 15000 },
            new OffenceEntry { id = NoTruckLicence, name = "Driving a truck without a truck licence", cents = 15000 },
            new OffenceEntry { id = NoFreightPapers, name = "A load without papers", cents = 7500 },
            new OffenceEntry { id = "cargo_theft", name = "Stealing a load", cents = 20000, serious = true },
            new OffenceEntry { id = "crate_theft", name = "Stealing a crate", cents = 12500, serious = true },
            new OffenceEntry { id = "murder", name = "Killing somebody", cents = 35000, serious = true },
            new OffenceEntry { id = "bank_robbery", name = "Robbing the bank", cents = 35000, serious = true },
            new OffenceEntry { id = "captive", name = "Holding somebody captive", cents = 25000, serious = true },
            new OffenceEntry { id = "hijacking", name = "Forcing a driver out of a vehicle", cents = 25000, serious = true },
            new OffenceEntry { id = "vandalism", name = "Breaking things of somebody else", cents = 7500 },
            new OffenceEntry { id = "dirty_money", name = "Having stolen money", cents = 15000, serious = true },
            new OffenceEntry { id = "false_call", name = "Calling 112 for nothing", cents = 10000 },
            new OffenceEntry { id = "unpaid_fine", name = "Not paying a fine", cents = 0, serious = true }
        };

        /// <summary>Minutes of playing before an unpaid fine makes somebody wanted, and how often the phone reminds them.</summary>
        public float fine_pay_minutes = 60f;
        public float fine_remind_minutes = 7f;

        /// <summary>The longest detention an officer can give, and an admin with the sentence command.</summary>
        public float detention_max_minutes = 30f;
        public float sentence_max_minutes = 1440f;
        public float knockout_seconds = 20f;
        public float taser_range = 8f;
        public float taser_wait_seconds = 6f;
        public float gun_damage = 34f;
        public float gun_range = 60f;
        public int gun_ammo = 24;

        [Rule(0d, 1440d, "Minutes of playing in which nobody can rob or hurt a new player, unless they do something wrong themselves")] public float protected_minutes = 30f;
        public float pickpocket_seconds = 4f;
        public float pickpocket_wait_minutes = 5f;
        public long pickpocket_most_cents = 5000;
        public long pickpocket_poor_below_cents = 2000;
        public float pickpocket_notice_seconds = 6f;
        [Rule(3d, 300d, "Seconds that robbing a register takes")] public float robbery_seconds = 20f;
        public long robbery_least_cents = 8000;
        public long robbery_most_cents = 20000;
        [Rule(1d, 10080d, "Minutes before the same register can be robbed again")] public float robbery_shop_wait_minutes = 60f;
        [Rule(1d, 10080d, "Minutes before the same robber can rob a register or a truck again")] public float robbery_player_wait_minutes = 120f;

        /// <summary>The cameras: how much too fast is let go, and the extra cents for every km/h above that.</summary>
        public int camera_margin_kmh = 5;
        public int camera_cents_per_kmh = 400;
        public int camera_most_cents = 40000;
        public float camera_wait_seconds = 30f;
    }

    /// <summary>
    /// The contents of life.config.json next to the server: items, hunger, shops, jobs, police. A number that is missing keeps the value from here, and
    /// one that cannot be right is put back within its limits.
    /// </summary>
    [Serializable]
    public sealed class LifeConfig
    {
        public const string FileName = "life.config.json";

        public ItemRules items = new ItemRules();
        public NeedRules needs = new NeedRules();
        public ShopRulesConfig shops = new ShopRulesConfig();
        public StartRules start = new StartRules();
        public JobRules jobs = new JobRules();
        public IncomeTaxRules income_tax = new IncomeTaxRules();
        public ServiceRules services = new ServiceRules();
        public LawRules law = new LawRules();
        public CompanyRules company = new CompanyRules();
        public KitchenRules kitchen = new KitchenRules();
        public GoodsRules goods = new GoodsRules();
        public PaperRules papers = new PaperRules();
        public FarmRules farm = new FarmRules();
        public CarTradeRules cars = new CarTradeRules();
        public TheftRules theft = new TheftRules();
        public WaterRules water = new WaterRules();
        public FreightRules freight = new FreightRules();
        public HousingRules housing = new HousingRules();
        public FurnitureRules furniture = new FurnitureRules();
        public MarketRules market = new MarketRules();
        public RaceRules races = new RaceRules();
        public BikeRules bikes = new BikeRules();
        public TransitRules transit = new TransitRules();
        public TownRules town = new TownRules();
        public MedicalRules medical = new MedicalRules();
        public CareRules care = new CareRules();
        public TransportRules transport = new TransportRules();
        public DrugRules drugs = new DrugRules();
        public GarageRules garage = new GarageRules();
        public DealerRules dealers = new DealerRules();
        public RideRules rides = new RideRules();
        public EmergencyRules emergency = new EmergencyRules();
        public BootRules boot = new BootRules();
        public HaulRules haul = new HaulRules();
        public CombatRules combat = new CombatRules();
        public GunList guns = new GunList();
        public CrimeRules crime = new CrimeRules();
        public DockRules docks = new DockRules();
        public ClothesRules clothes = new ClothesRules();
        public PictureRules pictures = new PictureRules();
        public TvRules tv = new TvRules();

        public static LifeConfig Parse(string json)
        {
            LifeConfig config = new LifeConfig();
            try
            {
                JsonUtility.FromJsonOverwrite(json, config);
            }
            catch (ArgumentException e)
            {
                throw new FormatException("not valid JSON (" + e.Message + ")");
            }
            config.Limit();
            return config;
        }

        /// <summary>Reads the file next to the server. Null when all is well (also without a file), else what is wrong; then the built-in numbers count.</summary>
        public static LifeConfig Load(string folder, out string problem)
        {
            problem = null;
            string path = System.IO.Path.Combine(folder, FileName);
            try
            {
                if (System.IO.File.Exists(path))
                {
                    return Parse(System.IO.File.ReadAllText(path));
                }
            }
            catch (Exception e)
            {
                problem = e.Message;
            }
            return new LifeConfig();
        }

        public void Limit()
        {
            items.drop_minutes = Mathf.Clamp(items.drop_minutes, 1f, 1440f);
            items.max_drops = Mathf.Clamp(items.max_drops, 10, 2000);
            needs.hunger_minutes = Mathf.Clamp(needs.hunger_minutes, 5f, 100000f);
            needs.thirst_minutes = Mathf.Clamp(needs.thirst_minutes, 5f, 100000f);
            needs.warn_below = Mathf.Clamp(needs.warn_below, 0f, 90f);
            needs.hurt_per_minute = Mathf.Clamp(needs.hurt_per_minute, 0f, 10f);
            LimitPrices(shops.cafe);
            LimitPrices(shops.supermarket);
            shops.supermarket_food_percent = Mathf.Clamp(shops.supermarket_food_percent, 100f, 2000f);
            shops.max_per_purchase = Mathf.Clamp(shops.max_per_purchase, 1, 50);
            shops.food_bank_below_cents = Math.Max(0, shops.food_bank_below_cents);
            shops.food_bank_meals_per_day = Mathf.Clamp(shops.food_bank_meals_per_day, 0, 20);
            start.Limit();
            jobs.Limit();
            income_tax.Limit();
            law.fine_pay_minutes = Mathf.Clamp(law.fine_pay_minutes, 1f, 100000f);
            law.fine_remind_minutes = Mathf.Clamp(law.fine_remind_minutes, 1f, 1440f);
            law.detention_max_minutes = Mathf.Clamp(law.detention_max_minutes, 1f, 1440f);
            law.sentence_max_minutes = Mathf.Clamp(law.sentence_max_minutes, law.detention_max_minutes, 43200f);
            law.knockout_seconds = Mathf.Clamp(law.knockout_seconds, 3f, 120f);
            law.taser_range = Mathf.Clamp(law.taser_range, 2f, 20f);
            law.gun_ammo = Mathf.Clamp(law.gun_ammo, 0, 200);
            law.gun_damage = Mathf.Clamp(law.gun_damage, 0f, 255f);
            law.gun_range = Mathf.Clamp(law.gun_range, 5f, 150f);
            law.pickpocket_seconds = Mathf.Clamp(law.pickpocket_seconds, 1f, 30f);
            law.pickpocket_most_cents = Math.Max(0, Math.Min(1000000, law.pickpocket_most_cents));
            law.robbery_seconds = Mathf.Clamp(law.robbery_seconds, 3f, 300f);
            law.robbery_least_cents = Math.Max(0, Math.Min(1000000, law.robbery_least_cents));
            law.robbery_most_cents = Math.Max(law.robbery_least_cents, Math.Min(1000000, law.robbery_most_cents));
            company.Limit();
            kitchen.Limit();
            goods.Limit();
            garage.Limit();
            rides.Limit();
            emergency.Limit();
            boot.Limit();
            haul.Limit();
            haul.AddFleet(cars, company);
            papers.Limit();
            farm.Limit();
            cars.Limit();
            dealers.Limit(cars);
            theft.Limit();
            water.Limit();
            freight.Limit();
            housing.Limit();
            furniture.Limit();
            market.Limit();
            races.Limit();
            bikes.Limit();
            transit.Limit();
            town.Limit();
            medical.Limit();
            care.Limit();
            transport.Limit();
            drugs.Limit();
            combat.Limit();
            guns.Limit();
            crime.Limit();
            docks.Limit();
            clothes.Limit();
            pictures.Limit();
            tv.Limit();
            AddNewGoods();
            AddNewOffences();
            for (int i = 0; law.offences != null && i < law.offences.Length; i++)
            {
                law.offences[i].cents = Mathf.Clamp(law.offences[i].cents, 0, 10000000);
            }
        }

        /// <summary>A list in a file from before an update misses the offences that came with it.</summary>
        private void AddNewOffences()
        {
            OffenceEntry[] known = new LawRules().offences;
            System.Collections.Generic.List<OffenceEntry> all = new System.Collections.Generic.List<OffenceEntry>(law.offences ?? new OffenceEntry[0]);
            int had = all.Count;
            for (int i = 0; i < known.Length; i++)
            {
                if (!all.Exists(o => o.id == known[i].id))
                {
                    all.Insert(Math.Min(i, all.Count), known[i]);
                }
            }
            law.offences = all.Count == had ? law.offences : all.ToArray();
        }

        /// <summary>The same for the shelves of the supermarket: the tools of build 28.</summary>
        private void AddNewGoods()
        {
            System.Collections.Generic.List<PriceEntry> all = new System.Collections.Generic.List<PriceEntry>(shops.supermarket ?? new PriceEntry[0]);
            foreach (PriceEntry one in new ShopRulesConfig().supermarket)
            {
                if (System.Array.IndexOf(ShopRulesConfig.NewTools, one.item) >= 0 && !all.Exists(p => p.item == one.item))
                {
                    all.Add(one);
                }
            }
            shops.supermarket = all.ToArray();
        }

        private static void LimitPrices(PriceEntry[] list)
        {
            for (int i = 0; list != null && i < list.Length; i++)
            {
                list[i].cents = Mathf.Clamp(list[i].cents, 1, 10000000);
            }
        }

        public OffenceEntry Offence(string id)
        {
            for (int i = 0; i < law.offences.Length; i++)
            {
                if (law.offences[i].id == id)
                {
                    return law.offences[i];
                }
            }
            return null;
        }
    }

    /// <summary>The day in the Netherlands. Worked out here, because the names of time zones differ between Windows and Linux.</summary>
    public static class DutchTime
    {
        /// <summary>Summer time runs from the last Sunday of March to the last Sunday of October, both at 01:00 UTC.</summary>
        public static DateTime FromUtc(DateTime utc)
        {
            bool summer = utc >= LastSunday(utc.Year, 3).AddHours(1) && utc < LastSunday(utc.Year, 10).AddHours(1);
            return DateTime.SpecifyKind(utc.AddHours(summer ? 2 : 1), DateTimeKind.Unspecified);
        }

        /// <summary>"2026-12-22". Days written like this can be compared as text.</summary>
        public static string Day(DateTime utc)
        {
            return FromUtc(utc).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static DateTime LastSunday(int year, int month)
        {
            DateTime last = new DateTime(year, month, 31, 0, 0, 0, DateTimeKind.Utc);
            return last.AddDays(-(int)last.DayOfWeek);
        }
    }
}
