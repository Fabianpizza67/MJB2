using System;
using CityGame.Economy;
using CityGame.Freight.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Roles with tick boxes, people from before there were roles, and what happens when pay stays owed: closing and the auction.</summary>
    public static partial class SelfTestsCompanies
    {
        /// <summary>Money leaves the account of a company in a way that no player can use.</summary>
        private static void Spend(TestWalletService wallet, Company c, long cents)
        {
            wallet.TryTransfer(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cents, "test");
        }

        private static void Work(LifeRig rig, Company c, ulong who, int minutes)
        {
            rig.life.BeginDuty(rig.life.Player(who), c.Duty, 0);
            for (int i = 0; i < minutes; i++)
            {
                rig.Pass(60f);
                rig.life.Player(who).idle = 0f;
            }
            rig.life.ClockOut(rig.life.Player(who));
        }

        private static void Roles()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            string list = "coroles:" + c.id;
            Check(c.roles.Count == 2 && c.Newcomer.name == "Shop assistant", "a shop starts with an assistant and a manager");
            Check(rig.Choose(Ann, list, "Make this role", "<b>x</b>").Contains("Use only") && rig.Choose(Ann, list, "Make this role", "manager").Contains("already"), "names of roles are checked");
            rig.Choose(Ann, list, "Make this role", "Buyer");
            CompanyRole buyer = c.roles.Find(r => r.name == "Buyer");
            string role = "corole:" + c.id + "." + buyer.id;
            Check(buyer.rights == 0 && rig.Read(Ann, role).Contains("[  ]  Ordering"), "a new role may nothing yet");
            foreach (string box in new[] { "Ordering:", "Hiring:", "Money:" })
            {
                rig.Choose(Ann, role, box);
            }
            rig.Choose(Ann, role, "Money:");
            rig.Choose(Ann, role, "Set this pay", "72.50");
            rig.Choose(Ann, role, "Newcomers start");
            Check(buyer.rights == (Rights.Order | Rights.Hire) && buyer.pay == 7250 && c.Newcomer == buyer, "boxes are ticked and unticked, and newcomers can get this role");
            Check(rig.Choose(Ann, role, "Take this role away").Contains("Newcomers"), "the role of newcomers stays");
            Hire(rig, c, Bob, "Bob");
            Check(c.StaffOf(2).pay == 7250 && c.May(2, Rights.Order) && !c.May(2, Rights.Restock) && !c.May(2, Rights.Money), "hired with exactly these boxes");
            Check(rig.Read(Bob, "co:" + c.id).Contains("Staff and roles") && !rig.Read(Bob, "co:" + c.id).Contains("Account") && rig.Read(Bob, "comoney:" + c.id).Contains("not your company")
                && all.TakeOut(rig.life.Player(Bob), c, 1).Contains("may not"), "somebody who orders and hires does not see or touch the money");

            // Somebody who hires cannot give more than they may, and not to themselves.
            Hire(rig, c, Cor, "Cor");
            Check(rig.Read(Bob, "coroles:" + c.id).Contains("not your company") && !rig.Read(Bob, "member:" + c.id + ".3").Contains("Make manager"), "a person who hires makes no managers");
            CompanyRole manager = c.roles.Find(r => r.name == "Manager");
            CompanyRole assistant = c.roles.Find(r => r.name == "Shop assistant");
            rig.life.Open(Bob, "member:" + c.id + ".2", out _);
            rig.life.Choose(Bob, "member:" + c.id + ".2", rig.life.Player(Bob).pageSerial, "role " + manager.id, string.Empty, out _);
            Check(c.StaffOf(2).role == buyer.id, "also not themselves, whatever their client sends");
            rig.Choose(Ann, "member:" + c.id + ".3", "Make manager");
            Check(c.May(3, Rights.Cook) && c.May(3, Rights.Hire) && !c.May(3, Rights.Money) && rig.Read(Cor, "comoney:" + c.id).Contains("Put this in") && !rig.Read(Cor, "comoney:" + c.id).Contains("Take this out"),
                "a manager may everything but take money out");
            Check(rig.Choose(Ann, "corole:" + c.id + "." + manager.id, "Take this role away").Contains("still has"), "a role that somebody has stays");
            rig.life.Open(Cor, "corole:" + c.id + "." + manager.id, out _);
            rig.life.Choose(Cor, "corole:" + c.id + "." + manager.id, rig.life.Player(Cor).pageSerial, "box " + Rights.Money, string.Empty, out _);
            Check(!c.May(3, Rights.Money), "a manager does not tick the money box for themselves");

            // The box "Money": taking money out is written in the books with a name.
            all.PutIn(rig.life.Player(Ann), c, 30000);
            rig.Choose(Ann, role, "Money:");
            long before = wallet.GetBank(Wallets.PlayerAccount(Bob));
            all.TakeOut(rig.life.Player(Bob), c, 500);
            Check(wallet.GetBank(Wallets.PlayerAccount(Bob)) == before + 500 && c.books[c.books.Count - 1].detail.Contains("Bob") && rig.told.Exists(t => t.StartsWith(Ann + ":") && t.Contains("took")),
                "with the box they can, and the owner hears of it");

            // Lowering the pay in the evening does not take away what was earned today.
            Work(rig, c, Bob, 16);
            rig.Choose(Ann, role, "Set this pay", "1");
            before = wallet.GetBank(Wallets.PlayerAccount(Bob));
            LifeRig other = new LifeRig(null, new StoreReplay(rig).data);
            Check(other.life.Companies.Find(c.id).StaffOf(2).dayPay == 7250 && other.life.Companies.Find(c.id).RoleOf(buyer.id).pay == 100, "the good pay of today is kept over a restart");
            Midnight(rig);
            Check(wallet.GetBank(Wallets.PlayerAccount(Bob)) == before + 7250, "today still counts for the old pay");
            Work(rig, c, Bob, 16);
            before = wallet.GetBank(Wallets.PlayerAccount(Bob));
            Midnight(rig);
            Check(wallet.GetBank(Wallets.PlayerAccount(Bob)) == before + 100, "tomorrow counts for the new pay");
            rig.Choose(Ann, "member:" + c.id + ".2", "Make shop assistant");
            Check(c.StaffOf(2).role == assistant.id && c.StaffOf(2).pay == assistant.pay && !c.May(2, Rights.Order), "another role changes all of it at once");
            LifeDatabase.Same("roles and pay", rig);
        }

        /// <summary>A database from before migration 022: people with their own pay and rights, no roles.</summary>
        private static void OldStaff()
        {
            LifeRig.Money(0, 0);
            LifeData data = new LifeData();
            DateTime at = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            data.Add(LifeTables.Companies, new object[] { 7L, 1L, "Oud", 0, 0, 9, at, false, false, false, "shop", 0L, false, "" });
            data.Add(LifeTables.CompanyStaff, new object[] { 7L, 2L, 2, 8000L, 5, at, 0L, 0L });
            data.Add(LifeTables.CompanyStaff, new object[] { 7L, 3L, 2, 9500L, 8, at, 0L, 0L });
            data.Add(LifeTables.CompanyStaff, new object[] { 7L, 4L, 2, 8000L, 5, at, 0L, 0L });
            LifeRig rig = new LifeRig(null, data);
            Company c = rig.life.Companies.Find(7);
            Check(c.StaffOf(2).pay == 8000 && c.StaffOf(2).rights == 5 && c.StaffOf(3).pay == 9500 && c.StaffOf(3).rights == Rights.Manage && c.StaffOf(4).role == c.StaffOf(2).role && c.StaffOf(3).role != c.StaffOf(2).role,
                "people from before the roles keep their pay and rights; the same ones share a role");
            rig.life.Tick(1f);
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(new StoreReplay(rig).Count(LifeTables.CompanyRoles) == c.roles.Count && new StoreReplay(rig).Count(LifeTables.CompanyStaff) == 3, "and that is stored once, at the start");
            next.life.Tick(1f);
            Check(next.stored.Count == 0 || new StoreReplay(next).Count(LifeTables.CompanyRoles) == 0, "the next start has nothing to change");
            OldDebt();
        }

        /// <summary>Pay that is owed since long, from before companies closed for it: three days from the first start, also when the server starts again in between.</summary>
        private static void OldDebt()
        {
            LifeRig.Money(0, 0);
            LifeData data = new LifeData();
            DateTime at = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            data.Add(LifeTables.Companies, new object[] { 7L, 1L, "Oud", 0, 0, 9, at, false, false, false, "shop", 0L, false, "" });
            data.Add(LifeTables.CompanyStaff, new object[] { 7L, 2L, 2, 8000L, 5, at, 0L, 0L });
            data.Add(LifeTables.Owed, new object[] { 7L, 2L, "2026-11-02", 8000L });
            LifeRig rig = new LifeRig(null, data);
            Company c = rig.life.Companies.Find(7);
            rig.life.Tick(1f);
            Check(!c.closed && c.owed.Count == 1 && c.owedFrom == DutchTime.Day(rig.now.AddDays(-1)), "an old debt does not close a company at the first start: " + c.owedFrom);
            Midnight(rig);
            LifeData later = new StoreReplay(rig).data;
            later.Add(LifeTables.Owed, new object[] { 7L, 2L, "2026-11-02", 8000L });
            rig = new LifeRig(null, later) { now = rig.now };
            c = rig.life.Companies.Find(7);
            rig.life.Tick(1f);
            Midnight(rig);
            Check(!c.closed && c.owed.Count == 1, "two days later it is still open");
            Midnight(rig);
            Check(c.closed && c.owed.Count == 1, "after three days it closes like any other");
        }

        private static void Auction()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, 100000);
            CompanyWorld all = rig.life.Companies;
            string ann = Wallets.PlayerAccount(Ann);
            string bob = Wallets.PlayerAccount(Bob);
            string cor = Wallets.PlayerAccount(Cor);
            Fill(rig, c, 0, "sandwich", 5, "1.00");
            Fill(rig, c, 1, "milk", 5, "1.00");
            Hire(rig, c, Bob, "Bob");
            all.PutIn(rig.life.Player(Ann), c, 6000);
            // Shut, so the town people do not buy the goods that this test needs.
            all.SetOpen(rig.life.Player(Ann), c, false);
            Work(rig, c, Bob, 16);
            // Every midnight costs 20 euros of rent; the pay of 60 euros comes first and does not fit after the first rent.
            Spend(wallet, c, 1);
            Midnight(rig);
            Check(c.owed.Count == 1 && !c.closed && wallet.GetBank(c.Account) == 3999, "the pay is owed: " + wallet.GetBank(c.Account));
            Midnight(rig);
            Midnight(rig);
            Check(!c.closed && c.premises != null, "two days later it is still open");
            c.premises.unpaidDays = 0;
            Midnight(rig);
            Check(c.closed && c.premises == null && c.staff.Count == 0 && all.Lots.Count == 2 && LooseCrates.Of(rig, c) == 0 && c.owed.Count == 1, "after three days it closes, and its goods are lots");
            Check(all.Rent(rig.life.Player(Ann), c, Shop).Contains("owes") && all.Invite(c, rig.life.FindPerson("Cor")).Contains("owes") && all.Stop(rig.life.Player(Ann), c).Contains("auction"), "a closed company does nothing new");

            // Bidding: set aside at once, back when somebody bids more.
            AuctionLot milk = null;
            AuctionLot bread = null;
            foreach (AuctionLot l in all.Lots)
            {
                milk = l.item == "milk" ? l : milk;
                bread = l.item == "sandwich" ? l : bread;
            }
            Check(milk.start == 156 && bread.start == 325, "a lot starts at a quarter of the shop price: " + milk.start + ", " + bread.start);
            long hadBob = wallet.GetBank(bob);
            long hadCor = wallet.GetBank(cor);
            foreach (string[] no in new[]
                     {
                         new[] { "1", "at least" }, new[] { "0", "" }, new[] { "-5", "Type an amount" }, new[] { "1e9", "Type an amount" }, new[] { "99999999999999999999", "Type an amount" }, new[] { "500000", "at least" },
                         new[] { "99999", "do not have" }
                     })
            {
                string said = rig.Choose(Bob, "lot:" + milk.id, "Bid this", no[0]);
                Check(said.Contains(no[1]) && milk.bidder == 0 && milk.bid == 0 && wallet.GetBank(bob) == hadBob && wallet.GetBank(CompanyWorld.Escrow) == 0, "\"" + no[0] + "\" is no bid: " + said);
            }
            rig.Choose(Bob, "lot:" + milk.id, "Bid this", "2.00");
            Check(wallet.GetBank(bob) == hadBob - 200 && wallet.GetBank(CompanyWorld.Escrow) == 200, "a bid is set aside at once");
            Check(rig.Choose(Cor, "lot:" + milk.id, "Bid this", "2.05").Contains("at least"), "the next bid is a step higher");
            rig.Choose(Cor, "lot:" + milk.id, "Bid this", "40");
            Check(wallet.GetBank(bob) == hadBob && wallet.GetBank(cor) == hadCor - 4000 && wallet.GetBank(CompanyWorld.Escrow) == 4000, "a higher bid gives the first one back");
            rig.Choose(Cor, "lot:" + milk.id, "Bid this", "45");
            Check(wallet.GetBank(cor) == hadCor - 4500 && milk.bid == 4500, "raising your own bid costs only the difference");

            // A restart in the middle.
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data) { now = rig.now, desk = DeskKind.CompanyDesk };
            next.Join(Ann, Bob, Cor);
            Company again = next.life.Companies.Find(c.id);
            Check(again.closed && next.life.Companies.Lots.Count == 2 && again.owed.Count == 1, "closed company, lots and bids are there after a restart");
            long town = wallet.GetBank(again.Account);
            next.now = next.now.AddHours(25);
            next.life.Tick(1f);
            Check(wallet.GetBank(CompanyWorld.Escrow) == 0 && again.owed.Count == 0 && wallet.GetBank(bob) == hadBob + 6000, "the highest bid and the traders of the town pay, and the staff gets its money: " + wallet.GetBank(again.Account));
            Check(wallet.GetBank(again.Account) == town + 4500 + 325 - 6000 && !again.closed, "the rest stays in the company, which can start again");
            string got = next.Choose(Cor, "auction", "Yours: ");
            Check(next.Count(Cor, "milk") == 5 && next.life.Companies.Lots.Count == 0 && next.Choose(Cor, "auction", "Yours: ").Contains("no row"), "the winner gets the goods once: " + got);
            long sum = 0;
            foreach (long cents in new StoreReplay(rig).money.Values)
            {
                sum += cents;
            }
            foreach (long cents in new StoreReplay(next).money.Values)
            {
                sum += cents;
            }
            Check(sum == 0, "no money appeared or got lost");
            Check(next.life.Companies.Rent(next.life.Player(Ann), again, Shop) == null, "the owner rents a building again");
            LifeDatabase.Same("closing, auction and starting again", rig, next);

            // An admin takes a company away while people bid.
            LifeRig third = Open(out wallet, out Company d, 100000);
            Fill(third, d, 0, "milk", 5, "1.00");
            third.life.Companies.CloseDown(d, "test");
            long had = wallet.GetBank(bob);
            third.Choose(Bob, "lot:" + third.life.Companies.Lots[0].id, "Bid this", "10");
            third.life.Admin("Tester", "deletecompany", new System.Collections.Generic.List<string> { d.id.ToString() });
            Check(wallet.GetBank(bob) == had && wallet.GetBank(CompanyWorld.Escrow) == 0 && third.life.Companies.Lots.Count == 0, "a company that is deleted gives the bids back");
        }
    }
}
