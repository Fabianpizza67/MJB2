using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Crime.EditorTools
{
    /// <summary>Stolen notes that are paid to a player: they stay stolen at a cashier, and no company takes them.</summary>
    public static partial class SelfTestsCrime
    {
        private static readonly string Cashier = WalletAccounts.ForShop("supermarket");

        static partial void RunDrawer()
        {
            Drawer();
            DrawerRestarted();
            DrawerLimits();
            Refused();
            TwoHeaps();
        }

        /// <summary>Ann has 500 of clean cash and 300 of stolen cash. The supermarket belongs to Bob.</summary>
        private static LifeRig WithCashier(out TestWalletService wallet, LifeData data = null)
        {
            LifeRig rig = Open(out wallet, data);
            CrimeRules rules = rig.life.config.crime;
            rules.launder_notice_percent = 0f;
            wallet.Open(Cashier, 0, 0);
            wallet.Moved += rig.life.Crime.CashMoved;
            rig.life.Crime.ShopWithCashier = () => new Till { name = "the supermarket of Bob", account = Cashier, owner = 2 };
            rig.life.Crime.AtBooks = client => true;
            return rig;
        }

        private static void Steal(LifeRig rig, long cents)
        {
            LifeChange change = new LifeChange();
            Check(rig.life.Crime.StolenCash(WalletAccounts.External, MoneyKind.Cash, rig.life.Player(Ann), cents, "test", change), "Ann has stolen money");
            rig.life.Store(change);
        }

        private static long Pay(ulong who, long cents)
        {
            return DirtyCash.PayCashier(Wallets.PlayerAccount(who), Cashier, cents, "sale");
        }

        private static void Drawer()
        {
            LifeRig rig = WithCashier(out TestWalletService wallet);
            CrimeWorld crime = rig.life.Crime;
            Steal(rig, 30000);
            Check(Pay(Ann, 80001) == -1 && Cash(Ann) == 80000 && crime.DirtyOf(1) == 30000 && wallet.GetBank(Cashier) == 0, "who has not enough cash pays nothing");
            Check(Pay(Ann, 60000) == 10000 && Cash(Ann) == 20000 && crime.DirtyOf(1) == 20000, "clean notes go first, the rest is stolen");
            Check(wallet.GetBank(Cashier) == 50000 && crime.DrawerOf(Till.CashierShop) == 10000, "only the clean notes are in the account of the shop, the others are in the drawer");
            Check(Pay(Ann, 5000) == 5000 && wallet.GetBank(Cashier) == 50000 && crime.DrawerOf(0) == 15000, "without clean notes everything goes in the drawer");
            Check(DirtyCash.In(Wallets.PlayerAccount(Cor), 1000) == false && Pay(Cor, 1000) == 0 && wallet.GetBank(Cashier) == 51000, "clean cash is paid as always");
            Check(!rig.Read(Cor, CrimeWorld.BooksPage).Contains("stolen"), "a customer sees nothing in the books");
            Check(rig.Read(Bob, CrimeWorld.BooksPage).Contains("in the drawer"), "the owner sees the notes");
            rig.Choose(Bob, CrimeWorld.BooksPage, "through the register");
            rig.Pass(9f);
            Check(crime.DrawerOf(0) == 0 && wallet.GetBank(Cashier) == 51000 + 11250, "cleaning them costs a quarter (" + wallet.GetBank(Cashier) + ")");
            Pay(Ann, 4000);
            rig.life.Player(Cor).duty = Jobs.Police;
            rig.Choose(Cor, CrimeWorld.BooksPage, "Check the books");
            rig.Pass(9f);
            Check(crime.DrawerOf(0) == 0 && wallet.GetBank(Cashier) == 62250 - 15000, "an officer takes what was cleaned and what is in the drawer (" + wallet.GetBank(Cashier) + ")");
            Check(crime.HasProof(2, "dirty_money"), "and knows who cleaned it");
            Check(rig.told.Exists(t => t.Contains("Ann") && t.Contains("receipts")), "and who paid with stolen notes");
            rig.Choose(Cor, CrimeWorld.BooksPage, "Check the books");
            rig.Pass(9f);
            Check(rig.told.Exists(t => t.Contains("are in order")), "after that the books are in order");
            LifeDatabase.Same("stolen notes at a cashier", rig);
        }

        private static void DrawerRestarted()
        {
            LifeRig rig = WithCashier(out _);
            Steal(rig, 30000);
            Pay(Ann, 70000);
            LifeDatabase.Same("notes in the drawer", rig);
            LifeRig next = WithCashier(out TestWalletService wallet, new StoreReplay(rig).data);
            Check(next.life.Crime.DrawerOf(0) == 20000 && next.life.Crime.DirtyOf(1) == 10000, "after a restart the notes are still in the drawer (" + next.life.Crime.DrawerOf(0) + ")");
            next.life.Player(Cor).duty = Jobs.Police;
            next.Choose(Cor, CrimeWorld.BooksPage, "Check the books");
            next.Pass(9f);
            Check(next.life.Crime.DrawerOf(0) == 0 && wallet.GetBank(Cashier) == 0, "the police finds them, and takes nothing else");
        }

        private static void DrawerLimits()
        {
            LifeRig rig = WithCashier(out TestWalletService wallet);
            CrimeWorld crime = rig.life.Crime;
            CrimeRules rules = rig.life.config.crime;
            rules.launder_most_cents = 4000;
            rules.launder_day_cents = 6000;
            Steal(rig, 30000);
            Pay(Ann, 80000);
            long bank = wallet.GetBank(Cashier);
            for (int i = 0; i < 2; i++)
            {
                rig.Choose(Bob, CrimeWorld.BooksPage, "through the register");
                rig.Pass(9f);
            }
            Check(crime.DrawerOf(0) == 24000 && wallet.GetBank(Cashier) - bank == 4500, "the most at once and the most in a day count here too (" + crime.DrawerOf(0) + ")");
            Check(rig.Read(Bob, CrimeWorld.BooksPage).Contains("would be noticed"), "after that it is enough for today");
            rig.now = rig.now.AddDays(1d);
            rules.launder_notice_percent = 100f;
            bank = wallet.GetBank(Cashier);
            rig.Choose(Bob, CrimeWorld.BooksPage, "through the register");
            rig.Pass(9f);
            Check(crime.DrawerOf(0) == 20000 && wallet.GetBank(Cashier) == bank && crime.HasProof(2, "dirty_money"), "when it is noticed these notes are gone");
        }

        /// <summary>Companies, garages, dealers, stakes in a race and all others who are paid into an account use the same two functions.</summary>
        private static void Refused()
        {
            LifeRig rig = WithCashier(out TestWalletService wallet);
            string ann = Wallets.PlayerAccount(Ann);
            CompanyWorld companies = rig.life.Companies;
            LifePlayer player = rig.life.Player(Ann);
            Steal(rig, 30000);
            long bank = wallet.GetBank(ann);
            Check(companies.PlayerPays(player, 60000, true, Cashier, "test", new LifeChange(), out bool card) == null && card && wallet.GetBank(ann) == bank - 60000 && Cash(Ann) == 80000, "a company does not take stolen notes: the bank card pays");
            wallet.TryTransfer(ann, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, wallet.GetBank(ann), "test");
            bank = wallet.GetBank(Cashier);
            Check(companies.PlayerPays(player, 60000, false, Cashier, "test", new LifeChange(), out _) != null && wallet.GetBank(Cashier) == bank && DirtyAnn(rig) == 30000, "without money on the card nothing is paid");
            Check(companies.PlayerPays(player, 50000, true, Cashier, "test", new LifeChange(), out card) == null && !card && DirtyAnn(rig) == 30000, "the clean part can be paid in cash");
            Check(CashMachines.Refuse(Ann, 1) != null, "and a cash machine takes none of the rest");
        }

        private static long DirtyAnn(LifeRig rig)
        {
            return rig.life.Crime.DirtyOf(1);
        }

        /// <summary>Every heap of cash on the ground knows by itself how much of it is stolen.</summary>
        private static void TwoHeaps()
        {
            LifeRig rig = WithCashier(out TestWalletService wallet);
            Steal(rig, 30000);
            wallet.TryTransfer(Wallets.PlayerAccount(Ann), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, 80000, "dropped cash");
            long stolen = DirtyCash.Dropped();
            wallet.TryTransfer(Wallets.PlayerAccount(Bob), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, 40000, "dropped cash");
            long clean = DirtyCash.Dropped();
            Check(stolen == 30000 && clean == 0, "one heap has stolen notes, the other has none");
            wallet.AddCash(Wallets.PlayerAccount(Cor), 40000, "found cash");
            DirtyCash.Found(Wallets.PlayerAccount(Cor), clean);
            Check(rig.life.Crime.DirtyOf(3) == 0, "who finds clean cash has clean cash");
            wallet.AddCash(Wallets.PlayerAccount(Bob), 80000, "found cash");
            DirtyCash.Found(Wallets.PlayerAccount(Bob), stolen);
            Check(rig.life.Crime.DirtyOf(2) == 30000, "and who finds the other heap has the stolen notes, also after somebody took the first");
        }
    }
}
