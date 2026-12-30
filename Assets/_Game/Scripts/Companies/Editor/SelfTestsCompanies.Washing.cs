using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Stolen money through the register of a company, and an officer who looks at the books.</summary>
    public static partial class SelfTestsCompanies
    {
        private static void Washing()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            foreach (long owner in new long[] { 1, 2, 3 })
            {
                rig.life.Of(owner).onlineSeconds = 1000000d;
            }
            CrimeRules rules = rig.life.config.crime;
            rules.launder_notice_percent = 0f;
            string key = Key(c, FittingKind.Register);
            Enter(rig, c, FittingKind.Register, Ann, Bob, Cor);
            Check(!rig.Read(Ann, key).Contains("stolen money"), "without stolen money there is nothing to clean");
            string ann = Wallets.PlayerAccount(Ann);
            LifeChange change = new LifeChange();
            Check(rig.life.Crime.StolenCash(WalletAccounts.External, MoneyKind.Cash, rig.life.Player(Ann), 50000, "test", change), "Ann has stolen money");
            rig.life.Store(change);
            long cash = wallet.GetCash(ann);
            long bank = wallet.GetBank(c.Account);
            Check(rig.Read(Ann, key).Contains("400"), "not everything goes at once");
            rig.Choose(Ann, key, "stolen money through");
            rig.Pass(3f);
            Check(wallet.GetCash(ann) == cash, "it takes a while");
            rig.Pass(7f);
            long clean = wallet.GetBank(c.Account) - bank;
            Check(cash - wallet.GetCash(ann) == rules.launder_most_cents && clean == 30000 && rig.life.Crime.DirtyOf(1) == 10000, "a quarter is lost, the rest is clean (" + clean + ")");
            LifeDatabase.Same("cleaning money", rig);
            rig.life.Player(Bob).duty = Jobs.Police;
            rig.Choose(Bob, key, "Check the books");
            rig.Pass(9f);
            Check(wallet.GetBank(c.Account) == bank + clean - System.Math.Min(bank + clean, rules.launder_most_cents) && rig.life.Crime.HasProof(1, "dirty_money"), "an officer finds it in the books, takes it, and knows who it was");
            LifeDatabase.Same("checked books", rig);
            rig.Choose(Bob, key, "Check the books");
            rig.Pass(9f);
            Check(rig.told.Exists(t => t.Contains("are in order")), "after that the books are in order");
            rules.launder_notice_percent = 100f;
            bank = wallet.GetBank(c.Account);
            rig.Choose(Ann, key, "stolen money through");
            rig.Pass(9f);
            Check(rig.life.Crime.DirtyOf(1) == 0 && wallet.GetBank(c.Account) == bank, "when it is noticed the money is gone");
            LifeDatabase.Same("noticed", rig);
        }
    }
}
