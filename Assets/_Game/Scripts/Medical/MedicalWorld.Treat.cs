using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>
    /// The work of a doctor: scan somebody, choose an injury, and treat it with a steady hand. Stitches, setting a bone and bandages are each a few timing
    /// bars of their own. How well it goes decides how long it takes to heal, whether it works at all, and what the doctor earns.
    /// </summary>
    public sealed partial class MedicalWorld
    {
        private const float TreatReach = 3.4f;

        private sealed class Treatment
        {
            public ulong doctor;

            /// <summary>"p12" for a player, "t3" for somebody of the town.</summary>
            public string who;
            public bool scanned;
            public Injury injury;
            public SkillGame game;
        }

        private readonly Dictionary<ulong, Treatment> treatments = new Dictionary<ulong, Treatment>();

        private void AddTreatMenus()
        {
            life.AddMenu("treat", WhyNoTreat, TreatPage, (p, a, act, t) => TreatAct(p, a, act));
        }

        /// <summary>The body behind a name like "p12" or "t3", and where it lies.</summary>
        private bool FindPatient(string who, out BodyState body, out string name, out Vector3 at)
        {
            body = null;
            name = string.Empty;
            at = Vector3.zero;
            if (who.Length < 2 || !long.TryParse(who.Substring(1), out long id))
            {
                return false;
            }
            if (who[0] == 't')
            {
                TownPatient patient = townPatients.Find(p => p.id == id);
                if (patient == null)
                {
                    return false;
                }
                body = patient.body;
                name = patient.name;
                at = patient.At;
                return true;
            }
            LifePlayer player = life.Player(life.ClientOf(id));
            Vector3? where = player != null ? life.Where(player.client) : null;
            if (!where.HasValue)
            {
                return false;
            }
            body = Of(id).body;
            name = life.NameOf(id);
            at = where.Value;
            return true;
        }

        private string WhyNoTreat(LifePlayer player, string who)
        {
            if (!AtWork(player))
            {
                return "Only for doctors at work.";
            }
            Vector3? here = life.Where(player.client);
            if (!FindPatient(who, out _, out _, out Vector3 at) || !here.HasValue)
            {
                return "They are not here any more.";
            }
            Vector3 far = at - here.Value;
            return far.x * far.x + far.z * far.z > TreatReach * TreatReach || Mathf.Abs(far.y) > 3f ? "Stand next to them first." : life.Blocked(player.client);
        }

        private bool BeingTreated(long owner)
        {
            string who = "p" + owner;
            foreach (Treatment t in treatments.Values)
            {
                if (t.who == who && WhyNoTreat(life.Player(t.doctor), who) == null)
                {
                    return true;
                }
            }
            return false;
        }

        private void DropPatients(LifePlayer player)
        {
            treatments.Remove(player.client);
        }

        private Treatment TreatmentOf(LifePlayer doctor, string who)
        {
            if (!treatments.TryGetValue(doctor.client, out Treatment t) || t.who != who)
            {
                t = new Treatment { doctor = doctor.client, who = who };
                treatments[doctor.client] = t;
            }
            return t;
        }

        // ---------------------------------------------------------------- the minigames

        private static string StepOf(InjuryKind kind)
        {
            return kind == InjuryKind.Cut ? "Make a stitch" : kind == InjuryKind.Break ? "Set the bone" : kind == InjuryKind.Concussion ? "Test the eyes with the light" : "Put on the bandage";
        }

        private static string PressOf(InjuryKind kind)
        {
            return kind == InjuryKind.Cut ? "Needle through!" : kind == InjuryKind.Break ? "Pull now!" : kind == InjuryKind.Concussion ? "Light now!" : "Tighten!";
        }

        /// <summary>Cuts: many quick stitches. Bones: a few, and very precise. Bandages: easy. Worse injuries take more and go faster.</summary>
        public SkillGame GameFor(Injury injury, float steady)
        {
            float slow = Rules.step_seconds * (injury.severity >= 3 ? 0.75f : injury.severity == 2 ? 0.88f : 1f);
            switch (injury.kind)
            {
                case InjuryKind.Cut: return new SkillGame(life.random, 2 + injury.severity, slow * 0.85f, 0.11f, 0.24f, steady);
                case InjuryKind.Break: return new SkillGame(life.random, 1 + injury.severity, slow, 0.08f, 0.19f, steady);
                case InjuryKind.Concussion: return new SkillGame(life.random, 1 + injury.severity, slow, 0.12f, 0.26f, steady);
                default: return new SkillGame(life.random, 1 + injury.severity, slow * 1.15f, 0.15f, 0.32f, steady);
            }
        }

        private MenuPage TreatPage(LifePlayer doctor, string who)
        {
            FindPatient(who, out BodyState body, out string name, out _);
            Treatment t = TreatmentOf(doctor, who);
            MenuPage page = new MenuPage { title = name };
            if (!t.scanned)
            {
                page.text = body.down ? "They lie on the ground. Look what is wrong first." : "Look what is wrong first.";
                return page.Button("Scan the body", "scan");
            }
            if (t.game != null && !t.game.Done)
            {
                page.text = BodyText.Of(t.injury) + ". Press when the needle is in the green part.";
                t.game.Show(page, StepOf(t.injury.kind), PressOf(t.injury.kind));
                if (!t.game.Runs)
                {
                    page.Button("Do something else first", "back");
                }
                return page;
            }
            page.scan = new int[BodyState.Parts];
            for (int i = 0; i < body.injuries.Count; i++)
            {
                Injury injury = body.injuries[i];
                int part = (int)injury.part;
                page.scan[part] = injury.treated ? page.scan[part] : Mathf.Max(page.scan[part], injury.severity);
                if (injury.treated)
                {
                    page.Line(BodyText.Of(injury) + ", healed in " + BodyText.Minutes(injury.left) + ".");
                }
                else
                {
                    page.Button(BodyText.Of(injury), "injury " + injury.Key);
                }
            }
            if (body.sickness != Sickness.None)
            {
                page.Button(BodyText.Of(body.sickness) + ": give medicine", "sick");
            }
            if (who[0] == 'p')
            {
                life.Drugs.DoctorRows(long.Parse(who.Substring(1)), page);
            }
            bool done = body.Untreated(false) == 0 && body.sickness == Sickness.None;
            page.text = done ? "Everything is treated. The rest is time and sleep." : "The scan shows this. Treat the red parts first.";
            if (body.down && body.Bleeding == 0)
            {
                page.Button("Bring them round", "wake");
            }
            return page;
        }

        private string TreatAct(LifePlayer doctor, string who, string act)
        {
            FindPatient(who, out BodyState body, out string name, out _);
            Treatment t = TreatmentOf(doctor, who);
            if (act == "scan")
            {
                t.scanned = true;
                life.Act(doctor);
                if (who[0] == 'p')
                {
                    life.TellOwner(long.Parse(who.Substring(1)), life.NameOf(doctor.owner) + " examines you.");
                }
                return body.injuries.Count == 0 && body.sickness == Sickness.None ? "There is nothing wrong." : null;
            }
            if (!t.scanned)
            {
                return null;
            }
            if (act == "back" && (t.game == null || !t.game.Runs))
            {
                t.game = null;
                return null;
            }
            if (act.StartsWith("injury ", System.StringComparison.Ordinal) && int.TryParse(act.Substring(7), out int key) && key >= 0 && key < BodyState.Parts * 4)
            {
                Injury chosen = body.Find((BodyPart)(key / 4), (InjuryKind)(key % 4));
                if (chosen == null || chosen.treated)
                {
                    return null;
                }
                t.injury = chosen;
                t.game = GameFor(chosen, Steady(doctor));
                return null;
            }
            if (act == "bar" && t.game != null)
            {
                t.game.Start(life.Clock());
                return null;
            }
            if (act.StartsWith("stop ", System.StringComparison.Ordinal) && t.game != null)
            {
                string how = t.game.Stop(SkillGame.BarOf(act), life.Clock());
                life.Act(doctor);
                return t.game.Done ? how + " " + Finished(doctor, t, body) : how;
            }
            if (act == "sick" && body.sickness != Sickness.None)
            {
                body.sickness = Sickness.None;
                Treated(doctor, who, "medicine", 1f, Rules.bill_minor_cents);
                return "They get medicine and feel better.";
            }
            if (act == "wake" && body.down && body.Bleeding == 0)
            {
                LifePlayer patient = life.Player(life.ClientOf(long.Parse(who.Substring(1))));
                BringRound(patient, Of(patient.owner), Mathf.Max(Rules.round_health, Rules.kit_health), "A doctor brought you round.");
                Settle(Of(patient.owner));
                return "They are awake.";
            }
            return who[0] == 'p' ? life.Drugs.DoctorAct(doctor, long.Parse(who.Substring(1)), act) : null;
        }

        /// <summary>Shaking hands of the doctor make the work harder.</summary>
        private float Steady(LifePlayer doctor)
        {
            return Mathf.Clamp(1f - Shake(doctor.owner) * 0.08f, 0.5f, 1f);
        }

        private string Finished(LifePlayer doctor, Treatment t, BodyState body)
        {
            float skill = t.game.Skill;
            Injury injury = t.injury;
            t.game = null;
            if (!body.injuries.Contains(injury))
            {
                return "It healed already.";
            }
            if (skill < Rules.skill_needed)
            {
                if (injury.kind == InjuryKind.Cut)
                {
                    injury.bleeding = Mathf.Max(injury.bleeding, 1);
                    injury.worseIn = Rules.bleed_worse_minutes * 60f;
                }
                CountWork(doctor, skill * 0.5f, false);
                ShowPatient(t.who);
                return "That went wrong. Take a breath and do it again.";
            }
            BodyState.Treat(Rules, injury, Mathf.Lerp(Rules.skill_worst_factor, Rules.skill_best_factor, Mathf.InverseLerp(Rules.skill_needed, 1f, skill)));
            Treated(doctor, t.who, BodyText.Of(injury), skill, injury.Serious ? Rules.bill_serious_cents : Rules.bill_minor_cents);
            return (skill >= 0.95f ? "Perfect work." : skill >= 0.7f ? "Good work." : "It holds, but it will take longer to heal.") + " Healed in " + BodyText.Minutes(injury.left) + ".";
        }

        /// <summary>Somebody was treated: the bill, the work of the doctor, and what the patient sees.</summary>
        private void Treated(LifePlayer doctor, string who, string what, float skill, int cents)
        {
            CountWork(doctor, skill, true);
            if (who[0] == 't')
            {
                TownTreated(who, doctor);
                return;
            }
            MedPerson p = Of(long.Parse(who.Substring(1)));
            Owe(p, cents);
            Raise(life.ClientOf(p.owner), p.body.down ? 0f : Mathf.Min(p.body.Cap(Rules), 80f));
            Changed(p);
            life.TellOwner(p.owner, "Treated: " + what + ".");
            if (p.body.Untreated(false) == 0 && p.body.sickness == Sickness.None)
            {
                Settle(p);
            }
        }

        private void ShowPatient(string who)
        {
            if (who[0] == 'p')
            {
                Changed(Of(long.Parse(who.Substring(1))));
            }
        }

        // ---------------------------------------------------------------- the bill

        /// <summary>What somebody has to pay when they are done, in cents.</summary>
        private readonly Dictionary<long, int> owed = new Dictionary<long, int>();

        private void Owe(MedPerson p, int cents)
        {
            owed[p.owner] = (owed.TryGetValue(p.owner, out int before) ? before : 0) + cents;
        }

        /// <summary>The bill comes from the bank and never takes the last money: what somebody cannot pay is paid by the town.</summary>
        private void Settle(MedPerson p)
        {
            if (!owed.TryGetValue(p.owner, out int cents) || cents <= 0)
            {
                return;
            }
            owed.Remove(p.owner);
            cents = Mathf.Min(cents, Rules.bill_most_cents);
            string account = life.OpenAccount(p.owner);
            long pays = System.Math.Max(0L, System.Math.Min(cents, Wallets.Service.GetBank(account) - Rules.bill_keep_cents));
            LifeChange change = new LifeChange();
            if (pays > 0 && !Wallets.Service.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, pays, "Hospital", change.money.Add))
            {
                pays = 0;
            }
            Note(change, "bill", p.owner, 0, pays, "of " + cents);
            life.Store(change);
            life.TellOwner(p.owner, pays >= cents ? "Hospital bill: " + Money.Format(cents) + ", paid from your bank account."
                : pays > 0 ? "Hospital bill: " + Money.Format(cents) + ". You pay " + Money.Format(pays) + ", the town pays the rest."
                : "Hospital bill: " + Money.Format(cents) + ". The town pays it for you.");
        }
    }
}
