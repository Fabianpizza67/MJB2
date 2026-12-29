using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Car dealers of players: the "dealers" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class DealerRules
    {
        /// <summary>What the harbour asks for a new car, in percent of the price at the dealer of the town. It is always more than that dealer gives for a used one.</summary>
        [Rule(50d, 100d, "Car dealers: what the harbour asks for a new car, in percent of the price in the town")] public float order_percent = 85f;
        [Rule(0.1d, 240d, "Car dealers: minutes until a new car comes from the harbour")] public float order_minutes = 10f;
        [Rule(1d, 100d, "Car dealers: cars that one company can have")] public int most_cars = 12;

        /// <summary>What the harbour gives for the cars of a company that stops, in percent of what they are worth. Never more than was paid.</summary>
        [Rule(0d, 80d, "Car dealers: what the cars of a company that stops bring, in percent of their worth")] public float stop_percent = 50f;
        public int most_price_cents = 100000000;

        /// <summary>How far from the walls of the building cars may be shown.</summary>
        public float reach_metres = 45f;

        /// <summary>A test drive: how long, how far from the dealer, how long the driver may be out of the car, and what is kept until it is back.</summary>
        [Rule(0.5d, 60d, "Test drives: minutes")] public float test_minutes = 5f;
        [Rule(100d, 20000d, "Test drives: metres from the dealer")] public float test_metres = 2500f;
        [Rule(5d, 600d, "Test drives: seconds out of the car before it is brought back")] public float test_out_seconds = 45f;
        public int test_deposit_cents = 5000;

        public void Limit(CarTradeRules cars)
        {
            order_percent = Mathf.Clamp(Mathf.Max(order_percent, cars.trade_in_percent + 5f), 50f, 100f);
            order_minutes = Mathf.Clamp(order_minutes, 0.1f, 240f);
            most_cars = Mathf.Clamp(most_cars, 1, 100);
            // Less than a car costs at the harbour, or somebody could earn by starting and stopping companies.
            stop_percent = Mathf.Clamp(stop_percent, 0f, Mathf.Min(80f, order_percent - 5f));
            most_price_cents = Mathf.Clamp(most_price_cents, 100, 1000000000);
            reach_metres = Mathf.Clamp(reach_metres, 5f, 100f);
            test_minutes = Mathf.Clamp(test_minutes, 0.5f, 60f);
            test_metres = Mathf.Clamp(test_metres, 100f, 20000f);
            test_out_seconds = Mathf.Clamp(test_out_seconds, 5f, 600f);
            test_deposit_cents = Mathf.Clamp(test_deposit_cents, 0, 10000000);
        }
    }

    /// <summary>People who drive others in their own car: the "rides" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class RideRules
    {
        public int start_cents = 300;
        public int per_km_cents = 250;
        public int least_cents = 500;

        /// <summary>The most that one ride can cost, however far it goes.</summary>
        public int most_cents = 10000;

        /// <summary>A driver hears of customers within this distance, and of people who wave within the shorter one.</summary>
        [Rule(100d, 20000d, "Rides: metres within which a driver hears of an order")] public float search_metres = 6000f;
        [Rule(10d, 500d, "Rides: metres within which a driver sees somebody wave")] public float wave_metres = 120f;
        [Rule(0.5d, 60d, "Rides: minutes until an order that nobody takes ends")] public float wait_minutes = 5f;

        /// <summary>Somebody who is out of the car this long has arrived.</summary>
        [Rule(3d, 300d, "Rides: seconds out of the car until the ride ends by itself")] public float out_seconds = 15f;

        public void Limit()
        {
            start_cents = Mathf.Clamp(start_cents, 0, 1000000);
            per_km_cents = Mathf.Clamp(per_km_cents, 0, 1000000);
            least_cents = Mathf.Clamp(least_cents, 0, 1000000);
            most_cents = Mathf.Clamp(most_cents, Mathf.Max(least_cents, 1), 10000000);
            search_metres = Mathf.Clamp(search_metres, 100f, 20000f);
            wave_metres = Mathf.Clamp(wave_metres, 10f, 500f);
            wait_minutes = Mathf.Clamp(wait_minutes, 0.5f, 60f);
            out_seconds = Mathf.Clamp(out_seconds, 3f, 300f);
        }
    }

    /// <summary>Calling 112 or 911: the "emergency" block of life.config.json.</summary>
    [Serializable]
    public sealed class EmergencyRules
    {
        /// <summary>How long a call stays on the map of the police and the doctors.</summary>
        [Rule(1d, 120d, "112: minutes that a call stays open")] public float open_minutes = 15f;

        /// <summary>Somebody can call again after this long.</summary>
        [Rule(0d, 600d, "112: seconds before the same person can report again")] public float again_seconds = 20f;

        public void Limit()
        {
            open_minutes = Mathf.Clamp(open_minutes, 1f, 120f);
            again_seconds = Mathf.Clamp(again_seconds, 0f, 600f);
        }
    }

    /// <summary>Things in the boot of a car: the "boot" block of life.config.json.</summary>
    [Serializable]
    public sealed class BootRules
    {
        /// <summary>One place for so many litres of boot. A crate or box in the boot takes the places of the litres it needs.</summary>
        [Rule(10d, 1000d, "Boot: litres for one place")] public float litres_per_place = 50f;
        [Rule(1d, 60d, "Boot: the most places")] public int most_places = 24;

        public void Limit()
        {
            litres_per_place = Mathf.Clamp(litres_per_place, 10f, 1000f);
            most_places = Mathf.Clamp(most_places, 1, 60);
        }
    }
}
