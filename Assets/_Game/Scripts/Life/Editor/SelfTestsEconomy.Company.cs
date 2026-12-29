using System;
using System.Text;
using CityGame.Companies;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>A shop that is played for two weeks with the real numbers: what is left of a day after goods, tax and rent.</summary>
    public static partial class SelfTestsEconomy
    {
        /// <summary>What a sensible new owner orders: the goods that the wholesale sells for half.</summary>
        private static readonly string[] Goods = { "sandwich", "cheese", "soda", "water", "bread_roll" };
        private const float PriceOfMarket = 0.95f;

        private static void CompanyDays()
        {
            long[] two = Shop(120, 14);
            long[] full = Shop(180, 14);
            long[] one = Shop(60, 14);
            long[] never = Shop(0, 3);
            Debug.Log("ECONOMY company profit a day in euros, owner online 60, 120, 180 minutes and never:\n" + Line(one) + "\n" + Line(two) + "\n" + Line(full) + "\n" + Line(never));
            Check(In(two[0], 100, 300) && In(full[0], 100, 300), "a new company earns 100 to 300 a day: " + two[0] / 100 + " with two hours, " + full[0] / 100 + " with three");
            Check(In(two[8], 400, 600) && In(full[8], 400, 600), "after a week 400 to 600: " + two[8] / 100 + " with two hours, " + full[8] / 100 + " with three");
            Check(two[13] - two[8] < 5000, "and it does not grow for ever: " + two[13] / 100);
            Check(never[0] < two[0] / 2, "without anybody there it is only a little: " + never[0] / 100);
        }

        private static string Line(long[] days)
        {
            StringBuilder text = new StringBuilder("ECONOMY ");
            for (int i = 0; i < days.Length; i++)
            {
                text.Append(days[i] / 100).Append(' ');
            }
            return text.ToString();
        }

        /// <summary>Profit in cents for each day: sales without tax, minus what the sold goods cost with delivery, minus the rent of the building.</summary>
        private static long[] Shop(int minutesOnline, int days)
        {
            LifeRig rig = Real(out _, 1000000);
            rig.Join(Ann);
            CompanyWorld all = rig.life.Companies;
            all.Watched = b => false;
            float hour = 12f;
            all.Hour = () => hour;
            all.Found(rig.life.Player(Ann), "Anns Winkel", out Company c);
            string no = all.Rent(rig.life.Player(Ann), c, 290);
            all.SetOpen(rig.life.Player(Ann), c, true);
            Check(no == null && all.IsOpen(c), "a shop for two weeks: " + no);
            long[] profit = new long[days];
            CompanyRules rules = rig.life.config.company;
            for (int day = 0; day < days; day++)
            {
                rig.now = rig.now.AddDays(1);
                rig.clock += 100000d;
                rig.life.Leave(Ann);
                long cost = 0;
                bool here = false;
                // From eight to ten in the evening is when most people play.
                int start = 21 * 60 - minutesOnline / 2;
                for (int step = 0; step < 14 * 120; step++)
                {
                    float minute = 8 * 60 + step * 0.5f;
                    hour = minute / 60f;
                    rig.clock += 30d;
                    bool on = minutesOnline > 0 && minute >= Math.Min(start, 22 * 60 - minutesOnline) && minute < Math.Min(start, 22 * 60 - minutesOnline) + minutesOnline;
                    if (on != here)
                    {
                        here = on;
                        if (on)
                        {
                            rig.Join(Ann);
                        }
                        else
                        {
                            rig.life.Leave(Ann);
                        }
                    }
                    Restock(all, c, rules);
                    all.DemandStep(30f);
                    cost += Sold(all, c, rules);
                }
                string today = DutchTime.Day(rig.now);
                CompanyDay d = all.DayOf(c.id, today);
                profit[day] = d.npc - d.tax - cost - rules.rent_per_day_cents;
            }
            return profit;
        }

        private static void Restock(CompanyWorld all, Company c, CompanyRules rules)
        {
            int at = 0;
            for (int f = 0; f < c.fittings.Count; f++)
            {
                for (int p = 0; c.fittings[f].kind == FittingKind.Shelf && p < c.fittings[f].places.Length && at < Goods.Length; p++, at++)
                {
                    c.fittings[f].places[p] = new StockPlace { item = Goods[at], amount = rules.shelf_place_amount, price = (long)(all.MarketPrice(Goods[at]) * PriceOfMarket) };
                }
            }
        }

        private static long Sold(CompanyWorld all, Company c, CompanyRules rules)
        {
            long cost = 0;
            for (int f = 0; f < c.fittings.Count; f++)
            {
                for (int p = 0; c.fittings[f].kind == FittingKind.Shelf && p < c.fittings[f].places.Length; p++)
                {
                    StockPlace s = c.fittings[f].places[p];
                    if (s != null)
                    {
                        long each = all.WholesalePrice(s.item);
                        cost += (rules.shelf_place_amount - s.amount) * (each + CompanyRules.Part(each, rules.delivery_percent));
                    }
                }
            }
            return cost;
        }
    }
}
