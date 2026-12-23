using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Races
{
    /// <summary>What somebody paid for a race that is not over: the entry fee, or a bet on a driver.</summary>
    public sealed class RaceStake
    {
        public const string Fee = "fee";
        public const string Bet = "bet";

        public long race;
        public long owner;
        public string kind;
        public long on;
        public long cents;
    }

    /// <summary>
    /// The pot. Every cent in it belongs to one stored stake; ending a race turns all its stakes into payments in one stored change. After a restart the
    /// stakes that are found go back to who paid them.
    /// </summary>
    public sealed partial class RaceWorld
    {
        public static readonly string Pot = WalletAccounts.ForShop("racing");

        private readonly List<RaceStake> stakes = new List<RaceStake>();
        private readonly List<RaceStake> orphans = new List<RaceStake>();
        private long nextLog = 1;
        private long nextRace = 1;

        public IReadOnlyList<RaceStake> Stakes => stakes;

        private void LoadMoney(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.RaceStakes))
            {
                RaceStake s = new RaceStake { race = r.Long(0), owner = r.Long(1), kind = r.Text(2), on = r.Long(3), cents = r.Long(4) };
                orphans.Add(s);
                nextRace = Math.Max(nextRace, s.race + 1);
            }
            foreach (LifeRow r in data.Rows(LifeTables.RaceLog))
            {
                nextLog = Math.Max(nextLog, r.Long(0) + 1);
                nextRace = Math.Max(nextRace, r.Long(2) + 1);
            }
        }

        private void Book(LifeChange change, long race, string kind, long owner, long cents, string detail)
        {
            change.Write(LifeTables.RaceLog, nextLog++, life.Now(), race, kind, owner, cents, detail.Length > 120 ? detail.Substring(0, 120) : detail);
        }

        /// <summary>Null when it is paid and stored.</summary>
        private string PayIn(LifePlayer player, long race, string kind, long on, long cents)
        {
            LifeChange change = new LifeChange();
            string no = life.Companies.PlayerPays(player, cents, player.payCash, Pot, kind == RaceStake.Fee ? "Race entry fee" : "Bet on a race", change, out _);
            if (no != null)
            {
                return no;
            }
            RaceStake s = new RaceStake { race = race, owner = player.owner, kind = kind, on = on, cents = cents };
            stakes.Add(s);
            change.Write(LifeTables.RaceStakes, s.race, s.owner, s.kind, s.on, s.cents, life.Now());
            Book(change, race, kind, player.owner, cents, on == 0 ? string.Empty : "on " + NameOf(on));
            life.Store(change);
            return null;
        }

        /// <summary>One payment out of the pot, as a part of a change. False when it could not be done.</summary>
        private bool PayOut(LifeChange change, long race, string kind, long owner, long cents, string reason)
        {
            if (cents <= 0)
            {
                return true;
            }
            CompanyWorld.Ready(Pot);
            if (!CompanyWorld.Move(Pot, MoneyKind.Bank, life.OpenAccount(owner), MoneyKind.Bank, cents, reason, change))
            {
                LifeWorld.Log("WARNING: " + cents + " cents of race " + race + " could not be paid to " + life.Person(owner).username + ".");
                return false;
            }
            Book(change, race, kind, owner, cents, reason);
            return true;
        }

        private void Refund(LifeChange change, RaceStake s, string why)
        {
            if (!PayOut(change, s.race, "refund", s.owner, s.cents, s.kind == RaceStake.Fee ? "Entry fee back" : "Bet back"))
            {
                // It stays stored, and the next start of the server tries again.
                stakes.Remove(s);
                return;
            }
            stakes.Remove(s);
            change.Delete(LifeTables.RaceStakes, s.race, s.owner, s.kind);
            life.TellOwner(s.owner, (s.kind == RaceStake.Fee ? "Your entry fee of " : "Your bet of ") + Money.Format(s.cents) + " came back: " + why);
        }

        private void RefundWhere(Predicate<RaceStake> which, string why)
        {
            List<RaceStake> back = stakes.FindAll(which);
            if (back.Count > 0)
            {
                LifeChange change = new LifeChange();
                for (int i = 0; i < back.Count; i++)
                {
                    Refund(change, back[i], why);
                }
                life.Store(change);
            }
        }

        private void PayOrphans()
        {
            if (orphans.Count == 0)
            {
                return;
            }
            stakes.AddRange(orphans);
            List<RaceStake> old = new List<RaceStake>(orphans);
            orphans.Clear();
            RefundWhere(old.Contains, "the race was interrupted.");
        }

        private long Sum(long race, string kind, long on = 0)
        {
            long sum = 0;
            for (int i = 0; i < stakes.Count; i++)
            {
                sum += stakes[i].race == race && stakes[i].kind == kind && (on == 0 || stakes[i].on == on) ? stakes[i].cents : 0;
            }
            return sum;
        }

        /// <summary>The prizes for so many finishers: together always exactly the pot. What nobody gets, and what is left of rounding, is for the winner.</summary>
        public static long[] Prizes(long pot, int finishers, int[] percent)
        {
            long[] prizes = new long[Math.Max(0, finishers)];
            long left = pot;
            for (int i = 1; i < prizes.Length && i < percent.Length; i++)
            {
                prizes[i] = pot * percent[i] / 100;
                left -= prizes[i];
            }
            if (prizes.Length > 0)
            {
                prizes[0] = left;
            }
            return prizes;
        }

        /// <summary>Everybody who bet on the winner shares all bets, by how much they bet. Together always exactly the pot.</summary>
        public static long[] Shares(long pot, long[] bets)
        {
            long[] shares = new long[bets.Length];
            long sum = 0;
            for (int i = 0; i < bets.Length; i++)
            {
                sum += bets[i];
            }
            long left = pot;
            int most = 0;
            for (int i = 0; i < bets.Length; i++)
            {
                shares[i] = sum > 0 ? (long)((decimal)pot * bets[i] / sum) : 0;
                left -= shares[i];
                most = bets[i] > bets[most] ? i : most;
            }
            if (bets.Length > 0)
            {
                shares[most] += left;
            }
            return shares;
        }

        /// <summary>The race is over: the fees to the first ones, the bets to who had it right.</summary>
        private void Settle(Race race, List<RaceDriver> order)
        {
            List<RaceStake> fees = stakes.FindAll(s => s.race == race.id && s.kind == RaceStake.Fee);
            List<RaceStake> bets = stakes.FindAll(s => s.race == race.id && s.kind == RaceStake.Bet);
            List<RaceStake> right = bets.FindAll(s => s.on == order[0].owner);
            LifeChange change = new LifeChange();
            long[] prizes = Prizes(Sum(race.id, RaceStake.Fee), order.Count, Rules.prize_percent);
            bool paid = true;
            for (int i = 0; i < order.Count; i++)
            {
                order[i].prize = prizes[i];
                paid &= PayOut(change, race.id, "prize", order[i].owner, prizes[i], "Prize, place " + (i + 1));
            }
            if (paid)
            {
                Close(change, fees);
            }
            if (right.Count == 0)
            {
                for (int i = 0; i < bets.Count; i++)
                {
                    Refund(change, bets[i], "nobody had the winner right.");
                }
            }
            else
            {
                long[] shares = Shares(Sum(race.id, RaceStake.Bet), right.ConvertAll(s => s.cents).ToArray());
                paid = true;
                for (int i = 0; i < right.Count; i++)
                {
                    paid &= PayOut(change, race.id, "payout", right[i].owner, shares[i], "Won a bet on " + NameOf(order[0].owner));
                    life.TellOwner(right[i].owner, "You had the winner right: " + Money.Format(shares[i]) + ".");
                }
                if (paid)
                {
                    Close(change, bets);
                }
            }
            stakes.RemoveAll(s => s.race == race.id);
            life.Store(change);
        }

        private static void Close(LifeChange change, List<RaceStake> done)
        {
            for (int i = 0; i < done.Count; i++)
            {
                change.Delete(LifeTables.RaceStakes, done[i].race, done[i].owner, done[i].kind);
            }
        }
    }
}
