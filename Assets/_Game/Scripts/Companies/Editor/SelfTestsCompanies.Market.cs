using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Rides;
using CityGame.Vehicles;
using CityGame.World.Expansion;
using UnityEngine;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Stalls on the market: renting, filling, players and town people who buy there, town workers behind it, and every way in which a stall ends.</summary>
    public static partial class SelfTestsCompanies
    {
        private const string Stall3 = "stall:2";
        private const string MarketDay = "2026-12-22";

        private static void Market()
        {
            RentingStalls();
            BuyingAtStalls();
            TownAtStalls();
            HelpAtStalls();
            LosingStalls();
            StallsInTheCity();
        }

        /// <summary>Ann has a company with money and a stall; she and Bob stand at it.</summary>
        private static LifeRig AtTheStall(out TestWalletService wallet, out Company c, out MarketStall stall)
        {
            LifeRig rig = Open(out wallet, out c);
            CompanyWorld all = rig.life.Companies;
            all.SetOpen(rig.life.Player(Ann), c, false);
            all.PutIn(rig.life.Player(Ann), c, 20000);
            rig.places[Ann] = MarketPlan.Front(2, -0.5f);
            rig.places[Bob] = MarketPlan.Front(2, 0.6f);
            string answer = rig.Choose(Ann, Stall3, "Rent it for");
            stall = all.Stall(2);
            Check(stall != null && stall.company == c, "Ann has a stall: " + answer);
            return rig;
        }

        private static void Lay(LifeRig rig, MarketStall stall, int place, string item, int number)
        {
            rig.Give(Ann, item, number);
            string answer = rig.life.Companies.PutGoods(rig.life.Player(Ann), stall.company, stall.table, place, item, int.MaxValue);
            Check(stall.table.places[place] != null && stall.table.places[place].amount >= number, "on the stall: " + answer);
        }

        private static int Everywhere(LifeRig rig, Company c, string item)
        {
            int n = rig.Count(Ann, item) + rig.Count(Bob, item) + rig.Count(Cor, item);
            for (int i = 0; i < c.fittings.Count; i++)
            {
                foreach (StockPlace s in c.fittings[i].places)
                {
                    n += s != null && s.item == item ? s.amount : 0;
                }
            }
            for (int box = 0; box < c.boxes.Length; box++)
            {
                n += c.boxes[box].TryGetValue(item, out Pile pile) ? pile.amount : 0;
            }
            return n;
        }

        private static void RentingStalls()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            string town = WalletAccounts.Government;
            Check(rig.Choose(Ann, Stall3, "Rent it for").Contains("Walk up") && all.Stall(2) == null, "a stall is rented at the stall itself");
            Check(rig.Choose(Ann, "stall:99", "Rent it for").Contains("not here") && rig.Choose(Ann, "stall:-1", "Rent it for").Contains("not here"), "there are only so many");
            rig.places[Ann] = rig.places[Bob] = rig.places[Cor] = MarketPlan.Front(2, 0.6f);
            Check(rig.Choose(Ann, Stall3, "Rent it for").Contains("does not have") && all.Stall(2) == null, "without money in the account of the company nothing is rented");
            all.PutIn(rig.life.Player(Ann), c, 10000);
            Check(rig.Read(Bob, Stall3).Contains("Only for people with a company"), "somebody without a company sees what it is");
            all.Found(rig.life.Player(Bob), "Kraam van Bob", out Company b);
            all.PutIn(rig.life.Player(Bob), b, 5000);
            long before = wallet.GetBank(town);
            MenuPage anns = rig.life.Open(Ann, Stall3, out _);
            MenuPage bobs = rig.life.Open(Bob, Stall3, out _);
            rig.life.Choose(Ann, Stall3, anns.serial, anns.rows[0].act, string.Empty, out string got);
            rig.life.Choose(Bob, Stall3, bobs.serial, bobs.rows[0].act, string.Empty, out string late);
            Check(all.Stall(2)?.company == c && wallet.GetBank(b.Account) == 5000, "two want one stall: the first gets it, the other pays nothing: " + got + " / " + late);
            Check(wallet.GetBank(c.Account) == 9600 && wallet.GetBank(town) == before + 400 && all.DayOf(c.id, MarketDay).rent == 2400, "the first day is paid at once, from the account: " + wallet.GetBank(c.Account));
            Check(b.premises == null, "a company without a building can rent one too");
            rig.places[Ann] = rig.places[Bob] = MarketPlan.Front(4, 0.6f);
            Check(rig.Choose(Ann, "stall:4", "Rent it for Anns").Contains("a company can rent at most 1") && all.Stall(4) == null, "one for each company");
            all.Found(rig.life.Player(Ann), "Tweede kraam", out Company second);
            all.Found(rig.life.Player(Ann), "Derde kraam", out Company third);
            all.PutIn(rig.life.Player(Ann), second, 1000);
            all.PutIn(rig.life.Player(Ann), third, 1000);
            string two = rig.Choose(Ann, "stall:4", "Rent it for Tweede");
            rig.places[Ann] = MarketPlan.Front(5, 0.6f);
            string three = rig.Choose(Ann, "stall:5", "Rent it for Derde");
            Check(all.Stall(4)?.company == second && all.Stall(5) == null && three.Contains("at most 2"), "and two for all companies of one owner: " + two + " / " + three);
            StallLook look = all.LookOf(2);
            Check(look.rented && look.name == "Anns Winkel" && !all.LookOf(5).rented && all.LookOf(5).name == string.Empty, "everybody sees whose stall it is");
            rig.places[Bob] = MarketPlan.Front(4, 0.6f);
            Check(!rig.Read(Bob, "stall:4").Contains("Give the stall back") && rig.Read(Ann, "co:" + second.id).Contains("Stall 5"), "only the boss gives it back, and it is on their phone");
            rig.places[Ann] = MarketPlan.Front(4, 0.6f);
            string back = rig.Choose(Ann, "stall:4", "Give the stall back");
            Check(all.Stall(4) == null && !second.Has(FittingKind.Stall, false) && wallet.GetBank(second.Account) == 600, "given back: " + back);
            LifeDatabase.Same("renting stalls", rig);
        }

        private static void BuyingAtStalls()
        {
            LifeRig rig = AtTheStall(out TestWalletService wallet, out Company c, out MarketStall stall);
            CompanyWorld all = rig.life.Companies;
            string table = c.id + "." + stall.table.id;
            rig.Give(Ann, "apple", 35);
            rig.Choose(Ann, Stall3, "Fill the stall");
            string put = rig.Choose(Ann, "place:" + table + ".0", "From your pockets");
            StockPlace apples = stall.table.places[0];
            Check(apples != null && apples.amount == 30 && apples.price == 41 && rig.Count(Ann, "apple") == 5, "thirty of one thing on a place, a little under the supermarket: " + put);
            Check(!rig.Read(Ann, "place:" + table + ".1").Contains("storage crates") && rig.Choose(Ann, "place:" + table + ".0", "Put here").Contains("full"), "not more, and nothing from the crates in the building");
            rig.Choose(Ann, "place:" + table + ".0", "Set this price", "0.40");
            Check(apples.price == 40 && all.LookOf(2).prices[0] == 40 && all.LookOf(2).amounts[0] == 30 && all.LookOf(2).items[0] == Items.Find("apple").index + 1, "the price is on the card");
            Check(rig.Read(Bob, "shelf:" + table).Contains("Only for people who work here") && rig.Choose(Bob, "place:" + table + ".0", "Take 1").Contains("Only for people"), "a customer cannot fill it or take things back");

            long bob = wallet.GetBank(Wallets.PlayerAccount(Bob));
            long company = wallet.GetBank(c.Account);
            rig.Choose(Bob, Stall3, "How many");
            string took = rig.Choose(Bob, Stall3, "Apple");
            Check(apples.reserved == 2 && apples.amount == 30 && rig.Count(Bob, "apple") == 0, "taken is not paid: " + took);
            Fill(rig, c, 1, "milk", 5, "1.00");
            Check(all.TakeGoods(rig.life.Player(Bob), c, Of(c, FittingKind.Shelf), 1, 1).Contains("closed"), "the shop itself is closed");
            all.SetOpen(rig.life.Player(Ann), c, true);
            Check(all.TakeGoods(rig.life.Player(Bob), c, Of(c, FittingKind.Shelf), 1, 1).Contains("first"), "things of the shop and of the stall never lie in one basket");
            all.SetOpen(rig.life.Player(Ann), c, false);
            string paid = rig.Choose(Bob, Stall3, "bank card");
            Check(rig.Count(Bob, "apple") == 2 && apples.amount == 28 && apples.reserved == 0 && wallet.GetBank(Wallets.PlayerAccount(Bob)) == bob - 80 && wallet.GetBank(c.Account) == company + 80 - 4 - 1,
                "paid at the stall, with tax and card fee: " + paid + " " + (wallet.GetBank(c.Account) - company));
            Check(rig.Choose(Bob, Stall3, "bank card") == "no row with bank card" && Everywhere(rig, c, "apple") == 35, "and only once");

            rig.Choose(Bob, Stall3, "Apple");
            rig.places[Bob] = Vector3.zero;
            rig.Pass(2f);
            Check(apples.reserved == 0 && all.BasketOf(Bob) == null, "who walks away without paying has nothing");
            rig.places[Bob] = MarketPlan.Front(2, 0.6f);
            all.Hour = () => 19f;
            Check(rig.Read(Bob, Stall3).Contains("Closed") && all.TakeGoods(rig.life.Player(Bob), c, stall.table, 0, 1).Contains("market is closed"), "in the evening the market is closed");
            all.Hour = () => 12f;
            rig.life.Admin("Tester", "freezecompany", new List<string> { c.id.ToString() });
            Check(all.TakeGoods(rig.life.Player(Bob), c, stall.table, 0, 1).Contains("closed"), "a frozen company sells nothing here either");
            rig.life.Admin("Tester", "unfreezecompany", new List<string> { c.id.ToString() });

            // Food goes off here as everywhere.
            Lay(rig, stall, 4, "bread", 5);
            rig.now = rig.now.AddDays(30);
            all.Hour = () => 12f;
            rig.Pass(25f);
            Check(stall.table.places[4].item == Items.Spoiled && stall.table.places[4].amount == 5 && all.Spoiled(c) >= 5, "bread that lies there for a month is spoiled");
            Check(all.LookOf(2).prices[4] == 0 && !rig.Read(Bob, Stall3).Contains(Items.Find(Items.Spoiled).name), "and cannot be bought");
            LifeDatabase.Same("buying at stalls", rig);
        }

        private static void TownAtStalls()
        {
            LifeRig rig = AtTheStall(out TestWalletService wallet, out Company c, out MarketStall stall);
            CompanyWorld all = rig.life.Companies;
            Lay(rig, stall, 0, "apple", 30);
            all.SetPrice(rig.life.Player(Ann), c, "apple", "0.30");
            StockPlace apples = stall.table.places[0];
            long start = wallet.GetBank(c.Account);
            rig.places[Ann] = Vector3.zero;
            all.DemandStep(86400f);
            Check(apples.amount == 30 && wallet.GetBank(c.Account) == start, "nobody of the company there: town people walk past");
            rig.places[Ann] = MarketPlan.Front(2, 5f);
            all.DemandStep(86400f);
            int sold = 30 - apples.amount;
            long tax = CompanyRules.Part(sold * 30, all.SalesTax);
            Check(sold > 0 && wallet.GetBank(c.Account) == start + sold * 30 - tax && all.DayOf(c.id, MarketDay).npc == sold * 30, "with Ann beside it they buy: " + sold + " apples for " + (wallet.GetBank(c.Account) - start));
            all.Hour = () => 19f;
            all.DemandStep(86400f);
            Check(30 - apples.amount == sold, "not in the evening");
            all.Hour = () => 12f;

            // Seen: they walk up to it first.
            all.Watched = at => true;
            int visits = 0;
            all.VisitChanged += (v, comes) => visits += comes && v.stall == stall ? 1 : 0;
            all.DemandStep(86400f);
            int amount = apples.amount;
            Check(visits == 1 && all.Visits.Count == 1 && apples.reserved > 0, "a customer who is seen walks up first");
            all.Watched = at => false;
            rig.life.config.company.npc_city_cents_per_day = 0;
            rig.Pass(60f);
            Check(apples.amount < amount && apples.reserved == 0 && all.Visits.Count == 0, "and pays there");

            // One limit for the shop and its stall together.
            rig.life.config.company.npc_city_cents_per_day = 150000;
            rig.life.config.company.npc_shop_cents_per_day = 700;
            Fill(rig, c, 0, "apple", 20, "0.30");
            Fill(rig, c, 1, "apple", 20, "0.30");
            all.SetOpen(rig.life.Player(Ann), c, true);
            for (int i = 0; i < 300; i++)
            {
                all.DemandStep(600f);
            }
            long npc = all.DayOf(c.id, MarketDay).npc;
            Check(npc <= 700 && npc > 500, "the shop and the stall share the limit of a day: " + npc);

            // It is given back while somebody walks up to it.
            rig.life.config.company.npc_shop_cents_per_day = 30000;
            all.SetOpen(rig.life.Player(Ann), c, false);
            all.Watched = at => true;
            all.DemandStep(86400f);
            int there = Everywhere(rig, c, "apple");
            long money = wallet.GetBank(c.Account);
            Check(all.Visits.Count == 1, "somebody is on the way");
            rig.places[Ann] = MarketPlan.Front(2, 0.6f);
            string gave = rig.Choose(Ann, Stall3, "Give the stall back");
            rig.Pass(60f);
            Check(all.Stall(2) == null && all.Visits.Count == 0 && wallet.GetBank(c.Account) == money && Everywhere(rig, c, "apple") == there, "they turn around, and nothing is lost or paid: " + gave);
            LifeDatabase.Same("town people at stalls", rig);
        }

        private static void HelpAtStalls()
        {
            LifeRig rig = AtTheStall(out TestWalletService wallet, out Company c, out MarketStall stall);
            CompanyWorld all = rig.life.Companies;
            rig.places[Ann] = Vector3.zero;
            all.HireWorkers(rig.life.Player(Ann), c, true);
            Check(c.workers.hired && !all.Helped(2), "with nothing on it nobody stands behind it");
            all.WorkerStep(600f);
            Check(c.workers.Bill == 0, "and that costs nothing");
            rig.places[Ann] = MarketPlan.Front(2, 0.6f);
            Lay(rig, stall, 0, "apple", 30);
            all.SetPrice(rig.life.Player(Ann), c, "apple", "0.30");
            rig.places[Ann] = Vector3.zero;
            Check(all.Helped(2) && all.LookOf(2).helped && all.LookOf(1).helped == false, "town workers sell while it is not empty");
            all.WorkerStep(600f);
            Check(Math.Abs(c.workers.seconds - 600d) < 0.5d && c.workers.Bill > 0, "their time at the stall is paid, also while the shop is closed: " + c.workers.seconds);
            Check(rig.Read(Ann, "coworkers:" + c.id).Contains("selling on the market"), "and the boss sees where they are");
            all.DemandStep(86400f);
            Check(stall.table.places[0].amount < 30 && wallet.GetBank(c.Account) > 0, "people buy from them");
            all.Hour = () => 20f;
            all.WorkerStep(600f);
            Check(!all.Helped(2) && Math.Abs(c.workers.seconds - 600d) < 0.5d, "after hours they are at home");
            LifeDatabase.Same("town workers at stalls", rig);
        }

        private static void LosingStalls()
        {
            LifeRig rig = AtTheStall(out TestWalletService wallet, out Company c, out MarketStall stall);
            CompanyWorld all = rig.life.Companies;
            Lay(rig, stall, 0, "apple", 30);
            Lay(rig, stall, 6, "pear", 12);
            long before = wallet.GetBank(c.Account);
            Midnight(rig);
            Check(before - wallet.GetBank(c.Account) == 2400 && stall.rentDay == "2026-12-23", "every midnight a day of rent, for the shop and for the stall: " + (before - wallet.GetBank(c.Account)));
            rig.Pass(5f);
            Midnight(rig, 4);
            Check(before - wallet.GetBank(c.Account) == 2400 + 4 * 2000 + 400, "days without a server are not asked for a stall: there was no market");

            // A restart in between: it is the same stall with the same goods.
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            MarketStall again = next.life.Companies.Stall(2);
            Check(again != null && again.company.id == c.id && again.table.places[0].amount == 30 && again.table.places[6].item == "pear" && again.rentDay == stall.rentDay, "after a restart it is all there");
            LifeDatabase.Same("a stall and its rent", rig);

            // The row of the stall is gone, for whatever reason: the goods are not.
            LifeChange lost = new LifeChange();
            lost.Delete(LifeTables.MarketStalls, 2);
            rig.life.Store(lost);
            next = new LifeRig(null, new StoreReplay(rig).data).Join(Ann);
            next.life.Tick(1f);
            Company same = next.life.Companies.Find(c.id);
            Check(next.life.Companies.Stall(2) == null && !same.Has(FittingKind.Stall, false) && same.boxes[0]["apple"].amount == 30 && same.boxes[0]["pear"].amount == 12, "goods of a stall that is gone wait at the town hall");

            // No money for the rent: the stall is lost, the goods are not, and nothing is owed.
            rig = AtTheStall(out wallet, out c, out stall);
            all = rig.life.Companies;
            Lay(rig, stall, 0, "apple", 30);
            all.TakeOut(rig.life.Player(Ann), c, wallet.GetBank(c.Account) - 2100);
            Midnight(rig);
            Check(all.Stall(2) == null && wallet.GetBank(c.Account) == 100 && c.boxes[0]["apple"].amount == 30 && c.premises != null && c.premises.unpaidDays == 0, "without rent the stall is free again: " + wallet.GetBank(c.Account));
            Check(rig.told.Exists(t => t.Contains("lost its stall")), "and Ann hears it");
            LifeDatabase.Same("a stall that is lost", rig);

            // Closing the company, taking it away, and the button of an admin.
            rig = AtTheStall(out wallet, out c, out stall);
            all = rig.life.Companies;
            Lay(rig, stall, 0, "apple", 30);
            string stop = all.GiveUpAndStop(rig, c);
            Check(stop.Contains("stall on the market") && all.Find(c.id) != null, "a company with a stall does not stop: " + stop);
            Check(all.Stall(2) != null && stall.table.places[0].amount == 30, "giving up the building leaves the stall alone");
            rig.life.Admin("Tester", "closecompany", new List<string> { c.id.ToString() });
            Check(all.Stall(2) == null && all.Lots.Count == 1 && all.Lots[0].item == "apple" && all.Lots[0].amount == 30, "a closed company loses it, and the goods go to the auction");
            rig = AtTheStall(out wallet, out c, out stall);
            all = rig.life.Companies;
            Lay(rig, stall, 0, "apple", 30);
            string list = rig.life.Admin("Tester", "stalls", new List<string>());
            Check(list.Split('\n').Length == MarketPlan.Count && list.Contains("3\tAnns Winkel") && list.Contains("sells: Ann"), "admins see all stalls: " + list.Replace("\n", " | "));
            Check(rig.life.Admin("Tester", "freestall", new List<string> { "1" }).Contains("Use:") && rig.life.Admin("Tester", "freestall", new List<string> { "x" }).Contains("Use:"), "a free one cannot be taken back");
            rig.life.Admin("Tester", "freestall", new List<string> { "3" });
            Check(all.Stall(2) == null && c.boxes[0]["apple"].amount == 30, "a rented one can");
            rig.Choose(Ann, Stall3, "Rent it for");
            Lay(rig, all.Stall(2), 0, "pear", 5);
            rig.life.Admin("Tester", "deletecompany", new List<string> { c.id.ToString() });
            Check(all.Stall(2) == null && all.Find(c.id) == null, "a company that is taken away leaves an empty stall");
            LifeDatabase.Same("stalls that end", rig);
        }

        private static string GiveUpAndStop(this CompanyWorld all, LifeRig rig, Company c)
        {
            all.EndRent(rig.life.Player(Ann), c);
            foreach (string item in new List<string>(c.boxes[0].Keys))
            {
                c.boxes[0].Remove(item);
            }
            return all.Stop(rig.life.Player(Ann), c);
        }

        /// <summary>In the real city: every stall can be reached, and one can stand before and behind it.</summary>
        private static void StallsInTheCity()
        {
            CityExpansion expansion = UnityEngine.Object.FindAnyObjectByType<CityExpansion>();
            if (expansion != null && expansion.Generated == null)
            {
                expansion.Build(true);
            }
            Physics.SyncTransforms();
            for (int i = 0; i < MarketPlan.Count; i++)
            {
                string name = MarketPlan.NameOf(i);
                Check(Physics.CheckBox(MarketPlan.At(i) + Vector3.up * 0.45f, new Vector3(0.9f, 0.3f, 0.3f), Quaternion.Euler(0f, MarketPlan.Yaw(i), 0f), VehiclePhysicsWorld.Mask), name + " is solid");
                string solid = string.Empty;
                foreach (Collider other in Physics.OverlapBox(MarketPlan.At(i) + Quaternion.Euler(0f, MarketPlan.Yaw(i), 0f) * new Vector3(0f, 1.3f, -0.2f), new Vector3(1.35f, 1.1f, 1.3f), Quaternion.Euler(0f, MarketPlan.Yaw(i), 0f),
                    VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
                {
                    solid += other.transform.parent != null && other.transform.parent.name == "MarketStall" ? string.Empty : " " + other.name;
                }
                Check(solid.Length == 0, name + " stands free" + solid);
                Check(StandSpots.Stand(MarketPlan.Front(i, -0.5f), out Vector3 behind) && Mathf.Abs(behind.y - 0.2f) < 0.1f, "one can stand behind " + name);
                string blocked = string.Empty;
                for (int seed = 0; seed < 3; seed++)
                {
                    Vector3[] way = MarketPlan.Way(i, seed, out Vector3[] back);
                    Check(way[way.Length - 1] == back[0] && way[0] == back[back.Length - 1] && MarketPlan.Metres(i, back[0]) < MarketPlan.Reach, "the way to " + name + " and back");
                    for (int k = 1; k < way.Length; k++)
                    {
                        int steps = Mathf.CeilToInt((way[k] - way[k - 1]).magnitude / 0.4f);
                        for (int s = 0; s <= steps; s++)
                        {
                            Vector3 at = Vector3.Lerp(way[k - 1], way[k], s / (float)steps);
                            bool stands = StandSpots.Stand(at + Vector3.up * 0.1f, out Vector3 spot) && Mathf.Abs(spot.y - at.y) < 0.25f;
                            blocked += stands ? string.Empty : " " + at;
                        }
                    }
                }
                Check(blocked.Length == 0, "customers can walk to " + name + blocked);
                for (int o = 0; o < i; o++)
                {
                    Check((MarketPlan.At(i) - MarketPlan.At(o)).magnitude > 3.8f, name + " and stall " + (o + 1) + " do not stand in each other");
                }
            }
        }
    }
}
