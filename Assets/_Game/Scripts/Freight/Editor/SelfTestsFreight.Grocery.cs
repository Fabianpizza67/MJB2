using CityGame.Companies;
using CityGame.Life;

namespace CityGame.Freight.EditorTools
{
    /// <summary>A grocery shop that orders fresh produce from a farm.</summary>
    public static partial class SelfTestsFreight
    {
        private static void FromTheFarm()
        {
            Town t = Make();
            t.mill.type = CompanyTypes.Find(CompanyTypes.Farm);
            t.bakery.type = CompanyTypes.Find(CompanyTypes.Grocery);
            Stock(t, t.mill, "tomato.2", 60);
            string offered = t.Freight.Offer(t.P(Ann), t.mill, "tomato.2", "0,50");
            Check(t.rig.Read(Bob, "cotrade:" + t.bakery.id).Contains("Order from other companies"), "a grocery shop can order: " + offered);
            long before = t.wallet.GetBank(t.bakery.Account);
            long farm = t.wallet.GetBank(t.mill.Account);
            string answer = t.Freight.Buy(t.P(Bob), t.bakery, t.mill, "tomato.2", 40, FreightWay.Courier, 0, 0);
            for (int i = 0; i < 120 && t.rig.life.Companies.InCrates(t.bakery, "tomato.2") < 40; i++)
            {
                t.rig.Pass(30f, 5f);
            }
            Check(t.rig.life.Companies.InCrates(t.bakery, "tomato.2") == 40 && t.rig.life.Companies.InCrates(t.mill, "tomato.2") == 20, "forty fresh tomatoes came from the farm: " + answer);
            Check(before - t.wallet.GetBank(t.bakery.Account) >= 2000 && t.wallet.GetBank(t.mill.Account) > farm && Escrow(t) == 0, "the shop paid and the farm has the money");
        }
    }
}
