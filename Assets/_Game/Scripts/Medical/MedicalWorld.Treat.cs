using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>
    /// The work of a doctor, the part that everything shares: who may treat whom, the hands that are busy, what a finished treatment leads to, and the bill.
    /// The pages are in the folder Care.
    /// </summary>
    public sealed partial class MedicalWorld
    {
        private const float TreatReach = 3.4f;

        private sealed class Treatment
        {
            public ulong doctor;

            /// <summary>"p12" for a player, "t3" for somebody of the town.</summary>
            public string who;

            /// <summary>Which part of the chart is open. Empty: the first page.</summary>
            public string tab = string.Empty;

            /// <summary>The bars of the thing that the hands do now.</summary>
            public SkillGame game;
            public Procedure hands;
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

        /// <summary>Shaking hands of the doctor make the work harder.</summary>
        private float Steady(LifePlayer doctor)
        {
            return Mathf.Clamp(1f - Shake(doctor.owner) * 0.08f, 0.5f, 1f);
        }

        /// <summary>Somebody was treated: the bill, the work of the doctor, and what the patient sees.</summary>
        private void Treated(LifePlayer doctor, string who, string what, float skill, int cents)
        {
            CountWork(doctor, skill, true);
            CountPatient(doctor);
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
            Earn(change, "bills", pays);
            Note(change, "bill", p.owner, 0, pays, "of " + cents);
            life.Store(change);
            life.TellOwner(p.owner, pays >= cents ? "Hospital bill: " + Money.Format(cents) + ", paid from your bank account."
                : pays > 0 ? "Hospital bill: " + Money.Format(cents) + ". You pay " + Money.Format(pays) + ", the town pays the rest."
                : "Hospital bill: " + Money.Format(cents) + ". The town pays it for you.");
        }
    }
}
