using System;
using System.Globalization;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>The bike shop, the sheds, and getting a bike back with the phone.</summary>
    public sealed partial class BikeWorld
    {
        private const float ShedReach = 6f;
        private const float ShopReach = 25f;

        private void AddMenus()
        {
            life.AddMenu("bikeshop", (p, a) => Near(p, BikePlaces.ShopDesk, BikePlaces.DeskReach) ? life.Blocked(p.client) : "Walk up to the bike shop first.", ShopPage, ShopAct);
            life.AddMenu("bikeshed", (p, a) => ShedOf(a, out BikeShed shed) && Near(p, shed.Front(1f), BikePlaces.DeskReach) ? life.Blocked(p.client) : "Stand at the doors of the shed.", ShedPage, ShedAct);
        }

        private bool Near(LifePlayer player, Vector3 place, float reach)
        {
            Vector3? at = life.Where(player.client);
            return at.HasValue && Flat(at.Value, place) <= reach && at.Value.y < 4f;
        }

        private static bool ShedOf(string arg, out BikeShed shed)
        {
            bool ok = int.TryParse(arg, NumberStyles.None, CultureInfo.InvariantCulture, out int i) && i < BikePlaces.Sheds.Length;
            shed = ok ? BikePlaces.Sheds[i] : default;
            return ok;
        }

        private static bool Numbers(string act, string word, out long a, out long b)
        {
            a = 0;
            b = 0;
            string[] parts = act.Split(' ');
            return parts.Length == 3 && parts[0] == word && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out a) && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out b);
        }

        private BikeEntry Mine(LifePlayer player, long id)
        {
            BikeEntry b = Find(id);
            return b != null && !b.Rental && b.owner == player.owner ? b : null;
        }

        // ---------------------------------------------------------------- the shop

        private MenuPage ShopPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Bike shop", text = "Every bike has a bell, lights, a lock, a back rack for a friend and its own frame number." };
            BikeSpec spec = arg.Length > 0 && arg != BikeSpec.Rental ? BikeSpec.Of(arg) : null;
            if (spec != null)
            {
                long cents = Rules.PriceOf(spec.id);
                page.title = spec.name;
                page.text = Money.Format(cents) + ". " + spec.about + " Up to " + Mathf.RoundToInt(spec.ride.topSpeed * 3.6f) + " km/h.";
                page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
                for (int i = 0; i < BikePaints.Names.Length; i++)
                {
                    page.Button("Buy it in " + BikePaints.Names[i].ToLowerInvariant(), "buy " + i + " " + cents, true);
                }
                return page.Button("Back", "back");
            }
            for (int i = 0; i < BikeSpec.All.Length; i++)
            {
                if (BikeSpec.All[i].id != BikeSpec.Rental && Rules.PriceOf(BikeSpec.All[i].id) > 0)
                {
                    page.Button(BikeSpec.All[i].name + "   " + Money.Format(Rules.PriceOf(BikeSpec.All[i].id)), "model " + BikeSpec.All[i].id);
                }
            }
            foreach (BikeEntry b in OwnedBy(player.owner))
            {
                string no = WhyNotSell(player, b);
                if (no != null)
                {
                    page.Line("Your " + Describe(b) + ": " + no);
                }
                else
                {
                    page.Button(TradeIn(b) > 0 ? "Sell your " + Describe(b) + " for " + Money.Format(TradeIn(b)) : "Give away your old " + Describe(b) + " (it is worth nothing)", "sell " + b.id + " " + TradeIn(b), true);
                }
            }
            return page;
        }

        private string ShopAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            if (act == "back" || act.StartsWith("model ", StringComparison.Ordinal))
            {
                life.GoTo(act == "back" ? "bikeshop" : "bikeshop:" + act.Substring(6));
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
            string answer = Buy(player, arg, (int)Math.Min(paint, 1000), seen, out BikeEntry bike);
            if (bike != null)
            {
                life.GoTo("bikeshop");
            }
            return answer;
        }

        public string Buy(LifePlayer player, string model, int paint, long seen, out BikeEntry bike)
        {
            bike = null;
            BikeSpec spec = BikeSpec.Of(model);
            long cents = Rules.PriceOf(model);
            if (spec == null || model == BikeSpec.Rental || cents <= 0 || paint < 0 || paint >= BikePaints.Names.Length)
            {
                return "That bike is not for sale.";
            }
            if (cents != seen)
            {
                return "The price has changed. Have another look.";
            }
            if (OwnedBy(player.owner).Count >= Rules.max_bikes)
            {
                return "You have " + Rules.max_bikes + " bikes. Sell one first.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player, cents, "Bike: " + spec.name, change);
            if (no != null)
            {
                return no;
            }
            bike = Add(player.owner, model, paint, cents, BikePlaces.ShopDesk);
            Write(change, bike);
            life.Store(change);
            LifeWorld.Log(life.Person(player.owner).username + " bought bike " + FrameText(bike.id) + " (" + model + ") for " + cents + " cents.");
            return "It is yours! Frame " + FrameText(bike.id) + ", locked, " + (bike.place == BikePlace.Shed ? "in a bike shed." : Flat(bike.at, BikePlaces.Shop) < 20f ? "in the rack beside the shop." : "in the rack near " + LifeWorld.PlaceName(bike.at) + ".");
        }

        /// <summary>The free old bike of a new player, in the rack nearest to them. Returns what to say, or null when there is none.</summary>
        public string GiveOld(long owner, Vector3 near)
        {
            string model = life.config.start.free_bike;
            BikeSpec spec = model.Length > 0 && model != BikeSpec.Rental ? BikeSpec.Of(model) : null;
            if (spec == null)
            {
                return null;
            }
            BikeEntry b = Add(owner, model, (int)(owner % BikePaints.Names.Length), 0, near);
            LifeChange change = new LifeChange();
            Write(change, b);
            life.Store(change);
            LifeWorld.Log(life.Person(owner).username + " got the free old bike " + FrameText(b.id) + ".");
            return "An old bike is yours, for free: frame " + FrameText(b.id) + ", " + (b.place == BikePlace.Shed ? "in a bike shed" : "in the rack near " + LifeWorld.PlaceName(b.at)) + ".";
        }

        private BikeEntry Add(long owner, string model, int paint, long cents, Vector3 near)
        {
            BikeEntry b = new BikeEntry { id = nextBike++, model = model, paint = paint, owner = owner, locked = true, cents = cents, bought = life.Now() };
            if (!PutInRack(b, near))
            {
                // Every rack in the city is full: it waits in a shed.
                b.place = BikePlace.Shed;
                b.at = near;
            }
            bikes.Add(b.id, b);
            Appear(b);
            return b;
        }

        public long TradeIn(BikeEntry b)
        {
            // Never more than a part of what a new one costs now, also when it was dearer once. The free old bike was not paid for.
            long now = Rules.PriceOf(b.model);
            return (long)Math.Floor((now > 0 ? Math.Min(b.cents, now) : b.cents) * (double)Rules.trade_in_percent / 100d);
        }

        private string WhyNotSell(LifePlayer player, BikeEntry b)
        {
            return b == null || b.Rental || b.owner != player.owner ? "that is not your bike." : b.stolen.HasValue ? "it is reported stolen." : b.Ridden ? "somebody is riding it."
                : b.place == BikePlace.Shed || b.place == BikePlace.Out && Flat(b.at, BikePlaces.Shop) < ShopReach ? null : "bring it here to sell it.";
        }

        public string Sell(LifePlayer player, long id, long seen)
        {
            BikeEntry b = Find(id);
            string no = WhyNotSell(player, b);
            if (no != null)
            {
                return "Sorry, " + no;
            }
            long cents = TradeIn(b);
            if (cents != seen)
            {
                return "It is worth something else now. Have another look.";
            }
            LifeChange change = new LifeChange();
            if (cents > 0 && !Companies.CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, life.WalletOf(player.client), MoneyKind.Bank, cents, "Sold a bike", change))
            {
                return "Not now.";
            }
            Forget(b, change);
            life.Store(change);
            LifeWorld.Log(life.Person(player.owner).username + " sold bike " + FrameText(b.id) + " for " + cents + " cents.");
            return cents > 0 ? "Sold. " + Money.Format(cents) + " is on your bank account." : "Thank you. We take it to the scrap yard.";
        }

        private void Forget(BikeEntry b, LifeChange change)
        {
            Empty(b, "This bike is taken away.");
            change.Delete(LifeTables.Bikes, b.id);
            bikes.Remove(b.id);
            Gone(b);
        }

        // ---------------------------------------------------------------- the sheds

        private MenuPage ShedPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Bike shed", text = "Bikes in a shed are safe and dry. You can take them out at any shed." };
            ShedOf(arg, out BikeShed shed);
            foreach (BikeEntry b in OwnedBy(player.owner))
            {
                if (b.place == BikePlace.Shed)
                {
                    page.Button("Take out your " + Describe(b), "take " + b.id + " 0");
                }
                else if (b.place == BikePlace.Out && !b.Ridden && Flat(b.at, shed.Front(1f)) < ShedReach)
                {
                    page.Button("Put away your " + Describe(b), "store " + b.id + " 0");
                }
            }
            return page.rows.Count == 0 ? page.Line("Bring your bike to the doors to put it away.") : page;
        }

        private string ShedAct(LifePlayer player, string arg, string act, string typed)
        {
            ShedOf(arg, out BikeShed shed);
            if (Numbers(act, "store", out long id, out _))
            {
                BikeEntry b = Mine(player, id);
                if (b == null || b.place != BikePlace.Out || b.Ridden || Flat(b.at, shed.Front(1f)) >= ShedReach)
                {
                    return "Bring your bike to the doors first.";
                }
                b.place = BikePlace.Shed;
                b.stolen = null;
                Gone(b);
                Store(b);
                return "Your bike is in the shed.";
            }
            if (Numbers(act, "take", out id, out _))
            {
                BikeEntry b = Mine(player, id);
                if (b == null || b.place != BikePlace.Shed)
                {
                    return null;
                }
                Vector3 to = shed.Front(1.3f, 2.4f);
                for (int i = 0; i < 6 && !SlotFree(to, b); i++)
                {
                    to = shed.Front(1.3f, 2.4f + 0.7f * (i + 1));
                }
                b.place = BikePlace.Out;
                Put(b, to, shed.yaw);
                Appear(b);
                Store(b);
                return "Your bike stands beside the doors" + (b.locked ? ", locked." : ".");
            }
            return null;
        }

        // ---------------------------------------------------------------- on the phone, on the page of the tow service

        private static string WhereIs(BikeEntry b)
        {
            return b.place == BikePlace.Shed ? "in a bike shed" : b.place == BikePlace.Lost ? "in the water" : b.Ridden ? "being ridden, near " + LifeWorld.PlaceName(b.at) : "near " + LifeWorld.PlaceName(b.at) + (b.locked ? ", locked" : ", NOT locked");
        }

        public void AddToPhone(LifePlayer player, MenuPage page)
        {
            foreach (BikeEntry b in OwnedBy(player.owner))
            {
                page.Line("Your " + Describe(b) + " (" + FrameText(b.id) + ") is " + WhereIs(b) + ".");
                if (b.place != BikePlace.Shed && !b.Ridden)
                {
                    page.Button("Bring it to the bike rack nearest to me   " + Money.Format(Rules.recovery_cents), "bike " + b.id + " " + Rules.recovery_cents, true);
                }
            }
        }

        /// <summary>Null when the act is about something else.</summary>
        public string PhoneAct(LifePlayer player, string act)
        {
            return Numbers(act, "bike", out long id, out long seen) ? Recover(player, id, seen) : null;
        }

        public string Recover(LifePlayer player, long id, long seen)
        {
            BikeEntry b = Mine(player, id);
            if (b == null || b.Ridden || b.place == BikePlace.Shed)
            {
                return b == null ? "That is not your bike." : b.Ridden ? "Somebody is riding it. Report it to the police." : "It is safe in a shed.";
            }
            if (seen != Rules.recovery_cents)
            {
                return "The price has changed. Have another look.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player, seen, "Bike recovery", change);
            if (no != null)
            {
                return no;
            }
            if (!PutInRack(b, life.Where(player.client) ?? BikePlaces.ShopDesk))
            {
                b.place = BikePlace.Shed;
                Gone(b);
            }
            b.stolen = null;
            SetLock(b, true);
            Appear(b);
            Write(change, b);
            life.Store(change);
            LifeWorld.Log(life.Person(player.owner).username + " paid " + seen + " cents to get bike " + FrameText(b.id) + " back.");
            return "Your bike is " + (b.place == BikePlace.Shed ? "in the bike shed, all racks are full." : "in the rack near " + LifeWorld.PlaceName(b.at) + ", locked.");
        }
    }
}
