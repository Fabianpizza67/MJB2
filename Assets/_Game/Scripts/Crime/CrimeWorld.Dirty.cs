using System;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>
    /// Stolen money. It is ordinary cash, and a number says how much of the cash of somebody is stolen. Clean notes are spent first; what is handed to somebody
    /// else, or dropped and found, stays stolen. A bank, a till and everybody who takes a lot of cash look at the notes.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        private const string Dropped = "dropped cash";

        /// <summary>We move stolen money ourselves and count it there.</summary>
        private bool counts;

        /// <summary>How much of the cash that was dropped last is stolen. Every heap on the ground remembers its own.</summary>
        private long dropped;

        private long CashOf(LifePlayer player)
        {
            return Wallets.Service.GetCash(life.WalletOf(player.client));
        }

        /// <summary>How much of the cash of somebody is stolen.</summary>
        public long DirtyOf(long owner)
        {
            if (!people.TryGetValue(owner, out CrimePerson p) || p.dirty <= 0)
            {
                return 0;
            }
            LifePlayer player = life.Player(life.ClientOf(owner));
            return player != null ? Math.Min(p.dirty, CashOf(player)) : p.dirty;
        }

        private LifePlayer PlayerWith(string account)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.WalletOf(life.Players[i].client) == account)
                {
                    return life.Players[i];
                }
            }
            return null;
        }

        /// <summary>Would there be stolen notes in this much cash? For whoever looks before they take it.</summary>
        public bool Marked(string account, long cents)
        {
            LifePlayer player = PlayerWith(account);
            long dirty = player != null ? DirtyOf(player.owner) : 0;
            return dirty > 0 && CashOf(player) - dirty < cents;
        }

        /// <summary>For the cash machine and the bank: why this cannot be put in, or null.</summary>
        public string WhyNoDeposit(ulong client, long cents)
        {
            LifePlayer player = life.Player(client);
            if (player == null || !Marked(life.WalletOf(client), cents))
            {
                return null;
            }
            long clean = Math.Max(0, CashOf(player) - DirtyOf(player.owner));
            return "The numbers of these notes are on a list: " + Money.Format(DirtyOf(player.owner)) + " of your cash is stolen. " + (clean > 0 ? "You can put in " + Money.Format(clean) + "." : "The bank does not take it.");
        }

        /// <summary>Cash from a crime, as part of a change. False (and nothing done) when there is not that much.</summary>
        public bool StolenCash(string from, MoneyKind kind, LifePlayer to, long cents, string reason, LifeChange change)
        {
            counts = true;
            bool moved;
            try
            {
                moved = cents > 0 && Wallets.Service.TryTransferBundled(from, kind, life.WalletOf(to.client), MoneyKind.Cash, cents, reason, change.money.Add);
            }
            finally
            {
                counts = false;
            }
            if (moved)
            {
                CrimePerson p = Of(to.owner);
                p.dirty = Math.Min(CashOf(to), p.dirty + cents);
                Write(p, change);
            }
            return moved;
        }

        /// <summary>Money moved somewhere: the stolen part of it goes along when the clean part is not enough.</summary>
        public void CashMoved(MoneyMove move)
        {
            if (counts || move.fromKind == MoneyKind.Cash == false && move.toKind == MoneyKind.Cash == false)
            {
                return;
            }
            if (move.reason == Dropped)
            {
                dropped = 0;
            }
            LifePlayer giver = move.fromKind == MoneyKind.Cash ? PlayerWith(move.from) : null;
            if (giver == null || !people.TryGetValue(giver.owner, out CrimePerson p) || p.dirty <= CashOf(giver))
            {
                return;
            }
            long over = p.dirty - CashOf(giver);
            p.dirty -= over;
            Store(p);
            LifePlayer other = move.toKind == MoneyKind.Cash ? PlayerWith(move.to) : null;
            if (other != null)
            {
                Of(other.owner).dirty += over;
                Store(Of(other.owner));
            }
            else if (move.reason == Dropped)
            {
                dropped = over;
            }
        }

        /// <summary>See <see cref="DirtyCash.Dropped"/>.</summary>
        public long TakeDropped()
        {
            long cents = dropped;
            dropped = 0;
            return cents;
        }

        /// <summary>See <see cref="DirtyCash.Found"/>: what was stolen when it was dropped is still stolen.</summary>
        public void FoundStolen(string account, long cents)
        {
            LifePlayer finder = cents > 0 ? PlayerWith(account) : null;
            if (finder != null)
            {
                Of(finder.owner).dirty = Math.Min(CashOf(finder), Of(finder.owner).dirty + cents);
                Store(Of(finder.owner));
            }
        }

        /// <summary>Money that is stolen goes first where nobody asks. Only call it when the cash is there.</summary>
        private void SpendDirty(LifePlayer player, long cents, LifeChange change)
        {
            CrimePerson p = Of(player.owner);
            if (p.dirty > 0)
            {
                p.dirty = Math.Max(0, p.dirty - cents);
                Write(p, change);
            }
        }

        /// <summary>The police takes stolen money that it finds on somebody. How much it was.</summary>
        public long TakeDirty(LifePlayer player, LifeChange change)
        {
            long cents = DirtyOf(player.owner);
            CrimePerson p = Of(player.owner);
            if (cents <= 0 || !Wallets.Service.TryTransferBundled(life.WalletOf(player.client), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, cents, "Taken by the police", change.money.Add))
            {
                return 0;
            }
            p.dirty = 0;
            Write(p, change);
            return cents;
        }
    }
}
