using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What something is worth, for one piece with one star.</summary>
    [Serializable]
    public sealed class GoodsEntry
    {
        public string item;

        /// <summary>The most that town people pay for it, and the number that all other prices are made from.</summary>
        public int cents;

        /// <summary>Town people buy it in a shop. False for things that only cooks need.</summary>
        public bool town;

        /// <summary>The harbour brings it in by the crate for this part of its worth. Dearer than from a player. 0 = never.</summary>
        public float import_percent;

        /// <summary>The harbour takes it for this part of its worth, up to a number per day. 0 = never.</summary>
        public float export_percent;
        public int export_per_day;

        /// <summary>The harbour only sells it to grocery shops. Everybody else has to buy it from one.</summary>
        public bool grocer;

        public GoodsEntry()
        {
        }

        public GoodsEntry(string item, int cents, bool town, float import = 0f, float export = 0f, int perDay = 0)
        {
            this.item = item;
            this.cents = cents;
            this.town = town;
            import_percent = import;
            export_percent = export;
            export_per_day = perDay;
        }
    }

    /// <summary>Goods that players make: the "goods" block of life.config.json. What is not in the file of a server has the number from here.</summary>
    [Serializable]
    public sealed class GoodsRules
    {
        public GoodsEntry[] list = Defaults();

        /// <summary>Two and three stars are worth this much more, in percent of one star.</summary>
        [Rule(100d, 500d, "Goods: worth of two stars in percent of one star")] public float star2_percent = 130f;
        [Rule(100d, 1000d, "Goods: worth of three stars in percent of one star")] public float star3_percent = 170f;

        /// <summary>Food lasts this many times longer in a fridge.</summary>
        public float fridge_factor = 4f;

        private static readonly GoodsEntry[] BuiltIn = Defaults();

        private static GoodsEntry[] Defaults()
        {
            return new[]
            {
                new GoodsEntry("wheat", 25, false, 130f, 40f, 400), new GoodsEntry("potato", 35, true, 130f, 40f, 300), new GoodsEntry("carrot", 40, true, 130f, 40f, 300),
                new GoodsEntry("onion", 35, true, 130f, 40f, 300), new GoodsEntry("tomato", 55, true, 130f, 40f, 200), new GoodsEntry("apple", 45, true, 130f, 40f, 200),
                new GoodsEntry("pear", 55, true, 130f, 40f, 200), new GoodsEntry("egg", 40, true, 130f, 40f, 200), new GoodsEntry("milk", 125, true, 110f, 40f, 100),
                new GoodsEntry("flour", 45, true, 130f, 40f, 200), new GoodsEntry("sugar", 110, true, 80f), new GoodsEntry("butter", 220, true, 80f), new GoodsEntry("ham", 260, true, 80f),
                new GoodsEntry("cheese", 240, true), new GoodsEntry("bread_roll", 60, true), new GoodsEntry("bread", 260, true, 0f, 30f, 40), new GoodsEntry("croissant", 160, true, 0f, 30f, 40),
                new GoodsEntry("pancake", 240, true), new GoodsEntry("apple_pie", 380, true, 0f, 30f, 30), new GoodsEntry("pear_tart", 420, true, 0f, 30f, 30),
                new GoodsEntry("carrot_cake", 420, true, 0f, 30f, 30), new GoodsEntry("sandwich", 260, true), new GoodsEntry("tomato_soup", 520, true), new GoodsEntry("vegetable_soup", 560, true),
                new GoodsEntry("wood", 400, false, 130f), new GoodsEntry("metal", 700, false, 130f), new GoodsEntry("omelette", 620, true), new GoodsEntry("fries", 380, true), new GoodsEntry("hutspot", 880, true),
                // For garages. Town people buy the small ones too.
                new GoodsEntry("repair_kit", 2200, true, 65f), new GoodsEntry("tyre", 800, true, 75f), new GoodsEntry("lamp_set", 650, true, 75f), new GoodsEntry("body_panel", 900, false, 75f),
                new GoodsEntry("engine_parts", 1000, false, 75f), new GoodsEntry("car_window", 800, false, 75f), new GoodsEntry("paint_can", 1200, false, 75f), new GoodsEntry("tint_film", 1500, false, 75f),
                new GoodsEntry("body_kit", 4500, false, 75f), new GoodsEntry("engine_kit", 14000, false, 75f), new GoodsEntry("exhaust", 5000, false, 75f), new GoodsEntry("interior_kit", 11000, false, 75f),
                // Only grocery shops get these from the harbour.
                Special("rice", 180), Special("pasta", 160), Special("olive_oil", 480), Special("spices", 240), Special("chocolate", 220), Special("vanilla", 450), Special("saffron", 900), Special("truffle", 1800),
                Special("crisps", 190), Special("biscuits", 170), Special("mixed_nuts", 260), Special("orange_juice", 230),
                new GoodsEntry("pasta_tomato", 640, true), new GoodsEntry("curry", 620, true), new GoodsEntry("chocolate_cake", 500, true), new GoodsEntry("vanilla_custard", 460, true),
                new GoodsEntry("saffron_rice", 1100, true), new GoodsEntry("truffle_fries", 1400, true)
            };
        }

        private static GoodsEntry Special(string item, int cents)
        {
            return new GoodsEntry(item, cents, true, 70f) { grocer = true };
        }

        private static GoodsEntry In(GoodsEntry[] list, string item)
        {
            for (int i = 0; list != null && i < list.Length; i++)
            {
                if (list[i] != null && list[i].item == item)
                {
                    return list[i];
                }
            }
            return null;
        }

        private static string Plain(string item, out int star)
        {
            star = 1;
            int dot = item != null ? item.LastIndexOf('.') : -1;
            if (dot <= 0 || dot != item.Length - 2 || item[dot + 1] < '1' || item[dot + 1] > '3')
            {
                return item;
            }
            star = item[dot + 1] - '0';
            return item.Substring(0, dot);
        }

        /// <summary>The numbers of a thing, with or without stars in its name. Null when it is not traded.</summary>
        public GoodsEntry Of(string item)
        {
            string plain = Plain(item, out _);
            return In(list, plain) ?? In(BuiltIn, plain) ?? Others?.Invoke(plain);
        }

        /// <summary>Goods that are written down somewhere else: the designs of furniture. Null for what it does not know.</summary>
        public static Func<string, GoodsEntry> Others;

        public float StarPercent(int star)
        {
            return star >= 3 ? star3_percent : star == 2 ? star2_percent : 100f;
        }

        /// <summary>What one is worth, also with stars ("tomato.3"). 0 when it is not traded.</summary>
        public long ValueOf(string item)
        {
            GoodsEntry entry = Of(item);
            Plain(item, out int star);
            return entry == null ? 0 : (long)Math.Round(entry.cents * StarPercent(star) / 100d, MidpointRounding.AwayFromZero);
        }

        public bool TownBuys(string item)
        {
            GoodsEntry entry = Of(item);
            return entry != null && entry.town;
        }

        public void Limit()
        {
            list = list ?? new GoodsEntry[0];
            for (int i = 0; i < list.Length; i++)
            {
                GoodsEntry e = list[i];
                e.cents = Mathf.Clamp(e.cents, 1, 1000000);
                e.export_percent = Mathf.Clamp(e.export_percent, 0f, 90f);
                // What comes in always costs more than what goes out brings, or somebody could live from carrying crates to and fro.
                e.import_percent = e.import_percent <= 0f ? 0f : Mathf.Clamp(e.import_percent, e.export_percent + 5f, 1000f);
                e.export_per_day = Mathf.Clamp(e.export_per_day, 0, 100000);
            }
            star2_percent = Mathf.Clamp(star2_percent, 100f, 500f);
            star3_percent = Mathf.Clamp(star3_percent, star2_percent, 1000f);
            fridge_factor = Mathf.Clamp(fridge_factor, 1f, 50f);
        }
    }
}
