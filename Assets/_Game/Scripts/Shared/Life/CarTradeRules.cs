using System;
using UnityEngine;

namespace CityGame.Life
{
    [Serializable]
    public sealed class CarPrice
    {
        /// <summary>The id of the model in vehicles.config.json. A model that is not in the list is not for sale.</summary>
        public string model;
        public int cents;
    }

    /// <summary>The car dealer, the used cars, pumps, the garage and the driving school: the "cars" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class CarTradeRules
    {
        /// <summary>What a new car costs at the dealer.</summary>
        public CarPrice[] models =
        {
            new CarPrice { model = "zeppa_uno", cents = 90000 }, new CarPrice { model = "orvik_e", cents = 120000 }, new CarPrice { model = "lindro_familia", cents = 150000 },
            new CarPrice { model = "lindro_sedan", cents = 250000 }, new CarPrice { model = "astrel_terra", cents = 350000 }, new CarPrice { model = "corvane_halden", cents = 500000 },
            new CarPrice { model = "corvane_eq", cents = 600000 }, new CarPrice { model = "velcore_fulmine", cents = 1000000 }
        };

        /// <summary>Old used cars at the dealer: the same model, with dirt and some wear.</summary>
        public CarPrice[] used = { new CarPrice { model = "zeppa_uno", cents = 50000 } };

        /// <summary>How good every part of an old used car still is, out of 100.</summary>
        public int used_condition = 80;

        public int registration_cents = 2500;

        /// <summary>For the new papers when a player buys the car of another player. The buyer pays it on top of the price.</summary>
        public int transfer_cents = 1500;

        /// <summary>Bought cars somebody can have. Cars that the test lot lends do not count.</summary>
        public int max_bought = 5;

        /// <summary>A car loses this part of its new price every real day, down to the least; damage comes off as well.</summary>
        [Rule(0d, 100d, "Cars: percent of the new price that a bought car loses every day")] public float value_loss_percent_per_day = 1f;
        [Rule(0d, 100d, "Cars: a bought car keeps at least this percent of its new price")] public float least_value_percent = 30f;

        /// <summary>What the dealer gives of the value.</summary>
        [Rule(0d, 100d, "Cars: percent of the value that the dealer gives back")] public float trade_in_percent = 60f;
        public int max_advert_cents = 10000000;

        public int garage_callout_cents = 1250;
        public float pump_litres_per_second = 2.5f;
        public float charger_kwh_per_second = 1.5f;

        public int course_cents = 10000;
        public int test_cents = 5000;
        public int theory_questions = 15;
        public float theory_pass_percent = 80f;

        /// <summary>Small mistakes in the driving test that are still fine.</summary>
        public int test_minor_faults = 4;

        /// <summary>Only somebody with a driving licence can be a police officer.</summary>
        public bool police_requires_licence = true;

        public void Limit()
        {
            for (int i = 0; models != null && i < models.Length; i++)
            {
                models[i].cents = Mathf.Clamp(models[i].cents, 1, 1000000000);
            }
            for (int i = 0; used != null && i < used.Length; i++)
            {
                used[i].cents = Mathf.Clamp(used[i].cents, 1, 1000000000);
            }
            used_condition = Mathf.Clamp(used_condition, 10, 100);
            registration_cents = Mathf.Clamp(registration_cents, 0, 10000000);
            transfer_cents = Mathf.Clamp(transfer_cents, 0, 10000000);
            max_bought = Mathf.Clamp(max_bought, 0, 50);
            value_loss_percent_per_day = Mathf.Clamp(value_loss_percent_per_day, 0f, 100f);
            least_value_percent = Mathf.Clamp(least_value_percent, 0f, 100f);
            // Above 100 the dealer would give more than a car is worth.
            trade_in_percent = Mathf.Clamp(trade_in_percent, 0f, 100f);
            max_advert_cents = Mathf.Clamp(max_advert_cents, 100, 1000000000);
            garage_callout_cents = Mathf.Clamp(garage_callout_cents, 0, 10000000);
            pump_litres_per_second = Mathf.Clamp(pump_litres_per_second, 0.1f, 100f);
            charger_kwh_per_second = Mathf.Clamp(charger_kwh_per_second, 0.1f, 100f);
            course_cents = Mathf.Clamp(course_cents, 0, 10000000);
            test_cents = Mathf.Clamp(test_cents, 0, 10000000);
            theory_questions = Mathf.Clamp(theory_questions, 1, 30);
            theory_pass_percent = Mathf.Clamp(theory_pass_percent, 1f, 100f);
            test_minor_faults = Mathf.Clamp(test_minor_faults, 0, 50);
        }

        /// <summary>The new price of a model, or 0 when it is not for sale.</summary>
        public long PriceOf(string model)
        {
            return In(models, model);
        }

        /// <summary>The price of an old used one, or 0 when the dealer has none.</summary>
        public long UsedPriceOf(string model)
        {
            return In(used, model);
        }

        private static long In(CarPrice[] list, string model)
        {
            for (int i = 0; list != null && i < list.Length; i++)
            {
                if (list[i].model == model)
                {
                    return list[i].cents;
                }
            }
            return 0;
        }

        public int RightAnswersNeeded(int questions)
        {
            return Mathf.CeilToInt(questions * theory_pass_percent / 100f - 0.0001f);
        }
    }
}
