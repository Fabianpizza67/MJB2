using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>Citizens who hold a criminal, shots of the police, many people killed in a short time, and cleaning stolen money.</summary>
    public sealed partial class CrimeWorld
    {
        private const double CriminalMinutes = 15d;
        private const float PolicePart = 0.6f;

        private struct KilledAt
        {
            public long by;
            public DateTime at;
        }

        /// <summary>Stolen money that went through the register of a company.</summary>
        private sealed class WashLine
        {
            public long id;
            public DateTime at;
            public long company;
            public long account;
            public long cents;
        }

        private readonly List<KilledAt> killed = new List<KilledAt>();
        private readonly List<WashLine> washes = new List<WashLine>();

        partial void MoreLaw(LifePlayer player, string act, string rest, ref string answer)
        {
            switch (act)
            {
                case "hold": answer = Hold(player, rest); break;
                case "traces": answer = FindTraces(player); break;
                case "frisk": answer = Frisk(player, rest); break;
            }
        }

        // ---------------------------------------------------------------- citizens

        /// <summary>Somebody did something serious a short time ago, or the police is after them now.</summary>
        public bool IsCriminal(long owner, out string kind)
        {
            for (int i = life.Crimes.Count - 1; i >= 0 && (life.Now() - life.Crimes[i].at).TotalMinutes < CriminalMinutes; i--)
            {
                if (life.Crimes[i].actor == owner && Leaves(life.Crimes[i].kind) && life.Crimes[i].detail != "by an officer at work")
                {
                    kind = life.Crimes[i].kind;
                    return !life.IsDetained(owner);
                }
            }
            kind = "robbery";
            LifePlayer player = life.Player(life.ClientOf(owner));
            return player != null && life.Town.IsChased(player.client);
        }

        private void HoldRow(LifePlayer player, LifePlayer near, MenuPage page)
        {
            if (CanTie(player, near) && IsCriminal(near.owner, out _) && !IsCriminal(player.owner, out _))
            {
                page.Button("Hold them for the police", "crime hold " + near.owner, true);
            }
        }

        private string Hold(LifePlayer player, string owner)
        {
            LifePlayer other = Close(player, owner, TieMetres);
            if (other == null || !CanTie(player, other))
            {
                return other == null ? "They are too far away." : "They have to lie on the ground or put their hands up first.";
            }
            if (!IsCriminal(other.owner, out _) || IsCriminal(player.owner, out _))
            {
                return "You have no right to do that.";
            }
            life.Tell(other.client, "Somebody holds you for the police!");
            return Start(player, Rules.tie_seconds, "You hold them. Stay close.", "They got away.",
                () => life.Player(other.client) == other && Close(player, owner, TieMetres) == other && CanTie(player, other), () => Held(player, other));
        }

        private string Held(LifePlayer player, LifePlayer other)
        {
            if (!IsCriminal(other.owner, out string kind))
            {
                return "You have to let them go.";
            }
            Bind(other, Rules.hold_minutes, player.owner, new LifeChange(), true);
            life.Tell(other.client, "A citizen holds you for the police. They have to come within " + Mathf.RoundToInt(Rules.hold_minutes) + " minutes.");
            LifeWorld.Log("Crime: account " + player.owner + " holds account " + other.owner + " for the police.");
            Vector3 at = life.Where(other.client) ?? Vector3.zero;
            life.AlertPolice("A citizen holds somebody for the police, " + LifeWorld.PlaceName(at) + ".");
            life.Town.Alarm(kind, at, other);
            return "You hold them. The police know where, and have " + Mathf.RoundToInt(Rules.hold_minutes) + " minutes to come.";
        }

        // ---------------------------------------------------------------- the police shoots

        /// <summary>An officer or a soldier of the town shoots at somebody who does not put a gun away.</summary>
        public void ShotByPolice(LifePlayer target, Vector3 from, bool hits, bool soldier)
        {
            Vector3 at = life.Where(target.client) ?? from;
            Vector3 way = (at - from).normalized;
            Show(HitKind.Shot, from + Vector3.up * 1.4f + way * 0.5f, way);
            if (!hits || life.Collapsed(target.client))
            {
                return;
            }
            Show(HitKind.Blood, at + Vector3.up * 1.2f, way);
            life.Hurt(target.client, (soldier ? life.config.guns.carbine.damage : life.config.guns.pistol.damage) * PolicePart, Weapons.ShotCause);
            Taken(target, 1, Combat.gun_knock_hits, life.config.law.knockout_seconds);
            LifeWorld.Log("Combat: the police of the town hit account " + target.owner + ".");
        }

        partial void KillCounts(LifePlayer player)
        {
            killed.RemoveAll(k => (life.Now() - k.at).TotalMinutes > Rules.army_minutes);
            killed.Add(new KilledAt { by = player.owner, at = life.Now() });
            int n = 0;
            for (int i = 0; i < killed.Count; i++)
            {
                n += killed[i].by == player.owner ? 1 : 0;
            }
            if (n >= Rules.army_kills && Rules.army_soldiers > 0)
            {
                life.Town.Army(player);
            }
        }

        // ---------------------------------------------------------------- cleaning money

        partial void LoadMoney(LifeData data)
        {
            foreach (LifeRow r in data.Rows(CrimeTables.Washed))
            {
                washes.Add(new WashLine { id = Seen(r.Long(0)), at = r.Time(1) ?? DateTime.UtcNow, company = r.Long(2), account = r.Long(3), cents = r.Long(4) });
            }
            LoadDrawers(data);
        }

        partial void LoadDrawers(LifeData data);

        partial void MoneySecond()
        {
            foreach (LifePlayer player in life.Players)
            {
                if (people.TryGetValue(player.owner, out CrimePerson p) && p.dirty > 0 && p.dirty > CashOf(player))
                {
                    p.dirty = CashOf(player);
                    Store(p);
                }
            }
            if (washes.Count > 0 && washes[0].at.AddDays(Rules.books_days) < life.Now())
            {
                life.Store(new LifeChange().Delete(CrimeTables.Washed, washes[0].id));
                washes.RemoveAt(0);
            }
        }

        private string Today => DutchTime.Day(life.Now());

        /// <summary>What somebody can still put through a register now: the notes in their pocket, or those in the drawer of the supermarket.</summary>
        private long Washable(LifePlayer player, Till till)
        {
            CrimePerson p = Of(player.owner);
            long today = p.washDay == Today ? p.washed : 0;
            return Math.Max(0, Math.Min(Math.Min(till.company != null ? DirtyOf(player.owner) : DrawerOf(till.id), Rules.launder_most_cents), Rules.launder_day_cents - today));
        }

        /// <summary>At the register of a company of a player.</summary>
        public void TillRows(LifePlayer player, Company c, MenuPage page)
        {
            TillRows(player, Till.Of(c), page);
        }

        private void TillRows(LifePlayer player, Till till, MenuPage page)
        {
            if (player.duty == Jobs.Police)
            {
                page.Button("Check the books for stolen money", "audit");
            }
            else if (till.May(player.owner) && (till.company != null ? DirtyOf(player.owner) : DrawerOf(till.id)) > 0)
            {
                long cents = Washable(player, till);
                if (cents > 0)
                {
                    page.Button("Put " + Money.Format(cents) + " of stolen money through the register (" + Mathf.RoundToInt(Rules.launder_cost_percent) + "% is lost)", "wash");
                }
                else
                {
                    page.Line("More stolen money today would be noticed.");
                }
            }
        }

        private bool Stays(LifePlayer player, Vector3 at)
        {
            return life.Where(player.client) is Vector3 now && (now - at).sqrMagnitude < 25f;
        }

        public string Wash(LifePlayer player, Company c)
        {
            return Wash(player, Till.Of(c));
        }

        private string Wash(LifePlayer player, Till c)
        {
            if (player.duty == Jobs.Police || !c.May(player.owner) || c.Frozen || Washable(player, c) <= 0)
            {
                return "That is not possible now.";
            }
            Vector3 at = life.Where(player.client) ?? Vector3.zero;
            return Start(player, 8f, "You write sales that never happened. Stay at the register.", "You stopped. Nothing is booked.", () => Stays(player, at), () => Washed(player, c));
        }

        private string Washed(LifePlayer player, Till c)
        {
            long cents = Washable(player, c);
            LifeChange change = new LifeChange();
            CrimePerson p = Of(player.owner);
            bool pocket = c.company != null;
            if (cents <= 0 || c.Frozen || !c.May(player.owner)
                || !(pocket ? Wallets.Service.TryTransferBundled(life.WalletOf(player.client), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, cents, "Into the register", change.money.Add) : TakeFromDrawer(c.id, cents, change)))
            {
                return "That is not possible now.";
            }
            p.dirty = pocket ? Math.Max(0, p.dirty - cents) : p.dirty;
            p.washed = (p.washDay == Today ? p.washed : 0) + cents;
            p.washDay = Today;
            Write(p, change);
            Vector3 at = life.Where(player.client) ?? Vector3.zero;
            if (Chance(Rules.launder_notice_percent))
            {
                life.Store(change);
                Prove("dirty_money", "books", player.owner, at, 0, c.name);
                life.AlertPolice("The tax office took " + Money.Format(cents) + " at " + c.name + ": sales that never happened.");
                LifeWorld.Log("Crime: cleaning " + cents + " cents by account " + player.owner + " at company " + c.id + " was noticed.");
                return "The tax office calls: these sales never happened! The money is gone, and the police know it.";
            }
            long clean = cents - (long)Math.Round(cents * (double)Rules.launder_cost_percent / 100d);
            if (pocket)
            {
                life.Companies.CashSales(c.company, clean, change);
            }
            else if (clean > 0)
            {
                Wallets.Service.TryTransferBundled(WalletAccounts.External, MoneyKind.Bank, c.account, MoneyKind.Bank, clean, "sale", change.money.Add);
            }
            WashLine line = new WashLine { id = nextId++, at = life.Now(), company = c.id, account = player.owner, cents = cents };
            washes.Add(line);
            change.Write(CrimeTables.Washed, line.id, line.at, line.company, line.account, line.cents, false);
            life.Store(change);
            LifeWorld.Log("Crime: account " + player.owner + " cleaned " + cents + " cents at company " + c.id + ".");
            return Money.Format(clean) + " of clean money is in the account of " + c.name + ". The books show it for " + Mathf.RoundToInt(Rules.books_days) + " days.";
        }

        public string Audit(LifePlayer officer, Company c)
        {
            return Audit(officer, Till.Of(c));
        }

        private string Audit(LifePlayer officer, Till c)
        {
            if (officer.duty != Jobs.Police)
            {
                return "Only for police officers at work.";
            }
            Vector3 at = life.Where(officer.client) ?? Vector3.zero;
            life.TellOwner(c.owner, "An officer looks at the books of " + c.name + ".");
            return Start(officer, 8f, "You compare the books with the shelves.", "You stopped looking.", () => Stays(officer, at) && officer.duty == Jobs.Police, () => Audited(officer, c, at));
        }

        private string Audited(LifePlayer officer, Till c, Vector3 at)
        {
            LifeChange change = new LifeChange();
            long sum = 0;
            for (int i = washes.Count - 1; i >= 0; i--)
            {
                WashLine line = washes[i];
                if (line.company != c.id)
                {
                    continue;
                }
                sum += line.cents;
                Prove("dirty_money", "books", line.account, at, officer.owner, c.name);
                change.Delete(CrimeTables.Washed, line.id);
                washes.RemoveAt(i);
            }
            long notes = DrawerOf(c.id);
            string payers = EmptyDrawer(c.id, change);
            if (sum == 0 && payers == null)
            {
                return "The books of " + c.name + " are in order.";
            }
            long taken = sum == 0 ? 0 : c.company != null ? life.Companies.TakeStolen(c.company, sum, change) : TakeCleaned(c.account, sum, change);
            life.Store(change);
            LifeWorld.Log("Crime: officer " + officer.owner + " took " + (taken + notes) + " cents at " + c.name + ".");
            life.TellOwner(c.owner, "The police found stolen money in the books of " + c.name + " and took " + Money.Format(taken + notes) + ".");
            string found = payers != null ? Money.Format(notes) + " of stolen notes from the drawer is taken. The receipts say who paid with them: " + payers + "." : string.Empty;
            if (sum == 0)
            {
                return found;
            }
            return "Sales of " + Money.Format(sum) + " never happened. " + Money.Format(taken) + " is taken from the account of the company, and who did it is in the files." + (found.Length > 0 ? " " + found : string.Empty);
        }

        /// <summary>The police takes cleaned money out of the account of the supermarket, as much as there is.</summary>
        private static long TakeCleaned(string account, long cents, LifeChange change)
        {
            cents = Math.Min(cents, Wallets.Service.GetBank(account));
            return cents > 0 && Wallets.Service.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cents, "Taken by the police", change.money.Add) ? cents : 0;
        }
    }
}
