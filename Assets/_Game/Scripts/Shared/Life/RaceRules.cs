using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The "races" part of life.config.json: the circuit, the pit lane, organised races and betting.</summary>
    [Serializable]
    public sealed class RaceRules
    {
        /// <summary>The most somebody can ask as entry fee, and the most somebody can bet on one race.</summary>
        public int max_fee_cents = 50000;
        public int max_bet_cents = 10000;
        public int max_drivers = 12;

        /// <summary>Signing up and betting, and then driving to the start.</summary>
        public int signup_seconds = 180;
        public int grid_seconds = 60;

        /// <summary>How long the others can still finish after the winner, and the longest time for one lap.</summary>
        public int finish_seconds = 120;
        public int lap_most_seconds = 240;

        /// <summary>Added to the time of somebody who drove off before the lights went out.</summary>
        public int false_start_seconds = 10;

        /// <summary>The entry fees for the first, second and third, in percent. What is not given out goes to the winner.</summary>
        public int[] prize_percent = { 60, 30, 10 };

        /// <summary>The work of the pit crew, on top of the damage and the petrol.</summary>
        public int pit_cents = 500;
        public float pit_repair_seconds = 6f;
        public float pit_litres_per_second = 6f;

        public void Limit()
        {
            max_fee_cents = Mathf.Clamp(max_fee_cents, 0, 10000000);
            max_bet_cents = Mathf.Clamp(max_bet_cents, 0, 10000000);
            max_drivers = Mathf.Clamp(max_drivers, 2, 20);
            signup_seconds = Mathf.Clamp(signup_seconds, 10, 1800);
            grid_seconds = Mathf.Clamp(grid_seconds, 10, 600);
            finish_seconds = Mathf.Clamp(finish_seconds, 5, 900);
            lap_most_seconds = Mathf.Clamp(lap_most_seconds, 60, 1800);
            false_start_seconds = Mathf.Clamp(false_start_seconds, 0, 120);
            pit_cents = Mathf.Clamp(pit_cents, 0, 1000000);
            pit_repair_seconds = Mathf.Clamp(pit_repair_seconds, 0f, 120f);
            pit_litres_per_second = Mathf.Clamp(pit_litres_per_second, 0.5f, 100f);
            int sum = 0;
            prize_percent = prize_percent == null || prize_percent.Length == 0 ? new[] { 100 } : prize_percent;
            for (int i = 0; i < prize_percent.Length; i++)
            {
                prize_percent[i] = Mathf.Clamp(prize_percent[i], 0, 100 - sum);
                sum += prize_percent[i];
            }
        }
    }
}
