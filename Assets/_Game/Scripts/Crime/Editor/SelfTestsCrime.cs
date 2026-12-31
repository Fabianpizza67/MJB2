using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Player.Movement;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Crime.EditorTools
{
    /// <summary>Fighting, guns, throwing, breaking and climbing. The other files have one subject each: holding up, evidence, money.</summary>
    public static partial class SelfTestsCrime
    {
        internal const ulong Ann = LifeRig.Ann;
        internal const ulong Bob = LifeRig.Bob;
        internal const ulong Cor = LifeRig.Cor;

        internal static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "crime: " + what);
        }

        public static void Run()
        {
            IWalletService before = Wallets.Current;
            try
            {
                Fists();
                Blocking();
                Guns();
                Protection();
                Throwing();
                Breaking();
                Climbing();
                Market();
                Docks();
                RunMore();
            }
            finally
            {
                Wallets.SetService(before);
            }
        }

        static partial void RunMore();

        /// <summary>Ann attacks, Bob stands in front of her, and everybody has played for a long time.</summary>
        internal static LifeRig Open(out TestWalletService wallet, LifeData data = null)
        {
            wallet = LifeRig.Money(50000, 1000000);
            LifeRig rig = new LifeRig(null, data).Join(Ann, Bob, Cor);
            TestWalletService w = wallet;
            rig.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
            for (long owner = 1; owner <= 3; owner++)
            {
                rig.life.Of(owner).onlineSeconds = 1000000;
            }
            rig.places[Ann] = new Vector3(300f, 0f, 0f);
            rig.places[Bob] = new Vector3(301f, 0f, 0f);
            rig.places[Cor] = new Vector3(-300f, 0f, 0f);
            rig.life.PersonAimedAt = (client, range) => client == Ann ? Bob : ulong.MaxValue;
            rig.life.CarAimedAt = (client, range) => null;
            rig.life.CarNear = client => null;
            rig.life.Crime.Faces = (one, other) => true;
            rig.life.Crime.Look = (ulong client, float range, out RaycastHit hit) =>
            {
                hit = default;
                return false;
            };
            rig.life.Crime.Eye = (ulong client, out Vector3 from, out Vector3 way) =>
            {
                from = rig.places[client] + Vector3.up * 1.62f;
                way = Vector3.right;
                return true;
            };
            return rig;
        }

        internal static void Hold(LifeRig rig, ulong who, string item)
        {
            Pack pack = rig.life.Items.PackOf(rig.owners[who]);
            for (int i = 0; i < Pack.Most; i++)
            {
                if (pack.ItemAt(i) == item)
                {
                    LifePlayer p = rig.life.Player(who);
                    p.heldSlot = i;
                    return;
                }
            }
            Check(false, "the test holds " + item);
        }

        private static float HurtOf(LifeRig rig, ulong who)
        {
            return rig.hurt.TryGetValue(who, out float much) ? much : 0f;
        }

        private static void Fists()
        {
            LifeRig rig = Open(out _);
            LifePlayer bob = rig.life.Player(Bob);
            rig.life.Crime.Punch(Ann);
            float one = HurtOf(rig, Bob);
            Check(one > 0f && one < 1f, "a punch does very little (" + one + ")");
            rig.life.Crime.Punch(Ann);
            Check(HurtOf(rig, Bob) == one, "the next punch has to wait");
            float seconds = 0f;
            int downs = 0;
            while (HurtOf(rig, Bob) < 100f && seconds < 1000f)
            {
                rig.clock += 0.61d;
                seconds += 0.61f;
                rig.life.Crime.Punch(Ann);
                if (rig.clock < bob.downUntil)
                {
                    downs++;
                    bob.downUntil = 0d;
                }
            }
            Check(seconds > 150f && seconds < 220f, "beating somebody down for good takes about 3 minutes (" + Mathf.RoundToInt(seconds) + " s)");
            Check(downs >= 5, "and they are on the ground many times before that (" + downs + ")");
            Hold(Give(rig, Ann, Items.Bat), Ann, Items.Bat);
            rig.clock += 5d;
            float was = HurtOf(rig, Bob);
            rig.life.Crime.Punch(Ann);
            Check(HurtOf(rig, Bob) > was && HurtOf(rig, Bob) - was < 1f, "the free hand punches while something is in the other");
        }

        private static LifeRig Give(LifeRig rig, ulong who, string item, int number = 1)
        {
            rig.Give(who, item, number);
            return rig;
        }

        private static void Blocking()
        {
            LifeRig rig = Open(out _);
            Hold(Give(rig, Ann, Items.Bat), Ann, Items.Bat);
            rig.life.UseHeld(Ann);
            float open = HurtOf(rig, Bob);
            Check(open >= 5f, "a bat hurts (" + open + ")");
            rig.life.Crime.SetBlock(Bob, true);
            Check(rig.life.StatusOf(rig.life.Player(Bob)).Has(LifeStatus.BlockFlag), "everybody sees somebody block");
            rig.clock += 2d;
            rig.life.UseHeld(Ann);
            float blocked = HurtOf(rig, Bob) - open;
            Check(blocked < open * 0.3f, "blocking takes most of it (" + blocked + ")");
            rig.life.Crime.Faces = (one, other) => false;
            rig.clock += 2d;
            rig.life.UseHeld(Ann);
            Check(HurtOf(rig, Bob) - open - blocked > open * 0.9f, "but not from behind");
        }

        private static void Guns()
        {
            LifeRig rig = Open(out _);
            rig.Give(Ann, Items.DockPistol);
            rig.Give(Ann, Items.Ammo, 40);
            Hold(rig, Ann, Items.DockPistol);
            LifePlayer ann = rig.life.Player(Ann);
            Pack pack = rig.life.Items.PackOf(1);
            Check(rig.life.UseHeld(Ann) == "Click. Reloading..." && HurtOf(rig, Bob) == 0f, "an empty gun does not shoot and is reloaded");
            GunRules rules = rig.life.config.guns.pistol;
            Wait(rig, rules.reload_seconds + 0.1f);
            Check(pack.MarkAt(ann.heldSlot) == rules.magazine && rig.Count(Ann, Items.Ammo) == 40 - rules.magazine, "the rounds went from the pocket into the gun");
            int shots = 0;
            LifePlayer bob = rig.life.Player(Bob);
            while (rig.clock >= bob.downUntil && shots < 9)
            {
                rig.clock += rules.wait_seconds + 0.01d;
                rig.life.UseHeld(Ann);
                shots++;
            }
            Check(shots >= 2 && shots <= 4, "a few hits knock somebody down (" + shots + ")");
            Check(pack.MarkAt(ann.heldSlot) == rules.magazine - shots && rig.Count(Ann, Items.Ammo) == 40 - rules.magazine, "every shot takes one round out of the gun");
            int before = pack.MarkAt(ann.heldSlot);
            rig.life.UseHeld(Ann);
            Check(pack.MarkAt(ann.heldSlot) == before, "a gun has to wait between shots");
            rig.life.Crime.Reload(Ann);
            ann.heldSlot = -1;
            Wait(rig, rules.reload_seconds + 0.1f);
            Check(rig.Count(Ann, Items.Ammo) == 40 - rules.magazine, "whoever puts the gun away while reloading loses nothing");

            // The carbine goes on while the trigger is held.
            rig = Open(out _);
            rig.Give(Ann, Items.Carbine);
            rig.Give(Ann, Items.RifleRounds, 60);
            Hold(rig, Ann, Items.Carbine);
            ann = rig.life.Player(Ann);
            pack = rig.life.Items.PackOf(1);
            rules = rig.life.config.guns.carbine;
            rig.life.Crime.Reload(Ann);
            Wait(rig, rules.reload_seconds + 0.1f);
            rig.life.Crime.Trigger(Ann, true);
            Wait(rig, 1f);
            int left = pack.MarkAt(ann.heldSlot);
            Check(rules.magazine - left >= 4, "a carbine keeps shooting (" + (rules.magazine - left) + " in a second)");
            rig.life.Crime.Trigger(Ann, false);
            Wait(rig, 1f);
            Check(pack.MarkAt(ann.heldSlot) == left, "until the trigger is let go");
        }

        internal static void Wait(LifeRig rig, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.02f)
            {
                rig.clock += 0.02d;
                rig.life.Crime.Step();
            }
        }

        /// <summary>One minute in the city, and nothing done wrong.</summary>
        private static void Beginner(LifeRig rig, long owner)
        {
            rig.life.Of(owner).onlineSeconds = 60;
            rig.life.Of(owner).unprotected = false;
        }

        /// <summary>What ends being left alone, and what does not.</summary>
        private static void Ends()
        {
            LifeRig rig = Open(out _);
            float minutes = rig.life.config.law.protected_minutes;
            Beginner(rig, 1);
            rig.life.Of(1).onlineSeconds = minutes * 60f - 1f;
            bool until = rig.life.IsNewHere(1);
            rig.life.Of(1).onlineSeconds = minutes * 60f;
            Check(minutes == 30f && until && !rig.life.IsNewHere(1), "after half an hour of playing it is over");
            foreach (string item in new[] { Items.Pistol, Items.Knife, Items.Bat, Items.Crowbar, Items.Hammer })
            {
                Beginner(rig, 1);
                rig.Give(Ann, item);
                int slot = 0;
                Pack pack = rig.life.Items.PackOf(1);
                while (pack.ItemAt(slot) != item)
                {
                    slot++;
                }
                bool carried = rig.life.IsNewHere(1);
                rig.told.Clear();
                string said = rig.life.Hold(Ann, slot);
                bool weapon = item != Items.Crowbar && item != Items.Hammer;
                Check(said == null && carried && rig.life.IsNewHere(1) == !weapon && rig.told.Count == 0, "taking a " + item + " in the hand " + (weapon ? "ends it, without a word" : "does not end it"));
                rig.life.Hold(Ann, -1);
                pack.Take(item, 1, new LifeChange());
            }
            Beginner(rig, 1);
            rig.told.Clear();
            rig.life.WriteCrime("bike_theft", Vector3.zero, 1, 2, "test");
            Check(!rig.life.IsNewHere(1) && !rig.told.Exists(line => line.Contains("rotect") || line.Contains("new here")), "a crime ends it, without a word");
            LifeDatabase.Same("not left alone any more", rig);
            rig.life.Of(1).onlineSeconds = 0;
            Check(!rig.life.IsNewHere(1), "and it does not come back");
            Beginner(rig, 2);
            rig.life.WriteCrime("pickpocket", Vector3.zero, 1, 2, "test");
            Check(rig.life.IsNewHere(2), "the victim keeps it");
        }

        private static void Protection()
        {
            LifeRig rig = Open(out _);
            rig.life.Of(2).onlineSeconds = 60;
            rig.life.Crime.Punch(Ann);
            Check(HurtOf(rig, Bob) == 0f, "nobody can hit somebody in their first hour");
            rig.life.Of(2).onlineSeconds = 1000000;
            Beginner(rig, 1);
            Check(rig.life.IsNewHere(1), "Ann has just begun");
            rig.clock += 2d;
            rig.life.Crime.Punch(Ann);
            Check(HurtOf(rig, Bob) > 0f && !rig.life.IsNewHere(1), "somebody who has just begun can hit, and is not left alone any more");
            rig.life.Of(1).onlineSeconds = 1000000;
            rig.hurt.Clear();
            Ends();
            CrimePerson bob = rig.life.Crime.Of(2);
            bob.safeUntil = rig.now.AddMinutes(5);
            rig.clock += 2d;
            rig.life.Crime.Punch(Ann);
            Check(HurtOf(rig, Bob) == 0f, "a victim is left alone for a while");
            rig.now = rig.now.AddMinutes(6);
            rig.clock += 2d;
            rig.life.Crime.Punch(Ann);
            Check(HurtOf(rig, Bob) > 0f, "but not for ever");
        }

        private static void Throwing()
        {
            LifeRig rig = Open(out _);
            rig.places[Bob] = new Vector3(3000f, 0f, 3000f);
            rig.places[Ann] = new Vector3(3100f, 50f, 3000f);
            rig.Give(Ann, Items.Bat);
            Hold(rig, Ann, Items.Bat);
            int before = Drops(rig, Items.Bat);
            int stored = rig.stored.Count;
            rig.life.Crime.Throw(Ann);
            Check(rig.Count(Ann, Items.Bat) == 0 && Drops(rig, Items.Bat) == before + 1, "what is thrown lies on the ground and is out of the pocket");
            Check(rig.stored.Count == stored + 1, "both in one change");
            rig.places[Bob] = rig.places[Ann] + new Vector3(4f, 0f, 0f);
            rig.Give(Ann, Items.Hammer);
            Hold(rig, Ann, Items.Hammer);
            rig.clock += 2d;
            rig.life.Crime.Throw(Ann);
            Check(HurtOf(rig, Bob) > 0f, "a thrown hammer hurts whoever it hits");
        }

        private static int Drops(LifeRig rig, string item)
        {
            int n = 0;
            foreach (DroppedItem d in rig.life.Items.Drops)
            {
                n += d.item == item ? d.count : 0;
            }
            return n;
        }

        private static void Breaking()
        {
            LifeRig rig = Open(out TestWalletService wallet);
            CrimeWorld crime = rig.life.Crime;
            LifePlayer ann = rig.life.Player(Ann);
            // A lamp belongs to the town and is repaired by it.
            float[] lamps = IslandData.Current.lamps;
            Check(BreakSpots.At(new Vector3(lamps[0], 1f, lamps[1]), out BreakSpot lamp) && lamp.kind == BreakKind.Lamp && lamp.place == 0, "a street lamp is found");
            BrokenThing b = crime.Break(ann, lamp);
            Check(b.owner == 0 && crime.IsBroken(lamp), "it breaks, and is the town's");
            rig.now = rig.now.AddMinutes(rig.life.config.combat.town_repair_minutes + 1f);
            rig.Pass(2f);
            Check(!crime.IsBroken(lamp), "the town repairs it after a while");
            // Every front door and window can be found from its own place, and nothing else than itself.
            int doors = 0;
            int windows = 0;
            int houses = 0;
            for (int i = 0; i < IslandData.Current.buildings.Length; i++)
            {
                List<WindowPlan.Spot> all = WindowPlan.AllOf(IslandData.Current.buildings[i]);
                string kind = IslandData.Current.buildings[i].kind;
                houses += all.Count == 0 && (kind == "canal" || kind == "row" || kind == "canalhome" || kind == "rowhome" || kind == "shop") ? 1 : 0;
                if (all.Count > 0)
                {
                    BreakSpot w = BreakSpots.OfWindow(i, 0);
                    windows += BreakSpots.Window(w.at + Vector3.up * w.height * 0.5f, out BreakSpot found) && found.Same(w) ? 0 : 1;
                }
            }
            for (int i = 0; i < DoorPlan.All.Count; i++)
            {
                DoorKind k = DoorPlan.All[i].kind;
                if (k == DoorKind.Entrance || k == DoorKind.Flat)
                {
                    BreakSpot d = BreakSpots.OfDoor(i);
                    doors += BreakSpots.Door(d.at + Vector3.up, out BreakSpot found) && found.Same(d) ? 0 : 1;
                }
            }
            Check(houses == 0, "every house and shop has windows that can break (" + houses + " do not)");
            Check(windows == 0 && doors == 0, "a stroke finds the right window (" + windows + " wrong) and door (" + doors + " wrong)");
            // The window of a home is for whoever lives there to repair.
            int number = 0;
            foreach (HomeSpot one in HomeBook.All)
            {
                number = number == 0 && one.number >= HomeBook.First ? one.number : number;
            }
            Housing.Home home = rig.life.Housing.Look(number);
            home.owner = 2;
            BreakSpot spot = default;
            HomeSpot at = HomeBook.Of(number);
            for (int i = 0; i < IslandData.Current.buildings.Length; i++)
            {
                if (IslandData.Current.buildings[i] == at.building)
                {
                    spot = BreakSpots.OfWindow(i, 0);
                }
            }
            b = crime.Break(ann, spot);
            Check(b.owner == 2, "the window of a home belongs to who lives there");
            rig.now = rig.now.AddDays(2);
            rig.Pass(20f);
            Check(crime.IsBroken(spot), "it stays broken");
            rig.places[Bob] = spot.at;
            long before = (wallet.GetCash(Wallets.PlayerAccount(Bob)) + wallet.GetBank(Wallets.PlayerAccount(Bob)));
            string said = rig.Choose(Bob, "person", "Repair");
            Check(!crime.IsBroken(spot) && before - (wallet.GetCash(Wallets.PlayerAccount(Bob)) + wallet.GetBank(Wallets.PlayerAccount(Bob))) == rig.life.config.combat.repair_window_cents, "and the repair costs a little (" + said + ")");
        }

        private static void Market()
        {
            LifeRig rig = Open(out TestWalletService wallet);
            rig.places[Ann] = Drugs.DealerSpot.Place;
            wallet.AddCash(Wallets.PlayerAccount(Ann), 2000000, "test");
            CrimeRules rules = rig.life.config.crime;
            long before = wallet.GetCash(Wallets.PlayerAccount(Ann));
            string said = rig.Choose(Ann, "docks", "Dock pistol");
            Check(rig.Count(Ann, Items.DockPistol) == 1 && before - wallet.GetCash(Wallets.PlayerAccount(Ann)) == rules.PriceOf(Items.DockPistol), "the dealer sells a pistol (" + said + ")");
            rig.Choose(Ann, "docks", "pump shotgun");
            Check(rig.Count(Ann, Items.Shotgun) == 0, "but not more than one gun a day");
            rig.now = rig.now.AddDays(1);
            rig.Choose(Ann, "docks", "pump shotgun");
            rig.now = rig.now.AddDays(1);
            said = rig.Choose(Ann, "docks", "hunting rifle");
            Check(rig.Count(Ann, Items.Shotgun) == 1 && rig.Count(Ann, Items.Rifle) == 0, "nobody carries two long guns (" + said + ")");
            for (int i = 0; i < 20; i++)
            {
                rig.Choose(Ann, "docks", "Shotgun shells");
            }
            int shells = rig.Count(Ann, Items.Shells);
            Check(shells > 0 && shells <= rules.carry_rounds, "or more rounds than allowed (" + shells + ")");
            rig.life.Of(1).onlineSeconds = 60;
            Check(!rig.Read(Ann, "docks").Contains("pistol"), "new players do not get weapons");
            rig.life.Of(1).onlineSeconds = 1000000;
            rig.life.Player(Ann).duty = Jobs.Police;
            Check(rig.Read(Ann, "docks").Contains("(closed)"), "and the police does not either");
        }

        /// <summary>A wall that can be reached, one that cannot, and every drainpipe and ladder of the town, with the real simulation.</summary>
        private static void Climbing()
        {
            Vector3 at = new Vector3(3000f, 0f, -3000f);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = at + Vector3.down * 0.5f;
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject town = null;
            GameObject body = new GameObject("Climber");
            try
            {
                CharacterController c = body.AddComponent<CharacterController>();
                c.height = 1.8f;
                c.center = new Vector3(0f, 0.92f, 0f);
                c.radius = 0.35f;
                c.stepOffset = 0.35f;
                WalkSimulator sim = new WalkSimulator(c, 4f, 6.5f, 1.1f, 20f);
                float Go(Vector3 from, float yaw, float seconds, bool climb)
                {
                    Physics.SyncTransforms();
                    MoveState s = new MoveState(from);
                    sim.Restore(s);
                    float highest = from.y;
                    for (float t = 0f; t < seconds; t += 0.02f)
                    {
                        s = sim.Step(s, new MoveCommand(1, 0.02f, Vector2.up, yaw, false, false, climb));
                        highest = Mathf.Max(highest, s.position.y);
                    }
                    return s.grounded ? s.position.y : highest;
                }
                void Wall(float high, float thick)
                {
                    wall.transform.position = at + new Vector3(0f, high * 0.5f, 3f);
                    wall.transform.localScale = new Vector3(20f, high, thick);
                }
                Wall(2.2f, 3f);
                Check(Go(at, 0f, 1.7f, true) > 2.15f, "a low roof can be climbed");
                Check(Go(at, 0f, 2.6f, false) < 0.2f, "only with the key held");
                Wall(1.9f, 0.06f);
                Check(Go(at, 0f, 4f, true) < 0.2f && body.transform.position.z > at.z + 3.2f, "over a thin fence, and down on the other side");
                Wall(3.4f, 3f);
                Check(Go(at, 0f, 5f, true) < 1.5f, "a high wall cannot be climbed");
                town = IslandWorld.BuildAll(null);
                Physics.SyncTransforms();
                int bad = 0;
                int number = 0;
                string first = string.Empty;
                ClimbPlan.Each((foot, way, top) =>
                {
                    number++;
                    float end = Go(foot + Vector3.up * 0.15f, Quaternion.LookRotation(way).eulerAngles.y, (top - foot.y) / ClimbRules.LineSpeed + 1.5f, true);
                    if (end < top - 0.7f)
                    {
                        bad++;
                        first += first.Length < 300 ? " (" + foot.x.ToString("0") + ", " + foot.z.ToString("0") + ") " + end.ToString("0.0") + "/" + top.ToString("0.0") : string.Empty;
                    }
                });
                Check(number > 20 && bad == 0, number + " drainpipes and ladders go up to their roof, " + bad + " do not:" + first);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(floor);
                UnityEngine.Object.DestroyImmediate(wall);
                UnityEngine.Object.DestroyImmediate(body);
                if (town != null)
                {
                    UnityEngine.Object.DestroyImmediate(town);
                }
            }
        }
    }
}
