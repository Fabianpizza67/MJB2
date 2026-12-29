using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>One kind of boat: what it costs to buy and to rent.</summary>
    [Serializable]
    public sealed class BoatPrice
    {
        public string model;
        public int cents;

        /// <summary>For every minute. A rental starts with rent_first_minutes at once.</summary>
        public int rent_cents_per_minute;
    }

    /// <summary>The "water" part of life.config.json: the tow service and boats.</summary>
    [Serializable]
    public sealed class WaterRules
    {
        /// <summary>Bringing a car back that lies in the water.</summary>
        public int tow_cents = 7500;

        public BoatPrice[] boats =
        {
            new BoatPrice { model = "rowboat", cents = 25000, rent_cents_per_minute = 25 }, new BoatPrice { model = "motorboat", cents = 150000, rent_cents_per_minute = 75 },
            new BoatPrice { model = "yacht", cents = 1500000, rent_cents_per_minute = 300 }
        };

        public int rent_first_minutes = 10;

        /// <summary>Boats somebody can own.</summary>
        public int max_boats = 3;

        /// <summary>What the dealer gives back of the new price.</summary>
        [Rule(0d, 100d, "Boats: percent of the price that the marina gives back")] public float boat_trade_in_percent = 60f;
        public int boat_fuel_cents_per_litre = 210;
        public int boat_key_cents = 1000;

        /// <summary>Getting an own boat back that sank or is lost: a part of its price, at least this much.</summary>
        public int recovery_least_cents = 2500;
        [Rule(0d, 100d, "Boats: what getting a sunk boat back costs, in percent of its price")] public float recovery_percent = 2f;

        /// <summary>Chance per minute, in percent, that a small boat on the open sea capsizes in a storm.</summary>
        public float capsize_percent_per_minute = 25f;

        public int PriceOf(string model)
        {
            return Find(model)?.cents ?? 0;
        }

        public BoatPrice Find(string model)
        {
            for (int i = 0; boats != null && i < boats.Length; i++)
            {
                if (boats[i] != null && boats[i].model == model)
                {
                    return boats[i];
                }
            }
            return null;
        }

        public long RecoveryOf(string model)
        {
            return Math.Max(recovery_least_cents, (long)Math.Floor(PriceOf(model) * (double)recovery_percent / 100d));
        }

        public void Limit()
        {
            tow_cents = Mathf.Clamp(tow_cents, 0, 10000000);
            for (int i = 0; boats != null && i < boats.Length; i++)
            {
                boats[i].cents = Mathf.Clamp(boats[i].cents, 1, 1000000000);
                boats[i].rent_cents_per_minute = Mathf.Clamp(boats[i].rent_cents_per_minute, 0, 1000000);
            }
            rent_first_minutes = Mathf.Clamp(rent_first_minutes, 1, 600);
            max_boats = Mathf.Clamp(max_boats, 0, 20);
            // Above 100 the dealer would give more than a boat costs.
            boat_trade_in_percent = Mathf.Clamp(boat_trade_in_percent, 0f, 100f);
            boat_fuel_cents_per_litre = Mathf.Clamp(boat_fuel_cents_per_litre, 0, 100000);
            boat_key_cents = Mathf.Clamp(boat_key_cents, 0, 1000000);
            recovery_least_cents = Mathf.Clamp(recovery_least_cents, 0, 10000000);
            recovery_percent = Mathf.Clamp(recovery_percent, 0f, 100f);
            capsize_percent_per_minute = Mathf.Clamp(capsize_percent_per_minute, 0f, 100f);
        }
    }
}
