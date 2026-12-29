using System;
using System.Collections.Generic;
using CityGame.Life;

namespace CityGame.Medical
{
    /// <summary>The medical handbook: everything that a doctor has to know, made from the same books that the treatments use, so it is always right.</summary>
    public sealed partial class MedicalWorld
    {
        private void AddHandbook()
        {
            life.AddMenu("handbook", null, HandbookPage, HandbookAct);
        }

        private static string Doing(string act)
        {
            string id = act.Substring(act.IndexOf(':') + 1);
            return act.StartsWith("med:", StringComparison.Ordinal) ? MedicineBook.Find(id).name : act.StartsWith("op:", StringComparison.Ordinal) ? "operation: " + OperationBook.Find(id).name.ToLowerInvariant() : ProcedureBook.Find(id).name;
        }

        private MenuPage HandbookPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Medical handbook" };
            string[] parts = arg.Split('.');
            string id = parts.Length > 1 ? parts[1] : string.Empty;
            switch (parts[0])
            {
                case "group" when int.TryParse(id, out int group) && group >= 0 && group <= (int)CareGroup.General:
                    page.title = ConditionBook.GroupName((CareGroup)group);
                    for (int i = 0; i < ConditionBook.All.Count; i++)
                    {
                        if ((int)ConditionBook.All[i].group == group)
                        {
                            page.Button(ConditionBook.All[i].name, "to is." + ConditionBook.All[i].id);
                        }
                    }
                    return page.Button("Back", "to ");
                case "is" when ConditionBook.Find(id) != null:
                    ConditionPage(ConditionBook.Find(id), page);
                    return page.Button("Back", "to group." + (int)ConditionBook.Find(id).group);
                case "meds":
                    page.title = "Medicines";
                    page.text = "Check the weight, and always ask for allergies.";
                    for (int i = 0; i < MedicineBook.All.Length; i++)
                    {
                        page.Button(MedicineBook.All[i].name, "to med." + MedicineBook.All[i].id);
                    }
                    return page.Button("Back", "to ");
                case "med" when MedicineBook.Find(id) != null:
                    MedicinePage(MedicineBook.Find(id), page);
                    return page.Button("Back", "to meds");
                case "hands":
                    page.title = "Work of the hands";
                    for (int i = 0; i < ProcedureBook.All.Length; i++)
                    {
                        page.Line(ProcedureBook.All[i].name + ": " + ProcedureBook.All[i].about);
                    }
                    return page.Button("Back", "to ");
                case "ops":
                    page.title = "Operations";
                    for (int i = 0; i < OperationBook.All.Length; i++)
                    {
                        page.Button(OperationBook.All[i].name, "to op." + OperationBook.All[i].id);
                    }
                    return page.Button("Back", "to ");
                case "op" when OperationBook.Find(id) != null:
                    OperationGuide(OperationBook.Find(id), page);
                    return page.Button("Back", "to ops");
                case "alarm":
                    page.title = "Sudden emergencies";
                    AlarmPage(page);
                    return page.Button("Back", "to ");
                case "how":
                    page.title = "How to work";
                    HowPage(page);
                    return page.Button("Back", "to ");
                default:
                    page.text = "Look up what you see. This is made for the game, it is not advice for real life.";
                    page.Button("How to work, step by step", "to how");
                    for (int g = 0; g <= (int)CareGroup.General; g++)
                    {
                        page.Button(ConditionBook.GroupName((CareGroup)g), "to group." + g);
                    }
                    page.Button("Medicines and doses", "to meds");
                    page.Button("Work of the hands", "to hands");
                    page.Button("Operations and their tools", "to ops");
                    page.Button("Sudden emergencies, and a heart that stops", "to alarm");
                    if (treatments.TryGetValue(player.client, out Treatment t) && WhyNoTreat(player, t.who) == null)
                    {
                        page.Button("Back to the patient", "patient");
                    }
                    return page;
            }
        }

        private string HandbookAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act.StartsWith("to ", StringComparison.Ordinal))
            {
                string to = act.Substring(3);
                life.GoTo(to.Length > 0 ? "handbook:" + to : "handbook");
            }
            else if (act == "patient" && treatments.TryGetValue(player.client, out Treatment t))
            {
                life.GoTo("treat:" + t.who);
            }
            return null;
        }

        private static void ConditionPage(Condition c, MenuPage page)
        {
            page.title = c.name;
            page.text = c.about;
            page.Line("How you know it: " + c.tell);
            page.Line("They say: " + c.main + " " + c.pain);
            List<string> signs = new List<string>();
            for (int i = 0; i < Looks.Length; i++)
            {
                string found = c.Finds((Exam)i);
                if (found != null)
                {
                    signs.Add(found);
                }
            }
            page.Line("You find: " + (signs.Count > 0 ? string.Join(" ", signs) : "nothing special."));
            for (int i = 0; i < TestNames.Length; i++)
            {
                string shows = c.Shows((MedTest)i);
                if (shows != null)
                {
                    page.Line(TestNames[i] + ": " + shows);
                }
            }
            for (int i = 0; i < c.plan.Length; i++)
            {
                page.Line("Treatment " + (i + 1) + ": " + Doing(c.plan[i]));
            }
            page.Line(c.danger == 0 ? "This can wait." : c.danger == 1 ? "Do not leave them alone for too long." : c.danger == 2 ? "Dangerous. Go on without breaks." : "A matter of minutes!");
        }

        private static void MedicinePage(Medicine m, MenuPage page)
        {
            page.title = m.name;
            page.text = m.about;
            page.Line("Dose: " + m.DoseRule + ". Take the dose on the list that is closest to it.");
            for (int kilos = 55; m.perKilo > 0f && kilos <= 95; kilos += 20)
            {
                page.Line("Somebody of " + kilos + " kilos: " + m.Dose(m.Right(kilos)) + ".");
            }
            if (m.allergy != null)
            {
                page.Line("Not for people who are allergic to " + m.allergy + ".");
            }
            if (m.avoid.Length > 0)
            {
                page.Line("Never with: " + NamesOf(new List<string>(m.avoid)) + ".");
            }
            if (m.insteadOf.Length > 0)
            {
                page.Line("Can be given instead of: " + string.Join(", ", Array.ConvertAll(m.insteadOf, i => MedicineBook.Find(i).name.ToLowerInvariant())) + ".");
            }
            page.Line("Side effect: " + m.side);
            if (m.strong)
            {
                page.Line("A strong medicine: the chief decides who may give it.");
            }
            string helps = string.Empty;
            for (int i = 0; i < ConditionBook.All.Count; i++)
            {
                helps += ConditionBook.All[i].Needs("med:" + m.id) ? (helps.Length > 0 ? ", " : string.Empty) + ConditionBook.All[i].name.ToLowerInvariant() : string.Empty;
            }
            if (helps.Length > 0)
            {
                page.Line("Used for: " + helps + ".");
            }
        }

        private static void OperationGuide(Operation o, MenuPage page)
        {
            page.title = o.name;
            page.text = o.about + " First read the wristband" + (o.sleep ? ", wash your hands, and give sleep medicine by weight (" + MedicineBook.Find(MedicineBook.Sleep).DoseRule + ")." : " and wash your hands. They stay awake.");
            List<OpStep> steps = OperationBook.StepsOf(o);
            for (int i = 0; i < steps.Count; i++)
            {
                page.Line(steps[i] == OperationBook.Swabs ? i + 1 + ". Count the swabs that you put inside." : i + 1 + ". " + steps[i].tool + (steps[i].hands >= 3 ? " (very steady!)" : string.Empty) + ": " + steps[i].see);
            }
            page.Line("When it goes wrong:");
            for (int i = 0; i < OperationBook.Troubles.Length; i++)
            {
                page.Line(OperationBook.Troubles[i].tool + ": " + OperationBook.Troubles[i].see);
            }
        }

        private static void AlarmPage(MenuPage page)
        {
            page.text = "The monitor calls you. You have less than a minute.";
            for (int i = 0; i < Emergency.Kinds.Length; i++)
            {
                page.Line(Emergency.Kinds[i].see + " Help: " + string.Join(" or ", Array.ConvertAll(Emergency.Kinds[i].right, a => Doing(a).ToLowerInvariant())) + ".");
            }
            page.Line(Emergency.Allergy.see + " Help: adrenaline or an antihistamine.");
            page.Line(Emergency.TooMuch.see + " Help: the antidote.");
            page.Line("A heart that stops: push on the chest at once, and keep going until the blood reaches the brain (45 of 100 or more).");
            page.Line("A wild, trembling line: then give a shock. A flat line: then give adrenaline. A shock does nothing for a flat line.");
        }

        private static void HowPage(MenuPage page)
        {
            page.Line("1. Bleeding first, then talking. Ask everything, also about allergies.");
            page.Line("2. Examine. Many illnesses look the same: the handbook says what sets them apart.");
            page.Line("3. Choose the test that shows the difference. An X-ray is for bones and lungs, a scan for the head and the belly, blood for bacteria, sugar and lost blood, the heart film for the heart, the echo for organs and stones.");
            page.Line("4. Write down the diagnosis. Without the right one, even good work counts for less.");
            page.Line("5. Treat in the order of the handbook. A painkiller before you pull a bone, a drip before an operation.");
            page.Line("6. Connect the monitor to everybody who is badly ill. Heart: 60 to 100. Pressure: about 120 over 80. Oxygen: 95 and up.");
            page.Line("7. Oxygen and a drip buy time. Do not leave dangerous patients alone.");
            page.Line("8. People of the town can die of mistakes. Players cannot, but they heal slower and pay more.");
        }
    }
}
