using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>The chart of a patient on the screen of a doctor: asking, examining, testing, and writing down what it is.</summary>
    public sealed partial class MedicalWorld
    {
        /// <summary>The window asks for the page again after this many seconds, so the numbers and an alarm come by themselves.</summary>
        private const float RefreshSeconds = 3f;

        private static readonly string[] Asks = { "What is wrong?", "When did it start?", "Where does it hurt?", "Is there anything else?" };
        private static readonly string[] Looks = { "Look at the skin", "Feel the arms and legs", "Feel the belly", "Listen to the chest", "Check the head, eyes and speech" };
        private static readonly string[] Normal = { "The skin looks healthy.", "Arms and legs are fine.", "The belly is soft and does not hurt.", "Heart and lungs sound normal.", "Awake and clear. The eyes react well." };
        private static readonly string[] TestNames = { "X-ray", "Scan", "Blood test", "Heart film (ECG)", "Echo" };
        private static readonly string[] Clean = { "Nothing is broken and the lungs are clear.", "Nothing strange on the scan.", "All numbers are normal.", "A normal, regular line.", "Everything looks normal." };

        private MenuPage TreatPage(LifePlayer doctor, string who)
        {
            CareCase c = CaseOf(who);
            Treatment t = TreatmentOf(doctor, who);
            c.seen = true;
            MenuPage page = new MenuPage { title = c.name, refresh = RefreshSeconds };
            if (c.monitor)
            {
                page.monitor = Screen(c);
            }
            if (t.game != null)
            {
                HandsPage(c, t, page);
                return page;
            }
            if (c.Arrest)
            {
                ArrestPage(c, page);
                return page;
            }
            if (c.run != null)
            {
                OperationPage(c, page);
                return page;
            }
            if (c.emergency != null)
            {
                page.text = "ALARM: " + c.emergency.see + " " + Mathf.Max(0, Mathf.CeilToInt((float)(c.emergency.until - life.Clock()))) + " seconds. ";
            }
            string tab = t.tab.Split(' ')[0];
            switch (tab)
            {
                case "ask": AskTab(c, page); break;
                case "look": LookTab(c, page); break;
                case "test": TestTab(c, page); break;
                case "what": WhatTab(c, page, t.tab); break;
                case "med": MedicineTab(c, page, t.tab); break;
                case "do": HandsTab(c, page); break;
                case "blood": BloodTab(c, page); break;
                case "op": OperationsTab(c, page); break;
                case "move": MoveTab(c, page); break;
                case "file": FileTab(c, page); break;
                default: FirstTab(c, who, page); return page;
            }
            return page.Button("Back", tab == "what" && t.tab.Length > 4 ? "tab what" : tab == "med" && t.tab.Length > 3 ? "tab med" : tab == "blood" ? "tab do" : "tab ");
        }

        private MonitorView Screen(CareCase c)
        {
            Vitals v = c.Measure(life.Clock());
            return new MonitorView { on = true, pulse = v.pulse, high = v.high, low = v.low, oxygen = v.oxygen, breath = v.breath, heat = v.heat, rhythm = v.rhythm, alarm = c.Arrest || c.emergency != null || c.strength < 30f };
        }

        private void FirstTab(CareCase c, string who, MenuPage page)
        {
            BodyState body = c.IsPlayer ? Of(c.Id).body : null;
            bool down = body != null && body.down;
            page.text += c.age + " years, " + Mathf.RoundToInt(c.kilos) + " kilos. " + (c.allergyAsked ? c.allergy != null ? "ALLERGIC to " + c.allergy + "." : "No allergies." : "Allergies: not asked yet.")
                + (c.closed ? " Everything is treated. The rest is time and sleep." : c.diagnoses.Count > 0 ? " Your diagnosis: " + NamesOf(c.diagnoses) + "." : " No diagnosis yet.")
                + (c.movingTo >= 0 ? " The bed is on its way to " + BedName(c.movingTo) + "." : string.Empty);
            if (c.examined.Contains(Exam.Skin))
            {
                page.scan = BodyPicture(c, body);
            }
            if (body != null && body.Bleeding > 0)
            {
                page.Button("Stop the bleeding first: press gauze on it", "press");
            }
            if (down && body.Bleeding == 0)
            {
                page.Button("Bring them round", "wake");
            }
            if (!c.closed)
            {
                page.Button("Ask questions", "tab ask");
                page.Button("Examine them", "tab look");
                page.Button("Tests: X-ray, scan, blood, heart film, echo", "tab test");
                page.Button(c.diagnoses.Count > 0 ? "Change the diagnosis" : "Write down the diagnosis", "tab what");
            }
            page.Button("Give medicine", "tab med");
            page.Button("Treat with your hands: oxygen, drip, stitches, plaster ...", "tab do");
            if (!c.monitor)
            {
                page.Button("Connect the monitor", "monitor");
            }
            int bed = BedOf(c);
            if (bed >= 0)
            {
                if (HospitalPlaces.KindOf(bed) == BedKind.Surgery && !c.closed)
                {
                    page.Button("Operate", "tab op");
                }
                page.Button("Bring them to another room", "tab move");
            }
            else if (!c.IsPlayer && !c.closed)
            {
                page.Button("Put them in the ambulance (it has to stand close by)", "ride");
            }
            if (c.IsPlayer)
            {
                life.Drugs.DoctorRows(c.Id, page);
            }
            page.Button("Read the notes of today", "tab file");
            page.Button("Handbook", "book");
        }

        private static int[] BodyPicture(CareCase c, BodyState body)
        {
            int[] picture = new int[BodyState.Parts];
            for (int i = 0; body != null && i < body.injuries.Count; i++)
            {
                int part = (int)body.injuries[i].part;
                picture[part] = body.injuries[i].treated ? picture[part] : Mathf.Max(picture[part], body.injuries[i].severity);
            }
            for (int i = 0; body == null && i < c.problems.Count; i++)
            {
                Condition k = c.problems[i].condition;
                if (k.part.HasValue && !c.problems[i].solved)
                {
                    picture[(int)k.part.Value] = Mathf.Clamp(k.danger + 1, 1, 3);
                }
            }
            return picture;
        }

        private static string NamesOf(List<string> ids)
        {
            string all = string.Empty;
            for (int i = 0; i < ids.Count; i++)
            {
                all += (i > 0 ? ", " : string.Empty) + ConditionBook.Find(ids[i]).name.ToLowerInvariant();
            }
            return all;
        }

        /// <summary>The words for all problems together; <paramref name="normal"/> when none of them shows anything.</summary>
        private static string Together(CareCase c, Func<Condition, string> of, string normal)
        {
            string all = string.Empty;
            for (int i = 0; i < c.problems.Count; i++)
            {
                string one = c.problems[i].solved ? null : of(c.problems[i].condition);
                if (one != null && !all.Contains(one))
                {
                    all += (all.Length > 0 ? " " : string.Empty) + one;
                }
            }
            return all.Length > 0 ? all : normal;
        }

        private static void AskTab(CareCase c, MenuPage page)
        {
            page.text += "What do you ask?";
            for (int i = 0; i < Asks.Length; i++)
            {
                Question q = (Question)i;
                if (c.asked.Contains(q))
                {
                    page.Line(Asks[i] + "  " + Together(c, k => k.Says(q), "\"I am fine.\""));
                }
                else
                {
                    page.Button(Asks[i], "ask " + i);
                }
            }
            if (c.allergyAsked)
            {
                page.Line("Are you allergic to a medicine?  " + (c.allergy != null ? "\"Yes, to " + c.allergy + ".\"" : "\"No.\""));
            }
            else
            {
                page.Button("Are you allergic to a medicine?", "ask 9");
            }
        }

        private static void LookTab(CareCase c, MenuPage page)
        {
            page.text += "With your hands, your ears and a small light.";
            for (int i = 0; i < Looks.Length; i++)
            {
                Exam e = (Exam)i;
                if (c.examined.Contains(e))
                {
                    page.Line(Looks[i] + ":  " + Together(c, k => k.Finds(e), Normal[i]));
                }
                else
                {
                    page.Button(Looks[i], "look " + i);
                }
            }
        }

        private void TestTab(CareCase c, MenuPage page)
        {
            page.text += "A test tells you what your hands cannot. Results can take a moment.";
            double now = life.Clock();
            for (int i = 0; i < TestNames.Length; i++)
            {
                MedTest test = (MedTest)i;
                if (!c.tests.TryGetValue(test, out double ready))
                {
                    page.Button(TestNames[i] + (test == MedTest.XRay && !InRoom(c, BedKind.XRay) ? " (in the X-ray room)" : test == MedTest.Scan && !InRoom(c, BedKind.Scanner) ? " (in the scan room)" : string.Empty), "test " + i);
                }
                else if (now < ready)
                {
                    page.Line(TestNames[i] + ":  ready in " + Mathf.CeilToInt((float)(ready - now)) + " seconds.");
                }
                else
                {
                    page.Line(TestNames[i] + ":  " + Together(c, k => k.Shows(test), Clean[i]) + (test == MedTest.Blood ? " Blood group " + c.group + "." : string.Empty));
                }
            }
        }

        private void WhatTab(CareCase c, MenuPage page, string tab)
        {
            if (tab.Length <= 5 || !int.TryParse(tab.Substring(5), out int group))
            {
                page.text += "Where do you look for it? You can write down more than one, and change your mind.";
                for (int i = 0; i < c.diagnoses.Count; i++)
                {
                    page.Button("Cross out: " + ConditionBook.Find(c.diagnoses[i]).name, "not " + c.diagnoses[i]);
                }
                for (int g = 0; g <= (int)CareGroup.General; g++)
                {
                    page.Button(ConditionBook.GroupName((CareGroup)g), "tab what " + g);
                }
                return;
            }
            page.text += ConditionBook.GroupName((CareGroup)group) + ": what is it?";
            for (int i = 0; i < ConditionBook.All.Count; i++)
            {
                Condition k = ConditionBook.All[i];
                if ((int)k.group == group && !c.diagnoses.Contains(k.id))
                {
                    page.Button(k.name, "is " + k.id);
                }
            }
        }

        private static void FileTab(CareCase c, MenuPage page)
        {
            page.text = c.log.Count == 0 ? "Nothing was written down yet." : "Written down so far:";
            for (int i = 0; i < c.log.Count; i++)
            {
                page.Line(c.log[i]);
            }
        }

        private void MoveTab(CareCase c, MenuPage page)
        {
            BedKind here = HospitalPlaces.KindOf(Mathf.Max(0, BedOf(c)));
            page.text += "A nurse pushes the bed. The lift takes care of the floors.";
            Room(page, here, BedKind.XRay, "To the X-ray room (ground floor)");
            Room(page, here, BedKind.Scanner, "To the scan room (ground floor)");
            Room(page, here, BedKind.Plaster, "To the plaster room (ground floor)");
            Room(page, here, BedKind.Surgery, "To an operating room (first floor)");
            Room(page, here, BedKind.Intensive, "To intensive care (first floor)");
            Room(page, here, BedKind.Recovery, "To recovery (first floor)");
            Room(page, here, BedKind.Ward, "To a patient room (second floor)");
            Room(page, here, BedKind.Emergency, "To the emergency room (ground floor)");
        }

        private void Room(MenuPage page, BedKind here, BedKind kind, string text)
        {
            if (kind != here)
            {
                page.Button(text + (FreeBed(kind, 0) < 0 ? ": taken now" : string.Empty), "move " + (int)kind);
            }
        }

        private bool InRoom(CareCase c, BedKind kind)
        {
            int bed = BedOf(c);
            return bed >= 0 && c.movingTo < 0 && HospitalPlaces.KindOf(bed) == kind;
        }

        // ---------------------------------------------------------------- what the doctor chose

        private string TreatAct(LifePlayer doctor, string who, string act)
        {
            CareCase c = CaseOf(who);
            Treatment t = TreatmentOf(doctor, who);
            c.doctor = doctor.owner;
            int space = act.IndexOf(' ');
            string first = space < 0 ? act : act.Substring(0, space);
            string rest = space < 0 ? string.Empty : act.Substring(space + 1);
            if (t.game != null)
            {
                return HandsAct(c, t, doctor, act);
            }
            if (c.Arrest)
            {
                return ArrestAct(c, t, doctor, first, rest);
            }
            if (c.run != null)
            {
                return OperationAct(c, doctor, first, rest);
            }
            int.TryParse(rest, out int number);
            switch (first)
            {
                case "tab":
                    t.tab = rest;
                    return null;
                case "book":
                    life.GoTo("handbook");
                    return null;
                case "monitor":
                    c.monitor = true;
                    return "The monitor is on.";
                case "ask": return AskAct(c, doctor, number);
                case "look": return LookAct(c, doctor, number);
                case "test": return TestAct(c, doctor, number);
                case "is":
                    Condition k = ConditionBook.Find(rest);
                    if (k == null || c.diagnoses.Contains(rest) || c.diagnoses.Count >= 6)
                    {
                        return null;
                    }
                    c.diagnoses.Add(rest);
                    c.Note(life.Now(), "Diagnosis: " + k.name);
                    t.tab = string.Empty;
                    return "Written down: " + k.name.ToLowerInvariant() + ".";
                case "not":
                    return c.diagnoses.Remove(rest) ? "Crossed out." : null;
                case "move":
                    return BedOf(c) < 0 || c.movingTo >= 0 || number < 0 || number > (int)BedKind.Scanner ? null : Push(c, (BedKind)number);
                case "ride": return IntoAmbulance(c, doctor);
                case "press":
                    if (!c.IsPlayer || !Of(c.Id).body.down && Of(c.Id).body.Bleeding == 0)
                    {
                        return null;
                    }
                    Of(c.Id).body.Bandage();
                    Changed(Of(c.Id));
                    life.Act(doctor);
                    c.Note(life.Now(), "Bleeding stopped");
                    return "The bleeding stops. Now you have time to look what it is.";
                case "wake":
                    if (!c.IsPlayer || !Of(c.Id).body.down || Of(c.Id).body.Bleeding > 0)
                    {
                        return null;
                    }
                    BringRound(life.Player(life.ClientOf(c.Id)), Of(c.Id), Mathf.Max(Rules.round_health, Rules.kit_health), "A doctor brought you round.");
                    Settle(Of(c.Id));
                    return "They are awake.";
                case "med": return MedicineAct(c, t, doctor, rest);
                case "do": return ProcedureAct(c, t, doctor, rest);
                case "bag": return BloodAct(c, t, doctor, rest);
                case "op": return StartOperation(c, doctor, rest);
                default: return c.IsPlayer ? life.Drugs.DoctorAct(doctor, c.Id, act) : null;
            }
        }

        private void Hear(CareCase c, LifePlayer doctor)
        {
            life.Act(doctor);
            if (c.IsPlayer && c.asked.Count + c.examined.Count == 1)
            {
                life.TellOwner(c.Id, life.NameOf(doctor.owner) + " examines you.");
            }
        }

        private string AskAct(CareCase c, LifePlayer doctor, int number)
        {
            if (number == 9)
            {
                c.allergyAsked = true;
                c.Note(life.Now(), c.allergy != null ? "Allergic to " + c.allergy : "No allergies");
                return c.allergy != null ? "\"Yes, to " + c.allergy + ".\" You write it on the chart in red." : "\"No, to nothing.\"";
            }
            if (number < 0 || number >= Asks.Length || !c.asked.Add((Question)number))
            {
                return null;
            }
            Hear(c, doctor);
            return null;
        }

        private string LookAct(CareCase c, LifePlayer doctor, int number)
        {
            if (number < 0 || number >= Looks.Length || !c.examined.Add((Exam)number))
            {
                return null;
            }
            Hear(c, doctor);
            c.Note(life.Now(), Looks[number] + ": " + Together(c, k => k.Finds((Exam)number), Normal[number]));
            return null;
        }

        private string TestAct(CareCase c, LifePlayer doctor, int number)
        {
            if (number < 0 || number >= TestNames.Length || c.tests.ContainsKey((MedTest)number))
            {
                return null;
            }
            MedTest test = (MedTest)number;
            if (BedOf(c) < 0)
            {
                return "Not here in the street. Bring them to the hospital first.";
            }
            if (test == MedTest.XRay && !InRoom(c, BedKind.XRay) || test == MedTest.Scan && !InRoom(c, BedKind.Scanner))
            {
                return "Bring them to the " + (test == MedTest.XRay ? "X-ray" : "scan") + " room first: go back and choose \"Bring them to another room\".";
            }
            if ((test == MedTest.XRay || test == MedTest.Scan) && !May(doctor, StaffRight.Scans))
            {
                return "The chief did not give you leave to use these machines.";
            }
            string uses = test == MedTest.XRay ? "film" : test == MedTest.Scan ? "contrast" : test == MedTest.Blood ? "tubes" : null;
            string no = uses != null ? TakeStock(uses) : null;
            if (no != null)
            {
                return no;
            }
            float seconds = test == MedTest.XRay ? Care.xray_seconds : test == MedTest.Scan ? Care.scan_seconds : test == MedTest.Blood ? Care.blood_seconds : 3f;
            c.tests[test] = life.Clock() + seconds;
            c.Note(life.Now(), TestNames[number]);
            Bill(c, Care.bill_test_cents);
            life.Act(doctor);
            return test == MedTest.Blood ? "The tubes are on their way to the laboratory." : test == MedTest.Scan ? "\"Lie still.\" The ring starts to turn." : test == MedTest.XRay ? "\"Breathe in... and hold.\"" : "One moment...";
        }
    }
}
