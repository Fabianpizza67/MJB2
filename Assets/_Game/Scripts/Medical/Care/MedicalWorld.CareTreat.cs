using System;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>Medicine with a dose, the work of the hands, blood, and bringing back a heart that stopped.</summary>
    public sealed partial class MedicalWorld
    {
        // ---------------------------------------------------------------- medicine

        private void MedicineTab(CareCase c, MenuPage page, string tab)
        {
            Medicine m = tab.Length > 4 ? MedicineBook.Find(tab.Substring(4)) : null;
            if (m == null)
            {
                page.text += "Which medicine? The handbook says what helps against what.";
                for (int i = 0; i < MedicineBook.All.Length; i++)
                {
                    if (MedicineBook.All[i].id != MedicineBook.Sleep)
                    {
                        page.Button(MedicineBook.All[i].name + " (" + StockOf(MedicineBook.All[i].id) + " left)", "tab med " + MedicineBook.All[i].id);
                    }
                }
                return;
            }
            page.text += m.name + ". " + m.about + " They weigh " + Mathf.RoundToInt(c.kilos) + " kilos. How much?";
            for (int i = 0; i < m.doses.Length; i++)
            {
                page.Button(m.Dose(i), "med " + m.id + " " + i);
            }
        }

        private string MedicineAct(CareCase c, Treatment t, LifePlayer doctor, string rest)
        {
            string[] parts = rest.Split(' ');
            Medicine m = MedicineBook.Find(parts[0]);
            if (m == null || m.id == MedicineBook.Sleep || parts.Length != 2 || !int.TryParse(parts[1], out int dose) || dose < 0 || dose >= m.doses.Length)
            {
                return null;
            }
            if (m.strong && !May(doctor, StaffRight.StrongMedicine))
            {
                return "The chief did not give you leave for strong medicine.";
            }
            string no = TakeStock(m.id);
            if (no != null)
            {
                return no;
            }
            t.tab = string.Empty;
            life.Act(doctor);
            Bill(c, Care.bill_medicine_cents);
            c.Note(life.Now(), m.name + ", " + m.Dose(dose));
            if (c.IsPlayer)
            {
                life.TellOwner(c.Id, "You get " + m.name.ToLowerInvariant() + ".");
            }
            string given = m.name + ", " + m.Dose(dose) + ". ";
            if (m.allergy != null && m.allergy == c.allergy)
            {
                Mistake(c, doctor, m.name + " for somebody who is allergic to it");
                if (!c.Arrest)
                {
                    Sudden(c, Emergency.Allergy);
                }
                return given + "They are allergic to it!";
            }
            Problem bad = c.problems.Find(p => !p.solved && Array.IndexOf(m.avoid, p.condition.id) >= 0);
            bool wanted = Wanted(c, "med:" + m.id) || c.emergency != null && Array.IndexOf(c.emergency.right, "med:" + m.id) >= 0;
            if (bad != null && !wanted)
            {
                Mistake(c, doctor, m.name + " makes this worse: " + bad.condition.name, 1.5f);
                return given + "They get worse at once!";
            }
            int right = m.Right(c.kilos);
            if (dose > right)
            {
                Mistake(c, doctor, "Too much " + m.name.ToLowerInvariant() + ": " + m.Dose(dose), dose - right > 1 || dose == m.doses.Length - 1 ? 1.6f : 0.7f);
                if (dose == m.doses.Length - 1 && (m.id == "morphine" || m.id == "diazepam") && !c.Arrest)
                {
                    Sudden(c, Emergency.TooMuch);
                }
                if (dose == m.doses.Length - 1 || c.Arrest)
                {
                    return given + "That was far too much!";
                }
            }
            if (!wanted && m.onlyWhenNeeded)
            {
                Mistake(c, doctor, m.name + " for somebody who does not need it", 1.5f);
                return given + "They did not need this, and it does harm!";
            }
            string side = life.random.NextDouble() * 100d < m.sidePercent * Care.side_effects ? " " + m.side : string.Empty;
            c.strength -= side.Length > 0 ? 3f : 0f;
            if (dose < right && right - dose > 1)
            {
                return given + "That is so little that nothing changes." + side;
            }
            string said = Apply(c, doctor, "med:" + m.id, dose == right ? 1f : dose < right ? 0.5f : 0.6f);
            return given + (said ?? "Nothing changes.") + side;
        }

        // ---------------------------------------------------------------- with the hands

        private void HandsTab(CareCase c, MenuPage page)
        {
            page.text += "What do you do?" + (c.oxygen ? " The oxygen is on." : string.Empty) + (c.drip ? " The drip runs." : string.Empty);
            for (int i = 0; i < ProcedureBook.All.Length; i++)
            {
                Procedure p = ProcedureBook.All[i];
                page.Button(p.name + (p.room.HasValue && !InRoom(c, p.room.Value) ? " (in the plaster room)" : string.Empty), p.id == ProcedureBook.Blood ? "tab blood" : "do " + p.id);
            }
        }

        private void BloodTab(CareCase c, MenuPage page)
        {
            page.text += "Which bag? A wrong group is dangerous. " + (Ready(c, MedTest.Blood) ? "The blood test says: group " + c.group + "." : "You do not know their group yet: a blood test shows it.");
            string[] groups = { "O", "A", "B", "AB" };
            for (int i = 0; i < groups.Length; i++)
            {
                page.Button("Group " + groups[i] + " (" + StockOf("blood") + " bags left of all groups)", "bag " + groups[i]);
            }
            page.Button("O negative, fits everybody (" + StockOf("blood_o") + " left)", "bag -");
        }

        private bool Ready(CareCase c, MedTest test)
        {
            return c.tests.TryGetValue(test, out double at) && life.Clock() >= at;
        }

        private string BloodAct(CareCase c, Treatment t, LifePlayer doctor, string bag)
        {
            if (bag != "-" && bag != "O" && bag != "A" && bag != "B" && bag != "AB")
            {
                return null;
            }
            if (BedOf(c) < 0)
            {
                return "There is no blood in the street. Bring them to the hospital.";
            }
            string no = TakeStock(bag == "-" ? "blood_o" : "blood");
            if (no != null)
            {
                return no;
            }
            t.tab = string.Empty;
            life.Act(doctor);
            Bill(c, Care.bill_medicine_cents);
            c.Note(life.Now(), "Blood, " + (bag == "-" ? "O negative" : "group " + bag));
            // Their own group, or a part of it: AB takes everything, and everybody takes O.
            if (bag != "-" && bag != "O" && bag != c.group && c.group != "AB")
            {
                Mistake(c, doctor, "Blood of group " + bag + " for group " + c.group, 2f);
                return "They shiver and get a fever: that was the wrong group!";
            }
            return ProcedureBook.Find(ProcedureBook.Blood).did + " " + (Apply(c, doctor, "do:blood", 1f) ?? "They did not need it.");
        }

        private string ProcedureAct(CareCase c, Treatment t, LifePlayer doctor, string id)
        {
            Procedure p = ProcedureBook.Find(id);
            if (p == null || p.id == ProcedureBook.Blood)
            {
                return null;
            }
            if (BedOf(c) < 0 && !p.street)
            {
                return "Not here in the street. Bring them to the hospital first.";
            }
            if (p.room.HasValue && !InRoom(c, p.room.Value))
            {
                return "Bring them to the plaster room first: go back and choose \"Bring them to another room\".";
            }
            string no = TakeStock(p.uses);
            if (no != null)
            {
                return no;
            }
            t.hands = p;
            if (p.rounds == 0)
            {
                return HandsDone(c, t, doctor, 1f);
            }
            t.game = new SkillGame(life.random, p.rounds, Rules.step_seconds * p.slow, p.best, p.good, Steady(doctor));
            return null;
        }

        private static void HandsPage(CareCase c, Treatment t, MenuPage page)
        {
            page.refresh = 0f;
            if (t.hands == null)
            {
                page.text = "Push hard and fast on the middle of the chest, and let it come up again. Press when the needle is in the green part.";
                t.game.Show(page, "Push on the chest", "Push!");
                return;
            }
            page.text = t.hands.name + ". " + t.hands.about + " Press when the needle is in the green part.";
            t.game.Show(page, t.hands.next, t.hands.press);
            if (!t.game.Runs && !c.Arrest)
            {
                page.Button("Do something else first", "back");
            }
        }

        private string HandsAct(CareCase c, Treatment t, LifePlayer doctor, string act)
        {
            if (act == "bar")
            {
                t.game.Start(life.Clock());
                return null;
            }
            if (act == "back" && !t.game.Runs && !c.Arrest)
            {
                t.game = null;
                t.hands = null;
                return null;
            }
            string how = t.game.Stop(SkillGame.BarOf(act), life.Clock());
            life.Act(doctor);
            if (how == null || !t.game.Done)
            {
                return how;
            }
            float skill = t.game.Skill;
            t.game = null;
            return how + " " + (t.hands == null ? Pushed(c, skill) : HandsDone(c, t, doctor, skill));
        }

        private string HandsDone(CareCase c, Treatment t, LifePlayer doctor, float skill)
        {
            Procedure p = t.hands;
            t.hands = null;
            t.tab = string.Empty;
            life.Act(doctor);
            if (p.id == ProcedureBook.Shock)
            {
                return Shocked(c, doctor, skill);
            }
            if (skill < Rules.skill_needed)
            {
                c.Note(life.Now(), p.name + ": did not work");
                CountWork(doctor, 0f, false);
                return "That went wrong. Take a breath and do it again.";
            }
            c.Note(life.Now(), p.name);
            if (p.id == ProcedureBook.Oxygen && !c.oxygen || p.id == ProcedureBook.Drip && !c.drip)
            {
                c.oxygen |= p.id == ProcedureBook.Oxygen;
                c.drip |= p.id == ProcedureBook.Drip;
                c.strength = Mathf.Min(100f, c.strength + 6f);
            }
            string act = "do:" + p.id;
            bool wanted = Wanted(c, act) || c.emergency != null && Array.IndexOf(c.emergency.right, act) >= 0;
            if (!wanted && p.harm != null && !c.closed)
            {
                Mistake(c, doctor, p.name + " that nobody needed");
                return p.harm;
            }
            return p.did + " " + (Apply(c, doctor, act, skill) ?? string.Empty);
        }

        // ---------------------------------------------------------------- a heart that stands still

        private void ArrestPage(CareCase c, MenuPage page)
        {
            page.refresh = 1.5f;
            page.text = "THE HEART STANDS STILL. " + Mathf.Max(0, Mathf.CeilToInt((float)(c.arrestUntil - life.Clock()))) + " seconds left. The monitor shows " + (c.shockable ? "a wild, trembling line." : "a flat line.")
                + " Blood in the brain: " + Mathf.RoundToInt(c.revived) + " of 100.";
            page.Button("Push on the chest (CPR)", "cpr");
            page.Button("Electric shock", "shock");
            page.Button("Adrenaline", "adrenaline");
        }

        private string ArrestAct(CareCase c, Treatment t, LifePlayer doctor, string act, string rest)
        {
            switch (act)
            {
                case "cpr":
                    t.hands = null;
                    t.game = new SkillGame(life.random, 4, 1.7f, 0.15f, 0.3f, 1f);
                    t.game.Start(life.Clock());
                    return null;
                case "shock":
                    string no = TakeStock(ProcedureBook.Find(ProcedureBook.Shock).uses);
                    return no ?? Shocked(c, doctor, 1f);
                case "adrenaline":
                    string empty = TakeStock("adrenaline");
                    if (empty != null)
                    {
                        return empty;
                    }
                    c.Note(life.Now(), "Adrenaline");
                    if (c.shockable)
                    {
                        c.revived = Mathf.Min(90f, c.revived + 10f);
                        return "The line trembles on, a bit bigger.";
                    }
                    if (c.revived < 45f)
                    {
                        return "Nothing: the blood does not flow. Push on the chest first!";
                    }
                    HeartBeats(c);
                    return "Beep... beep... beep. The heart beats again!";
                default: return null;
            }
        }

        private string Pushed(CareCase c, float skill)
        {
            if (!c.Arrest)
            {
                return null;
            }
            c.revived = Mathf.Min(100f, c.revived + 45f * skill);
            c.arrestUntil += 6d * skill;
            c.Note(life.Now(), "CPR (" + Mathf.RoundToInt(skill * 100f) + " of 100)");
            if (c.revived >= 100f && life.random.NextDouble() < 0.5d)
            {
                HeartBeats(c);
                return "They cough! The heart beats again!";
            }
            return skill > 0.6f ? "Good, the blood flows." : skill > 0.2f ? "Deeper, and keep the rhythm!" : "That did almost nothing. Again!";
        }

        private string Shocked(CareCase c, LifePlayer doctor, float skill)
        {
            Procedure p = ProcedureBook.Find(ProcedureBook.Shock);
            c.Note(life.Now(), p.name);
            life.Act(doctor);
            if (c.Arrest)
            {
                if (!c.shockable)
                {
                    c.arrestUntil -= 10d;
                    return "Nothing. A flat line cannot be shocked: push, and give adrenaline.";
                }
                if (c.revived < 40f)
                {
                    return p.did + " chaos again. The heart needs blood first: push on the chest!";
                }
                HeartBeats(c);
                return p.did + " beep... beep... beep. The heart beats again!";
            }
            if (c.emergency != null && Array.IndexOf(c.emergency.right, "do:shock") >= 0)
            {
                return p.did + " " + Apply(c, doctor, "do:shock", skill);
            }
            Mistake(c, doctor, "A shock for a heart that was beating", 1.5f);
            return p.harm;
        }
    }
}
