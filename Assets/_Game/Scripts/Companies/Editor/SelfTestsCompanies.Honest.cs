using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Ways around the rules that are closed: the pay of today, open rent, the limits of what the town spends, and who may do what.</summary>
    public static partial class SelfTestsCompanies
    {
        private static void PayOfToday()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            string bob = Wallets.PlayerAccount(Bob);
            Hire(rig, c, Bob, "Bob");
            long pay = c.StaffOf(2).pay;
            all.PutIn(ann, c, pay + 5000);
            Work(rig, c, Bob, 16);
            string no = all.TakeOut(ann, c, 5001);
            Check(no.Contains("pay of today") && wallet.GetBank(c.Account) == pay + 5000, "the owner cannot take out what somebody earned today: " + no);
            all.TakeOut(ann, c, 5000);
            Check(wallet.GetBank(c.Account) == pay, "all above that they can");

            // Quitting and coming back on the same day must not cost the day.
            all.PartWays(c, c.StaffOf(2));
            c.listed = true;
            rig.desk = DeskKind.JobBoard;
            string invite = all.Invite(c, rig.life.FindPerson("Bob"));
            string ask = rig.Choose(Bob, "cojobs", "Ask for work at Anns");
            Check(invite.Contains("after midnight") && ask.Contains("after midnight"), "somebody who left today is hired again tomorrow: " + invite + " " + ask);
            long before = wallet.GetBank(bob);
            Midnight(rig);
            Check(wallet.GetBank(bob) == before + pay && c.owed.Count == 0, "and gets the pay of the day that was worked");
            Check(all.Invite(c, rig.life.FindPerson("Bob")).StartsWith("Invited"), "the day after they can come back");

            // Pay that is still owed goes first, also from what a customer brings.
            rig = Open(out wallet, out c);
            all = rig.life.Companies;
            Fill(rig, c, 0, "sandwich", 5, "2.00");
            all.SetOpen(rig.life.Player(Ann), c, false);
            Hire(rig, c, Bob, "Bob");
            rig.Choose(Ann, "corole:" + c.id + "." + c.StaffOf(2).role, "Set this pay", "1.50");
            Work(rig, c, Bob, 16);
            Midnight(rig);
            Check(c.owed.Count == 1 && c.owed[0].cents == 150, "one euro fifty is owed");
            all.SetOpen(rig.life.Player(Ann), c, true);
            Enter(rig, c, FittingKind.Shelf, Cor);
            all.TakeGoods(rig.life.Player(Cor), c, Of(c, FittingKind.Shelf), 0, 1);
            Enter(rig, c, FittingKind.Register, Cor);
            before = wallet.GetBank(bob);
            string sold = all.Checkout(rig.life.Player(Cor), c, true);
            Check(c.owed.Count == 0 && wallet.GetBank(bob) == before + 150, "the first sandwich pays it: " + sold);
            LifeDatabase.Same("pay goes first", rig);
        }

        /// <summary>A day that is owed and in the stored rows also still open, as after a repair by hand: it counts once.</summary>
        private static void OwedAndOpen()
        {
            LifeRig rig = Open(out _, out Company c);
            Hire(rig, c, Bob, "Bob");
            Work(rig, c, Bob, 16);
            Midnight(rig);
            Check(c.owed.Count == 1, "without money the day is owed");
            rig.life.Store(new LifeChange().Write(LifeTables.Duty, 2L, c.Duty, c.owed[0].day, 960, false));
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data) { now = rig.now };
            bool open = next.life.HasOpenDuty(2, c.Duty);
            next.life.Tick(1f);
            Company same = next.life.Companies.Find(c.id);
            Check(open && same.owed.Count == 1 && same.owed[0].cents == c.owed[0].cents && !next.life.HasOpenDuty(2, c.Duty), "a day that is owed does not count a second time when its hours are still open");
        }

        private static void OpenRent()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, 100000);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            Fill(rig, c, 0, "milk", 5, "1.00");
            Midnight(rig);
            Check(c.premises.unpaidDays == 1, "a day of rent is open");
            string no = all.EndRent(ann, c);
            Check(c.premises != null && no.Contains("First pay the rent"), "leaving does not make it go away: " + no);
            all.PutIn(ann, c, 2000);
            c.boxPaid = true;
            string yes = all.EndRent(ann, c);
            Check(c.premises == null && c.boxes[0]["milk"] == 5 && !c.boxPaid, "paid: over. The storage asks its fee for the new goods, also when it was paid before: " + yes);

            // What a closed company has is for the people that it owes.
            all.CloseDown(c, "test");
            LifeChange change = new LifeChange();
            CompanyWorld.AddToBox(change, c, 1, "soda", 3, 0);
            rig.life.Store(change);
            no = all.EmptyBox(ann, c, 1, false);
            Check(rig.Count(Ann, "soda") == 0 && c.boxes[1]["soda"] == 3 && no.Contains("closed"), "the owner of a closed company takes nothing out of its storage: " + no);
        }

        private static void WhoMayWhat()
        {
            LifeRig rig = Open(out _, out Company c);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            Hire(rig, c, Bob, "Bob");
            Hire(rig, c, Cor, "Cor");
            rig.Choose(Ann, "member:" + c.id + ".3", "Make manager");
            CompanyRole assistant = c.RoleOf(c.StaffOf(2).role);
            long pay = assistant.pay;
            string role = "corole:" + c.id + "." + assistant.id;
            string no = rig.Choose(Cor, role, "Set this pay", "300");
            Check(assistant.pay == pay && no.Contains("raise"), "a manager without the box for money does not raise the pay of friends: " + no);
            rig.Choose(Cor, role, "Set this pay", "40");
            Check(assistant.pay == 4000, "lowering is fine");

            // A contract on a shelf would lose which contract it is.
            Fitting shelf = Of(c, FittingKind.Shelf);
            Enter(rig, c, FittingKind.Shelf, Ann);
            rig.Give(Ann, Papers.PaperWorld.Item);
            no = all.PutGoods(ann, c, shelf, 3, Papers.PaperWorld.Item, 1);
            Check(shelf.places[3] == null && rig.Count(Ann, Papers.PaperWorld.Item) == 1 && no.Contains("cannot be sold"), "contracts are not for sale: " + no);

            // Goods with stars have a dot in their name.
            Fill(rig, c, 1, "tomato_soup.3", 2, "2.00");
            rig.Choose(Ann, "coprice:" + c.id + ".tomato_soup.3", "Set this price", "2.75");
            Check(shelf.places[1].price == 275, "the phone changes the price of goods with stars: " + shelf.places[1].price);
        }

        /// <summary>The traders that buy what nobody wants at the auction are town people, with the same limits for a day.</summary>
        private static void TradersOfTheTown()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, 100000);
            CompanyWorld all = rig.life.Companies;
            all.SetOpen(rig.life.Player(Ann), c, false);
            Fill(rig, c, 0, "sandwich", 5, "1.00");
            Fill(rig, c, 1, "milk", 5, "1.00");
            rig.life.config.company.npc_owner_cents_per_day = 400;
            all.CloseDown(c, "test");
            long start = 0;
            foreach (AuctionLot l in all.Lots)
            {
                start += l.start;
            }
            rig.now = rig.now.AddHours(25);
            rig.life.Tick(1f);
            string day = DutchTime.Day(rig.now);
            Check(start > 400 && all.Lots.Count == 0 && wallet.GetBank(c.Account) == 400 && all.TownSpent(day) == 400, "goods for " + start + " at the auction, but the town spends no more than its limit for one owner: "
                + wallet.GetBank(c.Account));
        }

        /// <summary>A restart does not give a shop without people a new small part of the day.</summary>
        private static void AloneAgain()
        {
            LifeRig rig = Open(out _, out Company c, 500000);
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                rig.life.Leave(who);
            }
            rig.clock += 1000d;
            rig.life.Companies.DemandStep(1f);
            Busy(rig, c, "sandwich", 150, 1440);
            long first = rig.life.Companies.DayOf(c.id, Tuesday).npc;
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            next.life.Companies.Hour = () => 12f;
            Company again = next.life.Companies.Find(c.id);
            Check(!next.life.Companies.Attended(again), "nobody of the company is there after the restart");
            Busy(next, again, "sandwich", 150, 1440);
            long second = next.life.Companies.DayOf(c.id, Tuesday).npc;
            Check(first > 2000 && second <= 3000, "alone a shop sells for a tenth of its limit, also over a restart: " + first + ", then " + second);
        }

        /// <summary>Whoever stands inside a building is at the storage of that building, and not at the one behind the wall.</summary>
        private static void InWhichShop()
        {
            LifeRig rig = Open(out _, out Company c, 500000);
            CompanyWorld all = rig.life.Companies;
            Basket mixed = new Basket();
            foreach (string item in new[] { "apple", "bread", "apple", "apple" })
            {
                mixed.lines.Add(new BasketLine { item = item, amount = 1 });
            }
            Check(mixed.Text() == ItemService.Amount("apple", 3) + ", " + ItemService.Amount("bread", 1), "the books add up the same things: " + mixed.Text());
            all.Found(rig.life.Player(Bob), "Naast", out Company next);
            Check(all.Rent(rig.life.Player(Bob), next, Shop + 1) == null, "the building next door");
            foreach (Company x in new[] { c, next })
            {
                x.fittings.Add(new Fitting { id = 9000 + x.id, kind = FittingKind.Crate, placed = true, places = new StockPlace[6] });
            }
            int wrong = 0;
            int looked = 0;
            foreach (Company x in new[] { c, next })
            {
                IslandBuilding b = ShopFloor.Of(x.premises.building);
                Rect room = ShopFloor.Room(b);
                for (float dx = room.xMin; dx <= room.xMax; dx += 0.25f)
                {
                    for (float dz = room.yMin; dz <= room.yMax; dz += 0.25f)
                    {
                        looked++;
                        wrong += all.StoreNear(b.World(new Vector3(dx, 0f, dz)), 6f)?.Company == x ? 0 : 1;
                    }
                }
            }
            Check(looked > 100 && wrong == 0, "every place in both shops belongs to the shop it is in: " + wrong + " of " + looked + " do not");
            IslandBuilding own = ShopFloor.Of(c.premises.building);
            bool Near(float x, float y, float z) => all.StoreNear(own.World(new Vector3(x, y, z)), 4.5f) != null;
            Check(Near(0f, 0f, 4f) && Near(0f, 0f, -own.depth - 4f), "a crate can be handed over from four metres before the shop, and behind it");
            Check(!Near(0f, 0f, 6f) && !Near(0f, 0f, -own.depth - 6f) && !Near(0f, own.floorHeight + 0.5f, -3f), "not from six metres away, and not through the ceiling");
        }
    }
}
