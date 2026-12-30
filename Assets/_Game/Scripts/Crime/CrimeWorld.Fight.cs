using System;
using CityGame.Life;
using CityGame.Town;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>Punching, blocking and strokes with something in the hand.</summary>
    public sealed partial class CrimeWorld
    {
        private const double TakenSeconds = 9d;

        /// <summary>Two people look at each other enough to block. Replaceable for the self-tests.</summary>
        public Func<ulong, ulong, bool> Faces = LifeAim.Faces;

        /// <summary>Something that others see for a moment: blood, dust or splinters.</summary>
        public event Action<HitKind, Vector3, Vector3> HitSeen;

        private void Show(HitKind kind, Vector3 at, Vector3 way)
        {
            HitSeen?.Invoke(kind, at, way);
        }

        /// <summary>The key for punching. Also with something in the hand: then the free hand does it.</summary>
        public string Punch(ulong client)
        {
            LifePlayer player = life.Player(client);
            if (player != null && player.tied && !life.Collapsed(client))
            {
                return Struggle(player);
            }
            string no = life.Blocked(client);
            if (no != null || player == null)
            {
                return no;
            }
            if (player.crate || player.pallet || player.parcel)
            {
                return "Your hands are full.";
            }
            Strike(player, Weapons.Fist(Combat), BlowKind.Punch);
            return null;
        }

        /// <summary>A knife, a bat, a crowbar or a hammer in the hand.</summary>
        public void Swing(LifePlayer player, string item)
        {
            Strike(player, Weapons.Melee(Combat, item), item == Items.Knife ? BlowKind.Stab : BlowKind.Swing);
        }

        public void SetBlock(ulong client, bool on)
        {
            LifePlayer player = life.Player(client);
            if (player == null)
            {
                return;
            }
            on &= life.Blocked(client) == null && !player.crate && !player.pallet && !player.parcel && !player.handsUp;
            if (player.fighter.blocks != on)
            {
                player.fighter.blocks = on;
                life.ShowStatus(player);
            }
        }

        private void Strike(LifePlayer player, Blow blow, BlowKind kind)
        {
            Fighter f = player.fighter;
            if (life.Clock() < f.blowAt || f.reloadUntil > life.Clock())
            {
                return;
            }
            f.blowAt = life.Clock() + blow.wait;
            f.blocks = false;
            player.handsUp = false;
            player.blow++;
            player.blowKind = kind;
            life.ShowStatus(player);
            LifePlayer target = life.Player(life.PersonAimedAt(player.client, blow.reach));
            if (target != null)
            {
                Land(player, target, blow);
                return;
            }
            TownAgent agent = life.Town.AimedAt(player.client, blow.reach);
            if (agent != null)
            {
                string no = WhyNot(player, 0);
                if (no != null)
                {
                    TellOnce(player, no);
                    return;
                }
                Vector3 there = agent.now.at;
                life.Town.Struck(agent, player, blow.cause, blow.damage, blow.fist);
                Mark(player, there, blow);
                return;
            }
            if (life.IsNewHere(player.owner) || life.Medical.HitAbsent(player, blow.reach))
            {
                return;
            }
            StrikeThing(player, blow);
        }

        /// <summary>A blow that reaches somebody.</summary>
        private void Land(LifePlayer player, LifePlayer target, Blow blow)
        {
            string no = WhyNot(player, target.owner);
            if (no != null)
            {
                TellOnce(player, no);
                return;
            }
            if (life.Collapsed(target.client))
            {
                return;
            }
            Attacks(player);
            bool stopped = target.fighter.blocks && Faces(target.client, player.client);
            float damage = blow.damage * (stopped ? 1f - blow.block * 0.01f : 1f);
            Taken(target, stopped ? 0 : 1, blow.fist ? Combat.fist_knock_punches : Combat.melee_knock_strokes, blow.fist ? Combat.fist_down_seconds : life.config.law.knockout_seconds);
            Hurt(player, target, damage, blow.cause);
            Mark(player, life.Where(target.client) ?? Vector3.zero, blow);
            Note(player, target.owner, blow.cause);
        }

        private void Mark(LifePlayer player, Vector3 at, Blow blow)
        {
            Vector3 from = life.Where(player.client) ?? at;
            Show(blow.fist ? HitKind.Thud : blow.damage >= 8f ? HitKind.Blood : HitKind.Thud, at + Vector3.up * 1.2f, (at - from).normalized);
        }

        /// <summary>Counts what somebody got in a short time, and knocks them down when it is too much.</summary>
        private void Taken(LifePlayer target, int strokes, int most, float seconds)
        {
            Fighter f = target.fighter;
            f.taken = life.Clock() < f.takenUntil ? f.taken + strokes : strokes;
            f.takenUntil = life.Clock() + TakenSeconds;
            if (f.taken >= most)
            {
                f.taken = 0;
                KnockDown(target, seconds);
            }
        }

        public void KnockDown(LifePlayer target, float seconds)
        {
            target.downUntil = life.Clock() + seconds;
            target.handsUp = false;
            target.heldSlot = -1;
            target.crate = false;
            target.doing = null;
            target.fighter.blocks = false;
            target.fighter.trigger = false;
            StopJobs(target, "You are knocked down.");
            life.ShowStatus(target);
        }

        /// <summary>Damage by somebody. Whoever does not get up from it by themselves was killed, as far as the police is concerned; only fists just knock out.</summary>
        private void Hurt(LifePlayer player, LifePlayer target, float damage, string cause)
        {
            bool fists = cause == Weapons.PunchCause || cause == Weapons.ThrowCause;
            bool before = life.Collapsed(target.client);
            life.Hurt(target.client, damage, cause);
            if (before || !life.Collapsed(target.client))
            {
                return;
            }
            StopJobs(target, null);
            Protect(target.owner);
            LifeWorld.Log("Combat: account " + player.owner + (fists ? " knocked out" : " killed") + " account " + target.owner + " with " + cause + ".");
            if (!fists)
            {
                Killed(player, life.Where(target.client), target.owner, cause);
            }
        }

        /// <summary>A line in the crime log for an attack, but not for every single stroke.</summary>
        private void Note(LifePlayer player, long victim, string cause)
        {
            if (life.Clock() < player.fighter.noteAt || player.duty == Jobs.Police)
            {
                return;
            }
            player.fighter.noteAt = life.Clock() + 15d;
            life.WriteCrime("assault", life.Where(player.client), player.owner, victim, cause);
        }

        /// <summary>Somebody was killed. In the game they wake up in the hospital; for the police it is the worst there is.</summary>
        public void Killed(LifePlayer player, Vector3? at, long victim, string cause)
        {
            if (player.duty == Jobs.Police)
            {
                life.WriteCrime("shots", at, player.owner, victim, "by an officer at work");
                return;
            }
            CrimePerson p = Of(player.owner);
            p.kills++;
            Store(p);
            KillCounts(player);
            life.WriteCrime("murder", at, player.owner, victim, cause);
        }

        partial void KillCounts(LifePlayer player);
        partial void StopJobs(LifePlayer player, string why);
    }

    /// <summary>What a body does for a moment, so everybody sees it. The numbers are sent.</summary>
    public enum BlowKind : byte
    {
        Punch = 0,
        Swing = 1,
        Stab = 2,
        Throw = 3,
        Reload = 4
    }

    /// <summary>What is seen for a moment where something was hit. The numbers are sent.</summary>
    public enum HitKind : byte
    {
        Thud = 0,
        Blood = 1,
        Dust = 2,
        Glass = 3,
        Wood = 4,
        Metal = 5,

        /// <summary>A shot of an officer of the town: a flash and a bang.</summary>
        Shot = 6
    }
}
