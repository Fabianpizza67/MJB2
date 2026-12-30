using System;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>
    /// Tying somebody up with a rope. It lasts half an hour at most, on the clock on the wall: it stays on when they leave the game, and runs on. They can
    /// work it loose, and everybody can cut them loose.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        private const float TieMetres = 2.6f;
        private const double StruggleSeconds = 1.5d;

        private float TiedMinutes(long owner)
        {
            CrimePerson p = Of(owner);
            return p.tiedUntil.HasValue ? Mathf.Max(0f, (float)(p.tiedUntil.Value - life.Now()).TotalMinutes) : 0f;
        }

        partial void TieRows(LifePlayer player, LifePlayer near, MenuPage page)
        {
            if (near.tied)
            {
                page.Button("Cut them loose", "crime cut " + near.owner, true);
                if (player.duty.Length == 0)
                {
                    page.Button(near.escortedBy == player.client ? "Let them stand here" : "Take them along", "crime lead " + near.owner);
                }
            }
            HoldRow(player, near, page);
            if (CanTie(player, near) && life.Items.Has(player.owner, Items.Rope))
            {
                page.Button("Tie their hands with a rope", "crime tie " + near.owner);
            }
        }

        private bool CanTie(LifePlayer player, LifePlayer near)
        {
            return player.duty.Length == 0 && !near.tied && !near.cuffed && !near.Riding && !life.Collapsed(near.client) && Yields(player, near);
        }

        private string Tie(LifePlayer player, string owner)
        {
            LifePlayer other = Close(player, owner, TieMetres);
            if (other == null)
            {
                return "They are too far away.";
            }
            string no = WhyNot(player, other.owner);
            if (no != null)
            {
                return no;
            }
            if (!CanTie(player, other) || !life.Items.Has(player.owner, Items.Rope))
            {
                return life.Items.Has(player.owner, Items.Rope) ? "They have to put their hands up first." : "You have no rope.";
            }
            Attacks(player);
            life.Tell(other.client, "Somebody starts to tie your hands!");
            return Start(player, Rules.tie_seconds, "You tie their hands. Stay close.", "It did not work: they got away.",
                () => life.Player(other.client) == other && Close(player, owner, TieMetres) == other && CanTie(player, other), () => Tied(player, other));
        }

        private string Tied(LifePlayer player, LifePlayer other)
        {
            LifeChange change = new LifeChange();
            if (WhyNot(player, other.owner) != null || !life.Items.PackOf(player.owner).Take(Items.Rope, 1, change))
            {
                return "It did not work.";
            }
            Bind(other, Rules.tie_minutes, player.owner, change, false);
            life.Items.Done(player.owner, change);
            life.Tell(other.client, "Your hands are tied. Keep pressing the key for punching to work the rope loose, or wait for somebody who cuts it.");
            life.WriteCrime("captive", life.Where(other.client), player.owner, other.owner, "tied up");
            return "They are tied. It holds for " + Mathf.RoundToInt(Rules.tie_minutes) + " minutes at most.";
        }

        private void Bind(LifePlayer other, float minutes, long by, LifeChange change, bool store)
        {
            CrimePerson p = Of(other.owner);
            p.tiedUntil = life.Now().AddMinutes(minutes);
            p.tiedBy = by;
            Write(p, change);
            if (store)
            {
                life.Store(change);
            }
            KnockDown(other, 0f);
            other.parcel = false;
            other.pallet = false;
            other.tied = true;
            life.ShowStatus(other);
            life.Notify(other.owner, LifeView.Task);
        }

        /// <summary>The rope is off, whatever the reason.</summary>
        public void Untie(LifePlayer player, string text)
        {
            CrimePerson p = Of(player.owner);
            if (!player.tied && !p.tiedUntil.HasValue)
            {
                return;
            }
            p.tiedUntil = null;
            p.tiedBy = 0;
            player.tied = false;
            LifeChange change = new LifeChange();
            Write(p, change);
            Protect(player.owner, change);
            life.Store(change);
            if (player.Led && !player.cuffed)
            {
                life.StopLeading(player, true);
            }
            life.ShowStatus(player);
            life.Notify(player.owner, LifeView.Task);
            if (text != null)
            {
                life.Tell(player.client, text);
            }
        }

        private string CutLoose(LifePlayer player, string owner)
        {
            LifePlayer other = Close(player, owner, TieMetres);
            if (other == null || !other.tied)
            {
                return "They are too far away.";
            }
            return Start(player, Rules.cut_seconds, "You cut the rope.", "The rope is still on.",
                () => life.Player(other.client) == other && other.tied && Close(player, owner, TieMetres) == other, () =>
                {
                    Untie(other, "Somebody cut the rope. You are free!");
                    return "They are free.";
                });
        }

        private string LeadTied(LifePlayer player, string owner)
        {
            LifePlayer other = Close(player, owner, TieMetres);
            if (other == null || !other.tied || player.duty.Length > 0)
            {
                return "They are too far away.";
            }
            if (other.escortedBy == player.client)
            {
                life.StopLeading(other, true);
                return "They stay here.";
            }
            return other.Led ? "Somebody else has them." : life.TakeAlong(player, other, false) ?? "They walk along with you.";
        }

        /// <summary>One pull at the rope. With a little luck it comes off.</summary>
        private string Struggle(LifePlayer player)
        {
            if (life.Clock() < player.fighter.blowAt)
            {
                return null;
            }
            player.fighter.blowAt = life.Clock() + StruggleSeconds;
            player.blow++;
            player.blowKind = BlowKind.Reload;
            life.ShowStatus(player);
            if (life.random.NextDouble() * Rules.struggle_tries < 1d)
            {
                Untie(player, "The rope comes off. You are free!");
            }
            return null;
        }

        partial void TiedSecond()
        {
            for (int i = life.Players.Count - 1; i >= 0; i--)
            {
                LifePlayer player = life.Players[i];
                if (!player.tied)
                {
                    continue;
                }
                if (TiedMinutes(player.owner) <= 0f)
                {
                    Untie(player, "The rope gives way. You are free!");
                }
                else if (player.bed >= 0 || life.IsDetained(player.owner) || life.Collapsed(player.client))
                {
                    // Whoever takes care of them takes the rope off.
                    Untie(player, null);
                }
            }
        }

        partial void JoinTied(LifePlayer player)
        {
            CrimePerson p = Of(player.owner);
            if (!p.tiedUntil.HasValue)
            {
                return;
            }
            if (p.tiedUntil.Value <= life.Now() || life.IsDetained(player.owner))
            {
                p.tiedUntil = null;
                p.tiedBy = 0;
                Store(p);
                return;
            }
            player.tied = true;
            life.Tell(player.client, "Your hands are still tied. Keep pressing the key for punching to work the rope loose.");
        }

        partial void LeaveTied(LifePlayer player)
        {
            if (player.tied && player.Led)
            {
                life.StopLeading(player, true);
            }
        }
    }
}
