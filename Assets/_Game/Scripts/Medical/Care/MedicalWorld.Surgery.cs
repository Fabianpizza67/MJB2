using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    public enum RunPhase
    {
        Wristband,
        Wash,
        Sleep,
        Tool,
        Hands,
        Count,
        Trouble,
        TroubleHands,
        Awake
    }

    /// <summary>An operation that goes on: which step, what is on the tray, and how well it went so far.</summary>
    public sealed class OperationRun
    {
        public Operation operation;
        public List<OpStep> steps;
        public int step = -1;
        public RunPhase phase;
        public RunPhase before;
        public SkillGame game;
        public Trouble trouble;
        public string[] choices;
        public int right;
        public float sum;
        public int parts;
        public int swabs;
        public int mistakes;

        /// <summary>When the sleep medicine stops working; 0 for an operation without it.</summary>
        public double awakeAt;

        public float Quality => Mathf.Clamp01((parts > 0 ? sum / parts : 1f) - mistakes * 0.06f);
    }

    /// <summary>
    /// Operations: read the wristband, wash, bring them to sleep with the right dose, and then step after step. What is seen is told; which tool belongs to it
    /// the doctor has to know. Shaky hands and wrong tools make trouble, and trouble has to be solved before it goes on.
    /// </summary>
    public sealed partial class MedicalWorld
    {
        private const int TrayTools = 6;

        private void OperationsTab(CareCase c, MenuPage page)
        {
            page.text += c.diagnoses.Count == 0 ? "Write down a diagnosis first. Nobody opens a patient without knowing why." : "Which operation? Once you start you have to finish it.";
            for (int i = 0; c.diagnoses.Count > 0 && i < OperationBook.All.Length; i++)
            {
                page.Button(OperationBook.All[i].name, "op " + OperationBook.All[i].id, true);
            }
        }

        private string StartOperation(CareCase c, LifePlayer doctor, string id)
        {
            Operation o = OperationBook.Find(id);
            if (o == null || c.diagnoses.Count == 0 || c.closed)
            {
                return null;
            }
            if (!InRoom(c, BedKind.Surgery))
            {
                return "Only on the table of an operating room.";
            }
            if (!May(doctor, StaffRight.Operate))
            {
                return "The chief did not give you leave to operate.";
            }
            List<string> uses = new List<string>(o.uses);
            if (o.sleep)
            {
                uses.Add(MedicineBook.Sleep);
            }
            string no = TakeStock(uses.ToArray());
            if (no != null)
            {
                return no;
            }
            c.run = new OperationRun { operation = o, steps = OperationBook.StepsOf(o) };
            c.monitor = true;
            c.oxygen = true;
            c.drip = true;
            c.emergency = null;
            c.Note(life.Now(), "Operation started: " + o.name);
            Bill(c, Care.bill_operation_cents);
            Wristbands(c);
            foreach (Treatment t in treatments.Values)
            {
                if (t.who == c.who)
                {
                    t.tab = string.Empty;
                }
            }
            if (c.IsPlayer)
            {
                life.TellOwner(c.Id, "You are on the operating table: " + o.name.ToLowerInvariant() + ". " + (o.sleep ? "Count back from ten..." : "You stay awake, but you feel nothing."));
            }
            return "Everybody is ready. The lamp goes on.";
        }

        private void Wristbands(CareCase c)
        {
            OperationRun r = c.run;
            Operation other = OperationBook.All[life.random.Next(OperationBook.All.Length)];
            string plan = r.operation.plan;
            Problem p = c.problems.Find(q => !q.solved && q.condition.Needs("op:" + r.operation.id));
            BodyPart part = p != null && p.injury != null ? p.injury.part : p != null && p.condition.part.HasValue ? p.condition.part.Value : BodyPart.LeftLeg;
            string mirror = null;
            if (part != BodyPart.Head && part != BodyPart.Chest)
            {
                mirror = BodyText.Parts[(int)part ^ 1] + ": " + plan;
                plan = BodyText.Parts[(int)part] + ": " + plan;
            }
            string stranger = Names[life.random.Next(Names.Length)];
            Choices(r, c.name + ", " + c.age + " years, " + plan, (stranger == c.name ? "Olivier" : stranger) + ", " + (c.age + 3) + " years, " + plan,
                mirror != null ? c.name + ", " + c.age + " years, " + mirror : other.plan != r.operation.plan ? c.name + ", " + c.age + " years, " + other.plan : c.name + ", " + (c.age + 11) + " years, " + plan);
            r.phase = RunPhase.Wristband;
        }

        /// <summary>The first one is the right one; they are shown in another order.</summary>
        private void Choices(OperationRun r, params string[] all)
        {
            r.right = life.random.Next(all.Length);
            string first = all[0];
            all[0] = all[r.right];
            all[r.right] = first;
            r.choices = all;
        }

        private void Tray(OperationRun r, string tool)
        {
            string[] tray = new string[TrayTools];
            tray[0] = tool;
            for (int i = 1; i < TrayTools; i++)
            {
                do
                {
                    tray[i] = OperationBook.Tools[life.random.Next(OperationBook.Tools.Length)];
                }
                while (Array.IndexOf(tray, tray[i]) < i);
            }
            Choices(r, tray);
        }

        private void NextStep(OperationRun r)
        {
            r.step++;
            if (r.step >= r.steps.Count)
            {
                return;
            }
            OpStep s = r.steps[r.step];
            if (s == OperationBook.Swabs)
            {
                Choices(r, r.swabs + " swabs", r.swabs + 1 + " swabs", Mathf.Max(0, r.swabs - 1) + (r.swabs == 0 ? " and a half" : string.Empty) + " swabs");
                r.phase = RunPhase.Count;
                return;
            }
            Tray(r, s.tool);
            r.phase = RunPhase.Tool;
        }

        private void OperationPage(CareCase c, MenuPage page)
        {
            OperationRun r = c.run;
            Waking(c);
            page.title = c.name + ": " + r.operation.name.ToLowerInvariant();
            string at = r.step >= 0 ? "Step " + (r.step + 1) + " of " + r.steps.Count + ". " : string.Empty;
            switch (r.phase)
            {
                case RunPhase.Wristband:
                    page.text = "Stop for a moment. The nurse asks: \"Who is this, and what do we do?\" Compare it with the chart: " + c.name + ", " + c.age + " years.";
                    Chosen(r, page);
                    return;
                case RunPhase.Wash:
                    page.refresh = 0f;
                    page.text = "Wash your hands and arms, up to the elbows. Press when the needle is in the green part.";
                    r.game.Show(page, "Scrub", "Next side!");
                    return;
                case RunPhase.Sleep:
                case RunPhase.Awake:
                    Medicine m = MedicineBook.Find(MedicineBook.Sleep);
                    page.text = (r.phase == RunPhase.Awake ? "THEY MOVE! The sleep medicine stops working. " : "Now they have to sleep. ") + "They weigh " + Mathf.RoundToInt(c.kilos) + " kilos. " + m.about + " How much?";
                    for (int i = 0; i < m.doses.Length; i++)
                    {
                        page.Button(m.Dose(i), "pick " + i);
                    }
                    return;
                case RunPhase.Tool:
                    page.text = at + r.steps[r.step].see + " \"Doctor, which tool?\"";
                    Chosen(r, page);
                    return;
                case RunPhase.Trouble:
                    page.text = at + "TROUBLE: " + r.trouble.see + " Quick, which tool?";
                    Chosen(r, page);
                    return;
                case RunPhase.Count:
                    page.text = at + r.steps[r.step].see + " \"How many swabs did we put inside, doctor?\"";
                    Chosen(r, page);
                    return;
                default:
                    page.refresh = 0f;
                    string tool = r.phase == RunPhase.TroubleHands ? r.trouble.tool : r.steps[r.step].tool;
                    page.text = at + (r.phase == RunPhase.TroubleHands ? r.trouble.see : r.steps[r.step].see) + " In your hand: " + tool.ToLowerInvariant() + ". Press when the needle is in the green part.";
                    r.game.Show(page, "Go on", "Now!");
                    return;
            }
        }

        private static void Chosen(OperationRun r, MenuPage page)
        {
            for (int i = 0; i < r.choices.Length; i++)
            {
                page.Button(r.choices[i], "pick " + i);
            }
        }

        /// <summary>The sleep medicine is used up in the middle of it.</summary>
        private void Waking(CareCase c)
        {
            OperationRun r = c.run;
            if (r.awakeAt > 0d && life.Clock() >= r.awakeAt && r.phase != RunPhase.Awake && (r.game == null || !r.game.Runs))
            {
                r.before = r.phase;
                r.phase = RunPhase.Awake;
                c.Note(life.Now(), "They woke up during the operation");
            }
        }

        private SkillGame Bars(LifePlayer doctor, int hands)
        {
            float best = hands >= 3 ? 0.08f : hands == 2 ? 0.115f : 0.16f;
            float good = hands >= 3 ? 0.19f : hands == 2 ? 0.26f : 0.34f;
            return new SkillGame(life.random, hands, Care.operation_bar_seconds * (hands >= 3 ? 0.95f : 1f), best, good, Steady(doctor));
        }

        private string OperationAct(CareCase c, LifePlayer doctor, string act, string rest)
        {
            OperationRun r = c.run;
            int.TryParse(rest, out int pick);
            life.Act(doctor);
            if (act == "bar" && r.game != null)
            {
                r.game.Start(life.Clock());
                return null;
            }
            if (act == "stop" && r.game != null)
            {
                string how = r.game.Stop(pick, life.Clock());
                return r.game.Done && how != null ? how + " " + BarsDone(c, doctor) : how;
            }
            if (act != "pick" || pick < 0)
            {
                return null;
            }
            switch (r.phase)
            {
                case RunPhase.Wristband:
                    if (pick != r.right)
                    {
                        r.mistakes++;
                        Wristbands(c);
                        return "\"Doctor! Read it again, please.\" That could have gone very wrong.";
                    }
                    r.phase = RunPhase.Wash;
                    r.game = Bars(doctor, 1);
                    return "\"Correct.\" Everybody nods.";
                case RunPhase.Sleep:
                case RunPhase.Awake:
                    return Slept(c, doctor, pick);
                case RunPhase.Count:
                    if (pick != r.right)
                    {
                        r.mistakes += 2;
                        Mistake(c, doctor, "Counted the swabs wrong", 0.5f);
                        if (c.Arrest)
                        {
                            return "The nurse counts again.";
                        }
                        r.step--;
                        NextStep(r);
                        return "The nurse counts again: \"That is not right, doctor!\"";
                    }
                    NextStep(r);
                    return "\"" + r.swabs + ". All of them are out.\"";
                case RunPhase.Tool:
                case RunPhase.Trouble:
                    return Picked(c, doctor, pick);
                default: return null;
            }
        }

        private string Slept(CareCase c, LifePlayer doctor, int dose)
        {
            OperationRun r = c.run;
            Medicine m = MedicineBook.Find(MedicineBook.Sleep);
            if (dose >= m.doses.Length)
            {
                return null;
            }
            bool again = r.phase == RunPhase.Awake;
            int right = m.Right(c.kilos);
            c.Note(life.Now(), m.name + ", " + m.Dose(dose));
            r.awakeAt = life.Clock() + Care.sleep_seconds * (dose < right ? 0.35f : 1f);
            if (again)
            {
                r.phase = r.before;
                r.mistakes += dose == right ? 0 : 1;
            }
            else
            {
                NextStep(r);
            }
            if (dose > right)
            {
                r.mistakes++;
                Mistake(c, doctor, "Too much sleep medicine", dose == m.doses.Length - 1 ? 3f : 1f);
                return "The pressure falls. That was too much.";
            }
            return dose < right ? "They sleep, but not deeply. This will not last long." : "Ten, nine, eight... they sleep.";
        }

        private string Picked(CareCase c, LifePlayer doctor, int pick)
        {
            OperationRun r = c.run;
            bool trouble = r.phase == RunPhase.Trouble;
            string tool = trouble ? r.trouble.tool : r.steps[r.step].tool;
            if (pick != r.right)
            {
                string wrong = pick < r.choices.Length ? r.choices[pick] : string.Empty;
                r.mistakes++;
                c.strength = Mathf.Max(1f, c.strength - Care.mistake_points * (trouble ? 0.8f : 0.4f));
                c.mistakes.Add("Wrong tool: " + wrong + " instead of " + tool);
                Tray(r, tool);
                return "Not with the " + wrong.ToLowerInvariant() + "! You lose time.";
            }
            int hands = trouble ? 1 : r.steps[r.step].hands;
            if (hands == 0)
            {
                return StepDone(c, doctor, 1f, false);
            }
            r.phase = trouble ? RunPhase.TroubleHands : RunPhase.Hands;
            r.game = Bars(doctor, hands);
            return tool + ".";
        }

        private string BarsDone(CareCase c, LifePlayer doctor)
        {
            OperationRun r = c.run;
            float skill = r.game.Skill;
            r.game = null;
            if (r.phase == RunPhase.Wash)
            {
                r.sum += skill;
                r.parts++;
                if (r.operation.sleep)
                {
                    r.phase = RunPhase.Sleep;
                }
                else
                {
                    NextStep(r);
                }
                return skill > 0.5f ? "Your hands are clean." : "Not clean enough, says the nurse. She helps you with the gloves.";
            }
            if (r.phase == RunPhase.TroubleHands)
            {
                string solved = r.trouble.did;
                r.trouble = null;
                r.sum += skill;
                r.parts++;
                c.strength = Mathf.Clamp(c.strength - (1f - skill) * Care.mistake_points, 1f, 100f);
                NextStep(r);
                return solved + (r.step >= r.steps.Count ? " " + OperationDone(c, doctor) : string.Empty);
            }
            return StepDone(c, doctor, skill, true);
        }

        private string StepDone(CareCase c, LifePlayer doctor, float skill, bool canFail)
        {
            OperationRun r = c.run;
            OpStep s = r.steps[r.step];
            r.sum += skill;
            r.parts++;
            r.swabs += s.swabs;
            string did = s.did + (s.swabs > 0 ? " You put " + (s.swabs == 1 ? "1 swab" : s.swabs + " swabs") + " inside." : string.Empty);
            if (canFail && life.random.NextDouble() * 100d < (skill < 0.55f ? Care.trouble_bad_percent : Care.trouble_percent))
            {
                r.trouble = OperationBook.Troubles[life.random.Next(OperationBook.Troubles.Length)];
                r.phase = RunPhase.Trouble;
                c.Note(life.Now(), "Trouble: " + r.trouble.see);
                c.strength = Mathf.Max(1f, c.strength - Care.mistake_points * 0.5f);
                Tray(r, r.trouble.tool);
                return did + " But then...";
            }
            NextStep(r);
            return r.step >= r.steps.Count ? did + " " + OperationDone(c, doctor) : did;
        }

        private string OperationDone(CareCase c, LifePlayer doctor)
        {
            OperationRun r = c.run;
            float quality = r.Quality;
            string act = "op:" + r.operation.id;
            bool wanted = Wanted(c, act);
            c.run = null;
            c.Note(life.Now(), "Operation done: " + r.operation.name + " (" + Mathf.RoundToInt(quality * 100f) + " of 100, " + r.mistakes + " mistakes)");
            if (c.IsPlayer)
            {
                life.TellOwner(c.Id, "The operation is over. You wake up slowly.");
            }
            if (!wanted)
            {
                Mistake(c, doctor, "An operation that nobody needed: " + r.operation.name, 3f);
                return "It is over, but it changed nothing. This was the wrong operation!";
            }
            if (quality < Rules.skill_needed)
            {
                Mistake(c, doctor, "A bad operation: " + r.operation.name, 2f);
                if (c.Arrest)
                {
                    // It is done; first the heart.
                    Apply(c, doctor, act, 0.2f);
                    return "And then the monitor screams.";
                }
            }
            return "The operation is over. " + Apply(c, doctor, act, Mathf.Max(0.15f, quality)) + " In recovery they wake up.";
        }
    }
}
