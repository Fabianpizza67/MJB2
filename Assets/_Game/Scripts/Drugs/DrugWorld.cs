using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Medical;
using UnityEngine;

namespace CityGame.Drugs
{
    /// <summary>What a drug does to one person now, and how much they are used to it.</summary>
    public sealed class DrugUser
    {
        public long owner;

        /// <summary>Addiction, worked out at <see cref="pointsAt"/>; it goes away slowly, also while they are not here.</summary>
        public float points;
        public DateTime pointsAt;
        public string lastDrug = string.Empty;
        public DateTime? lastUse;

        /// <summary>On the clock of LifeWorld.</summary>
        public Drug drug;
        public double boostUntil;

        /// <summary>Seconds of the crash that are left; it starts when the boost is over.</summary>
        public float crash;
        public float crashWhole;
        public float nextWave;
        public float wave;

        public string soldDay = string.Empty;
        public int soldDealer;
        public int soldBuyers;
        public bool detoxPaid;
        public bool stored;
    }

    /// <summary>
    /// Server: the invented drugs. This file: a few good seconds, a long bad time after it, and addiction. DrugWorld.Lab.cs: growing and cooking.
    /// DrugWorld.Selling.cs: who buys. DrugWorld.Police.cs: tests, searches, the dog and raids.
    /// </summary>
    public sealed partial class DrugWorld
    {
        private readonly LifeWorld life;
        private readonly Dictionary<long, DrugUser> users = new Dictionary<long, DrugUser>();

        public DrugWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            life.TownRules.AddAll("drugs_", life.config.drugs);
            foreach (LifeRow row in data.Rows(DrugTables.Users))
            {
                DrugUser u = Of(row.Long(0));
                u.stored = true;
                u.points = row.Float(1);
                u.pointsAt = row.Time(2) ?? life.Now();
                u.lastDrug = row.Text(3) ?? string.Empty;
                u.lastUse = row.Time(4);
                u.crash = u.crashWhole = row.Float(5);
                u.soldDay = row.Text(6) ?? string.Empty;
                u.soldDealer = row.Int(7);
                u.soldBuyers = row.Int(8);
                u.detoxPaid = row.Bool(9);
            }
            LoadLab(data);
            AddLabMenus();
            AddDealerMenu();
        }

        public DrugRules Rules => life.config.drugs;

        public DrugUser Of(long owner)
        {
            if (!users.TryGetValue(owner, out DrugUser user))
            {
                user = new DrugUser { owner = owner, pointsAt = life.Now(), nextWave = life.config.drugs.wave_every_minutes * 60f };
                users.Add(owner, user);
            }
            return user;
        }

        private void Write(DrugUser u, LifeChange change)
        {
            u.stored = true;
            change.Write(DrugTables.Users, u.owner, Math.Round(u.points, 2), u.pointsAt, u.lastDrug, u.lastUse, Math.Round(u.crash, 1), u.soldDay, u.soldDealer, u.soldBuyers, u.detoxPaid);
        }

        public void Join(LifePlayer player)
        {
            DrugUser u = Of(player.owner);
            u.nextWave = Rules.wave_every_minutes * 60f * 0.5f;
            u.wave = 0f;
        }

        public void Leave(LifePlayer player)
        {
            DrugUser u = Of(player.owner);
            u.drug = null;
            u.boostUntil = 0d;
            u.wave = 0f;
            cooks.Remove(player.owner);
            DogAway(player);
            if (u.stored)
            {
                LifeChange change = new LifeChange();
                Write(u, change);
                life.Store(change);
            }
        }

        // ---------------------------------------------------------------- using

        /// <summary>Addiction as it is now.</summary>
        public float Points(DrugUser u)
        {
            return Mathf.Max(0f, u.points - (float)(life.Now() - u.pointsAt).TotalHours * Rules.points_fade_per_hour);
        }

        public bool Addicted(long owner)
        {
            return Points(Of(owner)) >= Rules.addict_at;
        }

        private void SetPoints(DrugUser u, float points)
        {
            u.points = Mathf.Clamp(points, 0f, Rules.points_most);
            u.pointsAt = life.Now();
        }

        /// <summary>Uses the portion in the hand.</summary>
        public string Use(LifePlayer player, ItemDef def)
        {
            Drug drug = DrugBook.Portion(def);
            if (drug == null)
            {
                return null;
            }
            LifeChange change = new LifeChange();
            life.Items.PackOf(player.owner).TakeFrom(player.heldSlot, 1, change);
            DrugUser u = Of(player.owner);
            bool before = Addicted(player.owner);
            bool tooMuch = u.drug != null || u.crash > 0f;
            float good = (def.star - 1) / (float)(Items.MostStars - 1);
            // Whoever is used to it feels less of the good part.
            float used = 1f - 0.4f * Mathf.Clamp01(Points(u) / Rules.points_most);
            u.drug = drug;
            u.boostUntil = life.Clock() + Mathf.Max(Rules.boost_least_seconds, Mathf.Lerp(Rules.boost_least_seconds, Rules.boost_most_seconds, good) * used);
            float crash = Mathf.Lerp(Rules.crash_most_minutes, Rules.crash_least_minutes, good) * 60f;
            u.crash = Mathf.Min(Rules.crash_most_minutes * 60f, u.crash + crash);
            u.crashWhole = u.crash;
            u.wave = 0f;
            u.nextWave = Rules.wave_every_minutes * 60f;
            SetPoints(u, Points(u) + Rules.points_per_use);
            u.lastDrug = drug.id;
            u.lastUse = life.Now();
            Write(u, change);
            life.Items.Done(player.owner, change);
            life.Act(player);
            Show(player);
            if (tooMuch && Rules.too_much_damage > 0f)
            {
                life.Hurt(player.client, Rules.too_much_damage, "too much " + drug.name);
                return "That was too much. You feel terrible.";
            }
            if (!before && Addicted(player.owner))
            {
                return drug.name + " again. You notice that you cannot do without it any more. A doctor can help.";
            }
            return drug.name + "! " + (drug.effect == DrugEffect.Fast ? "Your legs are light." : drug.effect == DrugEffect.Numb ? "You feel no pain." : drug.effect == DrugEffect.Endless ? "You never get tired." : "Your hands are like stone.");
        }

        private void Show(LifePlayer player)
        {
            life.ShowStatus(player);
            life.Notify(player.owner, LifeView.Body);
        }

        public void Second()
        {
            double now = life.Clock();
            for (int i = life.Players.Count - 1; i >= 0; i--)
            {
                LifePlayer player = life.Players[i];
                if (!users.TryGetValue(player.owner, out DrugUser u))
                {
                    continue;
                }
                if (u.drug != null)
                {
                    if (now >= u.boostUntil)
                    {
                        u.drug = null;
                        Show(player);
                    }
                    continue;
                }
                if (u.crash > 0f)
                {
                    u.crash = Mathf.Max(0f, u.crash - 1f);
                    if (u.crash <= 0f)
                    {
                        Show(player);
                        life.Tell(player.client, "You feel normal again.");
                        LifeChange change = new LifeChange();
                        Write(u, change);
                        life.Store(change);
                    }
                    continue;
                }
                Withdrawal(player, u);
            }
            LabSecond();
            PoliceSecond();
        }

        /// <summary>Somebody who is addicted and had nothing for a while: bad moments that come and go.</summary>
        private void Withdrawal(LifePlayer player, DrugUser u)
        {
            if (u.wave > 0f)
            {
                u.wave -= 1f;
                if (u.wave <= 0f)
                {
                    u.wave = 0f;
                    // Not like a clock: a bit sooner or later.
                    u.nextWave = Rules.wave_every_minutes * 60f * (0.7f + 0.6f * (float)life.random.NextDouble());
                    Show(player);
                }
                return;
            }
            if (Points(u) < Rules.addict_at)
            {
                return;
            }
            u.nextWave -= 1f;
            if (u.nextWave <= 0f)
            {
                u.wave = Rules.wave_seconds;
                Show(player);
                life.Tell(player.client, "Your hands shake: your body wants " + (DrugBook.Find(u.lastDrug)?.name ?? "more") + ". It passes. The hospital can help you to stop.");
            }
        }

        // ---------------------------------------------------------------- what the body does with it (see MedicalWorld)

        private bool Boosts(long owner, DrugEffect effect)
        {
            return users.TryGetValue(owner, out DrugUser u) && u.drug != null && u.drug.effect == effect;
        }

        private bool Crashes(long owner)
        {
            return users.TryGetValue(owner, out DrugUser u) && u.drug == null && u.crash > 0f;
        }

        private bool InWave(long owner)
        {
            return users.TryGetValue(owner, out DrugUser u) && u.wave > 0f;
        }

        /// <summary>How long breath lasts, 1 = normal.</summary>
        public float Strength(long owner) => Crashes(owner) ? 0.6f : InWave(owner) ? 0.5f : 1f;
        public bool Endless(long owner) => Boosts(owner, DrugEffect.Endless);
        public bool Numb(long owner) => Boosts(owner, DrugEffect.Numb);
        public float NumbPart(long owner) => Numb(owner) ? Rules.numb_percent * 0.01f : 0f;
        public float Pace(long owner) => Boosts(owner, DrugEffect.Fast) ? Rules.fast_pace : Crashes(owner) ? Rules.crash_pace : 1f;

        /// <summary>Times harder that a punch is. Ready for when there is punching.</summary>
        public float Punch(long owner) => Boosts(owner, DrugEffect.Punch) ? Rules.punch_factor : 1f;
        public float Shake(long owner) => Crashes(owner) || InWave(owner) ? Rules.crash_shake_degrees : 0f;
        public float Blur(long owner) => Crashes(owner) ? Rules.crash_blur_percent * Mathf.Lerp(0.35f, 1f, users[owner].crash / Mathf.Max(1f, users[owner].crashWhole)) : InWave(owner) ? Rules.crash_blur_percent * 0.6f : 0f;

        public void Fill(long owner, BodyView view)
        {
            if (!users.TryGetValue(owner, out DrugUser u))
            {
                return;
            }
            Drug last = u.drug ?? (u.crash > 0f ? DrugBook.Find(u.lastDrug) : null);
            view.drug = last != null ? last.number : 0;
            view.boost = u.drug != null ? (float)Math.Max(0d, u.boostUntil - life.Clock()) : 0f;
            view.crash = u.crash;
            view.wave = u.wave;
        }

        // ---------------------------------------------------------------- help from the hospital

        private int DetoxCents(bool town)
        {
            return Mathf.RoundToInt(Rules.detox_cents * (town ? 1f + life.config.medical.npc_extra_percent * 0.01f : 1f));
        }

        public void ReceptionRows(LifePlayer player, MenuPage page)
        {
            DrugUser u = Of(player.owner);
            if (!Addicted(player.owner))
            {
                return;
            }
            bool town = life.Medical.DoctorsAtWork() == 0;
            if (u.detoxPaid)
            {
                page.Line("Your treatment against addiction is paid. " + (town ? "The doctor of the town can do it now." : "Ask a doctor to examine you."));
                if (town)
                {
                    page.Button("Start the treatment", "detoxnow");
                }
                return;
            }
            page.Line("You are addicted. It goes away slowly by itself; with a treatment it goes much faster.");
            page.Button("Treatment against addiction (" + Money.Format(DetoxCents(town)) + ")", "detox", true);
        }

        public string ReceptionAct(LifePlayer player, string act)
        {
            if (act != "detox" && act != "detoxnow")
            {
                return null;
            }
            DrugUser u = Of(player.owner);
            bool town = life.Medical.DoctorsAtWork() == 0;
            LifeChange change = new LifeChange();
            if (!Addicted(player.owner) || u.detoxPaid != (act == "detoxnow") || u.detoxPaid && !town)
            {
                return "Not now.";
            }
            if (!u.detoxPaid)
            {
                string no = life.Pay(player.client, DetoxCents(town), player.payCash, "Hospital", change);
                if (no != null)
                {
                    return no;
                }
            }
            u.detoxPaid = !town;
            if (town)
            {
                SetPoints(u, Points(u) - Rules.detox_points);
                u.wave = 0f;
            }
            Write(u, change);
            life.Store(change);
            Show(player);
            return !town ? "Paid. A doctor who examines you can do the treatment now." : Addicted(player.owner) ? "That was the first part. You are still addicted: come back for more." : "You are free of it. Stay away from it!";
        }

        public void DoctorRows(long patient, MenuPage page)
        {
            if (Of(patient).detoxPaid)
            {
                page.Button("Treatment against addiction (paid)", "detox");
            }
            else if (Addicted(patient))
            {
                page.Line("Addicted. The treatment against it is paid at the reception.");
            }
        }

        /// <summary>A real doctor does it better than the one of the town.</summary>
        public string DoctorAct(LifePlayer doctor, long patient, string act)
        {
            DrugUser u = Of(patient);
            if (act != "detox" || !u.detoxPaid)
            {
                return null;
            }
            u.detoxPaid = false;
            u.wave = 0f;
            SetPoints(u, Points(u) - Rules.detox_points * 1.4f);
            LifeChange change = new LifeChange();
            Write(u, change);
            life.Store(change);
            life.TellOwner(patient, Addicted(patient) ? "The doctor helped you. You are still a little addicted." : "The doctor helped you: you are free of it.");
            life.Notify(patient, LifeView.Body);
            life.Act(doctor);
            return "Done. " + (Addicted(patient) ? "They need another treatment later." : "They are free of it.");
        }
    }
}
