using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Somebody with a knife at the till of a player's shop.</summary>
    public static partial class SelfTestsCompanies
    {
        private static void Robbed()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            foreach (long owner in new long[] { 1, 2, 3 })
            {
                rig.life.Of(owner).onlineSeconds = 1000000d;
            }
            Fill(rig, c, 0, "soda", 10, "20.00");
            CompanyWorld all = rig.life.Companies;
            string key = Key(c, FittingKind.Register);
            for (int i = 0; i < 6; i++)
            {
                all.TakeGoods(rig.life.Player(Cor), c, Of(c, FittingKind.Shelf), 0, 1);
            }
            Enter(rig, c, FittingKind.Register, Bob, Cor);
            all.Checkout(rig.life.Player(Cor), c, false);
            Check(rig.Choose(Bob, key, "robbery").StartsWith("no row"), "nobody robs a till with bare hands");
            rig.Give(Bob, Items.Knife);
            Pack pack = rig.life.Items.PackOf(2);
            for (int i = 0; i < Pack.Most; i++)
            {
                rig.life.Player(Bob).heldSlot = pack.ItemAt(i) == Items.Knife ? i : rig.life.Player(Bob).heldSlot;
            }
            long bank = wallet.GetBank(c.Account);
            long has = all.RegisterCents(c);
            Check(has == 3000, "a part of what was sold today lies in the register (" + has + ")");
            rig.life.Leave(Ann);
            Check(rig.Choose(Bob, key, "robbery").Contains("Nobody of this shop"), "not while nobody of the shop is in the city");
            rig.life.Join(Ann);
            string said = rig.Choose(Bob, key, "robbery");
            long cash = wallet.GetCash(Wallets.PlayerAccount(Bob));
            rig.Pass(rig.life.config.law.robbery_seconds + 2f);
            long got = wallet.GetCash(Wallets.PlayerAccount(Bob)) - cash;
            Check(got == has && bank - wallet.GetBank(c.Account) == has && rig.life.Crime.DirtyOf(2) == has, "the robber gets that and no more: " + said + " (" + got + ")");
            int stock = Of(c, FittingKind.Shelf).places[0].amount;
            Check(stock == 4 - rig.life.config.crime.company_stock && rig.Count(Bob, "soda") == 4 - stock, "and a few things from the shelf");
            Check(rig.Choose(Bob, key, "robbery").Contains("nobody can do") || rig.Choose(Bob, key, "robbery").Contains("before you"), "and not again soon");
            LifeDatabase.Same("robbing a shop", rig);
        }
    }
}
