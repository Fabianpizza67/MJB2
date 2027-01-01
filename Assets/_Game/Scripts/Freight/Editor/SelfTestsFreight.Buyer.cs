using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Freight.EditorTools
{
    /// <summary>The crate buyer in the harbour: what they pay, for whom, and that selling what is not yours is theft again.</summary>
    public static partial class SelfTestsFreight
    {
        private static int Crimes(Town t, string kind, long actor)
        {
            int n = 0;
            foreach (LifeRow r in new StoreReplay(t.rig).Rows(LifeTables.Crimes))
            {
                n += r.Text(2) == kind && r.Long(5) == actor ? 1 : 0;
            }
            return n;
        }

        private static void Buyer()
        {
            Town t = Make();
            CompanyWorld all = t.rig.life.Companies;
            string bad = string.Empty;
            foreach (ItemDef def in Items.All)
            {
                long pays = t.Freight.BuyerPrice(def.id);
                long costs = all.WholesalePrice(def.id);
                long market = all.MarketPrice(def.id);
                bad += pays > 0 && (costs > 0 && pays >= costs || market > 0 && pays * 2 > market) || pays < 0 ? " " + def.id + " " + pays : string.Empty;
            }
            Check(bad.Length == 0 && t.Freight.BuyerPrice(Items.Spoiled) == 0, "the crate buyer always pays less than it costs or brings elsewhere:" + bad);

            long each = t.Freight.BuyerPrice(Flour);
            long firm = CompanyWorld.Funds(t.mill);
            Stock(t, t.mill, Flour, 40);
            Stand(t, Ann, t.mill);
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
            Check(t.Freight.SellCrates(t.P(Ann)).Contains("Walk up") && t.Freight.CarriedBy(1) != null, "only at the desk");
            t.rig.desk = DeskKind.Wholesale;
            Check(t.rig.Read(Ann, "cratebuyer").Contains("Sell it"), "the page shows what it brings: " + t.rig.Read(Ann, "cratebuyer").Replace("\n", " | "));
            string answer = t.rig.Choose(Ann, "cratebuyer", "Sell it");
            Check(t.Freight.CarriedBy(1) == null && CompanyWorld.Funds(t.mill) == firm + 40 * each && Crimes(t, "crate_theft", 1) == 0, "goods of the company bring money for the company: " + answer);

            // Bob takes a crate of the mill after an hour and sells it.
            Crate c = Put(t, Ann, Street, 30);
            t.rig.places[Bob] = Street;
            t.rig.now = t.rig.now.AddMinutes(90);
            t.Freight.PickUp(t.P(Bob), c.id);
            Check(t.Freight.CarriedBy(2) == c && Crimes(t, "crate_theft", 2) == 1, "taking it is a crime of its own");
            string bob = Wallets.PlayerAccount(Bob);
            long cash = t.wallet.GetCash(bob);
            t.rig.told.Clear();
            string page = t.rig.Read(Bob, "cratebuyer");
            answer = t.rig.Choose(Bob, "cratebuyer", "Sell it. That is theft");
            Check(page.Contains("STOLEN") && t.wallet.GetCash(bob) == cash + 30 * each && t.rig.life.Crime.DirtyOf(2) == 30 * each && Crimes(t, "crate_theft", 2) == 2, "selling it is theft again, for stolen cash: " + answer);
            Check(t.rig.told.Exists(s => s.StartsWith(Ann + ":", System.StringComparison.Ordinal) && s.Contains("was sold")) && t.Freight.Find(c.id) == null, "and Ann hears where her crate went");

            // Three days later it is for everybody.
            c = Put(t, Ann, Street, 20);
            t.rig.now = t.rig.now.AddHours(73);
            cash = t.wallet.GetCash(bob);
            t.Freight.PickUp(t.P(Bob), c.id);
            answer = t.Freight.SellCrates(t.P(Bob));
            Check(t.wallet.GetCash(bob) == cash + 20 * each && Crimes(t, "crate_theft", 2) == 2 && t.rig.life.Crime.DirtyOf(2) == 30 * each, "a crate that stood there for three days is honest money: " + answer);

            // No more than so much a day.
            t.rig.life.config.freight.buyer_day_cents = (int)(25 * each) + 1;
            c = Put(t, Ann, Street, 40);
            t.rig.now = t.rig.now.AddHours(73);
            t.Freight.PickUp(t.P(Bob), c.id);
            t.Freight.SellCrates(t.P(Bob));
            Check(c.amount == 15 && t.Freight.SellCrates(t.P(Bob)).Contains("all we pay you") && c.amount == 15, "twenty-five today and not one more");
            LifeRig next = new LifeRig(null, new StoreReplay(t.rig).data);
            next.now = t.rig.now;
            next.life.config.freight.buyer_day_cents = t.rig.life.config.freight.buyer_day_cents;
            Check(next.life.Freight.BuyerLeft(2) == 1 && next.life.Freight.BuyerLeft(1) > 1, "also after a restart");
            t.rig.now = t.rig.now.AddDays(1);
            t.Freight.SellCrates(t.P(Bob));
            Check(t.Freight.CarriedBy(2) == null, "tomorrow again");

            // A delivery that somebody drives is not theirs to sell.
            FreightOrder f = Order(t, 20, FreightWay.Board, 0, 1000);
            t.Freight.TakeRide(t.P(Cor), f);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            answer = t.Freight.SellCrates(t.P(Cor));
            Check(answer.Contains("part of an order") && t.Freight.CarriedBy(3) != null, "the goods of an order are not sold by the driver: " + answer);
            LifeDatabase.Same("freight, the crate buyer", t.rig);
        }
    }
}
