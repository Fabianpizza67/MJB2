using System;
using System.Collections.Generic;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Races.EditorTools
{
    /// <summary>The racetrack: that laps are timed fairly, and above all that a race never makes or loses a cent, however it ends.</summary>
    public static class SelfTestsRaces
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;
        private const long Start = 100000;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "races: " + what);
        }

        public static void Run()
        {
            Sums();
            Timing();
            Drag();
            WholeRace();
            Bets();
            Refunds();
            Disconnects();
            Restart();
            Edges();
            Pits();
        }

        /// <summary>A world where cars are only points that the test moves.</summary>
        private sealed class Track
        {
            public LifeRig rig;
            public TestWalletService wallet;
            public RaceWorld races;
            public readonly Dictionary<ulong, RaceCar> cars = new Dictionary<ulong, RaceCar>();

            public Track(LifeData data = null, TestWalletService keep = null)
            {
                wallet = keep ?? LifeRig.Money(Start, Start);
                rig = new LifeRig(null, data);
                races = rig.life.Races;
                races.Drivers = into => into.AddRange(cars.Values);
                rig.life.AccountOf = owner => Wallets.PlayerAccount(owner == 1 ? Ann : owner == 2 ? Bob : Cor);
                TestWalletService w = wallet;
                rig.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
                rig.Join(Ann, Bob, Cor);
                foreach (ulong who in new[] { Ann, Bob, Cor })
                {
                    rig.life.Player(who).payCash = false;
                    rig.places[who] = RacePlaces.Desk;
                }
            }

            public LifePlayer P(ulong who)
            {
                return rig.life.Player(who);
            }

            public long Bank(ulong who)
            {
                return wallet.GetBank(Wallets.PlayerAccount(who));
            }

            public long All()
            {
                return Bank(Ann) + Bank(Bob) + Bank(Cor) + wallet.GetBank(RaceWorld.Pot);
            }

            /// <summary>Nothing made, nothing lost, nothing left behind.</summary>
            public void Clean(string what)
            {
                Check(All() == 3 * Start && wallet.GetBank(RaceWorld.Pot) == 0 && races.Stakes.Count == 0 && races.Current == null, what + ": the money is right: " + Bank(Ann) + " " + Bank(Bob) + " " + Bank(Cor)
                    + ", pot " + wallet.GetBank(RaceWorld.Pot));
                Check(new StoreReplay(rig).Count(LifeTables.RaceStakes) == 0, what + ": no stake is left in the store");
            }

            public void Put(ulong who, float x, float z, float kmh = 0f)
            {
                cars[who] = new RaceCar { client = who, car = (long)who, name = "Test car", at = new Vector2(x, z), kmh = kmh };
            }

            public void Step()
            {
                rig.clock += 0.02d;
                races.Step(rig.clock);
            }

            public void Wait(float seconds)
            {
                for (int i = 0; i < Mathf.CeilToInt(seconds); i++)
                {
                    Step();
                    rig.Pass(1f);
                    Step();
                }
            }

            /// <summary>Drives along the track at a speed, from the place of the car; calls the seconds as well.</summary>
            public void Laps(float seconds, params (ulong who, float speed)[] who)
            {
                double second = rig.clock + 1d;
                float[] far = new float[who.Length];
                for (int i = 0; i < who.Length; i++)
                {
                    far[i] = cars[who[i].who].at.x - TrackLine.Gate(0).x;
                }
                double end = rig.clock + seconds;
                while (rig.clock < end)
                {
                    for (int i = 0; i < who.Length; i++)
                    {
                        far[i] += who[i].speed * 0.02f;
                        Vector2 at = At(far[i]);
                        Put(who[i].who, at.x, at.y, who[i].speed * 3.6f);
                    }
                    Step();
                    if (rig.clock >= second)
                    {
                        second += 1d;
                        races.Second();
                    }
                }
            }
        }

        /// <summary>So many metres after the start line, along the middle of the track.</summary>
        private static Vector2 At(float metres)
        {
            float[] t = CoastData.Current.track;
            int n = t.Length / 2;
            metres = Mathf.Repeat(metres, TrackLine.Length);
            Vector2 start = TrackLine.Gate(0);
            int i = 0;
            float best = float.MaxValue;
            for (int k = 0; k < n; k++)
            {
                float d = (new Vector2(t[k * 2], t[k * 2 + 1]) - start).magnitude;
                if (d < best)
                {
                    best = d;
                    i = k;
                }
            }
            while (true)
            {
                Vector2 a = new Vector2(t[i % n * 2], t[i % n * 2 + 1]);
                Vector2 b = new Vector2(t[(i + 1) % n * 2], t[(i + 1) % n * 2 + 1]);
                float step = (b - a).magnitude;
                if (metres <= step)
                {
                    return Vector2.Lerp(a, b, metres / step);
                }
                metres -= step;
                i++;
            }
        }

        private static void Sums()
        {
            System.Random random = new System.Random(5);
            int[] percent = { 60, 30, 10 };
            for (int i = 0; i < 2000; i++)
            {
                long pot = random.Next(0, 2000000);
                long sum = 0;
                foreach (long p in RaceWorld.Prizes(pot, random.Next(1, 9), percent))
                {
                    sum += p;
                    Require(p >= 0, "a prize below zero");
                }
                Require(sum == pot, "prizes of " + pot + " together " + sum);
                long[] bets = new long[random.Next(1, 9)];
                long right = 0;
                for (int k = 0; k < bets.Length; k++)
                {
                    bets[k] = random.Next(1, 100000);
                    right += bets[k];
                }
                long all = right + random.Next(0, 1000000);
                sum = 0;
                long[] shares = RaceWorld.Shares(all, bets);
                for (int k = 0; k < bets.Length; k++)
                {
                    sum += shares[k];
                    Require(shares[k] >= bets[k], "somebody who was right loses");
                }
                Require(sum == all, "shares of " + all + " together " + sum);
            }
            Check(true, "2000 random pots are given out to the cent");
        }

        private static void Require(bool ok, string what)
        {
            if (!ok)
            {
                Check(false, what);
            }
        }

        private static void Timing()
        {
            Check(TrackLine.Length > 1100f && TrackLine.Length < 1200f, "the circuit is " + TrackLine.Length + " m");
            Track t = new Track();
            t.Put(Ann, 850f, -448f);
            t.Laps(TrackLine.Length * 2.2f / 30f, (Ann, 30f));
            List<RaceRecord> best = t.races.Best(RaceWorld.LapBoard);
            Check(best.Count == 1 && best[0].owner == 1 && Mathf.Abs(best[0].ms / 1000f - TrackLine.Length / 30f) < 0.1f, "a lap at 30 m/s takes " + (best.Count > 0 ? best[0].ms : 0) + " ms");
            t.Put(Bob, 850f, -448f);
            t.cars.Remove(Ann);
            t.Laps(TrackLine.Length * 1.2f / 40f, (Bob, 40f));
            t.races.Second();
            Check(t.races.Best(RaceWorld.LapBoard)[0].owner == 2 && t.races.Board.Contains("1.  ") && t.races.Board.Contains("Bob Smit") && t.rig.Read(Ann, "races:records").Contains("Bob Smit"), "a faster one comes on top, on the board and the phone");
            Check(new RaceWorld(t.rig.life, new StoreReplay(t.rig).data).Best(RaceWorld.LapBoard).Count == 2, "records are stored");

            // Over the line, back over the grass, and over the line again.
            Track cheat = new Track();
            float x = 850f;
            for (int round = 0; round < 3; round++)
            {
                for (; x < 875f; x += 0.5f)
                {
                    cheat.Put(Ann, x, -448f, 90f);
                    cheat.Step();
                }
                for (int i = 0; i < 1200; i++)
                {
                    cheat.Step();
                }
                for (; x > 850f; x -= 0.5f)
                {
                    cheat.Put(Ann, x, -448f, 90f);
                    cheat.Step();
                }
            }
            Check(cheat.races.Best(RaceWorld.LapBoard).Count == 0 && cheat.rig.told.Exists(s => s.Contains("does not count")), "back and forth over the line is no lap");
            cheat.Put(Ann, 855f, -434f, 60f);
            cheat.Step();
            Check(TrackLine.Crosses(0, new Vector2(859f, -434f), new Vector2(861f, -434f), out _) && !TrackLine.Crosses(0, new Vector2(859f, -415f), new Vector2(861f, -415f), out _), "through the pit lane counts, over the car park does not");
            Check(cheat.rig.life.Admin("t", "clearlap", new List<string> { "Ann" }).StartsWith("0"), "nothing to clear");
        }

        private static void Drag()
        {
            CoastData d = CoastData.Current;
            Track t = new Track();
            t.Put(Ann, d.stripStart - 4f, d.stripZ - 3f);
            t.Put(Bob, d.stripStart - 4f, d.stripZ + 3f);
            for (int i = 0; i < 400 && t.races.StripLights != DragStrip.Green; i++)
            {
                t.Step();
            }
            Check(t.races.StripLights == DragStrip.Green, "the lights turn green for two cars that stand still");
            float a = d.stripStart - 4f;
            float b = a;
            for (int i = 0; i < 1200; i++)
            {
                a += 30f * 0.02f;
                b += 25f * 0.02f;
                t.Put(Ann, a, d.stripZ - 3f, 108f);
                t.Put(Bob, b, d.stripZ + 3f, 90f);
                t.Step();
            }
            List<RaceRecord> best = t.races.Best(RaceWorld.DragBoard);
            float seconds = (d.stripFinish - d.stripStart) / 30f;
            Check(best.Count == 2 && best[0].owner == 1 && Mathf.Abs(best[0].ms / 1000f - seconds) < 0.05f, "times on the strip: " + (best.Count > 0 ? best[0].ms : 0) + " ms");
            Check(t.rig.told.Exists(s => s.StartsWith(Ann + ": ") && s.Contains("You won")) && t.rig.told.Exists(s => s.StartsWith(Bob + ": ") && s.Contains("The other was first")), "and who won");

            Track early = new Track();
            early.Put(Ann, d.stripStart - 4f, d.stripZ - 3f);
            for (int i = 0; i < 150; i++)
            {
                early.Step();
            }
            for (float x = d.stripStart - 4f; x < d.stripFinish + 5f; x += 1.2f)
            {
                early.Put(Ann, x, d.stripZ - 3f, 200f);
                early.Step();
            }
            Check(early.races.Best(RaceWorld.DragBoard).Count == 0 && early.rig.told.Exists(s => s.Contains("False start")), "too early gives no time");
        }

        /// <summary>Ann organises with Bob; both stand on the grid and the lights go out.</summary>
        private static Track Begin(int laps, long fee, bool cor = false, bool drive = true)
        {
            Track t = new Track();
            string no = t.races.Organise(t.P(Ann), laps, fee);
            Check(t.races.Current != null, "organised: " + no);
            t.races.Join(t.P(Bob), t.races.Current.id, fee);
            if (cor)
            {
                t.races.Join(t.P(Cor), t.races.Current.id, fee);
            }
            if (drive)
            {
                Grid(t, cor);
            }
            return t;
        }

        private static void Grid(Track t, bool cor = false)
        {
            t.races.StartNow(t.P(Ann));
            t.Put(Ann, 852f, -446f);
            t.Put(Bob, 845f, -450f);
            if (cor)
            {
                t.Put(Cor, 838f, -446f);
            }
            t.Wait(3f);
            Check(t.races.Current != null && t.races.Current.stage == RaceStage.Lights, "everybody is ready, so the lights begin");
            for (int i = 0; i < 12 && t.races.Current.stage == RaceStage.Lights; i++)
            {
                t.Wait(1f);
            }
            Check(t.races.Current.stage == RaceStage.Running && t.races.Lights == 6, "green");
        }

        private static void WholeRace()
        {
            Track t = Begin(2, 1000, true);
            Check(t.wallet.GetBank(RaceWorld.Pot) == 3000, "three fees in the pot");
            t.Laps(TrackLine.Length * 2.15f / 20f, (Ann, 24f), (Bob, 30f), (Cor, 20f));
            Check(t.races.Current == null, "the race is over when everybody is in");
            Check(t.Bank(Bob) == Start - 1000 + 1800 && t.Bank(Ann) == Start - 1000 + 900 && t.Bank(Cor) == Start - 1000 + 300, "60, 30 and 10 percent: " + t.Bank(Bob) + " " + t.Bank(Ann) + " " + t.Bank(Cor));
            t.Clean("a whole race");
            Check(t.rig.Read(Ann, "races").Contains("1.  Bob Smit"), "the result is on the phone");
            Check(t.races.Best(RaceWorld.LapBoard).Count == 3, "laps in a race count for the records");

            // One gives up, one is too slow.
            t = Begin(1, 1000, true);
            t.races.Withdraw(t.P(Cor));
            t.Laps(TrackLine.Length * 1.1f / 30f, (Ann, 30f), (Bob, 2f));
            Check(t.races.Current != null, "the others still have time to finish");
            t.Wait(130f);
            Check(t.Bank(Ann) == Start + 2000, "who finishes alone gets the whole pot");
            t.Clean("one finisher");

            // Driving off too early costs ten seconds.
            t = Begin(1, 1000, false, false);
            t.races.StartNow(t.P(Ann));
            t.Put(Ann, 856f, -446f);
            t.Put(Bob, 856f, -450f);
            t.Wait(3f);
            for (float x = 856f; x < 870f; x += 0.5f)
            {
                t.Put(Ann, x, -446f, 60f);
                t.Step();
            }
            for (int i = 0; i < 12 && t.races.Current.stage == RaceStage.Lights; i++)
            {
                t.Wait(1f);
            }
            t.Laps(TrackLine.Length * 1.1f / 28f, (Ann, 30f), (Bob, 28f));
            Check(t.Bank(Bob) == Start - 1000 + 1400 + 0 * 1 || t.Bank(Bob) > t.Bank(Ann), "a false start loses the race: " + t.Bank(Ann) + " " + t.Bank(Bob));
            t.Clean("a false start");
        }

        private static void Bets()
        {
            Track t = Begin(1, 0, false, false);
            long race = t.races.Current.id;
            Check(t.races.Bet(t.P(Ann), race, 2, 1000).Contains("Drivers do not bet"), "a driver cannot bet");
            Check(t.races.Bet(t.P(Cor), race, 3, 1000).Contains("not in the race") && t.races.Bet(t.P(Cor), race, 1, 10001).Contains("at most") && t.races.Bet(t.P(Cor), race, 1, -5).Contains("at most")
                && t.races.Bet(t.P(Cor), race + 1, 1, 500).Contains("too late"), "wrong bets are refused");
            MenuPage page = t.rig.life.Open(Cor, "races:bet1", out _);
            MenuRow row = page.rows.Find(r => r.text.Contains("10,00") || r.text.Contains("10.00"));
            t.rig.life.Choose(Cor, page.key, page.serial, row.act, "", out _);
            t.rig.life.Choose(Cor, page.key, page.serial, row.act, "", out _);
            Check(t.Bank(Cor) == Start - 1000, "a double click is one bet: " + t.Bank(Cor));
            Check(t.races.Bet(t.P(Cor), race, 2, 1000).Contains("One bet"), "one bet for every race");
            Check(t.races.Join(t.P(Cor), race, 0).Contains("bet on this race"), "who bet cannot drive");
            t.races.TakeBetBack(t.P(Cor));
            t.races.TakeBetBack(t.P(Cor));
            Check(t.Bank(Cor) == Start, "a bet goes back once");
            t.races.Bet(t.P(Cor), race, 1, 2500);
            Grid(t);
            Check(t.races.TakeBetBack(t.P(Cor)).Contains("no bet") && t.races.Bet(t.P(Cor), race, 2, 100).Contains("too late"), "not after the lights");
            t.Laps(TrackLine.Length * 1.1f / 25f, (Ann, 25f), (Bob, 30f));
            Check(t.Bank(Cor) == Start, "nobody had the winner: the bet goes back");
            t.Clean("a race with a bet");
        }

        private static void Refunds()
        {
            Track t = new Track();
            t.races.Organise(t.P(Ann), 3, 5000);
            t.Wait(190f);
            t.Clean("alone at the sign up");
            t = Begin(1, 5000, false, false);
            t.races.Bet(t.P(Cor), t.races.Current.id, 2, 3000);
            t.races.Withdraw(t.P(Bob));
            Check(t.Bank(Bob) == Start && t.Bank(Cor) == Start && t.races.Current != null, "a driver who withdraws gets the fee back, and who bet on them the bet");
            t.races.Withdraw(t.P(Ann));
            t.Clean("everybody withdrew");
            t = Begin(1, 5000, false, false);
            t.races.StartNow(t.P(Ann));
            t.Put(Ann, 852f, -446f);
            t.Wait(70f);
            t.Clean("not enough on the grid");
            t = Begin(1, 5000);
            t.rig.life.Admin("t", "cancelrace", new List<string>());
            t.Clean("an admin cancels");
            t = Begin(1, 5000);
            t.races.Withdraw(t.P(Ann));
            Check(t.races.Current != null, "giving up during the race is not for free");
            t.races.Withdraw(t.P(Bob));
            t.Clean("nobody finishes");
        }

        private static void Disconnects()
        {
            Track t = Begin(1, 5000, true);
            t.rig.life.Leave(Cor);
            t.cars.Remove(Cor);
            Check(t.races.Current != null && t.Bank(Cor) == Start, "who loses the connection gets the fee back, the others race on");
            t.Laps(TrackLine.Length * 1.1f / 25f, (Ann, 30f), (Bob, 25f));
            Check(t.Bank(Ann) == Start - 5000 + 7000, "and share what is left: " + t.Bank(Ann));
            t.Clean("one disconnected");
            t = Begin(1, 5000);
            t.rig.life.Leave(Bob);
            t.Clean("one of two disconnected");

            // Somebody who bet goes home; the bet still counts.
            t = Begin(1, 0, false, false);
            t.races.Bet(t.P(Cor), t.races.Current.id, 1, 4000);
            Grid(t);
            t.rig.life.Leave(Cor);
            t.Laps(TrackLine.Length * 1.1f / 25f, (Ann, 30f), (Bob, 25f));
            Check(t.Bank(Cor) == Start, "a bet is paid to somebody who is gone");
            t.Clean("who bet went home");
        }

        private static void Restart()
        {
            Track t = Begin(1, 5000, false, false);
            t.races.Bet(t.P(Cor), t.races.Current.id, 2, 3000);
            Check(t.wallet.GetBank(RaceWorld.Pot) == 13000, "in the pot before the crash");
            long race = t.races.Current.id;
            StoreReplay replay = new StoreReplay(t.rig);
            Check(replay.money.TryGetValue(RaceWorld.Pot, out long stored) && stored == 13000, "and the same is stored");
            RaceWorld next = new RaceWorld(t.rig.life, replay.data) { Drivers = into => { } };
            next.Second();
            next.Second();
            Check(t.Bank(Ann) == Start && t.Bank(Bob) == Start && t.Bank(Cor) == Start && t.wallet.GetBank(RaceWorld.Pot) == 0, "the next server gives it all back, once");
            Check(new StoreReplay(t.rig).Count(LifeTables.RaceStakes) == 0, "and forgets the stakes");
            next.Organise(t.P(Ann), 1, 0);
            Check(next.Current.id > race, "numbers of races are never used twice");
        }

        private static void Pits()
        {
            Track t = new Track();
            VehicleService s = new VehicleService(null, new SavedVehicles());
            t.races.Service = () => s;
            t.rig.life.Cars.Cars = () => s;
            t.rig.life.Cars.InUse = c => false;
            int model = Array.FindIndex(VehicleConfigStore.Current.models, m => m.id == "zeppa_uno");
            VehicleEntry car = s.Create(1, "10000000", model, 0, Vector3.zero, 0f, false);
            car.saved.fuel = 10f;
            float full = VehicleConfigStore.Current.Model(model).fuel_litres;
            float price = VehicleConfigStore.Current.economy.fuel_cents_per_litre;
            void Stop(int seconds)
            {
                t.cars[Ann] = new RaceCar { client = Ann, car = car.saved.id, name = "Uno", at = new Vector2(856f, -431f) };
                for (int i = 0; i < seconds; i++)
                {
                    t.Step();
                    t.races.Second();
                }
                t.cars[Ann] = new RaceCar { client = Ann, car = car.saved.id, name = "Uno", at = new Vector2(900f, -448f), kmh = 80f };
                t.Step();
                t.races.Second();
            }
            Stop(5);
            Check(t.Bank(Ann) == Start && car.saved.fuel == 10f, "nothing chosen, nothing done and nothing paid");
            t.races.PitOf(1).fuel = true;
            Stop(2);
            float litres = 2f * t.rig.life.config.races.pit_litres_per_second;
            Check(Mathf.Abs(car.saved.fuel - 10f - litres) < 0.01f && Mathf.Abs(Start - t.Bank(Ann) - litres * price) <= 2f, "who drives off early pays for what is in the tank: " + car.saved.fuel + " L, " + (Start - t.Bank(Ann)));
            Stop(30);
            Check(Mathf.Abs(car.saved.fuel - full) < 0.06f && Mathf.Abs(Start - t.Bank(Ann) - (full - 10f) * price) <= 10f, "full, for the normal price: " + (Start - t.Bank(Ann)));
            long bank = t.Bank(Ann);
            Stop(20);
            Check(t.Bank(Ann) == bank, "a full tank costs nothing");
            t.wallet.TryTransfer(Wallets.PlayerAccount(Ann), MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, t.Bank(Ann), "t");
            t.wallet.TryTransfer(Wallets.PlayerAccount(Ann), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Bank, Start, "t");
            car.saved.fuel = 5f;
            Stop(10);
            Check(car.saved.fuel == 5f, "without money the crew does nothing");
        }

        private static void Edges()
        {
            Track t = new Track();
            Check(t.races.Organise(t.P(Ann), 0, 0).Contains("1 to 10") && t.races.Organise(t.P(Ann), 2, -1).Contains("1 to 10") && t.races.Organise(t.P(Ann), 2, 50001).Contains("1 to 10") && t.races.Current == null, "odd races are refused");
            Check(t.rig.Choose(Ann, "races:new3", "Free").Contains("race office") || t.races.Current != null, "the phone sends you to the office");
            t = new Track();
            t.rig.places[Ann] = Vector3.zero;
            Check(t.rig.Read(Ann, "raceoffice").StartsWith("(closed)") && t.races.Organise(t.P(Ann), 1, 0).Contains("Come to the racetrack") && t.races.Current == null, "not from the other side of the island");
            Track poor = new Track();
            poor.wallet.TryTransfer(Wallets.PlayerAccount(Bob), MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, Start, "t");
            poor.wallet.TryTransfer(Wallets.PlayerAccount(Bob), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Bank, Start, "t");
            poor.races.Organise(poor.P(Ann), 1, 5000);
            poor.races.Join(poor.P(Bob), poor.races.Current.id, 5000);
            Check(poor.races.Current.drivers.Count == 1 && poor.races.Join(poor.P(Bob), poor.races.Current.id, 1).Contains("fee has changed"), "without money nobody races");
            poor.races.PitOf(1).repair = true;
            Check(poor.rig.Read(Ann, "races:pit").Contains("Repair: yes") && RaceWorld.InBox(new Vector2(856f, -431f)) && !RaceWorld.InBox(new Vector2(856f, -448f)), "the pit crew knows what to do and where");
            Check(LifeWorld.IsAdminCommand("cancelrace") && poor.rig.life.Admin("t", "races", new List<string>()).Contains("of which belongs to stakes"), "admin commands");
        }
    }
}
