using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Crime.EditorTools
{
    /// <summary>Holding up, tying, tills, the vault and stolen money.</summary>
    public static partial class SelfTestsCrime
    {
        static partial void RunMore()
        {
            HoldingUp();
            Poor();
            Tying();
            StolenMoney();
            Vault();
            RunLaw();
            RunRestart();
            RunDrawer();
        }

        static partial void RunLaw();
        static partial void RunRestart();
        static partial void RunDrawer();

        private static long Cash(ulong who)
        {
            return Wallets.Service.GetCash(Wallets.PlayerAccount(who));
        }

        private static long All(TestWalletService wallet)
        {
            long all = 0;
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                all += wallet.GetCash(Wallets.PlayerAccount(who)) + wallet.GetBank(Wallets.PlayerAccount(who));
            }
            return all;
        }

        private static LifeRig WithKnife(out TestWalletService wallet)
        {
            LifeRig rig = Open(out wallet);
            rig.inFront = Bob;
            rig.Give(Ann, Items.Knife);
            Hold(rig, Ann, Items.Knife);
            return rig;
        }

        private static void HoldingUp()
        {
            LifeRig rig = WithKnife(out TestWalletService wallet);
            rig.Give(Bob, "water", 3);
            rig.Give(Bob, "cheese", 2);
            LifePlayer bob = rig.life.Player(Bob);
            rig.Pass(1f);
            Check(rig.told.Exists(t => t.StartsWith("102: Somebody points a knife")), "whoever a weapon points at hears it");
            Check(!rig.Read(Ann, "person").Contains("Rob them"), "nobody is robbed who keeps their hands down");
            bob.handsUp = true;
            long all = All(wallet);
            string said = rig.Choose(Ann, "person", "Rob them");
            Check(Cash(Bob) == 0 && Cash(Ann) == 100000 && All(wallet) == all, "with hands up the robber gets the cash, and no money is made (" + said + ")");
            int left = rig.Count(Bob, "water") + rig.Count(Bob, "cheese");
            Check(left == 4 && rig.Count(Ann, "water") + rig.Count(Ann, "cheese") == 1, "and one thing");
            Check(rig.life.Crime.DirtyOf(1) == 50000, "that cash is stolen");
            bob.handsUp = true;
            wallet.AddCash(Wallets.PlayerAccount(Bob), 5000, "test");
            Check(rig.Choose(Ann, "person", "Rob them").Contains("Leave them alone") && Cash(Bob) == 5000, "not twice: the victim is left alone for a while");
            rig.now = rig.now.AddMinutes(rig.life.config.crime.safe_minutes + 1f);
            rig.life.Of(1).onlineSeconds = 60d;
            bob.handsUp = true;
            Check(rig.Choose(Ann, "person", "Rob them").Contains("new here") && Cash(Bob) == 5000, "new players cannot rob");
            rig.life.Of(1).onlineSeconds = 1000000d;
            rig.life.Of(2).onlineSeconds = 60d;
            Check(rig.Choose(Ann, "person", "Rob them").Contains("new here") && Cash(Bob) == 5000, "and are not robbed");
            rig.life.Of(2).onlineSeconds = 1000000d;
            LifePlayer officer = rig.life.Player(Bob);
            officer.duty = Jobs.Police;
            rig.Give(Bob, Items.Pistol);
            officer.handsUp = true;
            rig.Choose(Ann, "person", "Rob them");
            Check(rig.Count(Ann, Items.DockPistol) == 1 && rig.Count(Bob, Items.Pistol) == 0, "the thing that an officer loses is the gun");
        }

        private static void Poor()
        {
            LifeRig rig = WithKnife(out TestWalletService wallet);
            string bob = Wallets.PlayerAccount(Bob);
            wallet.TryTransfer(bob, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 1000000, "test");
            wallet.TryTransfer(bob, MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, 46000, "test");
            rig.Give(Bob, "water", 1);
            rig.life.Player(Bob).handsUp = true;
            rig.Choose(Ann, "person", "Rob them");
            Check(Cash(Bob) == 3600 && rig.Count(Bob, "water") == 1, "somebody poor loses almost nothing (" + Cash(Bob) + ")");
        }

        private static void Tying()
        {
            LifeRig rig = WithKnife(out _);
            LifePlayer bob = rig.life.Player(Bob);
            rig.Give(Ann, Items.Rope, 2);
            bob.handsUp = true;
            rig.Choose(Ann, "person", "Tie their hands");
            rig.places[Ann] = new Vector3(320f, 0f, 0f);
            rig.Pass(6f);
            Check(!bob.tied && rig.Count(Ann, Items.Rope) == 2, "walking away stops the tying");
            rig.places[Ann] = new Vector3(300f, 0f, 0f);
            bob.handsUp = true;
            rig.Choose(Ann, "person", "Tie their hands");
            rig.Pass(5f);
            Check(bob.tied && rig.Count(Ann, Items.Rope) == 1 && rig.life.Blocked(Bob) != null, "a rope ties somebody up");
            Check(rig.life.Crimes[rig.life.Crimes.Count - 1].kind == "captive", "and it is a crime");
            rig.life.Leave(Bob);
            rig.now = rig.now.AddMinutes(10d);
            bob = rig.life.Join(Bob);
            Check(bob.tied, "it stays on for whoever leaves the game");
            rig.life.Leave(Bob);
            rig.now = rig.now.AddMinutes(21d);
            bob = rig.life.Join(Bob);
            Check(!bob.tied && rig.life.Blocked(Bob) == null, "but not longer than half an hour");
            Bind(rig);
            Check(bob.tied, "tied again");
            int pulls = 0;
            while (bob.tied && pulls < 2000)
            {
                rig.clock += 1.6d;
                rig.life.Crime.Punch(Bob);
                pulls++;
            }
            Check(!bob.tied && rig.life.Crime.IsSafe(2), "pulling at the rope gets it off (" + pulls + " pulls), and then they are left alone");
            rig.now = rig.now.AddMinutes(10d);
            Bind(rig);
            rig.life.Player(Ann).duty = Jobs.Police;
            rig.Choose(Ann, "person", "Cut them loose");
            rig.Pass(4f);
            Check(!bob.tied, "somebody else cuts the rope");
            rig.life.Player(Ann).duty = string.Empty;
            rig.now = rig.now.AddMinutes(10d);
            Bind(rig);
            rig.life.Detain(2, "test", 5f, "test", false, true);
            Check(!bob.tied, "nobody is tied in a cell");
        }

        private static void Bind(LifeRig rig)
        {
            rig.Give(Ann, Items.Rope, 1);
            Hold(rig, Ann, Items.Knife);
            rig.life.Player(Bob).handsUp = true;
            rig.Choose(Ann, "person", "Tie their hands");
            rig.Pass(5f);
        }

        private static void StolenMoney()
        {
            LifeRig rig = Open(out TestWalletService wallet);
            CrimeWorld crime = rig.life.Crime;
            LifePlayer ann = rig.life.Player(Ann);
            LifeChange change = new LifeChange();
            string mine = Wallets.PlayerAccount(Ann);
            wallet.Moved += crime.CashMoved;
            Check(crime.StolenCash(WalletAccounts.External, MoneyKind.Cash, ann, 30000, "Robbery", change) && crime.DirtyOf(1) == 30000 && Cash(Ann) == 80000, "stolen cash is counted");
            Check(crime.WhyNoDeposit(Ann, 50000) == null && crime.WhyNoDeposit(Ann, 50001) != null, "the bank takes only the clean part");
            Check(rig.life.Pay(Ann, 60000, true, "test", change) == null && Cash(Ann) == 80000, "who is paid a lot looks at the notes: the bank card pays");
            wallet.TryTransfer(mine, MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, 40000, "test");
            Check(crime.DirtyOf(1) == 30000, "clean notes are spent first");
            wallet.TryTransfer(mine, MoneyKind.Cash, Wallets.PlayerAccount(Bob), MoneyKind.Cash, 25000, "test");
            Check(crime.DirtyOf(1) == 15000 && crime.DirtyOf(2) == 15000, "given to somebody else it stays stolen (" + crime.DirtyOf(1) + ", " + crime.DirtyOf(2) + ")");
            wallet.TryTransfer(mine, MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, 15000, "dropped cash");
            long heap = crime.TakeDropped();
            wallet.AddCash(Wallets.PlayerAccount(Cor), 15000, "found cash");
            crime.FoundStolen(Wallets.PlayerAccount(Cor), heap);
            Check(crime.DirtyOf(3) == 15000, "and also when it lay on the ground (" + crime.DirtyOf(3) + ")");
            wallet.Moved -= crime.CashMoved;
        }

        private static void Vault()
        {
            LifeRig rig = Open(out TestWalletService wallet);
            Vector3 vault = CrimeWorld.VaultPlace().Value;
            rig.places[Ann] = vault;
            rig.Give(Ann, Items.Drill);
            Check(rig.Choose(Ann, "person", "Put the drill").Contains("at least"), "nobody robs the bank alone");
            rig.places[Bob] = vault + Vector3.right;
            long all = All(wallet);
            Check(rig.Choose(Ann, "person", "Put the drill").Contains("bites"), "two people can");
            Check(rig.life.Crimes[rig.life.Crimes.Count - 1].kind == "bank_robbery", "and it is the worst robbery there is");
            CrimeRules rules = rig.life.config.crime;
            int stuck = 0;
            for (int s = 0; s < 3000 && !rig.Read(Ann, "person").Contains("Fill your bag"); s++)
            {
                rig.Pass(1f);
                if (rig.Read(Ann, "person").Contains("Get the drill"))
                {
                    stuck++;
                    rig.Choose(Ann, "person", "Get the drill");
                }
            }
            Check(rig.Count(Ann, Items.Drill) == 0, "the drill is worn out (" + stuck + " times stuck)");
            rig.Choose(Ann, "person", "Fill your bag");
            rig.Choose(Ann, "person", "Fill your bag");
            rig.Choose(Bob, "person", "Fill your bag");
            long got = All(wallet) - all;
            Check(got >= rules.heist_least_cents - 2 && got <= rules.heist_most_cents, "both get their part once (" + got + ")");
            Check(rig.life.Crime.DirtyOf(1) > 0 && rig.life.Crime.DirtyOf(2) > 0 && rig.life.Crime.DirtyOf(3) == 0, "and all of it is stolen");
            rig.Pass(130f);
            rig.Give(Ann, Items.Drill);
            Check(rig.Choose(Ann, "person", "Put the drill").Contains("empty"), "after that the vault is empty for a day");
        }
    }
}
