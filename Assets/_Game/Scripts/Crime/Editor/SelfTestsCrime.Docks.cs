using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using static CityGame.Life.EditorTools.LifeRig;

namespace CityGame.Crime.EditorTools
{
    /// <summary>The dealer at the docks: his stock follows what is bought, and he gets what he does not have for somebody who pays more.</summary>
    public static partial class SelfTestsCrime
    {
        private static void Docks()
        {
            Demand();
            Requests();
        }

        private static void Demand()
        {
            LifeRig rig = Open(out TestWalletService wallet);
            wallet.AddCash(Wallets.PlayerAccount(Ann), 5000000, "test");
            rig.places[Ann] = Drugs.DealerSpot.Place;
            DockStock docks = rig.life.Crime.Docks;
            DockRules rules = rig.life.config.docks;
            DockGood knife = rules.Of(Items.Knife);
            DockGood rope = rules.Of(Items.Rope);
            Check(docks.Amount(Items.Knife) == knife.start && docks.Wanted(Items.Knife) == knife.start, "he begins with what the file says (" + knife.start + " knives)");
            // Eight knives a day for a week, and nobody wants rope.
            for (int hour = 0; hour < 24 * 7; hour++)
            {
                rig.now = rig.now.AddHours(1);
                if (hour % 3 == 0)
                {
                    rig.Choose(Ann, "docks", "Knife: ");
                    rig.life.Items.PackOf(1).Take(Items.Knife, 1, new LifeChange());
                }
            }
            int knives = docks.Wanted(Items.Knife);
            Check(knives > knife.start * 2 && knives <= knife.most && docks.Amount(Items.Knife) > knife.start, "what sells a lot is stocked more (wants " + knives + ", has " + docks.Amount(Items.Knife) + ")");
            Check(docks.Wanted(Items.Rope) < rope.start && docks.Amount(Items.Rope) <= docks.Wanted(Items.Rope) + 1, "what nobody buys is stocked less (wants " + docks.Wanted(Items.Rope) + ", has "
                + docks.Amount(Items.Rope) + ")");
            LifeData saved = LifeDatabase.Same("the stock at the docks", rig);
            if (saved != null)
            {
                rig.life.Store(new LifeChange());
                LifeRig next = new LifeRig(null, saved) { now = rig.now };
                Check(next.life.Crime.Docks.Amount(Items.Knife) == docks.Amount(Items.Knife) && next.life.Crime.Docks.Wanted(Items.Knife) == knives, "the same after a restart");
            }
            // Two months with nobody, in one go: as after a server that was off.
            rig.now = rig.now.AddDays(60);
            Check(docks.Amount(Items.Knife) == knife.least && docks.Amount(Items.Rope) == rope.least, "and after a long time he is down to the least (" + docks.Amount(Items.Knife) + ", " + docks.Amount(Items.Rope) + ")");
            LifeChange many = new LifeChange();
            for (int i = 0; i < 500; i++)
            {
                docks.Ask(Items.Knife, many);
            }
            rig.now = rig.now.AddDays(1);
            Check(docks.Amount(Items.Knife) == knife.most, "never more than the most (" + docks.Amount(Items.Knife) + ")");
        }

        private static void Requests()
        {
            LifeRig rig = Open(out TestWalletService wallet);
            string mine = Wallets.PlayerAccount(Ann);
            wallet.AddCash(mine, 5000000, "test");
            rig.places[Ann] = rig.places[Bob] = Drugs.DealerSpot.Place;
            CrimeWorld crime = rig.life.Crime;
            CrimeRules rules = rig.life.config.crime;
            string gun = Items.Find(Items.Carbine).name;
            Check(crime.Docks.Amount(Items.Carbine) == 0 && rig.Read(Ann, "docks").Contains("Ask for " + gun), "what he does not have can be asked for");
            string none = rig.Choose(Ann, "docks", "Ask for Knife");
            Check(none.StartsWith("no row", StringComparison.Ordinal), "what he has cannot");
            long before = wallet.GetCash(mine);
            long price = rules.PriceOf(Items.Carbine);
            string said = rig.Choose(Ann, "docks", "Ask for " + gun);
            long paid = before - wallet.GetCash(mine);
            Check(paid == crime.RequestCents(price) && paid >= price * 3 / 2 && rig.Count(Ann, Items.Carbine) == 0, "the price and a hefty fee are paid at once (" + CityGame.Economy.Money.Format(paid) + " for " + CityGame.Economy.Money.Format(price) + ", " + said + ")");
            Check(rig.Read(Ann, "docks").Contains("on its way") && !rig.Read(Bob, "docks").Contains("on its way"), "it is on its way, and nobody else sees that");
            Check(rig.Choose(Ann, "docks", "Ask for " + gun).Contains("No more guns"), "the limit of guns for a day counts here too");
            LifeData saved = LifeDatabase.Same("asked for at the docks", rig);
            // Ann leaves; the server restarts; the hour passes without anybody.
            LifeRig next = rig;
            if (saved != null)
            {
                next = new LifeRig(null, saved) { now = rig.now };
                next.Join(Ann, Bob);
                foreach (long owner in new[] { 1L, 2L })
                {
                    next.life.Of(owner).onlineSeconds = 1000000;
                }
                next.places[Ann] = next.places[Bob] = Drugs.DealerSpot.Place;
            }
            next.now = next.now.AddMinutes(30);
            Check(next.Read(Ann, "docks").Contains("on its way"), "after half an hour not yet");
            next.life.Leave(Ann);
            next.now = next.now.AddMinutes(45);
            next.Pass(2f);
            next.told.Clear();
            next.Join(Ann);
            next.places[Ann] = Drugs.DealerSpot.Place;
            next.Pass(2f);
            Check(next.told.Exists(line => line.Contains("I have what you asked for")), "who was away hears about it when they come back");
            Check(next.life.Crime.Docks.Amount(Items.Knife) >= 0 && !next.Read(Bob, "docks").Contains("Take what you asked for"), "only for who asked");
            string got = next.Choose(Ann, "docks", "Take what you asked for");
            Check(next.Count(Ann, Items.Carbine) == 1 && !next.Read(Ann, "docks").Contains("asked for"), "and it is there, once (" + got + ")");
            Check(rig.life.Admin("test", "docks", new List<string>()).Contains(Items.Carbine), "an admin sees the stock");
        }
    }
}
