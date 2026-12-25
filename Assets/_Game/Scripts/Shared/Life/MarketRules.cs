using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The stalls on the market square: the "market" block of life.config.json.</summary>
    [Serializable]
    public sealed class MarketRules
    {
        /// <summary>From the account of the company: the first day at once, then every midnight. Who cannot pay loses the stall, without a debt.</summary>
        public int rent_per_day_cents = 400;

        /// <summary>There are only a few stalls. 0 = no limit.</summary>
        public int most_per_company = 1;
        public int most_per_owner = 2;

        /// <summary>The most of one thing on each of the eight places of a stall.</summary>
        public int place_amount = 30;

        /// <summary>Hours of the market, on the clock of the game. The same number twice is the whole day.</summary>
        public int from_hour = 8;
        public int until_hour = 18;

        /// <summary>So close to the stall somebody of the company has to stand, or town people walk past it.</summary>
        public float seller_metres = 8f;

        /// <summary>How many customers a stall has next to a shop with the same goods and prices.</summary>
        public float pull_percent = 80f;

        public void Limit()
        {
            rent_per_day_cents = Mathf.Clamp(rent_per_day_cents, 0, 10000000);
            most_per_company = Mathf.Clamp(most_per_company, 0, 100);
            most_per_owner = Mathf.Clamp(most_per_owner, 0, 100);
            place_amount = Mathf.Clamp(place_amount, 1, 1000);
            from_hour = Mathf.Clamp(from_hour, 0, 24);
            until_hour = Mathf.Clamp(until_hour, 0, 24);
            seller_metres = Mathf.Clamp(seller_metres, 2f, 60f);
            pull_percent = Mathf.Clamp(pull_percent, 0f, 200f);
        }
    }
}
