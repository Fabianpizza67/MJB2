using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Farms.EditorTools
{
    /// <summary>Full pockets at the mill, leaving fields with rent that is open, companies that close, and feed for a herd that grows.</summary>
    public static partial class SelfTestsFarms
    {
        /// <summary>The mill once took two hundred wheat and gave a hundred flour back, because less flour fitted in the same pockets.</summary>
        private static void WholeLoad()
        {
            LifeRig rig = Open(out _, out _, out FarmWorld farms);
            Check(Items.Find("flour").stack >= Items.Find("wheat").stack, "flour stacks at least like wheat");
            int load = rig.life.Items.PackOf(1).Room(Items.Find("wheat"));
            rig.Give(Ann, "wheat", load);
            Check(load >= 80 && rig.life.Items.PackOf(1).Room(Items.Find("soda")) == 0, "all pockets are full of wheat: " + load);
            rig.places[Ann] = PolderPlan.Mill;
            string answer = farms.Mill(rig.life.Player(Ann));
            Check(rig.Count(Ann, "flour") == load && rig.Count(Ann, "wheat") == 0, "the mill gives back as much flour: " + answer);
        }

        private static void Leaving()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, out FarmWorld farms, "10");
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            farms.Rent(ann, c, 0);
            farms.Rent(ann, c, 1);
            rig.Pass(2f);
            rig.now = rig.now.AddDays(1d);
            rig.Pass(2f);
            FarmField f = farms.Field(0);
            Check(f.unpaid == 1 && farms.OwesRent(c), "there was no money for the second day");
            string no = rig.Choose(Ann, "field:0", "Give the field back");
            Check(f.company == c.id && no.Contains("First pay the rent"), "giving it back does not make the open rent go away: " + no);
            Check(all.Stop(ann, c).Contains("fields"), "and a company with fields does not stop");
            all.PutIn(ann, c, 1500);
            Check(!farms.OwesRent(c) && CompanyWorld.Funds(c) == 500, "money that is put in pays the open rent: " + CompanyWorld.Funds(c));
            c.staff.Add(new Staff { account = 2, state = StaffState.Works, rights = Rights.Order | Rights.Hire | Rights.Prices | Rights.Farm });
            no = farms.Rent(rig.life.Player(Bob), c, 3);
            Check(farms.Field(3).company == 0 && no != null, "whoever orders goods does not rent fields: " + no);
            c.staff.Clear();
            string yes = rig.Choose(Ann, "field:0", "Give the field back");
            Check(f.company == 0 && farms.Of(c).Count == 1, "now it can go: " + yes);

            // A company that closes loses its fields before its goods go to the auction, so the harvest is with them.
            FarmField meadow = farms.Field(1);
            farms.Choose(ann, meadow, "chicken");
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "100" });
            farms.Choose(ann, meadow, "chicken");
            farms.Feed(ann, meadow);
            rig.now = rig.now.AddHours(8d);
            rig.Pass(6f);
            int eggs = meadow.Stored;
            all.CloseDown(c, "test");
            int lots = 0;
            foreach (AuctionLot l in all.Lots)
            {
                lots += Items.Find(l.item).plain == "egg" ? l.amount : 0;
            }
            Check(eggs > 0 && meadow.company == 0 && lots == eggs, "the eggs at the gate are at the auction: " + lots + " of " + eggs);
            LifeDatabase.Same("fields that are given back", rig);
            Check(wallet != null, "the test bank was there");
        }

        /// <summary>Feeding one cow and then buying three more does not feed those too.</summary>
        private static void MoreCows()
        {
            LifeRig rig = Open(out _, out Company c, out FarmWorld farms, "2000");
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            FarmField f = farms.Field(0);
            farms.Rent(ann, c, 0);
            farms.Choose(ann, f, "cow");
            farms.Feed(ann, f);
            double feed = (f.fed.Value - rig.now).TotalHours;
            for (int i = 0; i < 3; i++)
            {
                farms.Choose(ann, f, "cow");
            }
            double left = (f.fed.Value - rig.now).TotalHours;
            Check(f.animals == 4 && System.Math.Abs(left - feed / 4d) < 0.01d, "feed for one cow lasts a quarter as long for four: " + left + " of " + feed + " hours");

            // Town workers do not feed animals whose milk has no place.
            rig.life.Companies.Hour = () => 12f;
            rig.Pass(2f);
            all.HireWorkers(ann, c, true);
            rig.now = rig.now.AddHours(left + 1d);
            rig.life.config.farm.store_most = 1;
            rig.Pass(1f);
            long before = CompanyWorld.Funds(c);
            all.WorkerStep(600f);
            Check(CompanyWorld.Funds(c) == before && c.workers.why.Contains("full"), "with a full gate they buy no feed: " + c.workers.why);
        }
    }
}
