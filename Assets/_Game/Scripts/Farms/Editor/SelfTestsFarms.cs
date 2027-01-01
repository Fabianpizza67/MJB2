using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Freight.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Farms.EditorTools
{
    /// <summary>The fields: renting, growing, the tractor, trees, animals, the mill, rot, and that no money or goods appear or go missing.</summary>
    public static partial class SelfTestsFarms
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "farms: " + what);
        }

        public static void Run()
        {
            Plan();
            Renting();
            Growing();
            Rotting();
            Orchard();
            Animals();
            Milling();
            Restart();
            Unpaid();
            NothingTwice();
            FieldHands();
            WholeLoad();
            Leaving();
            MoreCows();
            Guide();
        }

        private static LifeRig Open(out TestWalletService wallet, out Company c, out FarmWorld farms, string funds = "500")
        {
            wallet = LifeRig.Money(50000, 50000);
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            string no = rig.life.Companies.Found(rig.life.Player(Ann), "Anns Hoeve", out c);
            Check(no == null, "the test farm is there: " + no);
            c.type = CompanyTypes.Find("farm");
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), funds });
            farms = rig.life.Farms;
            farms.Weather = () => 1f;
            rig.places[Ann] = PolderPlan.Sign(0);
            rig.places[Bob] = PolderPlan.Sign(0);
            return rig;
        }

        private static void Plan()
        {
            int wrong = 0;
            for (int f = 0; f < PolderPlan.Count; f++)
            {
                for (int i = 0; i < PolderPlan.Cells; i++)
                {
                    Vector3 at = PolderPlan.Middle(f, i);
                    wrong += PolderPlan.At(at.x, at.z, out int cell) == f && cell == i ? 0 : 1;
                }
                wrong += PolderPlan.At(PolderPlan.Sign(f).x, PolderPlan.Sign(f).z, out _) == -1 ? 0 : 1;
                for (int t = 0; t < PolderPlan.Trees; t++)
                {
                    Vector3 tree = PolderPlan.Tree(f, t);
                    wrong += PolderPlan.At(tree.x, tree.z, out _) == f ? 0 : 1;
                }
            }
            Check(wrong == 0, "every square and tree lies on its own field, every gate beside it: " + wrong);
            foreach (CropEntry crop in new FarmRules().crops)
            {
                Check(Items.Find(crop.item) != null && crop.months.Length == 12, crop.id + " gives an item that exists");
            }
        }

        private static void Renting()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, out FarmWorld farms);
            LifePlayer ann = rig.life.Player(Ann);
            long before = CompanyWorld.Funds(c);
            Check(farms.Rent(rig.life.Player(Bob), c, 0) != null && farms.Field(0).company == 0, "somebody else cannot rent for it");
            string answer = rig.Choose(Ann, "field:0", "Rent it for");
            Check(farms.Field(0).company == c.id && before - CompanyWorld.Funds(c) == 500, "rented at the gate for the first day: " + answer);
            Check(farms.Rent(ann, c, 0) != null && before - CompanyWorld.Funds(c) == 500, "twice is not paid twice");
            Check(farms.Rent(ann, c, -1) != null && farms.Rent(ann, c, 99) != null, "no field outside the list");
            rig.places[Ann] = PolderPlan.Sign(5);
            Check(rig.Read(Ann, "field:0").Contains("Walk up"), "only at the gate");
            for (int i = 1; i < 9; i++)
            {
                farms.Rent(ann, c, i);
            }
            Check(farms.Of(c).Count == rig.life.config.farm.most_fields, "at most so many fields: " + farms.Of(c).Count);
            c.type = CompanyTypes.Find("shop");
            Check(farms.Rent(ann, c, 12) != null, "a shop rents no field");
        }

        /// <summary>Drives a tractor over the whole field with a tool. Returns how many squares were done.</summary>
        private static int Tractor(LifeRig rig, FarmWorld farms, int field, FarmTool tool, ulong who = Ann, float kmh = 8f)
        {
            farms.SetTool(rig.life.Player(who), tool);
            int done = 0;
            for (int i = 0; i < PolderPlan.Cells; i++)
            {
                // Twice over the same square: only the first time does something.
                Vector3 at = PolderPlan.Middle(field, i) + Vector3.forward * 2.6f;
                done += farms.Drive(who, at, 0f, kmh) != null ? 1 : 0;
                done += farms.Drive(who, at, 0f, kmh) != null ? 1 : 0;
            }
            return done;
        }

        private static void Growing()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, out FarmWorld farms);
            LifePlayer ann = rig.life.Player(Ann);
            FarmField f = farms.Field(0);
            farms.Rent(ann, c, 0);
            Check(Tractor(rig, farms, 0, FarmTool.Sow) == 0, "nothing to sow before it is ploughed and chosen");
            Check(Tractor(rig, farms, 0, FarmTool.Plough, Bob) == 0 && Tractor(rig, farms, 0, FarmTool.Plough, Ann, 60f) == 0 && Tractor(rig, farms, 0, FarmTool.Plough, Ann, 0f) == 0
                && Tractor(rig, farms, 0, FarmTool.Plough, Ann, float.NaN) == 0, "not by a stranger, not racing, not standing still");
            Check(Tractor(rig, farms, 0, FarmTool.Plough) == 50 && Tractor(rig, farms, 0, FarmTool.Plough) == 0, "all fifty squares are ploughed, once");
            long before = CompanyWorld.Funds(c);
            string answer = rig.Choose(Ann, "field:0", "Sow wheat");
            Check(f.crop == "wheat" && f.seeds == 50 && before - CompanyWorld.Funds(c) == 300, "seed for the field is paid from the account: " + answer);
            Check(farms.Choose(ann, f, "potato") != null && f.crop == "wheat" && before - CompanyWorld.Funds(c) == 300, "one thing at a time");
            Check(Tractor(rig, farms, 0, FarmTool.Sow) == 50 && f.seeds == 0, "sown");
            Check(Tractor(rig, farms, 0, FarmTool.Harvest) == 0 && Tractor(rig, farms, 0, FarmTool.Plough) == 0, "what grows is not harvested or ploughed too early");
            // December: 60 percent, so twenty hours take a bit more than 33.
            rig.now = rig.now.AddHours(16.7d);
            rig.Pass(6f);
            Check(f.grown > 0.49d && f.grown < 0.52d && !f.ripe.HasValue, "half way in winter after half of 33 hours: " + f.grown);
            farms.Weather = () => 1.25f;
            rig.now = rig.now.AddHours(13.4d);
            rig.Pass(6f);
            Check(f.ripe.HasValue, "with rain the rest goes faster: " + f.grown);
            Check(farms.StarsOf(f, rig.life.config.farm.Crop("wheat")) == 2, "in time, but it was winter: two stars");
            Check(Tractor(rig, farms, 0, FarmTool.Harvest) == 50 && farms.AtGate(f).Count == 1 && farms.AtGate(f)["wheat.2"] == 200 && f.crop.Length == 0, "harvested once: two hundred wheat at the gate");
            Check(Tractor(rig, farms, 0, FarmTool.Harvest) == 0 && farms.AtGate(f)["wheat.2"] == 200, "and not again");
            Check(f.Count(CellState.Picked) == 50, "stubble");
            int had = rig.Count(Ann, "wheat.2");
            answer = farms.TakeOut(ann, f, "wheat.2");
            int got = rig.Count(Ann, "wheat.2") - had;
            Check(got > 0 && got + farms.AtGate(f)["wheat.2"] == 200, "in the pockets, and the rest stays: " + answer);
            Check(farms.TakeOut(rig.life.Player(Bob), f, "wheat.2") != null && rig.Count(Bob, "wheat.2") == 0 && farms.TakeOut(ann, f, "tomato") != null, "not for strangers, and not what is not there");
            IGoodsStore gate = rig.life.Companies.StoreFinders[rig.life.Companies.StoreFinders.Count - 1](PolderPlan.Sign(0), 5f);
            LifeChange change = new LifeChange();
            Check(gate != null && gate.Company == c && !gate.Take(change, "wheat.2", 1000, out _) && !gate.Take(change, "wheat.2", -5, out _) && !gate.Put(change, "wheat.2", -5, 0),
                "a van at the gate cannot take or bring what is not there, or less than nothing");
            LifeDatabase.Same("a field from ploughed to harvested", rig);
        }

        private static void Rotting()
        {
            LifeRig rig = Open(out _, out Company c, out FarmWorld farms);
            FarmField f = farms.Field(0);
            farms.Rent(rig.life.Player(Ann), c, 0);
            Tractor(rig, farms, 0, FarmTool.Plough);
            farms.Choose(rig.life.Player(Ann), f, "carrot");
            Tractor(rig, farms, 0, FarmTool.Sow);
            rig.life.Admin("Tester", "growfield", new List<string> { "1" });
            Check(f.ripe.HasValue, "an admin can make a field ripe");
            rig.now = rig.now.AddHours(30d);
            rig.Pass(6f);
            Check(f.ripe.HasValue && farms.StarsOf(f, rig.life.config.farm.Crop("carrot")) == 2, "late in the ripe time one star less");
            rig.now = rig.now.AddHours(19d);
            rig.Pass(6f);
            Check(!f.ripe.HasValue && f.crop.Length == 0 && f.Count(CellState.Sown) == 0 && farms.Stored(f) == 0, "after two days it has rotted and gives nothing");
            Check(Tractor(rig, farms, 0, FarmTool.Harvest) == 0 && Tractor(rig, farms, 0, FarmTool.Plough) == 50, "and the field can be ploughed again");
        }

        private static void Orchard()
        {
            LifeRig rig = Open(out _, out Company c, out FarmWorld farms);
            LifePlayer ann = rig.life.Player(Ann);
            FarmField f = farms.Field(0);
            farms.Rent(ann, c, 0);
            farms.Choose(ann, f, "apple");
            Check(Tractor(rig, farms, 0, FarmTool.Plough) == 0 && f.Count(CellState.Sown) == 10, "ten trees, and no tractor over them");
            rig.places[Ann] = PolderPlan.Tree(0, 3);
            Check(farms.Pick(ann, f, 3) != null && rig.Count(Ann, "apple") + rig.Count(Ann, "apple.2") + rig.Count(Ann, "apple.3") == 0, "not before it is ripe");
            rig.now = rig.now.AddHours(41d);
            rig.Pass(6f);
            string answer = rig.Choose(Ann, "tree:0.3", "Pick the fruit");
            Check(rig.Count(Ann, "apple.2") == 8, "eight apples of a tree: " + answer);
            farms.Pick(ann, f, 3);
            Check(rig.Count(Ann, "apple.2") + farms.Stored(f) == 8, "a tree is picked once");
            for (int i = 0; i < 10; i++)
            {
                farms.Pick(ann, f, i);
            }
            Check(rig.Count(Ann, "apple.2") + farms.Stored(f) == 80 && f.Count(CellState.Sown) == 10 && !f.ripe.HasValue, "eighty in all, then the trees start again");
            Check(farms.Pick(ann, f, -1) != null && farms.Pick(ann, f, 10) != null && farms.Pick(rig.life.Player(Bob), f, 0) != null, "no trees that are not there, and no strangers");
            LifeDatabase.Same("an orchard", rig);
        }

        private static void Animals()
        {
            LifeRig rig = Open(out _, out Company c, out FarmWorld farms, "2000");
            LifePlayer ann = rig.life.Player(Ann);
            FarmField f = farms.Field(0);
            farms.Rent(ann, c, 0);
            for (int i = 0; i < 6; i++)
            {
                farms.Choose(ann, f, "cow");
            }
            Check(f.animals == 4, "four cows at most: " + f.animals);
            rig.now = rig.now.AddHours(10d);
            rig.Pass(6f);
            Check(farms.Stored(f) == 0 && f.animals == 4, "hungry cows give nothing, and stay alive");
            long before = CompanyWorld.Funds(c);
            Check(farms.Feed(ann, f).StartsWith("Fed") && before - CompanyWorld.Funds(c) == 1200, "feed for four");
            rig.now = rig.now.AddHours(10d);
            rig.Pass(6f);
            Check(farms.Stored(f) == 20, "ten hours, four cows, one milk each two hours: " + farms.Stored(f));
            rig.now = rig.now.AddHours(100d);
            rig.Pass(6f);
            Check(farms.Stored(f) == 48 && f.animals == 4, "after a day of feed it stops, and nobody dies: " + farms.Stored(f));
            rig.life.config.freight.waste_hours = 9999f;
            rig.now = rig.now.AddHours(Items.Find("milk").keeps + 1f);
            rig.Pass(45f, 5f);
            Check(farms.Stored(f) == 48 && farms.AtGate(f).Count == 1 && farms.AtGate(f).ContainsKey(Items.Spoiled), "milk that nobody takes away goes off");
            rig.life.config.freight.waste_hours = 24f;
            rig.Pass(45f, 5f);
            Check(farms.Stored(f) == 0, "waste that nobody cleared away for days is swept up in the end");
            farms.Feed(ann, f);
            farms.Feed(ann, f);
            before = CompanyWorld.Funds(c);
            Check(!farms.Feed(ann, f).StartsWith("Fed") && CompanyWorld.Funds(c) == before, "not more than two days ahead");
            rig.now = rig.now.AddHours(10d);
            rig.Pass(6f);
            rig.life.Admin("Tester", "freefield", new List<string> { "1" });
            Check(f.company == 0 && f.animals == 0 && farms.Stored(f) == 0 && LooseCrates.Of(rig, c) > 0, "a field that is taken back leaves its milk at the door of the owner");
            LifeDatabase.Same("cows", rig);
        }

        private static void Milling()
        {
            LifeRig rig = Open(out TestWalletService wallet, out _, out FarmWorld farms);
            rig.Give(Ann, "wheat", 7);
            rig.Give(Ann, "wheat.3", 5);
            long before = wallet.GetBank(Wallets.PlayerAccount(Ann));
            rig.places[Ann] = PolderPlan.Mill;
            string answer = rig.Choose(Ann, "windmill", "Mill all the wheat");
            Check(rig.Count(Ann, "flour") == 7 && rig.Count(Ann, "flour.3") == 5 && rig.Count(Ann, "wheat") + rig.Count(Ann, "wheat.3") == 0 && before - wallet.GetBank(Wallets.PlayerAccount(Ann)) == 36,
                "wheat becomes as much flour, just as good: " + answer);
            Check(farms.Mill(rig.life.Player(Ann)).Contains("no wheat"), "and not twice");
        }

        private static void Restart()
        {
            LifeRig rig = Open(out _, out Company c, out FarmWorld farms);
            farms.Rent(rig.life.Player(Ann), c, 0);
            Tractor(rig, farms, 0, FarmTool.Plough);
            farms.Choose(rig.life.Player(Ann), farms.Field(0), "wheat");
            Tractor(rig, farms, 0, FarmTool.Sow);
            rig.now = rig.now.AddHours(5d);
            rig.Pass(6f);
            LifeData next = LifeDatabase.Same("a field in the middle of growing", rig);
            if (next == null)
            {
                return;
            }
            LifeRig second = new LifeRig(null, next) { now = rig.now.AddHours(40d) };
            FarmField f = second.life.Farms.Field(0);
            Check(f.company == c.id && f.crop == "wheat" && f.Count(CellState.Sown) == 50, "the next server knows the field");
            second.life.Farms.Weather = () => 1f;
            second.Join(Ann);
            second.Pass(6f);
            Check(f.ripe.HasValue, "and counts the hours that it was off");
        }

        private static void Unpaid()
        {
            LifeRig rig = Open(out _, out Company c, out FarmWorld farms, "12");
            FarmField f = farms.Field(0);
            farms.Rent(rig.life.Player(Ann), c, 0);
            rig.Pass(2f);
            for (int day = 0; day < 5; day++)
            {
                rig.now = rig.now.AddDays(1d);
                rig.Pass(2f);
            }
            Check(f.company == 0 && CompanyWorld.Funds(c) >= 0, "a field that is not paid for goes back to the town: " + CompanyWorld.Funds(c));
        }
    }
}
