using System;
using System.Globalization;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>The pages of the rental desk, the dealer and the pump, and the boats on the phone.</summary>
    public sealed partial class BoatWorld
    {
        private void AddMenus()
        {
            life.AddMenu("boatrent", (p, a) => At(p, BoatPlaces.Rental, "Walk up to the rental desk first."), RentPage, RentAct);
            life.AddMenu("boatdealer", (p, a) => At(p, BoatPlaces.Dealer, "Walk up to the boat dealer first."), DealerPage, DealerAct);
            life.AddMenu("boatpump", (p, a) => At(p, BoatPlaces.Pump, "Stand at the pump."), PumpPage, PumpAct);
        }

        private string At(LifePlayer player, Vector3 place, string no)
        {
            Vector3? at = life.Where(player.client);
            return !at.HasValue || Flat(at.Value, place.x, place.z) > BoatPlaces.DeskReach || at.Value.y > 4f ? no : life.Blocked(player.client);
        }

        private static bool Numbers(string act, string word, out long a, out long b)
        {
            a = 0;
            b = 0;
            string[] parts = act.Split(' ');
            return parts.Length == 3 && parts[0] == word && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out a) && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out b);
        }

        private static string PayWith(LifePlayer player)
        {
            return "Pay with: " + (player.payCash ? "cash" : "bank card");
        }

        private MenuPage RentPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage
            {
                title = "Boat rental", text = "You pay the first " + Rules.rent_first_minutes + " minutes now and every minute after that by itself. Whole minutes you do not use are paid back when you return the boat to the marina."
            };
            BoatRental r = RentalOf(player.owner);
            if (r != null)
            {
                page.Line("You rent a " + r.boat.Spec.name.ToLowerInvariant() + (AtMarina(r.boat) ? ". It lies in the marina." : ". It is not in the marina."));
                return page.Button("Return the boat", "return");
            }
            for (int i = 0; i < BoatSpec.All.Length; i++)
            {
                BoatPrice price = Rules.Find(BoatSpec.All[i].id);
                if (price != null)
                {
                    long cents = (long)price.rent_cents_per_minute * Rules.rent_first_minutes;
                    page.Button(BoatSpec.All[i].name + ", " + BoatSpec.All[i].seats.Length + " places   " + Money.Format(cents) + ", then " + Money.Format(price.rent_cents_per_minute) + " a minute", "rent " + i + " " + cents, true);
                }
            }
            return page.Button(PayWith(player), "with");
        }

        private string RentAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            return act == "return" ? Return(player) : Numbers(act, "rent", out long i, out long seen) && i < BoatSpec.All.Length ? Rent(player, BoatSpec.All[i].id, seen) : null;
        }

        private MenuPage DealerPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Boat dealer", text = "A new boat comes with a key, half a tank and a place in the marina." };
            BoatSpec spec = BoatSpec.Of(arg);
            if (spec != null)
            {
                long cents = Rules.PriceOf(spec.id);
                page.title = spec.name;
                page.text = Money.Format(cents) + ". " + spec.seats.Length + " places, " + spec.length.ToString("0.0", CultureInfo.InvariantCulture) + " m long, " + Mathf.RoundToInt(spec.topSpeed * 3.6f) + " km/h"
                    + (spec.UsesFuel ? ", a tank of " + spec.fuelLitres.ToString("0") + " L." : ". No petrol needed.") + (spec.capsizes ? " Not made for storms." : string.Empty);
                page.Button(PayWith(player), "with");
                for (int i = 0; i < BoatPaints.Names.Length; i++)
                {
                    page.Button("Buy it in " + BoatPaints.Names[i].ToLowerInvariant(), "buy " + i + " " + cents, true);
                }
                return page.Button("Back", "back");
            }
            for (int i = 0; i < BoatSpec.All.Length; i++)
            {
                if (Rules.PriceOf(BoatSpec.All[i].id) > 0)
                {
                    page.Button(BoatSpec.All[i].name + "   " + Money.Format(Rules.PriceOf(BoatSpec.All[i].id)), "model " + BoatSpec.All[i].id);
                }
            }
            foreach (BoatEntry b in OwnedBy(player.owner))
            {
                string no = WhyNotSell(player, b);
                if (no != null)
                {
                    page.Line("Your " + b.Spec.name.ToLowerInvariant() + ": " + no);
                }
                else
                {
                    page.Button("Sell your " + b.Spec.name.ToLowerInvariant() + " for " + Money.Format(TradeIn(b)), "sell " + b.id + " " + TradeIn(b), true);
                }
            }
            return page;
        }

        private string DealerAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            if (act == "back" || act.StartsWith("model ", StringComparison.Ordinal))
            {
                life.GoTo(act == "back" ? "boatdealer" : "boatdealer:" + act.Substring(6));
                return null;
            }
            if (Numbers(act, "sell", out long id, out long worth))
            {
                return Sell(player, id, worth);
            }
            if (!Numbers(act, "buy", out long paint, out long seen))
            {
                return null;
            }
            string answer = Buy(player, arg, (int)Math.Min(paint, 1000), seen, out BoatEntry boat);
            if (boat != null)
            {
                life.GoTo("boatdealer");
            }
            return answer;
        }

        private MenuPage PumpPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Boat pump", text = Money.Format(Rules.boat_fuel_cents_per_litre) + " per litre." };
            BoatEntry b = AtPump(player);
            if (b == null)
            {
                return page.Line("Bring a boat you have the key of alongside. This is the end of pier 2.");
            }
            long full = FuelCost(b);
            page.Line(b.Spec.name + ": " + b.fuel.ToString("0") + " of " + b.Spec.fuelLitres.ToString("0") + " L");
            if (b.Spec.fuelLitres - b.fuel < 0.1f)
            {
                return page.Line("The tank is full.");
            }
            page.Button("Fill it up   " + Money.Format(full), "take " + full + " 0");
            foreach (int euros in new[] { 10, 25, 50, 100 })
            {
                if (euros * 100 < full)
                {
                    page.Button("For " + Money.Format(euros * 100), "take " + euros * 100 + " 0");
                }
            }
            return page.Button(PayWith(player), "with");
        }

        private string PumpAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            return Numbers(act, "take", out long most, out _) ? Fuel(player, most) : null;
        }

        // ---------------------------------------------------------------- on the phone, on the page of the tow service

        public void AddToPhone(LifePlayer player, MenuPage page)
        {
            foreach (BoatEntry b in OwnedBy(player.owner))
            {
                string where = b.sunk ? "on the bottom" : AtMarina(b) ? "in the marina, " + BerthName(b.pose) : Moored(b) ? "at a public dock" : "at anchor";
                page.Line("Your " + b.Spec.name.ToLowerInvariant() + " is " + where + "." + (b.Spec.UsesFuel ? " Fuel " + b.fuel.ToString("0") + " L." : string.Empty));
                if (WhyNotRecover(b) == null)
                {
                    long cents = Rules.RecoveryOf(b.model);
                    page.Button("Bring it back to the marina   " + Money.Format(cents), "boat " + b.id + " " + cents, true);
                }
                page.Button(b.locked ? "Unlock it" : "Lock it", "lock " + b.id + " 0");
                page.Button("Give a key to the person in front of me   " + Money.Format(Rules.boat_key_cents), "key " + b.id + " " + Rules.boat_key_cents, true);
                if (b.keys.Count > 0)
                {
                    page.Button("New locks: take back " + b.keys.Count + " key(s)", "nokeys " + b.id + " 0", true);
                }
            }
        }

        public string PhoneAct(LifePlayer player, string act)
        {
            return Numbers(act, "boat", out long id, out long seen) ? Recover(player, id, seen) : Numbers(act, "lock", out id, out _) ? ToggleLock(player, id)
                : Numbers(act, "key", out id, out seen) ? GiveKey(player, id, seen) : Numbers(act, "nokeys", out id, out _) ? TakeKeys(player, id) : null;
        }
    }
}
