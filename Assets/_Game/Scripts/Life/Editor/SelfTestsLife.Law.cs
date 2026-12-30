using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Network.Server;
using CityGame.Server;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>Police gear, fines, handcuffs, cells, pickpockets and robberies.</summary>
    public static partial class SelfTestsLife
    {
        private static void Law()
        {
            Gear();
            Fines();
            Arrests();
            Cells();
            StealingFrom();
            Robbing();
            Speeding();
            LawStored();
        }

        /// <summary>Ann is an officer at work, Bob and Cor have lived here for a while.</summary>
        private static LifeRig Officers(long cash, long bank, out TestWalletService wallet)
        {
            wallet = LifeRig.Money(cash, bank);
            LifeRig rig = new LifeRig().Join(LifeRig.Ann, LifeRig.Bob, LifeRig.Cor);
            Ready(rig);
            for (long i = 1; i <= 3; i++)
            {
                rig.life.Of(i).onlineSeconds = 100000d;
            }
            rig.desk = DeskKind.PoliceLocker;
            rig.life.TakeJob(1, Jobs.Police);
            rig.Choose(Ann, "locker", "Start work");
            return rig;
        }

        private static void Ready(LifeRig rig)
        {
            rig.life.IsBehind = (a, b) => true;
            rig.life.CarNear = id => null;
            rig.life.CarAimedAt = (id, range) => null;
            rig.life.PersonAimedAt = (id, range) => rig.inFront;
            rig.life.FreeBody = id => { };
        }

        private static void Use(LifeRig rig, ulong who, string item)
        {
            Pack pack = rig.life.Items.PackOf(rig.owners[who]);
            for (int i = 0; i < Pack.Pockets; i++)
            {
                if (pack.ItemAt(i) == item && rig.life.Player(who).heldSlot != i)
                {
                    rig.life.Hold(who, i);
                }
            }
            rig.clock += 10d;
            rig.life.UseHeld(who);
        }

        private static void Gear()
        {
            LifeRig rig = Officers(0, 0, out _);
            Check(rig.life.OnDuty(Ann, Jobs.Police) && rig.Count(Ann, "pistol") == 1 && rig.Count(Ann, "handcuffs") == 1 && rig.Count(Ann, "ammo") == rig.life.config.law.gun_ammo,
                "an officer gets the gear from the locker");
            int gun = Slot(rig, Ann, "pistol");
            rig.inFront = Bob;
            Check(rig.life.Items.Drop(Ann, gun, 1).Contains("belongs") && rig.life.Items.Give(Ann, gun, 1).Contains("belongs") && rig.Count(Ann, "pistol") == 1, "and cannot put it down or give it away");
            LifeChange change = new LifeChange();
            rig.life.Items.PackOf(1).Take("pistol", 1, change);
            rig.life.Items.Done(1, change);
            Check(rig.Choose(Ann, "locker", "Stop work").Contains("Missing") && rig.life.OnDuty(Ann, Jobs.Police), "without the gun nobody clocks out");
            rig.Choose(Ann, "locker", "Report as lost");
            rig.Choose(Ann, "locker", "Stop work");
            Check(!rig.life.OnDuty(Ann, Jobs.Police) && rig.Count(Ann, "taser") == 0 && rig.Count(Ann, "ammo") == 0, "after reporting it lost the rest goes back into the locker");
            rig.Choose(Ann, "locker", "Start work");
            rig.life.Leave(Ann);
            Check(rig.Count(Ann, "pistol") == 0 && rig.Count(Ann, "handcuffs") == 0, "who disconnects at work leaves the gear in the locker");
            LifeRig full = new LifeRig().Join(Bob);
            full.desk = DeskKind.PoliceLocker;
            full.life.TakeJob(2, Jobs.Police);
            foreach (string item in new[] { "apple", "sandwich", "coffee" })
            {
                full.Give(Bob, item);
            }
            string no = full.Choose(Bob, "locker", "Start work");
            Check(no.Contains("pockets") && !full.life.OnDuty(Bob, Jobs.Police) && full.Count(Bob, "taser") == 0 && full.Count(Bob, "handcuffs") == 0, "with full pockets there is no half set of gear: " + no);
        }

        private static int Slot(LifeRig rig, ulong who, string item)
        {
            Pack pack = rig.life.Items.PackOf(rig.owners[who]);
            for (int i = 0; i < Pack.Most; i++)
            {
                if (pack.ItemAt(i) == item)
                {
                    return i;
                }
            }
            return -1;
        }

        private static void Fines()
        {
            LifeRig rig = Officers(0, 100000, out TestWalletService wallet);
            string bob = Wallets.PlayerAccount(Bob);
            rig.inFront = Bob;
            rig.Choose(Ann, "person", "Write a fine");
            string written = rig.Choose(Ann, "fine:2", "Speeding");
            long cents = rig.life.config.Offence("speeding").cents;
            Check(rig.life.OpenFines(2).Count == 1 && rig.life.OpenFines(2)[0].cents == cents, "an officer fines the person in front: " + written);
            rig.Choose(Ann, "fine:2", "Speeding");
            Check(rig.life.OpenFines(2).Count == 1, "not twice in a row for the same thing");
            Check(rig.life.Open(Bob, "fine:1", out string no) == null && no.Contains("Only"), "somebody else cannot write fines");
            Check(!rig.Read(Bob, "fines").Contains("Pay €") && rig.life.PayFine(rig.life.Player(Bob), rig.life.OpenFines(2)[0].id).Contains("town hall") && wallet.GetBank(bob) == 100000, "a fine cannot be paid on the phone");
            rig.told.Clear();
            rig.Pass(rig.life.config.law.fine_remind_minutes * 60f + 5f);
            Check(rig.told.FindAll(t => t.StartsWith(Bob + ": Reminder")).Count == 1, "there is one reminder after some minutes");
            rig.desk = DeskKind.IdDesk;
            rig.Choose(Bob, "payfines", "Pay ");
            Check(rig.life.OpenFines(2).Count == 0 && wallet.GetBank(bob) == 100000 - cents, "paid at the town hall");
            string back = rig.life.Admin("test", "fines", new List<string> { "Bob" });
            string id = back.Split('\t')[0];
            rig.life.Admin("test", "refundfine", new List<string> { id });
            rig.life.Admin("test", "refundfine", new List<string> { id });
            Check(wallet.GetBank(bob) == 100000, "an admin pays a fine back, once");

            rig.life.GiveFine(2, "speeding", cents, "here", "test");
            rig.life.Leave(Bob);
            rig.Pass(600f, 10f);
            rig.life.Join(Bob);
            Check(rig.life.OpenFines(2)[0].secondsLeft > rig.life.config.law.fine_pay_minutes * 60f - 5f, "the time to pay stands still while somebody is away");
            rig.life.OpenFines(2)[0].secondsLeft = 2f;
            rig.Pass(4f);
            Check(rig.life.IsWanted(2) && rig.Read(Ann, "tablet").Contains("WANTED: Bob"), "too late: wanted, and the tablet of the police says so");
            Check(!rig.Read(Cor, "tablet").Contains("WANTED"), "other people do not see that");
        }

        private static void Arrests()
        {
            LifeRig rig = Officers(0, 0, out _);
            LifePlayer bob = rig.life.Player(Bob);
            rig.inFront = Bob;
            string first = rig.Choose(Ann, "person", "Handcuff");
            Check(!bob.cuffed, "nobody is handcuffed just like that: " + first);
            rig.life.HandsUp(Bob);
            rig.Choose(Ann, "person", "Handcuff");
            Check(bob.cuffed && rig.life.Blocked(Bob) != null, "with the hands up it works, and the hands are bound");
            rig.Give(Bob, "apple");
            Check(rig.life.Hold(Bob, 0) != null && rig.life.Items.Use(Bob, 0) != null, "no items in handcuffs");
            rig.Choose(Ann, "person", "Lead");
            Check(bob.escortedBy == Ann, "led along");
            rig.Choose(Ann, "person", "Stop leading");
            rig.Choose(Ann, "person", "Take the handcuffs off");
            Check(!bob.cuffed && !bob.Led, "and let go");

            Use(rig, Ann, "taser");
            Check(bob.downUntil > rig.clock && rig.life.Blocked(Bob) != null, "the taser puts somebody on the ground");
            rig.Choose(Ann, "person", "Handcuff");
            Check(bob.cuffed && bob.downUntil <= rig.clock, "where they can be handcuffed");
            rig.life.Leave(Bob);
            Check(rig.life.OpenFines(2).Count == 1, "leaving in handcuffs costs a fine");
            rig.life.Join(Bob);
            bob = rig.life.Player(Bob);
            Check(!bob.cuffed && rig.life.Admin("test", "records", new List<string> { "Bob" }).Contains("disobeying"), "and a record");
            Use(rig, Ann, "baton");
            Check(bob.downUntil <= rig.clock, "one stroke is not enough");
            rig.clock += 1d;
            rig.life.UseHeld(Ann);
            Check(bob.downUntil > rig.clock, "two strokes are");
            int rounds = rig.Count(Ann, "ammo");
            float before = rig.hurt.TryGetValue(Bob, out float h) ? h : 0f;
            Use(rig, Ann, "pistol");
            int full = rig.life.config.guns.pistol.magazine;
            rig.clock += rig.life.config.guns.pistol.reload_seconds + 0.1d;
            rig.life.Crime.Step();
            Check(rig.Count(Ann, "ammo") == rounds - full, "an empty gun is loaded first");
            Use(rig, Ann, "pistol");
            Check(rig.life.Items.PackOf(1).MarkAt(Slot(rig, Ann, "pistol")) == full - 1 && rig.hurt[Bob] >= before + rig.life.config.law.gun_damage, "a shot costs a round and hurts");
        }

        private static void Cells()
        {
            LifeRig rig = Officers(0, 0, out _);
            LifePlayer bob = rig.life.Player(Bob);
            rig.inFront = Bob;
            rig.places[Ann] = LawRooms.Station.World(new Vector3(0f, 0.1f, -3f));
            rig.places[Bob] = rig.places[Ann];
            rig.life.HandsUp(Bob);
            rig.Choose(Ann, "person", "Handcuff");
            rig.Give(Bob, "pistol");
            Check(rig.Read(Ann, "policedesk").Contains("Book Bob"), "the desk knows who was brought in");
            Check(rig.life.Open(Cor, "book:2", out _) == null, "only officers book people");
            MenuPage page = rig.life.Open(Ann, "hold:2.assault", out _);
            rig.life.Choose(Ann, page.key, page.serial, "600", string.Empty, out string tooLong);
            Check(!rig.life.IsDetained(2), "not longer than allowed: " + tooLong);
            rig.Choose(Ann, "hold:2.assault", "5 minutes");
            Detention d = rig.life.DetentionOf(2);
            Check(d != null && d.cell >= 11 && LawRooms.StationCellAt(rig.places[Bob]) == d.cell && !bob.cuffed && rig.Count(Bob, "pistol") == 0, "a short time is in a cell of the station, without handcuffs and guns");
            rig.places[Bob] = LawRooms.StationFront;
            rig.Pass(1f);
            Check(LawRooms.StationCellAt(rig.places[Bob]) == d.cell, "who gets out is put back");
            rig.life.Leave(Bob);
            rig.now = rig.now.AddMinutes(2);
            rig.life.Join(Bob);
            Check(rig.life.IsDetained(2) && LawRooms.StationCellAt(rig.places[Bob]) == d.cell, "logging out and in does not help");
            rig.life.Leave(Bob);
            rig.now = rig.now.AddMinutes(4);
            rig.life.Join(Bob);
            Check(!rig.life.IsDetained(2) && Vector3.Distance(rig.places[Bob], LawRooms.StationFront) < 0.1f, "but the time runs on while away, and then they are free");

            string sentence = rig.life.Admin("test", "sentence", new List<string> { "Bob", "90", "very", "bad" });
            d = rig.life.DetentionOf(2);
            Check(d != null && d.cell <= 4 && LawRooms.InPrisonBlock(rig.places[Bob]) && d.reason == "very bad", "an admin sends somebody to the prison: " + sentence);
            List<DoorSpec> doors = new List<DoorSpec>();
            InteriorPlans.Doors(LawRooms.Prison, doors);
            DoorSpec cell = doors.Find(door => door.kind == DoorKind.Cell);
            rig.places[Cor] = LawRooms.PrisonGate;
            Check(rig.life.WhyShut(Cor, cell) != null && rig.life.WhyShut(Ann, cell) == null && rig.life.WhyShut(Bob, cell) == null, "visitors cannot open a cell; officers can");
            rig.life.Admin("test", "release", new List<string> { "Bob" });
            Check(!rig.life.IsDetained(2) && Vector3.Distance(rig.places[Bob], LawRooms.PrisonGate) < 0.1f, "released at the gate");
        }

        private static void StealingFrom()
        {
            LifeRig rig = Officers(10000, 0, out TestWalletService wallet);
            string bob = Wallets.PlayerAccount(Bob);
            string cor = Wallets.PlayerAccount(Cor);
            rig.Give(Bob, "apple", 2);
            LifePlayer thief = rig.life.Player(Cor);
            LifePlayer victim = rig.life.Player(Bob);
            rig.life.Of(2).onlineSeconds = 10d;
            Check(rig.life.StartStealing(thief, victim).Contains("new here") && thief.doing == null, "new players are left alone");
            rig.life.Of(2).onlineSeconds = 100000d;
            rig.life.IsBehind = (a, b) => false;
            Check(rig.life.StartStealing(thief, victim).Contains("behind"), "only from behind");
            rig.life.IsBehind = (a, b) => true;
            rig.life.StartStealing(thief, victim);
            rig.Pass(1f);
            rig.places[Bob] = new Vector3(30f, 0f, 0f);
            rig.Pass(6f);
            Check(wallet.GetCash(cor) == 10000 && rig.Count(Bob, "apple") == 2, "nothing is taken when the other walks away");
            rig.places[Bob] = Vector3.zero;
            Check(rig.life.StartStealing(thief, victim).Contains("Wait"), "and not again at once");
            rig.Pass(rig.life.config.law.pickpocket_wait_minutes * 60f + 1f);
            rig.told.Clear();
            rig.life.StartStealing(thief, victim);
            rig.Pass(rig.life.config.law.pickpocket_seconds + 1f);
            long taken = 10000 - wallet.GetCash(bob);
            Check(taken > 0 && taken <= rig.life.config.law.pickpocket_most_cents && wallet.GetCash(cor) == 10000 + taken && rig.Count(Cor, "apple") == 1 && rig.Count(Bob, "apple") == 1,
                "some cash and one thing change hands: " + taken);
            rig.Pass(rig.life.config.law.pickpocket_notice_seconds + 1f);
            Check(rig.told.Exists(t => t.StartsWith(Bob + ": Your pocket")) && rig.life.Crimes.Count == 1 && rig.life.Crimes[0].actor == 3 && rig.life.Crimes[0].victim == 2, "the victim finds out, and it is in the crime log");
            rig = Officers(500, 500, out wallet);
            Check(rig.life.StartStealing(rig.life.Player(Cor), rig.life.Player(Bob)).Contains("nothing"), "nothing is taken from the poor");
        }

        private static void Robbing()
        {
            LifeRig rig = Officers(0, 0, out TestWalletService wallet);
            string bob = Wallets.PlayerAccount(Bob);
            rig.desk = DeskKind.CafeCounter;
            Check(!rig.Read(Bob, "cafe").Contains("Threaten") && rig.life.StartRobbery(rig.life.Player(Bob), Jobs.Cafe).Contains("funny"), "without a gun there is no robbery");
            rig.Give(Bob, "pistol");
            rig.life.Hold(Bob, Slot(rig, Bob, "pistol"));
            rig.told.Clear();
            rig.Choose(Bob, "cafe", "Threaten");
            Check(rig.told.Exists(t => t.StartsWith(Ann + ": Police radio")) && wallet.GetCash(bob) == 0, "the silent alarm goes off, the money comes later");
            rig.Pass(rig.life.config.law.robbery_seconds + 1f);
            long got = wallet.GetCash(bob);
            Check(got >= rig.life.config.law.robbery_least_cents && got <= rig.life.config.law.robbery_most_cents, "after a while there is money: " + got);
            rig.Choose(Bob, "cafe", "Threaten");
            rig.Pass(rig.life.config.law.robbery_seconds + 1f);
            Check(wallet.GetCash(bob) == got, "the register stays empty for a while");
            rig.now = rig.now.AddMinutes(rig.life.config.law.robbery_player_wait_minutes + 1);
            rig.Choose(Bob, "cafe", "Threaten");
            rig.life.Hold(Bob, -1);
            rig.Pass(rig.life.config.law.robbery_seconds + 1f);
            Check(wallet.GetCash(bob) == got, "who puts the gun away gets nothing");
        }

        private static void Speeding()
        {
            LifeRig rig = Officers(0, 0, out _);
            Check(rig.life.SpeedingCents(53f, 50) == 0 && rig.life.SpeedingCents(80f, 50) > rig.life.SpeedingCents(60f, 50) && rig.life.SpeedingCents(300f, 50) == rig.life.config.law.camera_most_cents, "faster costs more, up to a maximum");
            Fine fine = rig.life.CameraFine(7, 2, Bob, "speeding", 5000, "here", "Speed camera");
            Check(fine != null && rig.life.CameraFine(7, 2, Bob, "speeding", 5000, "here", "Speed camera") == null, "one photo gives one fine");
            rig.clock += rig.life.config.law.camera_wait_seconds + 1;
            SirenCar siren = SirenCar.Police;
            rig.life.SirenOf = id => siren;
            Check(rig.life.CameraFine(7, 2, Ann, "speeding", 5000, "here", "Speed camera") == null, "an officer on a run with the siren on is not fined");
            Check(!rig.life.OnSirenRun(rig.life.Player(Bob)), "a siren in the hands of somebody else is no excuse");
            siren = SirenCar.Ambulance;
            Check(!rig.life.OnSirenRun(rig.life.Player(Ann)), "nor is an ambulance for an officer");
            rig.life.Player(Bob).duty = Jobs.Doctor;
            Check(rig.life.OnSirenRun(rig.life.Player(Bob)), "a doctor at work in an ambulance with the siren on may hurry");
            rig.life.Player(Bob).duty = string.Empty;
            siren = SirenCar.None;
            Check(rig.life.CameraFine(7, 2, Ann, "speeding", 5000, "here", "Speed camera") != null, "without the siren an officer pays like everybody");
            rig.life.SetStolen(7, true, 3);
            Check(rig.life.IsStolen(7) && rig.life.CameraFine(7, 2, Cor, "speeding", 5000, "here", "Speed camera") == null, "the owner does not pay for the thief");
            Check(rig.life.CameraFine(8, 0, Bob, "speeding", 5000, "here", "Speed camera") == null, "a car of nobody gives no fine");
        }

        private static void LawStored()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            WriteQueue queue = new WriteQueue(store);
            try
            {
                long ann = Account(store, "Wann");
                LifeRig.Money(0, 0);
                LifeRig rig = new LifeRig(new LifeSaver(queue), store.LoadLife());
                rig.owners[Ann] = ann;
                Ready(rig);
                rig.Join(Ann);
                rig.desk = DeskKind.PoliceLocker;
                rig.life.TakeJob(ann, Jobs.Police);
                rig.Choose(Ann, "locker", "Start work");
                rig.life.GiveFine(ann, "speeding", 4500, "here", "test");
                rig.life.SetStolen(12, true, ann);
                Flush(queue);
                // The server stops hard: nobody clocked out.
                LifeRig again = new LifeRig(new LifeSaver(queue), store.LoadLife());
                Check(again.life.Items.PackOf(ann).Count("pistol") == 0 && again.life.Items.PackOf(ann).Count("taser") == 0, "after a crash the gear is back in the locker");
                Check(again.life.OpenFines(ann).Count == 1 && again.life.OpenFines(ann)[0].cents == 4500 && again.life.IsStolen(12), "fines and stolen cars come back");
                rig.life.Detain(ann, "test", 30, "test", true);
                rig.life.SetStolen(12, false, 0);
                Flush(queue);
                again = new LifeRig(null, store.LoadLife());
                Check(again.life.DetentionOf(ann)?.reason == "test" && !again.life.IsStolen(12), "somebody in a cell is still there after a restart");
            }
            finally
            {
                queue.Dispose();
            }
        }
    }
}
