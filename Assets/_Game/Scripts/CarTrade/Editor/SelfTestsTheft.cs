using System;
using System.Collections.Generic;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.CarTrade.EditorTools
{
    /// <summary>Stealing cars: who may, the wires, the chances, the chop shop, and that neither a car nor a cent ever exists twice.</summary>
    public static class SelfTestsTheft
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static readonly Vector3 Street = new Vector3(300f, 0f, 0f);

        private static VehicleEntry wheel;
        private static double roll;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "theft: " + what);
        }

        public static void Run()
        {
            Func<long, VehicleEntry, bool?> before = VehicleService.StartRule;
            try
            {
                Chances();
                Wires();
                Break();
                Limits();
                Chop();
                Fees();
                Found();
                Security();
                Restart();
            }
            finally
            {
                VehicleService.StartRule = before;
            }
        }

        private static LifeRig Open(out TestWalletService wallet, out VehicleService cars, LifeData data = null, VehicleService service = null)
        {
            wallet = LifeRig.Money(10000000, 10000000);
            LifeRig rig = new LifeRig(null, data).Join(Ann, Bob, Cor);
            VehicleService s = service ?? new VehicleService(null, new SavedVehicles());
            cars = s;
            rig.life.Cars.Cars = () => s;
            rig.life.Cars.InUse = car => false;
            TestWalletService w = wallet;
            rig.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
            foreach (long owner in new long[] { 1, 2, 3 })
            {
                rig.life.Of(owner).onlineSeconds = 1000000;
            }
            wheel = null;
            roll = 0.99d;
            CarTheft t = rig.life.Cars.Theft;
            t.CarNear = client => Near(s, rig.life.Where(client) ?? Vector3.zero);
            t.CarOf = client => wheel;
            t.Roll = () => roll;
            VehicleService.StartRule = rig.life.MayStart;
            rig.places[Bob] = Street;
            rig.places[Ann] = rig.places[Cor] = new Vector3(-300f, 0f, 0f);
            return rig;
        }

        private static VehicleEntry Near(VehicleService cars, Vector3 at)
        {
            foreach (VehicleEntry car in cars.Entries)
            {
                if ((VehicleService.PlaceOf(car) - at).sqrMagnitude < 16f)
                {
                    return car;
                }
            }
            return null;
        }

        private static VehicleEntry Buy(LifeRig rig, ulong who, string model, Vector3 at)
        {
            LifePlayer p = rig.life.Player(who);
            string no = rig.life.Cars.BuyNew(p, model, 1, rig.life.config.cars.PriceOf(model), out VehicleEntry car);
            Check(car != null, "bought for the test: " + no);
            Put(car, at);
            return car;
        }

        private static void Put(VehicleEntry car, Vector3 at)
        {
            car.saved.x = at.x;
            car.saved.y = at.y;
            car.saved.z = at.z;
        }

        /// <summary>Joins every wire the right way, or the first one wrong until it is over. The last answer.</summary>
        private static string Play(LifeRig rig, ulong who, VehicleEntry car, bool right)
        {
            string key = "hotwire:" + car.saved.id;
            MenuPage page = rig.life.Open(who, key, out string answer);
            for (int i = 0; page != null && !page.close && i < 12; i++)
            {
                int to = Array.IndexOf(page.wires.right, page.wires.left[page.wires.at]);
                page = rig.life.Choose(who, key, page.serial, "to " + (right ? to : (to + 1) % page.wires.right.Length), string.Empty, out answer);
            }
            return page != null ? page.answer : answer;
        }

        // ----------------------------------------------------------------

        private static void Chances()
        {
            TheftRules rules = new TheftRules();
            foreach (VehicleModelConfig m in VehicleConfigStore.Current.models)
            {
                float dear = TheftRules.Class(m.tier, m.price_cents);
                float chance = rules.StartChance(dear, false);
                float with = rules.StartChance(dear, true);
                Check(chance >= 0.25f && chance <= 0.75f && with >= 0.25f && with <= chance, m.id + " starts between 25 and 75%: " + chance + ", " + with);
                Check(TheftRules.Wires(dear, true) <= 6 && TheftRules.Wires(dear, false) >= 3, m.id + " has 3 to 6 wires");
            }
            Check(rules.StartChance(TheftRules.Class("cheap", 650000), false) > 0.7f && rules.StartChance(TheftRules.Class("super", 14500000), false) < 0.3f, "cheap is easy, expensive is hard");
            int[] alarms = new int[2];
            for (int i = 1; i <= 1000; i++)
            {
                alarms[0] += TheftRules.FactoryAlarm("cheap", i) ? 1 : 0;
                alarms[1] += TheftRules.FactoryAlarm("top", i) ? 1 : 0;
            }
            Check(alarms[0] > 60 && alarms[0] < 200 && alarms[1] > 700 && alarms[1] < 880, "alarms from the factory: " + alarms[0] + " and " + alarms[1] + " of 1000");
            Check(rules.AlarmChance(true, false, 2) > rules.AlarmChance(true, false, 0) && rules.AlarmChance(false, true, 9) <= 1f, "every failure makes an alarm more likely");
            for (long value = 0; value < 20000000; value += 77777)
            {
                Check(rules.ChopCents(value) < rules.BackCents(value), "the chop shop gives less than it costs to get a car back: " + value);
            }
        }

        private static void Wires()
        {
            HashSet<string> names = new HashSet<string>();
            HashSet<string> letters = new HashSet<string>();
            for (int i = 0; i < WireBook.Count; i++)
            {
                names.Add(WireBook.Name(i));
                letters.Add(WireBook.Short(i));
            }
            Check(names.Count == WireBook.Count && letters.Count == WireBook.Count, "every wire looks different: " + names.Count);
            LifeRig rig = Open(out _, out _);
            VehicleEntry car = Buy(rig, Ann, "zeppa_uno", Street);
            car.saved.locked = false;
            wheel = car;
            MenuPage page = rig.life.Open(Bob, "hotwire:" + car.saved.id, out string no);
            Check(page != null && page.wires.left.Length >= 3 && page.wires.right.Length == page.wires.left.Length, "the wires: " + no);
            string json = JsonUtility.ToJson(page);
            Check(!json.Contains("%") && !json.ToLowerInvariant().Contains("chance"), "the page never says how likely it is");
            rig.clock += rig.life.config.theft.wire_seconds + 1f;
            page = rig.life.Choose(Bob, page.key, page.serial, "to 0", string.Empty, out _);
            Check(page.close && page.answer.StartsWith("Too slow"), "too slow: " + page.answer);
            Check(rig.life.Open(Bob, "hotwire:" + car.saved.id, out no) == null && no.Contains("hot"), "wait a moment first: " + no);
            rig.clock += rig.life.config.theft.retry_seconds + 1f;
            Check(Play(rig, Bob, car, false).StartsWith("A bang"), "two wrong wires");
            wheel = null;
            rig.clock += 100d;
            Check(rig.life.Open(Bob, "hotwire:" + car.saved.id, out no) == null, "not from outside: " + no);
        }

        private static void Break()
        {
            LifeRig rig = Open(out _, out VehicleService cars);
            CarTheft t = rig.life.Cars.Theft;
            VehicleEntry car = Buy(rig, Ann, "lindro_sedan", Street);
            LifePlayer bob = rig.life.Player(Bob);
            MenuPage page = rig.life.Open(Bob, "person", out _);
            Check(car.saved.locked, "it is locked");
            rig.life.Of(2).onlineSeconds = 0;
            Check(t.Smash(bob, car.saved.plate).Contains("new here") && car.saved.locked, "a new player cannot steal");
            rig.life.Of(2).onlineSeconds = 1000000;
            rig.life.Of(1).onlineSeconds = 0;
            Check(t.Smash(bob, car.saved.plate).Contains("new here") && car.saved.locked, "the car of a new player is safe");
            rig.life.Of(1).onlineSeconds = 1000000;
            bob.duty = "police";
            Check(t.Smash(bob, car.saved.plate).Contains("at work"), "not at work");
            bob.duty = string.Empty;
            roll = 0d;
            string answer = t.Smash(bob, car.saved.plate);
            Check(!car.saved.locked && VehicleService.IsBroken(car, VehicleParts.WindowFrontLeft), "the window is broken and the door open: " + answer);
            Check(answer.Contains("alarm") && rig.told.Exists(x => x.StartsWith(Ann + ": Car alarm")), "the alarm goes off and the owner hears it");
            Check(!cars.CanStart(2, car) && !rig.life.IsStolen(car.saved.id), "it does not start yet");
            wheel = car;
            roll = 0.99d;
            answer = Play(rig, Bob, car, true);
            Check(answer.StartsWith("Every wire is right") && !cars.CanStart(2, car), "bad luck: " + answer);
            Check(!answer.Contains("%"), "and no word about chances");
            rig.clock += 100d;
            roll = 0d;
            Check(Play(rig, Bob, car, true).StartsWith("The engine starts"), "good luck");
            Check(cars.CanStart(2, car) && !cars.CanStart(3, car) && cars.CanStart(1, car), "the thief can drive, others cannot");
            Check(rig.life.IsStolen(car.saved.id), "after an alarm the police know the plate");
            Check(rig.life.Crimes[rig.life.Crimes.Count - 1].kind == "car_theft", "it is in the crime log");
            Check(car.saved.ownerAccountId == 1, "it stays the car of its owner");
            Check(rig.life.Cars.SellBack(rig.life.Player(Ann), car.saved.id, 1).Contains("stolen"), "nobody sells a stolen car");
            rig.life.OwnerDrives(1, car);
            Check(!rig.life.IsStolen(car.saved.id) && !cars.CanStart(2, car), "the owner has it back, and the thief has nothing left");
            Check(t.WhyNot(bob, car) != null, "and has to leave it alone for a while: " + t.WhyNot(bob, car));
        }

        private static void Limits()
        {
            LifeRig rig = Open(out _, out _);
            CarTheft t = rig.life.Cars.Theft;
            LifePlayer bob = rig.life.Player(Bob);
            LifePlayer cor = rig.life.Player(Cor);
            VehicleEntry a = Buy(rig, Ann, "zeppa_uno", Street);
            VehicleEntry b = Buy(rig, Ann, "zeppa_uno", new Vector3(400f, 0f, 0f));
            Check(t.WhyNot(bob, a) == null && t.WhyNot(cor, b) == null, "both can be tried while the owner plays");
            t.Smash(bob, a.saved.plate);
            Check(t.WhyNot(bob, a) == null, "who began goes on");
            Check(t.WhyNot(cor, a) != null && t.WhyNot(cor, b) != null && t.WhyNot(bob, b) != null, "everything else of this owner is left alone now");
            rig.now = rig.now.AddHours(4);
            Check(t.WhyNot(cor, b) == null, "a few hours later again");
            rig.life.Leave(Ann);
            Check(!rig.life.Online(1), "the owner is away");
            int days = 0;
            rig.now = rig.now.AddDays(10);
            for (int i = 0; i < 200; i++)
            {
                rig.now = rig.now.AddDays(1);
                days += t.WhyNot(bob, a) == null ? 1 : 0;
            }
            Check(days > 15 && days < 70, "a car of somebody who is away can be taken on few days: " + days + " of 200");
            while (t.WhyNot(bob, a) != null)
            {
                rig.now = rig.now.AddDays(1);
            }
            a.saved.locked = false;
            wheel = a;
            roll = 0d;
            Play(rig, Bob, a, true);
            Check(t.IsTaken(a.saved.id), "taken while the owner is away");
            int more = 0;
            for (int i = 0; i < 100; i++)
            {
                rig.now = rig.now.AddDays(1);
                more += t.WhyNot(cor, b) == null ? 1 : 0;
            }
            Check(more == 0, "and never a second car until that one is back");
        }

        private static void Chop()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleService cars);
            CarTheft t = rig.life.Cars.Theft;
            LifePlayer bob = rig.life.Player(Bob);
            VehicleEntry car = Buy(rig, Ann, "corvane_eq", Street);
            VehicleEntry own = Buy(rig, Bob, "zeppa_uno", ChopYard.Bell + new Vector3(5f, 0f, 0f));
            Check(rig.life.Open(Bob, "chop", out string no) == null, "not from afar: " + no);
            car.saved.locked = false;
            wheel = car;
            roll = 0d;
            Play(rig, Bob, car, true);
            rig.places[Bob] = ChopYard.Bell;
            MenuPage page = rig.life.Open(Bob, "chop", out _);
            Check(page != null && !page.rows.Exists(r => r.act.StartsWith("sell")), "the own car is not bought, and the stolen one is not here");
            Put(car, ChopYard.Bell + new Vector3(6f, 0f, 2f));
            page = rig.life.Open(Bob, "chop", out _);
            MenuRow sell = page.rows.Find(r => r.act.StartsWith("sell"));
            Check(sell != null && sell.act.StartsWith("sell " + car.saved.id + " "), "the stolen one is");
            long value = rig.life.Cars.ValueOf(car);
            long before = wallet.GetCash(Wallets.PlayerAccount(Bob));
            int serial = page.serial;
            string act = sell.act;
            page = rig.life.Choose(Bob, "chop", serial, act, string.Empty, out _);
            long got = wallet.GetCash(Wallets.PlayerAccount(Bob)) - before;
            Check(got == rig.life.config.theft.ChopCents(value) && got > 0 && got <= rig.life.config.theft.chop_most_cents, "a fair but small price: " + got + " of " + value);
            rig.life.Choose(Bob, "chop", serial, act, string.Empty, out _);
            page = rig.life.Open(Bob, "chop", out _);
            rig.life.Choose(Bob, "chop", page.serial, act, string.Empty, out _);
            Check(wallet.GetCash(Wallets.PlayerAccount(Bob)) - before == got, "paid once, also when asked again");
            Check(t.IsAway(car.saved.id) && cars.FindId(car.saved.id) == car && car.saved.ownerAccountId == 1, "the car is away but still of its owner");
            Check(!cars.CanStart(2, car) && t.WhyNot(rig.life.Player(Cor), car) != null, "nobody can use it");
            VehicleEntry next = Buy(rig, Cor, "zeppa_uno", Street);
            next.saved.locked = false;
            wheel = next;
            rig.clock += 100d;
            Play(rig, Bob, next, true);
            Check(t.IsTaken(next.saved.id), "a second car of somebody else");
            Put(next, ChopYard.Bell + new Vector3(6f, 0f, -2f));
            page = rig.life.Open(Bob, "chop", out _);
            Check(!page.rows.Exists(r => r.act.Length > 0), "but only one sale a day: " + page.rows[0].text);
            rig.now = rig.now.AddHours(21);
            page = rig.life.Open(Bob, "chop", out _);
            Check(page.rows.Exists(r => r.act.StartsWith("sell")), "the next day again");
            Check(own.saved.ownerAccountId == 2, "nothing happened to the own car");
        }

        private static void Fees()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleService cars);
            CarTheft t = rig.life.Cars.Theft;
            LifePlayer ann = rig.life.Player(Ann);
            LifePlayer bob = rig.life.Player(Bob);
            VehicleEntry car = Buy(rig, Ann, "corvane_eq", Street);
            car.saved.locked = false;
            wheel = car;
            roll = 0d;
            Play(rig, Bob, car, true);
            Check(!rig.life.IsStolen(car.saved.id), "without an alarm nobody knows yet");
            rig.now = rig.now.AddSeconds(200);
            rig.told.Clear();
            t.Second();
            t.Second();
            Check(rig.told.FindAll(x => x.StartsWith(Ann + ": ") && x.Contains("stolen")).Count == 1, "the owner finds out once");
            string ask = car.saved.id + " " + rig.life.config.theft.BackCents(rig.life.Cars.ValueOf(car));
            Check(t.BringBack(ann, ask).StartsWith("Not yet"), "report it first");
            rig.life.SetStolen(car.saved.id, true, 0);
            Check(t.BringBack(ann, ask).StartsWith("Not yet"), "and wait a little");
            rig.now = rig.now.AddMinutes(11);
            rig.life.Cars.InUse = c => true;
            Check(t.BringBack(ann, ask).StartsWith("Not yet"), "longer while it is driven");
            rig.now = rig.now.AddMinutes(20);
            Check(t.BringBack(bob, ask) == "That car is not away.", "only for the owner");
            ask = car.saved.id + " " + rig.life.config.theft.BackCents(rig.life.Cars.ValueOf(car));
            long before = Worth(wallet, Ann);
            string answer = t.BringBack(ann, ask);
            Check(answer.Contains("stands in"), "in the end always: " + answer);
            long fee = before - Worth(wallet, Ann);
            Check(fee == long.Parse(ask.Split(' ')[1]), "for the fee: " + fee);
            Check(!rig.life.IsStolen(car.saved.id) && !cars.CanStart(2, car) && car.saved.locked, "it is locked and all of its owner again");
            Check(t.BringBack(ann, ask) == "That car is not away." && before - Worth(wallet, Ann) == fee, "paid once");

            // Two friends who steal from each other never earn by it, and the car is there once.
            rig = Open(out wallet, out cars);
            t = rig.life.Cars.Theft;
            rig.life.Cars.InUse = c => false;
            car = Buy(rig, Ann, "velcore_fulmine", Street);
            long all = Worth(wallet, Ann) + Worth(wallet, Bob);
            car.saved.locked = false;
            wheel = car;
            roll = 0d;
            Play(rig, Bob, car, true);
            Put(car, ChopYard.Bell);
            rig.places[Bob] = ChopYard.Bell;
            MenuPage page = rig.life.Open(Bob, "chop", out _);
            rig.life.Choose(Bob, "chop", page.serial, page.rows.Find(r => r.act.StartsWith("sell")).act, string.Empty, out _);
            t.BringBack(rig.life.Player(Ann), car.saved.id + " " + t.Look(car.saved.id).fee);
            Check(!t.IsAway(car.saved.id) && Worth(wallet, Ann) + Worth(wallet, Bob) < all, "together they lost " + (all - Worth(wallet, Ann) - Worth(wallet, Bob)));
            int n = 0;
            foreach (VehicleEntry entry in cars.Entries)
            {
                n += entry.saved.plate == car.saved.plate ? 1 : 0;
            }
            Check(n == 1, "one car");
        }

        private static long Worth(TestWalletService wallet, ulong who)
        {
            string account = Wallets.PlayerAccount(who);
            return wallet.GetCash(account) + wallet.GetBank(account);
        }

        private static void Found()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleService cars);
            CarTheft t = rig.life.Cars.Theft;
            VehicleEntry car = Buy(rig, Ann, "zeppa_uno", Street);
            t.Found(car);
            Check(!rig.told.Exists(x => x.Contains("found your car")), "a car that is not stolen is not found");
            car.saved.locked = false;
            wheel = car;
            roll = 0d;
            Play(rig, Bob, car, true);
            long before = Worth(wallet, Ann);
            t.Found(car);
            Check(car.saved.locked && !cars.CanStart(2, car) && rig.told.Exists(x => x.StartsWith(Ann + ": The police found")), "found: locked, and the owner knows");
            Check(Worth(wallet, Ann) == before, "for nothing");
        }

        private static void Security()
        {
            LifeRig rig = Open(out TestWalletService wallet, out _);
            CarWorld cars = rig.life.Cars;
            LifePlayer ann = rig.life.Player(Ann);
            VehicleEntry car = Buy(rig, Ann, "zeppa_uno", Street);
            long price = rig.life.config.theft.tracker_cents;
            Check(cars.BuySecurity(ann, "tracker", car.saved.id, price).Contains("in front"), "the car has to be at the garage");
            Vector3 garage = World.Island.CityPlaces.Named(World.Island.CityPlaces.Garage).World(new Vector3(0f, 0f, 5f));
            Put(car, garage);
            long before = Worth(wallet, Ann);
            foreach (string what in new[] { "alarm", "immobiliser", "tracker" })
            {
                Check(!cars.Theft.Has(car.saved.id, what), "no " + what + " yet");
            }
            Check(cars.BuySecurity(ann, "tracker", car.saved.id, 1).Contains("now"), "only for the real price");
            Check(cars.BuySecurity(ann, "tracker", car.saved.id, price).StartsWith("Built in") && cars.Theft.HasTracker(car.saved.id), "a tracker");
            Check(cars.BuySecurity(ann, "tracker", car.saved.id, price) == "It has one already." && before - Worth(wallet, Ann) == price, "once, and paid once");
            Check(cars.BuySecurity(rig.life.Player(Bob), "alarm", car.saved.id, rig.life.config.theft.alarm_cents).Contains("not a car"), "not for the car of another");
        }

        private static void Restart()
        {
            LifeRig rig = Open(out _, out VehicleService cars);
            VehicleEntry car = Buy(rig, Ann, "zeppa_uno", Street);
            car.saved.locked = false;
            wheel = car;
            roll = 0d;
            Play(rig, Bob, car, true);
            rig.life.SetStolen(car.saved.id, true, 0);
            LifeData data = new StoreReplay(rig).data;
            LifeRig later = Open(out _, out _, data, cars);
            CarTheft t = later.life.Cars.Theft;
            Check(t.IsTaken(car.saved.id) && t.MayDrive(2, car.saved.id) && later.life.IsStolen(car.saved.id) && later.life.StolenSince(car.saved.id).HasValue, "after a restart the thief still has it, and the report is there");
            Check(t.WhyNot(later.life.Player(Cor), car) == null && t.WhyNot(later.life.Player(Bob), car) == null, "and the car can be taken from where it stands");
            later.life.CarGone(car.saved.id);
            Check(t.Look(car.saved.id) == null, "a car that is gone leaves nothing");
        }
    }
}
