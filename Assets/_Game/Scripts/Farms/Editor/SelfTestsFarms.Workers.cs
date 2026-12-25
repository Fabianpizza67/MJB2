using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Farms.EditorTools
{
    /// <summary>Town workers on the fields, and that nothing which grew stays only in memory.</summary>
    public static partial class SelfTestsFarms
    {
        /// <summary>What a server that starts now would find at the gate of a field, from what was stored.</summary>
        private static int Kept(LifeRig rig, int field)
        {
            int sum = 0;
            foreach (LifeRow r in new StoreReplay(rig).Rows(LifeTables.FarmStore))
            {
                sum += r.Int(0) == field ? r.Int(2) : 0;
            }
            return sum;
        }

        /// <summary>A crash after something that did not work out must not let the same milk come twice.</summary>
        private static void NothingTwice()
        {
            LifeRig rig = Open(out _, out Company c, out FarmWorld farms, "2000");
            LifePlayer ann = rig.life.Player(Ann);
            FarmField f = farms.Field(0);
            farms.Rent(ann, c, 0);
            farms.Choose(ann, f, "cow");
            farms.Feed(ann, f);
            rig.now = rig.now.AddHours(10d);
            farms.SetTool(ann, FarmTool.Plough);
            Check(Tractor(rig, farms, 0, FarmTool.Plough) == 0 && f.Stored == Kept(rig, 0), "a tractor on a meadow does nothing, and leaves nothing only in memory: " + f.Stored + " and " + Kept(rig, 0));
            CompanyWorld.Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, CompanyWorld.Funds(c), "test", new LifeChange());
            rig.now = rig.now.AddHours(6d);
            string no = farms.Feed(ann, f);
            Check(no.Contains("does not have") && f.Stored > 0 && f.Stored == Kept(rig, 0), "milk from before feed that could not be paid is stored: " + f.Stored + " and " + Kept(rig, 0));
            rig.now = rig.now.AddHours(4d);
            no = farms.Choose(ann, f, "cow");
            Check(no.Contains("does not have") && f.animals == 1 && f.Stored == 10 && Kept(rig, 0) == 10, "and before a cow that could not be paid: " + f.Stored + " and " + Kept(rig, 0));
        }

        private static void FieldHands()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, out FarmWorld farms, "1000");
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            FarmField f = farms.Field(0);
            float hour = 12f;
            all.Hour = () => hour;
            rig.Pass(2f);
            farms.Rent(ann, c, 0);
            Check(all.HireWorkers(ann, c, true).Contains("fields") && c.workers.hired, "a farm without a building can hire them for its fields");
            all.WorkerStep(3600f);
            Check(c.workers.Bill == 0 && f.Count(CellState.Rough) == 50, "without seed they do nothing, and cost nothing");
            farms.Choose(ann, f, "wheat");
            all.WorkerStep(899f);
            Check(f.Count(CellState.Ploughed) == 49 && f.Count(CellState.Sown) == 0, "first they plough, eighteen seconds for a square: " + f.Count(CellState.Ploughed));
            all.WorkerStep(2f);
            Check(f.Count(CellState.Ploughed) == 50, "the time of the last step was not lost");
            all.WorkerStep(3600f);
            Check(f.Count(CellState.Sown) == 50 && f.seeds == 0 && Math.Abs(c.workers.seconds - 1800d) < 3d, "then they sow, and only the time they worked is paid: " + c.workers.seconds);
            long bill = c.workers.Bill;
            all.WorkerStep(3600f);
            Check(c.workers.Bill == bill, "while it grows they cost nothing");

            rig.now = rig.now.AddHours(34d);
            rig.Pass(6f);
            Check(f.ripe.HasValue && farms.StarsOf(f, rig.life.config.farm.Crop("wheat")) == 2, "it is ripe, and a player would get two stars for it now");
            hour = 22f;
            int made = f.Stored;
            all.WorkerStep(3600f);
            Check(f.Stored == made, "at night they are at home");
            hour = 12f;
            all.WorkerStep(3600f);
            Check(f.crop.Length == 0 && f.store.Count == 1 && f.store["wheat"].amount == 200, "they bring it to the gate, and it is plain: " + f.Stored);

            // Animals: fed from the account, until it is empty.
            farms.Rent(ann, c, 1);
            FarmField meadow = farms.Field(1);
            farms.Choose(ann, meadow, "cow");
            long before = CompanyWorld.Funds(c);
            all.WorkerStep(600f);
            Check(before - CompanyWorld.Funds(c) == 300 && meadow.fed > rig.now, "they feed the cow from the account, once: " + (before - CompanyWorld.Funds(c)));
            rig.now = rig.now.AddHours(25d);
            // Midnight first: the day before is paid.
            rig.Pass(2f);
            long money = CompanyWorld.Funds(c);
            CompanyWorld.Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, money, "test", new LifeChange());
            double worked = c.workers.seconds;
            all.WorkerStep(600f);
            Check(meadow.fed < rig.now && c.workers.why.Contains("no money for feed") && Math.Abs(c.workers.seconds - worked) < 0.5d, "without money they wait, and waiting is not paid: " + c.workers.why);
            CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, money, "test", new LifeChange());

            // Trees, and a gate that is full.
            farms.Rent(ann, c, 2);
            FarmField trees = farms.Field(2);
            farms.Choose(ann, trees, "apple");
            rig.life.Admin("Tester", "growfield", new List<string> { "3" });
            rig.life.config.farm.store_most = 30;
            all.WorkerStep(3600f);
            Check(trees.store["apple"].amount == 24 && trees.Count(CellState.Sown) == 7 && c.workers.why.Contains("full"), "they pick until the gate is full: " + trees.Stored + ", " + c.workers.why);
            rig.life.config.farm.store_most = 400;
            all.WorkerStep(3600f);
            Check(trees.store["apple"].amount == 80 && trees.Count(CellState.Sown) == 10 && !trees.ripe.HasValue, "and go on when there is room; then the trees start again: " + trees.Stored);
            Check(rig.Read(Ann, "coworkers:" + c.id).Contains("On the fields"), "the page says what they do there");
            all.HireWorkers(ann, c, false);
            farms.Choose(ann, f, "carrot");
            all.WorkerStep(3600f);
            Check(f.Count(CellState.Ploughed) == 0, "sent home they do nothing any more");
            LifeDatabase.Same("town workers on the fields", rig);
            Check(wallet != null, "the test bank was there");
        }
    }
}
