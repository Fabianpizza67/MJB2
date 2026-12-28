using System;
using CityGame.Companies.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical.EditorTools
{
    /// <summary>The part of the tests that needs the hospital: lying down, being carried, beds, doctors, the chief and the bill.</summary>
    public static partial class SelfTestsMedical
    {
        private static readonly Vector3 Town = new Vector3(20f, 0f, 0f);

        private static void Fall(Ward w, ulong who)
        {
            w.health[w.rig.owners[who]] = 0f;
            Check(w.Medical.Falls(who, "a fall", out bool safe) && !safe && w.Body(who).down, "somebody without health lies down and waits");
        }

        private static void Places()
        {
            bool inside = true, reach = true;
            for (int i = 0; i < HospitalPlaces.Beds; i++)
            {
                Vector3 bed = HospitalPlaces.Bed(i, out _);
                Vector3 beside = HospitalPlaces.BesideBed(i, out _);
                inside &= HospitalPlaces.Inside(bed) && HospitalPlaces.Inside(beside);
                reach &= HospitalPlaces.NearestBed(beside, 2.6f) == i;
            }
            Check(inside && reach, "all " + HospitalPlaces.Beds + " beds are in the building and can be reached");
            Check(HospitalPlaces.AtDoor(HospitalPlaces.Hall(out _)) && !HospitalPlaces.AtDoor(Town), "the door knows who is there");
            bool bays = true;
            for (int i = 0; i < HospitalPlaces.Bays; i++)
            {
                bays &= !HospitalPlaces.Inside(HospitalPlaces.Bay(i, out _)) && HospitalPlaces.AtDoor(HospitalPlaces.Bay(i, out _));
            }
            Check(bays, "ambulances stand outside, close to the door");
        }

        private static void OnTheGround()
        {
            // With a doctor at work somewhere, the ambulance of the town stays at home.
            Ward w = new Ward(Ann, Cor);
            w.MakeDoctor(Cor);
            w.rig.places[Cor] = Town * 20f;
            Fall(w, Ann);
            LifeStatus status = w.rig.life.StatusOf(w.rig.life.Player(Ann));
            Check(status.Has(LifeStatus.DownFlag), "everybody sees them lie");
            w.rig.Pass(2f);
            w.Medical.GiveUp(Ann);
            Check(w.Body(Ann).down, "giving up is not possible by accident in the first seconds");
            w.rig.Pass(100f);
            BodyView view = w.Medical.ViewOf(1);
            Check(w.Body(Ann).down && view.downLeft > 60f && view.downLeft < 90f, "the screen counts down (" + view.downLeft.ToString("0") + " seconds left)");
            w.rig.Pass(90f);
            Check(!w.Body(Ann).down && w.rig.life.Player(Ann).bed >= 0 && HospitalPlaces.Inside(w.rig.places[Ann]), "after three minutes they are in a hospital bed");
            Check(w.health[1] >= w.Medical.Rules.hospital_health, "alive");

            w = new Ward(Ann);
            Fall(w, Ann);
            w.rig.Pass(5f);
            Check(w.Body(Ann).down, "the ambulance of the town takes a moment");
            w.rig.Pass(w.Medical.Rules.npc_ambulance_after_seconds + w.Medical.Rules.npc_ambulance_seconds);
            Check(!w.Body(Ann).down && w.rig.life.Player(Ann).bed >= 0, "but without a doctor at work it comes sooner than three minutes");

            w = new Ward(Ann);
            Fall(w, Ann);
            w.rig.Pass(8f);
            w.Medical.GiveUp(Ann);
            Check(!w.Body(Ann).down && w.rig.life.Player(Ann).bed >= 0, "somebody may give up earlier");

            w = new Ward(Ann, Bob);
            Fall(w, Ann);
            w.rig.places[Bob] = w.rig.places[Ann] + Vector3.right;
            w.rig.Give(Bob, Items.FirstAidKit);
            LifePlayer bob = w.rig.life.Player(Bob);
            w.Medical.UseCare(bob, w.SlotOf(2, Items.FirstAidKit), Items.Find(Items.FirstAidKit), w.Medical.NearestDown(bob));
            Check(!w.Body(Ann).down && w.health[1] > 0f && w.health[1] < 70f && w.rig.life.Player(Ann).bed < 0, "a first aid kit of somebody else brings them round on the street");
        }

        private static void Carried()
        {
            Ward w = new Ward(Ann, Bob, Cor);
            Fall(w, Ann);
            w.rig.places[Bob] = w.rig.places[Ann] + Vector3.right;
            LifePlayer ann = w.rig.life.Player(Ann);
            string said = w.Medical.PersonAct(w.rig.life.Player(Bob), "carry 1");
            Check(ann.Led && ann.escortedBy == Bob, "anybody can carry somebody (" + said + ")");
            w.rig.places[Cor] = w.rig.places[Ann];
            w.Medical.PersonAct(w.rig.life.Player(Cor), "carry 1");
            Check(ann.escortedBy == Bob, "one at a time");
            w.rig.Pass(200f);
            Check(w.Body(Ann).down, "being carried gives more time");
            w.rig.places[Ann] = w.rig.places[Bob] = HospitalPlaces.Hall(out _);
            w.rig.Pass(2f);
            Check(!w.Body(Ann).down && ann.bed >= 0 && !ann.Led, "at the hospital the nurses take over");

            w = new Ward(Ann, Bob);
            Fall(w, Ann);
            w.Medical.InCar = id => id == Ann;
            w.rig.Pass(220f);
            Check(w.Body(Ann).down, "riding in a car gives more time too");
            w.rig.Pass(600f);
            Check(!w.Body(Ann).down, "but not for ever");

            w = new Ward(Ann, Bob);
            w.Body(Bob).Add(w.Medical.Rules, BodyPart.LeftArm, InjuryKind.Break, 2);
            Fall(w, Ann);
            w.rig.places[Bob] = w.rig.places[Ann];
            w.Medical.PersonAct(w.rig.life.Player(Bob), "carry 1");
            Check(!w.rig.life.Player(Ann).Led, "nobody carries with a broken arm");

            // Leaving the game is no way out, and no way to die.
            w = new Ward(Ann);
            w.Body(Ann).Add(w.Medical.Rules, BodyPart.LeftLeg, InjuryKind.Break, 3);
            Fall(w, Ann);
            w.rig.life.Leave(Ann);
            w.rig.now = w.rig.now.AddMinutes(20);
            w.rig.life.Join(Ann);
            Check(!w.Body(Ann).down && w.Body(Ann).injuries.Count == 0, "somebody who leaves while badly hurt comes back healed after a while");
        }

        private static void InTheHospital()
        {
            string account = null;
            Ward w = new Ward(Ann);
            MedicalRules rules = w.Medical.Rules;
            account = w.rig.life.OpenAccount(1);
            w.Body(Ann).Add(rules, BodyPart.LeftLeg, InjuryKind.Break, 2);
            w.rig.desk = DeskKind.HospitalDesk;
            string said = w.rig.Choose(Ann, "hospital", "I need a doctor");
            LifePlayer ann = w.rig.life.Player(Ann);
            Check(ann.bed >= 0, "the reception gives a bed (" + said + ")");
            w.rig.Pass(20f);
            Check(w.Body(Ann).NeedsDoctor, "the doctor of the town takes some time");
            w.rig.Pass(rules.npc_serious_seconds);
            Check(!w.Body(Ann).NeedsDoctor && w.Body(Ann).injuries[0].treated, "but treats everything");
            long bill = 100000 - Economy.Wallets.Service.GetBank(account);
            long expected = rules.bill_visit_cents + Mathf.RoundToInt(rules.bill_serious_cents * (1f + rules.npc_extra_percent * 0.01f));
            Check(bill == expected, "the bill is " + bill + " cents from the bank, expected " + expected);
            w.rig.life.Leave(Ann);
            w.rig.now = w.rig.now.AddMinutes(12);
            w.rig.life.Join(Ann);
            Check(w.Body(Ann).injuries.Count == 0 && w.health[1] >= 100f, "somebody who logs out in the bed is cured when they come back");

            // Poor people are treated too.
            w = new Ward(Bob);
            LifeRig.Money(500, rules.bill_keep_cents + 300);
            w.Body(Bob).Add(rules, BodyPart.Chest, InjuryKind.Cut, 3);
            w.rig.desk = DeskKind.HospitalDesk;
            w.rig.Choose(Bob, "hospital", "I need a doctor");
            w.rig.Pass(rules.npc_serious_seconds + 5f);
            Check(!w.Body(Bob).NeedsDoctor && Economy.Wallets.Service.GetBank(w.rig.life.OpenAccount(2)) == rules.bill_keep_cents && Economy.Wallets.Service.GetCash(w.rig.life.OpenAccount(2)) == 500,
                "a bill never takes the last money of somebody");

            w = new Ward(Ann);
            w.rig.desk = DeskKind.Pharmacy;
            said = w.rig.Choose(Ann, "pharmacy", "irst aid kit");
            Check(w.rig.Count(Ann, Items.FirstAidKit) == 1, "the pharmacy sells first aid kits (" + said + ")");
        }

        private static float Treat(Ward w, float beside)
        {
            w.rig.Choose(Bob, "treat:p1", "Scan");
            w.rig.Choose(Bob, "treat:p1", "Left leg");
            w.Play(Bob, "treat:p1", beside);
            Injury leg = w.Body(Ann).Find(BodyPart.LeftLeg, InjuryKind.Break);
            return leg != null && leg.treated ? leg.left : -1f;
        }

        private static void Work()
        {
            Ward w = new Ward(Ann, Bob, Cor);
            MedicalRules rules = w.Medical.Rules;
            w.Body(Ann).Add(rules, BodyPart.LeftLeg, InjuryKind.Break, 2);
            w.rig.places[Bob] = w.rig.places[Ann];
            Check(w.rig.Read(Bob, "treat:p1").StartsWith("(closed)", StringComparison.Ordinal), "only doctors at work can treat");
            w.MakeDoctor(Bob);
            Check(w.Medical.DoctorsAtWork() == 1, "a doctor at work counts");
            float bad = Treat(w, 1f);
            Check(bad < 0f && w.Body(Ann).NeedsDoctor, "somebody who misses everything treats nothing");
            float weak = Treat(w, 0.15f);
            Ward other = new Ward(Ann, Bob);
            other.Body(Ann).Add(rules, BodyPart.LeftLeg, InjuryKind.Break, 2);
            other.rig.places[Bob] = other.rig.places[Ann];
            other.MakeDoctor(Bob);
            float perfect = Treat(other, 0f);
            Check(weak > 0f && perfect > 0f && perfect * 1.5f < weak, "skill matters: perfect work heals in " + perfect.ToString("0") + " seconds, weak work in " + weak.ToString("0"));
            string today = DutchTime.Day(other.rig.now);
            long pay = other.Medical.PayFor(2, Jobs.Doctor, today);
            Check(pay > rules.doctor_least_cents && pay < rules.doctor_most_cents, "good work pays more: " + pay + " cents for one treatment");
            for (int i = 0; i < 6; i++)
            {
                other.Body(Ann).Add(rules, BodyPart.LeftLeg, InjuryKind.Break, 2);
                Treat(other, 0f);
            }
            Check(other.Medical.PayFor(2, Jobs.Doctor, today) == rules.doctor_most_cents, "up to 200 a day");
            other.rig.places[Bob] = Town * 9f;
            Check(other.rig.Read(Bob, "treat:p1").StartsWith("(closed)", StringComparison.Ordinal), "not from far away");

            // With a player as doctor, the doctor of the town waits.
            w.Body(Ann).injuries.Clear();
            w.Body(Ann).Add(rules, BodyPart.Head, InjuryKind.Concussion, 2);
            w.rig.desk = DeskKind.HospitalDesk;
            w.rig.Choose(Ann, "hospital", "I need a doctor");
            w.rig.Pass(100f);
            Check(w.Body(Ann).NeedsDoctor, "a patient waits for the player who is a doctor");
            w.rig.Choose(Ann, "hospitalbed", "doctor of the town");
            w.rig.Pass(rules.npc_serious_seconds + 3f);
            Check(!w.Body(Ann).NeedsDoctor, "or chooses the doctor of the town");

            // Work when no player is hurt.
            TownPatient patient = w.Medical.NewTownPatient(false);
            Check(patient != null && patient.bed >= 0 && patient.body.NeedsDoctor, "somebody of the town lies in a bed");
            w.rig.places[Bob] = HospitalPlaces.BesideBed(patient.bed, out _);
            w.rig.Choose(Bob, "treat:t" + patient.id, "Scan");
            for (int i = 0; i < 8 && patient.body.NeedsDoctor; i++)
            {
                MenuPage page = w.rig.life.Open(Bob, "treat:t" + patient.id, out _);
                MenuRow row = page.rows.Find(r => r.act.StartsWith("injury ", StringComparison.Ordinal));
                w.rig.life.Choose(Bob, page.key, page.serial, row.act, string.Empty, out _);
                w.Play(Bob, "treat:t" + patient.id, 0f);
            }
            Check(!patient.body.NeedsDoctor && patient.goesAt > 0d, "and goes home after the treatment");
            w.rig.Pass(40f);
            Check(!System.Linq.Enumerable.Contains(w.Medical.TownPatients, patient), "the bed is free again");
        }

        private static void Staff()
        {
            Ward w = new Ward(Ann, Bob);
            MedicalRules rules = w.Medical.Rules;
            LifeRig rig = w.rig;
            rig.desk = DeskKind.HospitalDesk;
            Check(rig.Read(Ann, "hospital").Contains("Follow the course"), "the reception offers the course");
            rig.Choose(Ann, "hospital", "Follow the course");
            Check(!rig.Read(Ann, "hospital").Contains("Do the exam"), "the exam is later");
            rig.Pass(rules.course_minutes * 60f + 2f, 5f);
            rig.Choose(Ann, "hospital", "Do the exam");
            string failed = w.Play(Ann, "doctorexam", 0.8f);
            Check(!rig.life.HasJob(1, Jobs.Doctor) && rig.Read(Ann, "hospital").Contains("Do the exam"), "bad hands fail the exam (" + failed + ")");
            rig.Choose(Ann, "hospital", "Do the exam");
            string passed = w.Play(Ann, "doctorexam", 0.02f);
            rig.Choose(Ann, "hospital", "work here as a doctor");
            Check(rig.life.HasJob(1, Jobs.Doctor), "good hands pass and are hired while there is no chief (" + passed + ")");
            rig.desk = DeskKind.HospitalLocker;
            string start = rig.Choose(Ann, "hospitallocker", "Start work");
            Check(rig.life.Player(Ann).duty == Jobs.Doctor && w.Medical.DoctorsAtWork() == 1, "the locker room starts the work (" + start + ")");
            rig.Choose(Ann, "hospitallocker", "Stop work");
            Check(rig.life.Player(Ann).duty.Length == 0, "and stops it");

            rig.desk = DeskKind.HospitalDesk;
            Check(!rig.Read(Ann, "hospital").Contains("Become the chief"), "a new doctor cannot be chief at once");
            LifeChange change = new LifeChange();
            for (int i = 0; i < rules.chief_after_days; i++)
            {
                w.Medical.Paid(1, Jobs.Doctor, "2026-12-2" + i, change);
            }
            rig.Choose(Ann, "hospital", "Become the chief");
            Check(rig.life.HasJob(1, Jobs.Chief) && !rig.life.HasJob(1, Jobs.Doctor), "after some days of work they can");
            Check(w.Medical.PayFor(1, Jobs.Chief, string.Empty) == rules.chief_least_cents, "a new chief earns 500 a day");
            for (int i = 0; i < 40; i++)
            {
                w.Medical.Paid(1, Jobs.Chief, "2026-12-22", change);
            }
            Check(w.Medical.PayFor(1, Jobs.Chief, string.Empty) == rules.chief_most_cents, "one who stays long 850");

            rig.Choose(Bob, "hospital", "Follow the course");
            rig.Pass(rules.course_minutes * 60f + 2f, 5f);
            rig.Choose(Bob, "hospital", "Do the exam");
            w.Play(Bob, "doctorexam", 0f);
            rig.Choose(Bob, "hospital", "work here as a doctor");
            Check(!rig.life.HasJob(2, Jobs.Doctor), "with a chief, the chief decides");
            rig.desk = DeskKind.HospitalChief;
            Check(!rig.Read(Bob, "hospitalchief").Contains("Hire"), "nobody else hires");
            rig.Choose(Ann, "hospitalchief", "Hire");
            Check(rig.life.HasJob(2, Jobs.Doctor), "the chief hires");
            rig.Choose(Ann, "hospitalchief", "Let go");
            Check(!rig.life.HasJob(2, Jobs.Doctor), "and lets go");
            rig.now = rig.now.AddDays(rules.chief_absent_days + 2);
            rig.Pass(70f);
            Check(!rig.life.HasJob(1, Jobs.Chief) && rig.life.HasJob(1, Jobs.Doctor), "a chief who never comes makes room");
        }

        private static void Stored()
        {
            Ward w = new Ward(Ann, Bob);
            MedicalRules rules = w.Medical.Rules;
            w.Body(Ann).Add(rules, BodyPart.LeftLeg, InjuryKind.Break, 2);
            w.Body(Ann).Add(rules, BodyPart.Chest, InjuryKind.Cut, 3);
            w.rig.life.Leave(Ann);
            w.Body(Bob).Add(rules, BodyPart.LeftArm, InjuryKind.Bruise, 1);
            w.rig.Pass(70f);
            w.Body(Bob).injuries.Clear();
            w.rig.life.Leave(Bob);
            LifeRig next = new LifeRig(null, new StoreReplay(w.rig).data);
            next.Join(Ann, Bob);
            BodyState body = next.life.Medical.BodyOf(Ann);
            Injury cut = body.Find(BodyPart.Chest, InjuryKind.Cut);
            Check(body.injuries.Count == 2 && cut != null && cut.severity == 3 && cut.bleeding > 0, "injuries are still there after a restart of the server");
            Check(next.life.Medical.BodyOf(Bob).injuries.Count == 0, "what healed does not come back");
        }
    }
}
