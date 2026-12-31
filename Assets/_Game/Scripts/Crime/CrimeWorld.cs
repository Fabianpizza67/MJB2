using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>What is remembered of somebody, also after they leave.</summary>
    public sealed class CrimePerson
    {
        public long owner;

        /// <summary>How much of their cash is stolen. Never more than the cash they have, see <see cref="CrimeWorld.DirtyOf"/>.</summary>
        public long dirty;
        public DateTime? safeUntil;
        public DateTime? tiedUntil;
        public long tiedBy;
        public int kills;
        public string washDay = string.Empty;
        public long washed;
        public string gunsDay = string.Empty;
        public int guns;
    }

    /// <summary>What somebody does with fists and weapons now. Gone when they leave.</summary>
    public sealed class Fighter
    {
        public double blowAt;
        public bool blocks;

        /// <summary>Punches and strokes that landed on this person in a short time.</summary>
        public int taken;
        public double takenUntil;

        public bool trigger;
        public double shotAt;
        public double reloadUntil = -1d;
        public int reloadSlot;
        public double noteAt;

        /// <summary>Degrees that the next shot can be off because of the ones before it.</summary>
        public float kick;
        public double kickAt;

        public double toldAt;
        public ulong heldUpBy = ulong.MaxValue;
        public double heldUpUntil;
        public double heldUpToldAt = -1000d;
    }

    /// <summary>
    /// Server only: fighting, guns, breaking things, robbing people and places, and what the police finds of it. This file: who may do something to whom, and
    /// what is remembered. The other files of CrimeWorld each have one subject. Only the server decides; a client says which key was pressed.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        private readonly LifeWorld life;
        private readonly Dictionary<long, CrimePerson> people = new Dictionary<long, CrimePerson>();
        private readonly Dictionary<string, DateTime> waits = new Dictionary<string, DateTime>();
        private long nextId = 1;

        public CrimeRules Rules => life.config.crime;
        public CombatRules Combat => life.config.combat;

        public CrimeWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(CrimeTables.People))
            {
                people[r.Long(0)] = new CrimePerson
                {
                    owner = r.Long(0), dirty = Math.Max(0, r.Long(1)), safeUntil = r.Time(2), tiedUntil = r.Time(3), tiedBy = r.Long(4), kills = r.Int(5), washDay = r.Text(6), washed = r.Long(7),
                    gunsDay = r.Text(8), guns = r.Int(9)
                };
            }
            foreach (LifeRow r in data.Rows(CrimeTables.Waits))
            {
                waits[r.Text(0)] = r.Time(1) ?? DateTime.UtcNow;
            }
            LoadBroken(data);
            LoadEvidence(data);
            LoadMoney(data);
            LoadDocks(data);
            AddMenus();
            AddBooks();
        }

        partial void LoadEvidence(LifeData data);
        partial void LoadMoney(LifeData data);
        partial void LoadDocks(LifeData data);
        partial void AddMenus();
        partial void AddBooks();

        private long Seen(long id)
        {
            nextId = Math.Max(nextId, id + 1);
            return id;
        }

        public CrimePerson Of(long owner)
        {
            if (!people.TryGetValue(owner, out CrimePerson p))
            {
                people[owner] = p = new CrimePerson { owner = owner };
            }
            return p;
        }

        private static void Write(CrimePerson p, LifeChange change)
        {
            change.Write(CrimeTables.People, p.owner, p.dirty, p.safeUntil, p.tiedUntil, p.tiedBy, p.kills, p.washDay, p.washed, p.gunsDay, p.guns);
        }

        private void Store(CrimePerson p)
        {
            LifeChange change = new LifeChange();
            Write(p, change);
            life.Store(change);
        }

        // ---------------------------------------------------------------- waiting times that survive a restart

        /// <summary>Minutes until something can be done again, 0 when it can be done now.</summary>
        public int WaitMinutes(string name)
        {
            return waits.TryGetValue(name, out DateTime until) && until > life.Now() ? Mathf.CeilToInt((float)(until - life.Now()).TotalMinutes) : 0;
        }

        /// <summary>For the other parts of the game: this cannot happen again for so long, also after a restart.</summary>
        public void SetWait(string name, float minutes, LifeChange change)
        {
            Wait(name, minutes, change);
        }

        private void Wait(string name, float minutes, LifeChange change)
        {
            DateTime until = life.Now().AddMinutes(minutes);
            waits[name] = until;
            change.Write(CrimeTables.Waits, name, until);
        }

        private float tidyIn = 60f;

        /// <summary>Waiting times that are over are not kept.</summary>
        private void Tidy()
        {
            List<string> over = null;
            foreach (KeyValuePair<string, DateTime> wait in waits)
            {
                if (wait.Value < life.Now())
                {
                    (over = over ?? new List<string>()).Add(wait.Key);
                }
            }
            if (over == null)
            {
                return;
            }
            LifeChange change = new LifeChange();
            for (int i = 0; i < over.Count; i++)
            {
                waits.Remove(over[i]);
                change.Delete(CrimeTables.Waits, over[i]);
            }
            life.Store(change);
        }

        // ---------------------------------------------------------------- who is left alone

        /// <summary>Why this person cannot do somebody anything now, or null. An officer at work who uses the gear of the police is never asked.</summary>
        public string WhyNot(LifePlayer actor, long victim)
        {
            if (victim == 0 || victim == actor.owner)
            {
                return null;
            }
            if (life.IsNewHere(victim))
            {
                return "They are new here. Leave them alone.";
            }
            if (life.IsDetained(victim))
            {
                return "They are with the police. Leave them alone.";
            }
            return IsSafe(victim) ? "Somebody just did them wrong. Leave them alone for a while." : null;
        }

        public bool IsSafe(long owner)
        {
            return people.TryGetValue(owner, out CrimePerson p) && p.safeUntil.HasValue && p.safeUntil.Value > life.Now();
        }

        /// <summary>After a crime somebody is left alone for a while.</summary>
        private void Protect(long owner, LifeChange change = null)
        {
            if (owner == 0 || Rules.safe_minutes <= 0f)
            {
                return;
            }
            CrimePerson p = Of(owner);
            p.safeUntil = life.Now().AddMinutes(Rules.safe_minutes);
            LifeChange mine = change ?? new LifeChange();
            Write(p, mine);
            if (change == null)
            {
                life.Store(mine);
            }
        }

        /// <summary>Whoever does something to others is not protected any more.</summary>
        private void Attacks(LifePlayer actor)
        {
            life.EndProtection(actor.owner);
            if (IsSafe(actor.owner))
            {
                CrimePerson p = Of(actor.owner);
                p.safeUntil = null;
                Store(p);
            }
        }

        /// <summary>Says why something is not possible, but not with every stroke.</summary>
        private void TellOnce(LifePlayer player, string text)
        {
            if (life.Clock() > player.fighter.toldAt)
            {
                player.fighter.toldAt = life.Clock() + 4d;
                life.Tell(player.client, text);
            }
        }

        // ---------------------------------------------------------------- coming, leaving, time

        public void Join(LifePlayer player)
        {
            JoinTied(player);
            JoinBroken(player);
            JoinMoney(player);
        }

        public void Leave(LifePlayer player)
        {
            LeaveTied(player);
            LeaveJobs(player);
            LeaveMoney(player);
            LeaveDocks(player);
        }

        partial void JoinTied(LifePlayer player);
        partial void JoinMoney(LifePlayer player);
        partial void LeaveTied(LifePlayer player);
        partial void LeaveJobs(LifePlayer player);
        partial void LeaveMoney(LifePlayer player);
        partial void LeaveDocks(LifePlayer player);
        partial void DocksSecond();
        partial void TiedSecond();
        partial void JobsSecond();
        partial void MoneySecond();
        partial void EvidenceSecond();
        partial void HoldUpSecond();

        public void Second()
        {
            BrokenSecond();
            HoldUpSecond();
            TiedSecond();
            JobsSecond();
            MoneySecond();
            EvidenceSecond();
            DocksSecond();
            tidyIn -= 1f;
            if (tidyIn <= 0f)
            {
                tidyIn = 60f;
                Tidy();
            }
        }

        /// <summary>Every frame of the server: guns that keep shooting, and reloading.</summary>
        public void Step()
        {
            for (int i = life.Players.Count - 1; i >= 0; i--)
            {
                StepGun(life.Players[i]);
            }
        }
    }
}
