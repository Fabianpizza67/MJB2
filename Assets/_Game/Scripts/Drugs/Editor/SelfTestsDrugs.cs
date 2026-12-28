using System;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Drugs.Scene;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Medical;
using CityGame.Medical.EditorTools;
using CityGame.Town;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Drugs.EditorTools
{
    /// <summary>The invented drugs: growing, cooking, a short boost and a long crash, addiction and help, selling with limits, and what the police can do.</summary>
    public static class SelfTestsDrugs
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;
        private static int Home => World.Interiors.HomeBook.All[0].number;

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "drugs: " + what);
        }

        /// <summary>Everybody stands in home number one, which belongs to Ann.</summary>
        private static SelfTestsMedical.Ward City(params ulong[] who)
        {
            SelfTestsMedical.Ward w = new SelfTestsMedical.Ward(who);
            Prepare(w.rig);
            w.rig.life.Housing.Look(Home).owner = 1;
            return w;
        }

        private static void Prepare(LifeRig rig)
        {
            DrugWorld drugs = rig.life.Drugs;
            drugs.HomeAt = at => at.y > -5f ? Home : 0;
            drugs.HasRoom = (here, at) => true;
            drugs.FacingOf = id => 0f;
            drugs.Faces = id => null;
        }

        public static void Run()
        {
            Names();
            Growing();
            Cooking();
            Using();
            Addiction();
            Selling();
            Police();
            Raids();
            Restart();
            Numbers();
            Wallets.SetService(null);
        }

        private static void Names()
        {
            Check(DrugBook.All.Length == 3, "there are three drugs");
            for (int i = 0; i < DrugBook.All.Length; i++)
            {
                Drug d = DrugBook.All[i];
                ItemDef portion = Items.Find(d.id);
                ItemDef leaves = Items.Find(d.Leaves);
                Check(portion != null && portion.illegal && leaves != null && leaves.illegal && Items.Find(d.Seeds) != null && !Items.Find(d.Seeds).illegal && d.effect != DrugEffect.Punch, d.name + " has seeds, leaves and portions, and an effect that works in this game");
                Check(Items.WithStars(d.id, 3) != null && DrugBook.Portion(Items.WithStars(d.id, 3)) == d, d.name + " exists with stars");
            }
            for (int look = 0; look < LabShapes.Most; look++)
            {
                Mesh mesh = LabShapes.Of((byte)look);
                Check(mesh.triangles.Length / 3 < 1300, "shape " + look + " of the lab is light (" + mesh.triangles.Length / 3 + " triangles)");
            }
        }

        private static LabPiece Put(SelfTestsMedical.Ward w, ulong who, string item, Vector3 at)
        {
            LifePlayer player = w.rig.life.Player(who);
            w.rig.places[who] = at;
            w.rig.Give(who, item);
            player.heldSlot = w.SlotOf(w.rig.owners[who], item);
            int before = w.rig.life.Drugs.Pieces.Count;
            string said = w.rig.life.Drugs.PutDown(player, Items.Find(item));
            player.heldSlot = -1;
            return w.rig.life.Drugs.Pieces.Count > before ? w.rig.life.Drugs.Pieces[before] : Refused(said);
        }

        private static string refused;

        private static LabPiece Refused(string why)
        {
            refused = why;
            return null;
        }

        private static void Growing()
        {
            SelfTestsMedical.Ward w = City(Ann, Bob);
            DrugRules rules = w.rig.life.Drugs.Rules;
            Check(Put(w, Bob, DrugBook.Tent, Vector3.zero) == null, "nobody builds a lab in the home of somebody else (" + refused + ")");
            LabPiece tent = Put(w, Ann, DrugBook.Tent, Vector3.zero);
            Check(tent != null && tent.home == Home && tent.look == 1 && w.rig.Count(Ann, DrugBook.Tent) == 0, "a tent can be put in the own home");
            Check(Put(w, Ann, DrugBook.Table, new Vector3(0.2f, 0f, 0f)) == null, "not on top of the other one");
            string page = "lab:" + tent.id;
            w.rig.places[Ann] = tent.at + Vector3.back;
            Check(w.rig.Read(Ann, page).Contains("You need seeds"), "it needs seeds");
            w.rig.Give(Ann, "zwirl_seeds");
            w.rig.Choose(Ann, page, "Plant");
            Check(tent.drug != null && tent.look == 2 && w.rig.Count(Ann, "zwirl_seeds") == 0, "seeds go into the tent");
            for (int i = 0; i < 40 && !w.rig.Read(Ann, page).Contains("ripe."); i++)
            {
                w.rig.now = w.rig.now.AddMinutes(rules.water_minutes * 0.5f);
                w.rig.Choose(Ann, page, "Give water");
            }
            w.rig.Pass(16f);
            Check(tent.look == 4, "with water it gets ripe, and everybody sees it");
            w.rig.Choose(Ann, page, "Pick");
            Check(w.rig.Count(Ann, "zwirl_leaves") == rules.harvest && tent.drug == null, "good care gives " + rules.harvest + " leaves");

            // Dry plants wait and give less.
            w.rig.Give(Ann, "grumm_seeds");
            w.rig.Choose(Ann, page, "Plant");
            w.rig.now = w.rig.now.AddHours(10);
            Check(w.rig.Read(Ann, page).Contains("dry"), "without water nothing grows");
            for (int i = 0; i < 40 && !w.rig.Read(Ann, page).Contains("ripe."); i++)
            {
                w.rig.Choose(Ann, page, "Give water");
                w.rig.now = w.rig.now.AddMinutes(rules.water_minutes);
            }
            w.rig.Choose(Ann, page, "Pick");
            int poor = w.rig.Count(Ann, "grumm_leaves");
            Check(poor >= 1 && poor < rules.harvest, "bad care gives less: " + poor);

            Check(w.rig.Read(Bob, page).StartsWith("(closed)", StringComparison.Ordinal) || w.rig.Read(Bob, page).Contains("not yours"), "somebody else cannot use it");
            w.rig.Choose(Ann, page, "Pack up");
            Check(w.rig.life.Drugs.Pieces.Count == 0 && w.rig.Count(Ann, DrugBook.Tent) == 1, "it can be packed up again");
            tent = Put(w, Ann, DrugBook.Tent, Vector3.zero);
            w.rig.life.Housing.Look(Home).owner = 0;
            w.rig.Pass(20f);
            Check(w.rig.life.Drugs.Pieces.Count == 0, "it does not stay in a home that somebody left");
        }

        private static string Cook(SelfTestsMedical.Ward w, float beside, out int stars)
        {
            LabPiece table = w.rig.life.Drugs.Pieces[0];
            w.rig.places[Ann] = table.at + Vector3.back;
            w.rig.Give(Ann, "lumo_leaves", w.rig.life.Drugs.Rules.leaves_per_cook);
            w.rig.Choose(Ann, "lab:" + table.id, "Make Lumo");
            string said = w.Play(Ann, "lab:" + table.id, beside);
            stars = 0;
            for (int s = 1; s <= 3; s++)
            {
                string item = Items.WithStars("lumo", s).id;
                int n = w.rig.Count(Ann, item);
                if (n > 0)
                {
                    stars = s;
                    w.rig.life.Items.PackOf(1).Take(item, n, new LifeChange());
                    Check(n == w.rig.life.Drugs.Rules.portions_per_cook, "one time cooking gives " + n + " portions");
                }
            }
            Check(w.rig.Count(Ann, "lumo_leaves") == 0, "the leaves are used");
            return said;
        }

        private static void Cooking()
        {
            SelfTestsMedical.Ward w = City(Ann);
            Put(w, Ann, DrugBook.Table, Vector3.zero);
            string best = Cook(w, 0f, out int good);
            Check(good == 3, "steady hands make three stars (" + best + ")");
            Cook(w, 0.18f, out int middle);
            Check(middle == 2, "good hands two");
            string burned = Cook(w, 0.7f, out int none);
            Check(none == 0, "bad hands burn it (" + burned + ")");
        }

        private static string Use(SelfTestsMedical.Ward w, ulong who, string item)
        {
            w.rig.Give(who, item);
            LifePlayer player = w.rig.life.Player(who);
            player.heldSlot = w.SlotOf(w.rig.owners[who], item);
            string said = w.rig.life.Drugs.Use(player, Items.Find(item));
            player.heldSlot = -1;
            return said;
        }

        private static void Using()
        {
            SelfTestsMedical.Ward w = City(Ann, Bob, Cor);
            DrugWorld drugs = w.rig.life.Drugs;
            DrugRules rules = drugs.Rules;
            LifePlayer ann = w.rig.life.Player(Ann);
            Use(w, Ann, Items.WithStars("zwirl", 3).id);
            Check(w.rig.life.StatusOf(ann).Pace > 1.2f && w.Medical.ViewOf(1).boost > 5f, "Zwirl makes somebody fast");
            int boost = 0;
            while (w.Medical.ViewOf(1).boost > 0f && boost < 60)
            {
                w.rig.Pass(1f);
                boost++;
            }
            Check(boost >= rules.boost_least_seconds && boost <= rules.boost_most_seconds + 1, "for " + boost + " seconds");
            w.rig.Pass(2f);
            Check(w.rig.life.StatusOf(ann).Pace < 0.95f && drugs.Shake(1) > 0f && drugs.Blur(1) > 0f, "then they are slow, shaky and blurry");
            int crash = 0;
            while (w.Medical.ViewOf(1).crash > 0f && crash < 2000)
            {
                w.rig.Pass(1f);
                crash++;
            }
            Check(crash >= rules.crash_least_minutes * 60f - 5f && crash <= rules.crash_most_minutes * 60f, "for " + crash / 60 + " minutes with the best quality");
            Use(w, Bob, "grumm");
            Check(w.Medical.Soften(Bob, 50f, "a fall", 100f) < 20f && w.Medical.Soften(Ann, 50f, "a fall", 100f) == 50f, "Grumm: hits are hardly felt");
            w.rig.Pass(12f);
            Check(w.Medical.ViewOf(2).crash > 5f * 60f && w.Medical.ViewOf(2).crash <= 10f * 60f, "bad quality has a longer crash");
            Use(w, Cor, "lumo");
            Check(drugs.Endless(3), "Lumo: never out of breath");
            w.rig.Pass(1f);
            w.rig.hurt.Clear();
            Use(w, Cor, "lumo");
            Check(w.rig.hurt.ContainsKey(Cor), "two at once is too much for a body");
        }

        private static void Addiction()
        {
            SelfTestsMedical.Ward w = City(Ann);
            DrugWorld drugs = w.rig.life.Drugs;
            DrugRules rules = drugs.Rules;
            int uses = 0;
            while (!drugs.Addicted(1) && uses < 20)
            {
                Use(w, Ann, "zwirl");
                uses++;
                w.rig.now = w.rig.now.AddMinutes(12);
                drugs.Of(1).crash = 0f;
            }
            Check(uses >= 4 && uses <= 8, "addicted after " + uses + " times, not after one or two");
            w.rig.Pass(15f);
            drugs.Of(1).crash = 0f;
            int waves = 0;
            bool before = false, shook = false;
            for (int i = 0; i < 60 * 30; i++)
            {
                w.rig.Pass(1f);
                bool now = w.Medical.ViewOf(1).wave > 0f;
                waves += now && !before ? 1 : 0;
                shook |= now && drugs.Shake(1) > 0f && drugs.Strength(1) < 1f;
                before = now;
            }
            Check(waves >= 2 && waves <= 5 && shook, "withdrawal comes in waves: " + waves + " in half an hour");
            w.rig.desk = DeskKind.HospitalDesk;
            string said = w.rig.Choose(Ann, "hospital", "Treatment against addiction");
            Check(!drugs.Addicted(1), "a doctor helps for a fee (" + said + ")");
            SelfTestsMedical.Ward other = City(Ann);
            DrugWorld slow = other.rig.life.Drugs;
            for (int i = 0; i < 6; i++)
            {
                Use(other, Ann, "zwirl");
            }
            Check(slow.Addicted(1), "somebody who took a lot is addicted");
            other.rig.now = other.rig.now.AddDays(3);
            Check(!slow.Addicted(1), "it also goes away by itself in some days");
        }

        private static void Selling()
        {
            SelfTestsMedical.Ward w = City(Ann, Bob);
            DrugWorld drugs = w.rig.life.Drugs;
            DrugRules rules = drugs.Rules;
            string annMoney = w.rig.life.WalletOf(Ann);
            string bobMoney = w.rig.life.WalletOf(Bob);
            w.rig.places[Ann] = DealerSpot.Place + new Vector3(-1.2f, 0f, 0f);
            Check(w.rig.Read(Ann, "docks").Contains("Seeds, a tent"), "the dealer talks to somebody who stands there (" + w.rig.Read(Ann, "docks") + ")");
            w.rig.Choose(Ann, "docks", "Plant tent");
            Check(w.rig.Count(Ann, DrugBook.Tent) == 1 && Wallets.Service.GetCash(annMoney) == 100000 - rules.tent_cents, "and sells a tent for cash");
            w.rig.Give(Ann, "zwirl", rules.dealer_per_day + 6);
            long cash = Wallets.Service.GetCash(annMoney);
            w.rig.Choose(Ann, "docks", "Sell");
            Check(w.rig.Count(Ann, "zwirl") == 6 && Wallets.Service.GetCash(annMoney) == cash + rules.dealer_per_day * rules.dealer_cents, "buys " + rules.dealer_per_day + " portions a day");
            Check(!w.rig.Read(Ann, "docks").Contains("Sell "), "and no more today");
            w.rig.now = w.rig.now.AddDays(1);
            Check(w.rig.Read(Ann, "docks").Contains("Sell 6"), "tomorrow again");
            Check(rules.dealer_cents < rules.buyer_cents, "in bulk the price is lower");
            w.rig.places[Ann] = Vector3.zero;
            Check(w.rig.Read(Ann, "docks").StartsWith("(closed)", StringComparison.Ordinal), "not from far away");

            // The people of the town.
            ushort id = 1;
            TownAgent agent = null;
            drugs.Faces = who => agent;
            int crimes = w.rig.life.Crimes.Count;
            int sold = 0, asked = 0;
            w.rig.Give(Ann, "zwirl", 14);
            for (; asked < 600; asked++)
            {
                agent = new TownAgent { look = new TownLook { id = id++, kind = TownKind.Person } };
                int had = w.rig.Count(Ann, "zwirl");
                drugs.PersonAct(w.rig.life.Player(Ann), "town");
                sold += had - w.rig.Count(Ann, "zwirl");
            }
            Check(sold == rules.buyers_per_day, "of " + asked + " people only a few buy, at most " + sold + " in a day");
            Check(w.rig.life.Crimes.Count > crimes, "some of the others tell the police");
            string twice = drugs.PersonAct(w.rig.life.Player(Ann), "town");
            Check(twice.Contains("already"), "nobody is asked twice");

            // From hand to hand.
            agent = null;
            w.rig.places[Bob] = w.rig.places[Ann] + Vector3.right;
            w.rig.inFront = Bob;
            string offered = w.rig.Choose(Ann, "drugoffer:2", "Offer Zwirl", "12");
            cash = Wallets.Service.GetCash(annMoney);
            w.rig.inFront = ulong.MaxValue;
            string bought = drugs.PersonAct(w.rig.life.Player(Bob), "buy");
            Check(w.rig.Count(Bob, "zwirl") == 1 && Wallets.Service.GetCash(annMoney) == cash + 1200 && Wallets.Service.GetCash(bobMoney) == 100000 - 1200, "players sell to each other for cash (" + offered + " " + bought + ")");
            Check(drugs.PersonAct(w.rig.life.Player(Bob), "buy") == "They are gone.", "an offer counts once");
        }

        private static void Police()
        {
            SelfTestsMedical.Ward w = City(Ann, Bob);
            DrugWorld drugs = w.rig.life.Drugs;
            w.rig.life.PutInJob(2, Jobs.Find(Jobs.Police));
            LifePlayer officer = w.rig.life.Player(Bob);
            officer.duty = Jobs.Police;
            LifePlayer ann = w.rig.life.Player(Ann);
            w.rig.places[Ann] = Vector3.zero;
            w.rig.places[Bob] = Vector3.right;
            Check(drugs.PersonAct(officer, "test.1").Contains("nothing"), "a test of somebody clean shows nothing");
            Use(w, Ann, "lumo");
            Check(drugs.PersonAct(officer, "test.1").Contains("Lumo"), "a test shows what somebody took");
            w.rig.now = w.rig.now.AddMinutes(drugs.Rules.test_minutes + 1f);
            Check(drugs.PersonAct(officer, "test.1").Contains("nothing"), "but not for ever");
            w.rig.Give(Ann, "zwirl", 8);
            w.rig.Give(Ann, "apple");
            Check(drugs.PersonAct(officer, "pat.1").Contains("small bags"), "a pat-down finds a lot in the pockets");
            Check(drugs.PersonAct(officer, "search.1").Contains("hands up") && w.rig.Count(Ann, "zwirl") == 8, "a search needs hands up or handcuffs");
            ann.handsUp = true;
            int fines = w.rig.life.OpenFines(1).Count;
            string found = drugs.PersonAct(officer, "search.1");
            Check(w.rig.Count(Ann, "zwirl") == 0 && w.rig.Count(Ann, "apple") == 1 && w.rig.life.OpenFines(1).Count == fines + 1, "a search takes only the drugs and gives a fine (" + found + ")");
            ann.handsUp = false;
            w.rig.Give(Ann, "zwirl", 2);
            drugs.PersonAct(officer, "dog");
            w.rig.told.Clear();
            w.rig.Pass(3f);
            Check(w.rig.told.Exists(t => t.Contains("smells drugs")), "the dog smells it on somebody close by");
            Check(!drugs.PersonAct(w.rig.life.Player(Ann), "search.2")?.Contains("Taken") ?? true, "somebody else cannot search");
        }

        private static void Raids()
        {
            SelfTestsMedical.Ward w = City(Ann, Bob);
            DrugWorld drugs = w.rig.life.Drugs;
            LabPiece table = Put(w, Ann, DrugBook.Table, Vector3.zero);
            LabPiece tent = Put(w, Ann, DrugBook.Tent, new Vector3(3f, 0f, 0f));
            w.rig.life.PutInJob(2, Jobs.Find(Jobs.Police));
            LifePlayer officer = w.rig.life.Player(Bob);
            officer.duty = Jobs.Police;
            w.rig.places[Ann] = new Vector3(400f, 0f, 0f);
            w.rig.places[Bob] = new Vector3(0f, 0f, -12f);
            drugs.PersonAct(officer, "dog");
            w.rig.told.Clear();
            w.rig.Pass(3f);
            Check(w.rig.told.Exists(t => t.Contains("drug lab")), "the dog smells a lab through the wall");
            w.rig.places[Bob] = table.at + Vector3.back;
            string raid = w.rig.Choose(Bob, "lab:" + table.id, "Take everything");
            Check(drugs.Pieces.Count == 0 && w.rig.life.OpenFines(1).Count == 1, "a raid takes the whole lab and gives a fine (" + raid + ")");
            Check(tent != null, "both pieces stood there");
        }

        private static void Restart()
        {
            SelfTestsMedical.Ward w = City(Ann);
            LabPiece tent = Put(w, Ann, DrugBook.Tent, Vector3.zero);
            w.rig.Give(Ann, "lumo_seeds");
            w.rig.places[Ann] = tent.at + Vector3.back;
            w.rig.Choose(Ann, "lab:" + tent.id, "Plant");
            Use(w, Ann, "zwirl");
            w.rig.Pass(12f);
            w.rig.life.Leave(Ann);
            LifeRig next = new LifeRig(null, new StoreReplay(w.rig).data) { now = w.rig.now };
            Prepare(next);
            next.Join(Ann);
            Check(next.life.Drugs.Pieces.Count == 1 && next.life.Drugs.Pieces[0].drug != null && next.life.Drugs.Pieces[0].drug.id == "lumo", "a tent and its plant are still there after a restart of the server");
            Check(next.life.Drugs.Of(1).crash > 0f && next.life.Drugs.Points(next.life.Drugs.Of(1)) > 10f, "logging out does not end the crash");
        }

        /// <summary>F10 and the console: every number can be changed while the server runs.</summary>
        private static void Numbers()
        {
            SelfTestsMedical.Ward w = City(Ann, Bob);
            string Say(string name, params string[] args)
            {
                return w.rig.life.Admin("test", name, new System.Collections.Generic.List<string>(args));
            }
            int medical = Say("townrules", "medical_").Split('\n').Length;
            int own = Say("townrules", "drugs_").Split('\n').Length;
            Check(medical > 40 && own > 25, "admins see " + medical + " numbers of the hospital and " + own + " of the drugs");
            Say("townrule", "drugs_dealer_cents", "700");
            Check(w.rig.life.Drugs.Rules.dealer_cents == 700, "a new number counts at once");
            Say("townrule", "drugs_dealer_cents", "file");
            Check(w.rig.life.Drugs.Rules.dealer_cents == new DrugRules().dealer_cents, "and can go back to the file");
            Check(Say("setjob", "ann", "chief").Contains("chief") && Say("setjob", "bob", "chief").Contains("chief") && w.rig.life.With(Jobs.Chief).Count == 1, "an admin cannot make two chiefs");
            Check(Say("hospital").Contains("Chief") && Say("drugs").Contains("Tents") && Say("sober", "ann").Contains("sober"), "the lists of F10 answer");
        }
    }
}
