using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What one kind of bike costs new.</summary>
    [Serializable]
    public sealed class BikePrice
    {
        public string model;
        public int cents;
    }

    /// <summary>The "bikes" part of life.config.json: the bike shop, rental bikes and getting a lost bike back.</summary>
    [Serializable]
    public sealed class BikeRules
    {
        public BikePrice[] bikes =
        {
            new BikePrice { model = "granny", cents = 3000 }, new BikePrice { model = "city", cents = 7000 }, new BikePrice { model = "sport", cents = 12500 },
            new BikePrice { model = "electric", cents = 20000 }
        };

        /// <summary>For one ride on a rental bike, however long.</summary>
        public int rent_cents = 50;

        /// <summary>A rental bike that its rider left somewhere goes back to its rack after this many minutes.</summary>
        public float rent_wait_minutes = 5f;

        /// <summary>Bikes somebody can own.</summary>
        public int max_bikes = 5;

        /// <summary>What the shop gives back of the price.</summary>
        [Rule(0d, 100d, "Bikes: percent of the price that the shop gives back")] public float trade_in_percent = 60f;

        /// <summary>Getting a bike back that is lost, sunk or far away.</summary>
        public int recovery_cents = 500;

        /// <summary>Riding off this far on somebody else's bike is theft.</summary>
        public float theft_metres = 15f;

        public int PriceOf(string model)
        {
            for (int i = 0; bikes != null && i < bikes.Length; i++)
            {
                if (bikes[i] != null && bikes[i].model == model)
                {
                    return bikes[i].cents;
                }
            }
            return 0;
        }

        public void Limit()
        {
            for (int i = 0; bikes != null && i < bikes.Length; i++)
            {
                bikes[i].cents = Mathf.Clamp(bikes[i].cents, 1, 100000000);
            }
            rent_cents = Mathf.Clamp(rent_cents, 0, 1000000);
            rent_wait_minutes = Mathf.Clamp(rent_wait_minutes, 0.1f, 1440f);
            max_bikes = Mathf.Clamp(max_bikes, 1, 50);
            trade_in_percent = Mathf.Clamp(trade_in_percent, 0f, 100f);
            recovery_cents = Mathf.Clamp(recovery_cents, 0, 1000000);
            theft_metres = Mathf.Clamp(theft_metres, 1f, 1000f);
        }
    }

    /// <summary>The "transit" part of life.config.json: bus fares and the timetable.</summary>
    [Serializable]
    public sealed class TransitRules
    {
        /// <summary>A ride costs base_cents plus cents_per_km for the way that was ridden, and never more than most_cents.</summary>
        public int base_cents = 75;
        public int cents_per_km = 25;
        public int most_cents = 200;

        /// <summary>Buses on the line. 0 = no buses.</summary>
        public int buses = 4;

        public long Fare(float metres)
        {
            return Math.Min(most_cents, base_cents + (long)Math.Round(Math.Max(0f, metres) * (double)cents_per_km / 1000d));
        }

        public void Limit()
        {
            base_cents = Mathf.Clamp(base_cents, 0, 100000);
            cents_per_km = Mathf.Clamp(cents_per_km, 0, 100000);
            most_cents = Mathf.Clamp(most_cents, base_cents, 1000000);
            buses = Mathf.Clamp(buses, 0, 6);
        }
    }
}
