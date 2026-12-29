using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical.EditorTools
{
    /// <summary>Asking, testing, medicine, operations, emergencies, the store and the desk of the chief. A doctor who follows the handbook does all of it through the pages.</summary>
    public static partial class SelfTestsMedical
    {
        /// <summary>Chooses the row with exactly this act, like a click on it.</summary>
        private static string Act(Ward w, ulong who, string key, string act, string typed = "")
        {
            MenuPage page = w.rig.life.Open(who, key, out string no);
            if (page == null)
            {
                return no;
            }
            // From another part of the chart: back to its first page.
            for (int i = 0; i < 3 && act.StartsWith("tab ", StringComparison.Ordinal) && !page.rows.Exists(r => r.act == act); i++)
            {
                MenuRow back = page.rows.Find(r => r.text == "Back");
                if (back == null)
                {
                    break;
                }
                w.rig.life.Choose(who, page.key, page.serial, back.act, string.Empty, out _);
                page = w.rig.life.Open(who, key, out no);
            }
            if (act == "tab " && !page.rows.Exists(r => r.act == act))
            {
                return null;
            }
            if (!page.rows.Exists(r => r.act == act))
            {
                return "(no row " + act + ")";
            }
            w.rig.life.Choose(who, page.key, page.serial, act, typed, out string answer);
            return answer;
        }

        private static void GoTo(Ward w, CareCase c, BedKind kind)
        {
            string key = "treat:" + c.who;
            Act(w, Bob, key, "tab move");
            Act(w, Bob, key, "move " + (int)kind);
            w.rig.Pass(w.Medical.Care.porter_seconds + 2f);
            int bed = c.IsPlayer ? w.rig.life.Player(w.rig.life.ClientOf(c.Id)).bed : System.Linq.Enumerable.First(w.Medical.TownPatients, t => "t" + t.id == c.who).bed;
            Check(bed >= 0 && HospitalPlaces.KindOf(bed) == kind, "a nurse brings " + c.name + " to " + kind);
            w.rig.places[Bob] = HospitalPlaces.BesideBed(bed, out _);
        }

        /// <summary>Plays an operation by the book. <paramref name="beside"/>: seconds beside the best moment.</summary>
        private static void Operate(Ward w, CareCase c, string id, float beside, List<string> tools = null)
        {
            string key = "treat:" + c.who;
            Act(w, Bob, key, "tab ");
            Act(w, Bob, key, "tab op");
            string said = Act(w, Bob, key, "op " + id);
            Check(c.run != null, "the operation starts: " + id + " (" + said + ")");
            for (int i = 0; i < 400 && c.run != null && !c.Arrest; i++)
            {
                OperationRun r = c.run;
                if (r.game != null)
                {
                    w.Play(Bob, key, beside);
                    continue;
                }
                if (r.phase == RunPhase.Tool)
                {
                    tools?.Add(r.steps[r.step].tool);
                }
                bool sleep = r.phase == RunPhase.Sleep || r.phase == RunPhase.Awake;
                w.rig.clock += 1d;
                Act(w, Bob, key, "pick " + (sleep ? MedicineBook.Find(MedicineBook.Sleep).Right(c.kilos) : r.right));
            }
            Check(c.run == null, "the operation comes to an end: " + id);
        }

        /// <summary>Everything that the handbook says, in its order.</summary>
        private static void Cure(Ward w, CareCase c, float beside)
        {
            string key = "treat:" + c.who;
            foreach (Problem p in new List<Problem>(c.problems))
            {
                if (p.solved)
                {
                    continue;
                }
                Act(w, Bob, key, "tab what");
                Act(w, Bob, key, "tab what " + (int)p.condition.group);
                Act(w, Bob, key, "is " + p.condition.id);
                foreach (string step in p.condition.plan)
                {
                    string id = step.Substring(step.IndexOf(':') + 1);
                    Act(w, Bob, key, "tab ");
                    if (step.StartsWith("med:", StringComparison.Ordinal))
                    {
                        Medicine m = MedicineBook.Find(id);
                        if (m.allergy != null && m.allergy == c.allergy)
                        {
                            m = Array.Find(MedicineBook.All, o => Array.IndexOf(o.insteadOf, id) >= 0 && o.allergy == null && Array.IndexOf(o.avoid, p.condition.id) < 0);
                        }
                        Act(w, Bob, key, "tab med");
                        Act(w, Bob, key, "tab med " + m.id);
                        Act(w, Bob, key, "med " + m.id + " " + m.Right(c.kilos));
                    }
                    else if (step.StartsWith("op:", StringComparison.Ordinal))
                    {
                        GoTo(w, c, BedKind.Surgery);
                        Operate(w, c, id, beside);
                    }
                    else if (id == ProcedureBook.Blood)
                    {
                        Act(w, Bob, key, "tab do");
                        Act(w, Bob, key, "tab blood");
                        Act(w, Bob, key, "bag " + c.group);
                    }
                    else
                    {
                        if (ProcedureBook.Find(id).room.HasValue)
                        {
                            GoTo(w, c, ProcedureBook.Find(id).room.Value);
                        }
                        Act(w, Bob, key, "tab do");
                        Act(w, Bob, key, "do " + id);
                        w.Play(Bob, key, beside);
                    }
                }
            }
        }

        /// <summary>A ward where nothing happens by chance, with Bob as its doctor.</summary>
        private static Ward Calm(params ulong[] who)
        {
            Ward w = new Ward(who);
            CareRules care = w.Medical.Care;
            care.emergency_percent = 0f;
            care.trouble_percent = 0f;
            care.trouble_bad_percent = 0f;
            care.side_effects = 0.1f;
            w.Medical.Rules.town_patient_minutes = 0f;
            w.MakeDoctor(Bob);
            return w;
        }

        private static CareCase Patient(Ward w, string condition, out TownPatient t)
        {
            t = w.Medical.NewTownPatient(false);
            CareCase c = w.Medical.CaseOf("t" + t.id);
            c.problems.Clear();
            c.problems.Add(new Problem { condition = ConditionBook.Find(condition) });
            c.allergy = null;
            w.rig.places[Bob] = HospitalPlaces.BesideBed(t.bed, out _);
            return c;
        }

        private static void CareTests()
        {
            Books();
            Chart();
            WholeBook();
            Doses();
            Hearts();
            Knives();
            PlayersToo();
            Ambulance();
            Shelves();
            Office();
        }

        private static void Books()
        {
            bool plans = true, words = true, avoid = true, tools = true, supplies = true;
            foreach (Condition c in ConditionBook.All)
            {
                words &= c.about != null && c.tell != null && c.main != null && c.start != null && c.pain != null && c.more != null;
                foreach (string act in c.plan)
                {
                    string id = act.Substring(act.IndexOf(':') + 1);
                    plans &= act.StartsWith("med:", StringComparison.Ordinal) ? MedicineBook.Find(id) != null : act.StartsWith("op:", StringComparison.Ordinal) ? OperationBook.Find(id) != null : ProcedureBook.Find(id) != null;
                    avoid &= !act.StartsWith("med:", StringComparison.Ordinal) || Array.IndexOf(MedicineBook.Find(id).avoid, c.id) < 0;
                }
            }
            foreach (Medicine m in MedicineBook.All)
            {
                avoid &= Array.TrueForAll(m.avoid, a => ConditionBook.Find(a) != null) && Array.TrueForAll(m.insteadOf, a => MedicineBook.Find(a) != null);
                supplies &= SupplyBook.Find(m.id) != null && m.Right(70f) < m.doses.Length - 1 && m.Right(103f) < m.doses.Length - 1;
            }
            foreach (Procedure p in ProcedureBook.All)
            {
                supplies &= Array.TrueForAll(p.uses, u => SupplyBook.Find(u) != null);
            }
            int least = 100;
            foreach (Operation o in OperationBook.All)
            {
                supplies &= Array.TrueForAll(o.uses, u => SupplyBook.Find(u) != null);
                List<OpStep> steps = OperationBook.StepsOf(o);
                tools &= steps.TrueForAll(s => s == OperationBook.Swabs || Array.IndexOf(OperationBook.Tools, s.tool) >= 0);
                least = o.sleep ? Mathf.Min(least, steps.Count) : least;
            }
            Check(plans && words && avoid, "every illness has words and a plan that exists, and no plan does harm (" + ConditionBook.All.Count + " conditions)");
            Check(tools && supplies && least >= 13, "every tool and supply exists, and an operation under sleep has at least " + least + " steps");
            foreach (InjuryKind kind in Enum.GetValues(typeof(InjuryKind)))
            {
                for (int i = 0; i < BodyState.Parts * 3; i++)
                {
                    plans &= ConditionBook.Of(new Injury { part = (BodyPart)(i / 3), kind = kind, severity = i % 3 + 1 }) != null;
                }
            }
            foreach (Sickness s in Enum.GetValues(typeof(Sickness)))
            {
                plans &= s == Medical.Sickness.None || ConditionBook.Of(s) != null;
            }
            Check(plans, "every injury and sickness of a player is in the book");
        }

        private static void Chart()
        {
            Ward w = Calm(Ann, Bob);
            CareCase c = Patient(w, "appendix", out TownPatient t);
            string key = "treat:" + c.who;
            Act(w, Bob, key, "tab ask");
            Act(w, Bob, key, "ask 2");
            Check(w.rig.Read(Bob, key).Contains("low on the right"), "a patient tells where it hurts");
            Act(w, Bob, key, "tab look");
            Act(w, Bob, key, "look 2");
            Act(w, Bob, key, "look 3");
            string looks = w.rig.Read(Bob, key);
            Check(looks.Contains("when you let go") && looks.Contains("Heart and lungs sound normal"), "examining finds something, or says that it is normal");
            Act(w, Bob, key, "tab test");
            Act(w, Bob, key, "test 2");
            Check(w.rig.Read(Bob, key).Contains("ready in"), "a blood test takes a moment");
            w.rig.Pass(w.Medical.Care.blood_seconds + 1f);
            Check(w.rig.Read(Bob, key).Contains("white blood cells"), "and then it says something");
            string no = Act(w, Bob, key, "test 1");
            Check(!c.tests.ContainsKey(MedTest.Scan) && no.Contains("scan room"), "a scan is only made in the scan room");
            GoTo(w, c, BedKind.Scanner);
            Act(w, Bob, key, "tab test");
            Act(w, Bob, key, "test 1");
            w.rig.Pass(w.Medical.Care.scan_seconds + 1f);
            Check(w.rig.Read(Bob, key).Contains("thick and swollen"), "there it shows the appendix");
            Act(w, Bob, key, "tab ");
            Act(w, Bob, key, "monitor");
            MenuPage page = w.rig.life.Open(Bob, key, out _);
            Check(page.monitor.on && page.monitor.pulse > 80 && page.refresh > 0f, "the monitor shows a pulse of " + page.monitor.pulse);
            Act(w, Bob, key, "book");
            Check(w.rig.Read(Bob, "handbook:is.appendix").Contains("take out the appendix") && w.rig.Read(Bob, "handbook:op.appendix").Contains("1. Breathing tube") && w.rig.Read(Bob, "handbook:med.morphine").Contains("Never with"),
                "the handbook has the illness, the operation and the medicine");
        }

        private static void WholeBook()
        {
            int treated = 0;
            string wrong = string.Empty;
            foreach (Condition k in ConditionBook.All)
            {
                Ward w = Calm(Ann, Bob);
                CareCase c = Patient(w, k.id, out TownPatient t);
                Cure(w, c, 0f);
                bool good = c.closed && t.goesAt > 0d && c.mistakes.Count == 0;
                treated += good ? 1 : 0;
                wrong += good ? string.Empty : " " + k.id + "(" + string.Join("/", c.mistakes) + ")";
            }
            Check(treated == ConditionBook.All.Count, "a doctor who follows the handbook cures all " + ConditionBook.All.Count + " conditions without a mistake" + wrong);
        }

        private static void Doses()
        {
            Ward w = Calm(Ann, Bob);
            CareCase c = Patient(w, "tonsils", out _);
            string key = "treat:" + c.who;
            Medicine m = MedicineBook.Find("amoxicillin");
            c.allergy = MedicineBook.Penicillin;
            Act(w, Bob, key, "tab med");
            Act(w, Bob, key, "tab med amoxicillin");
            string said = Act(w, Bob, key, "med amoxicillin " + m.Right(c.kilos));
            Check(c.emergency != null && c.mistakes.Count == 1, "an allergy is an emergency and a mistake (" + said + ")");
            Act(w, Bob, key, "tab med");
            Act(w, Bob, key, "tab med adrenaline");
            said = Act(w, Bob, key, "med adrenaline 1");
            Check(c.emergency == null, "adrenaline solves it (" + said + ")");

            c = Patient(w, "break", out _);
            key = "treat:" + c.who;
            float before = c.strength;
            Act(w, Bob, key, "tab med");
            Act(w, Bob, key, "tab med morphine");
            Act(w, Bob, key, "med morphine 4");
            Check(c.strength < before && c.emergency != null, "far too much morphine stops the breath");
            w.rig.Pass(w.Medical.Care.emergency_seconds + 2f);
            Check(c.emergency == null && c.strength < before - 30f, "and nobody who helps makes it much worse");

            c = Patient(w, "ulcer", out _);
            key = "treat:" + c.who;
            Act(w, Bob, key, "tab med");
            Act(w, Bob, key, "tab med ibuprofen");
            Act(w, Bob, key, "med ibuprofen 1");
            Check(c.mistakes.Count == 1, "ibuprofen for a bleeding stomach is a mistake");
        }

        private static void Hearts()
        {
            Ward w = Calm(Ann, Bob);
            CareCase c = Patient(w, "inner_bleed", out TownPatient t);
            string key = "treat:" + c.who;
            w.rig.life.Open(Bob, key, out _);
            int seconds = 0;
            while (!c.Arrest && seconds++ < 1200)
            {
                w.rig.life.Player(Bob).idle = 0f;
                w.rig.Pass(1f);
            }
            Check(c.Arrest && seconds > 120, "without treatment a dangerous bleeding stops the heart after " + seconds + " seconds");
            c.shockable = true;
            Act(w, Bob, key, "shock");
            Check(c.Arrest, "a shock without blood in the heart does nothing");
            for (int i = 0; i < 3 && c.revived < 60f && c.Arrest; i++)
            {
                Act(w, Bob, key, "cpr");
                w.Play(Bob, key, 0f);
            }
            Act(w, Bob, key, "shock");
            Check(!c.Arrest && c.strength > 20f, "pushing and then a shock brings the heart back");
            c.strength = 0.01f;
            w.rig.Pass(2f);
            c.shockable = false;
            Act(w, Bob, key, "cpr");
            w.Play(Bob, key, 0f);
            Act(w, Bob, key, "cpr");
            w.Play(Bob, key, 0f);
            Act(w, Bob, key, "adrenaline");
            Check(!c.Arrest, "a flat line needs adrenaline");
            c.strength = 0.01f;
            w.rig.Pass(w.Medical.Care.arrest_seconds + 5f);
            Check(!System.Linq.Enumerable.Contains(w.Medical.TownPatients, t), "somebody of the town whose heart is not brought back dies");
            MakeChief(w, Ann);
            w.rig.desk = DeskKind.HospitalChief;
            Check(w.rig.Read(Ann, "hospitalchief:files").Contains("died"), "and that is in the files of the chief");
        }

        private static void Knives()
        {
            Ward w = Calm(Ann, Bob);
            CareCase c = Patient(w, "appendix", out _);
            string key = "treat:" + c.who;
            GoTo(w, c, BedKind.Surgery);
            Act(w, Bob, key, "tab op");
            Check(!w.rig.Read(Bob, key).Contains("Take out the appendix"), "nobody operates without a diagnosis");
            c.diagnoses.Add("appendix");
            List<string> tools = new List<string>();
            Operate(w, c, "appendix", 0f, tools);
            Check(tools.Count >= 14 && tools[0] == "Breathing tube" && tools[tools.Count - 1] == "Wound dressing", "an operation goes through " + tools.Count + " tools, from the breathing tube to the dressing");

            c = Patient(w, "appendix", out _);
            c.diagnoses.Add("appendix");
            GoTo(w, c, BedKind.Surgery);
            key = "treat:" + c.who;
            Act(w, Bob, key, "tab op");
            Act(w, Bob, key, "op appendix");
            Act(w, Bob, key, "pick " + (c.run.right + 1) % 3);
            Check(c.run.phase == RunPhase.Wristband && c.run.mistakes == 1, "the wrong patient is stopped by the nurse");
            Act(w, Bob, key, "pick " + c.run.right);
            w.Play(Bob, key, 0f);
            Act(w, Bob, key, "pick 0");
            w.rig.Pass(w.Medical.Care.sleep_seconds * 0.4f);
            w.rig.life.Open(Bob, key, out _);
            Check(c.run.phase == RunPhase.Awake, "with too little sleep medicine they wake up in the middle of it");
            Act(w, Bob, key, "pick " + MedicineBook.Find(MedicineBook.Sleep).Right(c.kilos));
            Check(c.run.phase == RunPhase.Tool, "and with more it goes on");
            int mistakes = c.run.mistakes;
            Act(w, Bob, key, "pick " + (c.run.right + 1) % 6);
            Check(c.run.mistakes == mistakes + 1 && c.run.phase == RunPhase.Tool, "a wrong tool is a mistake, and the step stays");
            w.Medical.Care.trouble_bad_percent = 100f;
            Act(w, Bob, key, "pick " + c.run.right);
            w.Play(Bob, key, 1.2f);
            Check(c.run.phase == RunPhase.Trouble, "shaky hands make trouble");

            w = Calm(Ann, Bob);
            c = Patient(w, "panic", out _);
            c.diagnoses.Add("gallstones");
            GoTo(w, c, BedKind.Surgery);
            Operate(w, c, "gall", 0f);
            Check(c.mistakes.Count > 0 && c.strength < 70f, "a wrong operation is a big mistake");
        }

        private static void PlayersToo()
        {
            Ward w = Calm(Ann, Bob);
            MedicalRules rules = w.Medical.Rules;
            BodyState body = w.Body(Ann);
            body.Add(rules, BodyPart.LeftLeg, InjuryKind.Break, 3);
            w.rig.desk = DeskKind.HospitalDesk;
            w.rig.Choose(Ann, "hospital", "I need a doctor");
            LifePlayer ann = w.rig.life.Player(Ann);
            w.rig.places[Bob] = HospitalPlaces.BesideBed(ann.bed, out _);
            CareCase c = w.Medical.CaseOf("p1");
            c.allergy = null;
            Cure(w, c, 0f);
            Check(body.injuries.Count == 1 && body.injuries[0].treated && body.injuries[0].left < rules.heal_grave_minutes * 60f * 0.7f, "a player is operated in the same way, and good work heals fast (" + body.injuries[0].left.ToString("0") + " seconds)");
            w.rig.Pass(30f);
            Check(ann.bed >= 0 && HospitalPlaces.KindOf(ann.bed) == BedKind.Recovery, "afterwards they lie in recovery, and the operating room is free");

            Ward other = Calm(Ann, Bob);
            other.Body(Ann).Add(rules, BodyPart.Head, InjuryKind.Concussion, 3);
            other.rig.desk = DeskKind.HospitalDesk;
            other.rig.Choose(Ann, "hospital", "I need a doctor");
            other.rig.places[Bob] = HospitalPlaces.BesideBed(other.rig.life.Player(Ann).bed, out _);
            CareCase bad = other.Medical.CaseOf("p1");
            other.rig.life.Open(Bob, "treat:p1", out _);
            bad.strength = 0.001f;
            other.rig.Pass(other.Medical.Care.arrest_seconds + 5f);
            Check(!bad.Arrest && other.rig.life.Player(Ann).bed >= 0 && bad.heal > 1.3f && bad.cents > 0, "a player never dies: longer healing (x" + bad.heal.ToString("0.0") + ") and a higher bill");
        }

        private static void Ambulance()
        {
            Ward w = Calm(Ann, Bob);
            TownPatient t = w.Medical.NewTownPatient(true);
            Check(t != null, "somebody falls in the street, or in a bed when the town is not there");
            w.Medical.Rules.flu_percent = 100f;
            w.Medical.InRain = id => id == Ann;
            w.rig.Pass(w.Medical.Rules.rain_minutes * 60f + 5f, 1f);
            Check(w.Body(Ann).sickness == Medical.Sickness.Flu, "cold rain can give the flu");
            w.Medical.Rules.flu_minutes = 100f;
            w.Body(Ann).sickLeft = 9999f;
            w.rig.Pass(w.Medical.Rules.rain_minutes * 60f + 5f, 1f);
            Check(w.Body(Ann).sickness == Medical.Sickness.Pneumonia, "staying in the rain with it gives pneumonia");
        }

        internal static void MakeChief(Ward w, ulong who)
        {
            w.rig.life.PutInJob(w.rig.owners[who], Jobs.Find(Jobs.Chief));
            LifeChange change = new LifeChange();
            w.Medical.Paid(w.rig.owners[who], Jobs.Chief, DutchTime.Day(w.rig.now), change);
        }

        private static void Shelves()
        {
            Ward w = Calm(Ann, Bob);
            LifeRig rig = w.rig;
            CareRules care = w.Medical.Care;
            rig.Pass(6f);
            Check(w.Medical.StockOf("plaster") == SupplyBook.Find("plaster").full && w.Medical.HospitalCents == care.start_cents + care.budget_day_cents, "the store starts full, with money");
            CareCase c = Patient(w, "cut", out _);
            Cure(w, c, 0f);
            Check(w.Medical.StockOf("stitches") == SupplyBook.Find("stitches").full - 1 && w.Medical.StockOf("tetanus") == SupplyBook.Find("tetanus").full - 1, "a treatment uses things up");
            Check(w.Medical.HospitalCents == care.start_cents + care.budget_day_cents + care.town_patient_cents, "the town pays for its people");

            // With a chief who works nobody else fills the store.
            MakeChief(w, Ann);
            for (int i = 0; i < SupplyBook.Find("stitches").full + 2; i++)
            {
                c = Patient(w, "cut", out TownPatient t);
                Act(w, Bob, "treat:" + c.who, "tab do");
                string said = Act(w, Bob, "treat:" + c.who, "do stitch");
                if (w.Medical.StockOf("stitches") == 0 && said != null && said.Contains("no needles"))
                {
                    break;
                }
                w.rig.Pass(1f);
                t.goesAt = 1d;
                w.rig.Pass(2f);
            }
            Check(w.Medical.StockOf("stitches") == 0, "without stock the treatment is not possible");
            rig.Pass(care.town_restock_minutes * 60f + 10f, 5f);
            Check(w.Medical.StockOf("stitches") == 0, "with a chief at work the town does not order");
            rig.desk = DeskKind.HospitalChief;
            long before = w.Medical.HospitalCents;
            Act(w, Ann, "hospitalstore:stitches", "order 20 0");
            Check(w.Medical.HospitalCents == before - 20 * SupplyBook.Find("stitches").cents, "an order is paid from the money of the hospital");
            Check(Act(w, Bob, "hospitalstore:stitches", "order 20 0") == "(no row order 20 0)", "a doctor without that right cannot order");
            LifeRig next = new LifeRig(null, new CityGame.Companies.EditorTools.StoreReplay(rig).data) { now = rig.now.AddMinutes(care.delivery_minutes + 1f) };
            next.Join(Bob);
            next.Pass(6f);
            Check(next.life.Medical.StockOf("stitches") == 20, "an hour later it is there, also when the server stood still");
            Act(w, Ann, "hospitalstore:stitches", "order 5 1");
            rig.now = rig.now.AddMinutes(care.fast_delivery_minutes + 1f);
            rig.Pass(6f);
            Check(w.Medical.StockOf("stitches") == 5, "an emergency delivery is there in minutes");

            // A poor hospital.
            int kit = w.Medical.Priced(1000);
            care.budget_day_cents = care.budget_normal_cents / 2;
            Check(kit == 1000 && w.Medical.Priced(1000) == 1500, "with half the budget the bills are half as much more");
            Act(w, Ann, "hospitalstore:plaster", "order 20 1");
            Act(w, Ann, "hospitalstore:film", "order 20 1");
            int film = w.Medical.StockOf("film");
            rig.now = rig.now.AddMinutes(care.fast_delivery_minutes + 1f);
            rig.Pass(6f);
            Check(w.Medical.StockOf("film") == film + 14, "and less comes in for an order: " + (w.Medical.StockOf("film") - film) + " of 20");

            // Without a chief nobody gets stuck.
            rig.life.QuitJob(1, Jobs.Chief);
            Set(w, "stitches", 0);
            rig.Pass(care.town_restock_minutes * 60f + 60f, 5f);
            Check(w.Medical.StockOf("stitches") > 10, "without a chief the town fills the store");
        }

        private static void Set(Ward w, string item, int amount)
        {
            System.Reflection.FieldInfo field = typeof(MedicalWorld).GetField("stock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            ((Dictionary<string, int>)field.GetValue(w.Medical))[item] = amount;
        }

        private static void Office()
        {
            Ward w = Calm(Ann, Bob, Cor);
            LifeRig rig = w.rig;
            MakeChief(w, Ann);
            rig.desk = DeskKind.HospitalChief;
            string card = "hospitalchief:doctor.2";
            Act(w, Ann, card, "right 1");
            CareCase c = Patient(w, "appendix", out _);
            c.diagnoses.Add("appendix");
            GoTo(w, c, BedKind.Surgery);
            Act(w, Bob, "treat:" + c.who, "tab op");
            string no = Act(w, Bob, "treat:" + c.who, "op appendix");
            Check(c.run == null && no.Contains("leave"), "the chief decides who may operate");
            Act(w, Ann, card, "right 1");
            Act(w, Bob, "treat:" + c.who, "tab op");
            Act(w, Bob, "treat:" + c.who, "op appendix");
            Check(c.run != null, "and can give it back");

            rig.life.PutInJob(3, Jobs.Find(Jobs.Doctor));
            rig.told.Clear();
            Act(w, Ann, "hospitalchief", "pageall");
            Check(rig.told.Exists(s => s.StartsWith("103", StringComparison.Ordinal) && s.Contains("Pager")) && !rig.told.Exists(s => s.StartsWith("102", StringComparison.Ordinal) && s.Contains("Pager")), "the pager finds doctors who are not at work, and only them");
            int day = ((int)DutchTime.FromUtc(rig.now).DayOfWeek + 6) % 7;
            Act(w, Ann, "hospitalchief:doctor.3", "shift " + day);
            Check(rig.Read(Ann, "hospitalchief:doctor.3").Contains("morning (8 to 16)"), "the duty roster can be set for every day");
            rig.told.Clear();
            rig.Pass(35f);
            Check(rig.told.Exists(s => s.Contains("Duty roster")), "somebody with a shift now is told");

            long before = w.Medical.HospitalCents;
            string sent = Act(w, Ann, "hospitalchief:ask", "typed ask", "250 for new plates");
            Check(rig.Read(Ann, "hospitalchief:ask").Contains("new plates") && w.Medical.HospitalCents == before, "the chief asks the town for money (" + sent + ")");
            w.Medical.Admin("test", MedicalWorld.BudgetCommand, new List<string> { "yes", "1" });
            Check(w.Medical.HospitalCents == before + 25000, "and the hospital gets it when the town says yes");
            w.Medical.Admin("test", MedicalWorld.BudgetCommand, new List<string> { "yes", "1" });
            Check(w.Medical.HospitalCents == before + 25000, "once");
            Check(rig.Read(Ann, "hospitalchief:money").Contains("extra"), "it is in the books");
            Check(Act(w, Bob, "hospitalchief:doctor.3", "right 1").Contains("no row"), "a doctor changes nothing at the desk of the chief");
        }
    }
}
