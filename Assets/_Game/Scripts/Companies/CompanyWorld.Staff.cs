using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Companies
{
    /// <summary>People who work in a company: asking, inviting, what they may do, and their pay at midnight out of the account of the company.</summary>
    public sealed partial class CompanyWorld
    {
        private const int MostStaff = 20;

        private void AddStaffMenus()
        {
            life.AddMenu("costaff", For(Rights.Hire), StaffPage, StaffAct);
            life.AddMenu("member", For(Rights.Hire), MemberPage, MemberAct);
            life.AddMenu("cojobs", (p, a) => life.CanReach(p.client, DeskKind.JobBoard) ? null : "Walk up to the job board first.", (p, a) => LookingPage(p), (p, a, act, t) => LookingAct(p, act));
        }

        private static void WriteStaff(LifeChange change, Company c, Staff s)
        {
            change.Write(LifeTables.CompanyStaff, c.id, s.account, (int)s.state, s.pay, s.rights, s.since, s.role, s.dayPay);
        }

        private static string RoleName(Company c, Staff s)
        {
            CompanyRole r = c.RoleOf(s.role);
            return r != null ? r.name : "Helper";
        }

        // ---------------------------------------------------------------- the people who run it

        private MenuPage StaffPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage
            {
                title = "Staff of " + c.name, text = "Staff who work at least " + life.config.jobs.minutes_needed + " minutes a day get their pay at midnight from the account of the company. They start at the cash register."
            };
            page.Button(c.listed ? "On the job board: yes (change to no)" : "On the job board: no (change to yes)", "listed");
            if (c.May(player.owner, Rights.Manage))
            {
                page.Button("Roles: rights and pay", "roles");
            }
            for (int i = 0; i < c.staff.Count; i++)
            {
                Staff s = c.staff[i];
                string name = life.NameOf(s.account);
                if (s.state == StaffState.Asked)
                {
                    page.Button("Hire " + name + ", who asked for work", "hire " + s.account);
                    page.Button("Say no to " + name, "no " + s.account);
                }
                else if (s.state == StaffState.Invited)
                {
                    page.Button("Take back the invitation to " + name, "no " + s.account);
                }
                else if (s.state == StaffState.Works)
                {
                    page.Button(name + "   " + RoleName(c, s) + "   " + Money.Format(s.pay) + " a day", "see " + s.account);
                }
            }
            for (int i = 0; i < c.owed.Count; i++)
            {
                page.Line("Owed to " + life.NameOf(c.owed[i].account) + " for " + c.owed[i].day + ": " + Money.Format(c.owed[i].cents));
            }
            page.input = "Name, username or citizen number";
            page.Button("Invite this person as " + c.Newcomer.name.ToLowerInvariant(), "typed invite");
            return page.Button("Back", "back");
        }

        private string StaffAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            if (act == "back")
            {
                life.GoTo("co:" + c.id);
                return null;
            }
            if (act == "roles")
            {
                life.GoTo("coroles:" + c.id);
                return null;
            }
            if (act == "listed")
            {
                if (c.closed)
                {
                    return ClosedText(c);
                }
                c.listed = !c.listed;
                LifeChange change = new LifeChange();
                WriteCompany(change, c);
                life.Store(change);
                return c.listed ? c.name + " is on the job board in the town hall." : c.name + " is not on the job board any more.";
            }
            if (act == "typed invite")
            {
                return Invite(c, life.FindPerson(typed));
            }
            string[] parts = act.Split(' ');
            if (parts.Length != 2 || !IdOf(parts[1], out long account))
            {
                return null;
            }
            if (parts[0] == "see")
            {
                life.GoTo("member:" + c.id + "." + account);
                return null;
            }
            return parts[0] == "hire" ? Accept(c, account, StaffState.Asked) : SayNo(c, account);
        }

        public string Invite(Company c, LifePerson who)
        {
            if (who == null || who.id == c.owner)
            {
                return who == null ? "Nobody has that name." : "The owner cannot be hired.";
            }
            Staff s = c.StaffOf(who.id);
            if (s != null && s.state == StaffState.Asked)
            {
                return Accept(c, who.id, StaffState.Asked);
            }
            if (s != null && s.state != StaffState.Left)
            {
                return s.state == StaffState.Works ? "That person already works here." : "That person is already invited.";
            }
            if (s != null && life.HasOpenDuty(who.id, c.Duty))
            {
                // Somebody who is invited is not paid at midnight: the day that was worked would be lost.
                return "That person still gets the pay of today. Invite them again after midnight.";
            }
            if (c.staff.Count >= MostStaff || c.closed)
            {
                return c.closed ? ClosedText(c) : "You have enough people.";
            }
            Join(c, who.id, s, StaffState.Invited);
            life.TellOwner(who.id, c.name + " wants to hire you as " + c.Newcomer.name.ToLowerInvariant() + " for " + Money.Format(c.Newcomer.pay)
                + " a day. Answer in the Company app on your phone or at the job board.");
            return "Invited. " + life.NameOf(who.id) + " can say yes on the phone or at the job board.";
        }

        private void Join(Company c, long account, Staff s, StaffState state)
        {
            LifeChange change = new LifeChange();
            bool fresh = s == null;
            if (fresh)
            {
                s = new Staff { account = account };
                c.staff.Add(s);
            }
            bool again = !fresh && s.state == StaffState.Left;
            s.state = state;
            s.since = life.Now();
            if (fresh || again)
            {
                TakeRole(change, c, s, c.Newcomer);
            }
            else
            {
                WriteStaff(change, c, s);
            }
            if (state == StaffState.Works && c.premises != null && !HasKey(account, c))
            {
                SetKeys(change, c, account, 1);
            }
            life.Store(change);
            Refresh(c);
        }

        /// <summary>The other side says yes: the company to somebody who asked, or somebody to an invitation.</summary>
        public string Accept(Company c, long account, StaffState from)
        {
            Staff s = c.StaffOf(account);
            if (s == null || s.state != from)
            {
                return "That is not open any more.";
            }
            Join(c, account, s, StaffState.Works);
            string name = life.NameOf(account);
            life.TellOwner(account, "You work for " + c.name + " now, as " + RoleName(c, s).ToLowerInvariant() + ". Start at the cash register"
                + (c.premises != null ? " in " + ShopFloor.Address(c.premises.building) : string.Empty) + ". You have a key.");
            if (from == StaffState.Invited)
            {
                life.TellOwner(c.owner, name + " works for " + c.name + " now.");
            }
            LifeWorld.Log(life.Person(account).username + " works for company " + c.id + ".");
            return from == StaffState.Asked ? name + " works here now." : "Welcome at " + c.name + "! Start at the cash register in the shop.";
        }

        private string SayNo(Company c, long account)
        {
            Staff s = c.StaffOf(account);
            if (s == null || s.state != StaffState.Asked && s.state != StaffState.Invited)
            {
                return "That is not open any more.";
            }
            c.staff.Remove(s);
            LifeChange change = new LifeChange();
            change.Delete(LifeTables.CompanyStaff, c.id, account);
            life.Store(change);
            Refresh(c);
            life.Notify(account, LifeView.Phone);
            return "Done.";
        }

        private MenuPage MemberPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg.Split('.')[0]);
            Staff s = Member(c, arg);
            MenuPage page = new MenuPage { title = s != null ? life.NameOf(s.account) : c.name };
            if (s == null)
            {
                return page.Line("This person does not work here any more.").Button("Back", "back");
            }
            page.text = "Works here since " + DutchTime.FromUtc(s.since).ToString("d-M-yyyy") + " as " + RoleName(c, s).ToLowerInvariant() + ", " + Money.Format(s.pay) + " a day. May: "
                + Rights.Text(s.rights) + ". Today: " + life.MinutesToday(s.account, c.Duty) + " minutes.";
            if (!MayChange(player, c, s))
            {
                return page.Line("Only the owner can change this.").Button("Back", "back");
            }
            for (int i = 0; i < c.roles.Count; i++)
            {
                CompanyRole r = c.roles[i];
                if (r.id != s.role && MayGive(player.owner, c, r.rights))
                {
                    page.Button("Make " + r.name.ToLowerInvariant() + "   " + Money.Format(r.pay) + " a day", "role " + r.id);
                }
            }
            page.Button("Fire " + life.NameOf(s.account), "fire", true);
            return page.Button("Back", "back");
        }

        private Staff Member(Company c, string arg)
        {
            string[] parts = arg.Split('.');
            Staff s = parts.Length == 2 && IdOf(parts[1], out long account) ? c.StaffOf(account) : null;
            return s != null && s.state == StaffState.Works ? s : null;
        }

        /// <summary>Whoever hires cannot change managers and others who hire, also not themselves.</summary>
        private static bool MayChange(LifePlayer player, Company c, Staff s)
        {
            return MayGive(player.owner, c, s.rights);
        }

        private string MemberAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg.Split('.')[0]);
            Staff s = Member(c, arg);
            if (s == null || act == "back")
            {
                life.GoTo("costaff:" + c.id);
                return null;
            }
            if (!MayChange(player, c, s))
            {
                return "Only the owner can change this.";
            }
            if (act == "fire")
            {
                life.GoTo("costaff:" + c.id);
                life.TellOwner(s.account, "You do not work for " + c.name + " any more.");
                string name = life.NameOf(s.account);
                PartWays(c, s);
                return name + " does not work here any more.";
            }
            CompanyRole role = act.StartsWith("role ", StringComparison.Ordinal) && IdOf(act.Substring(5), out long id) ? c.RoleOf(id) : null;
            if (role == null || !MayGive(player.owner, c, role.rights))
            {
                return null;
            }
            LifeChange change = new LifeChange();
            TakeRole(change, c, s, role);
            life.Store(change);
            life.TellOwner(s.account, "You are " + role.name.ToLowerInvariant() + " at " + c.name + " now, for " + Money.Format(role.pay) + " a day. You may: " + Rights.Text(role.rights) + ".");
            life.Notify(s.account, LifeView.Phone);
            return life.NameOf(s.account) + " is " + role.name.ToLowerInvariant() + " now.";
        }

        /// <summary>Quit or fired: work stops now, the key goes back, and a day that was worked long enough is still paid.</summary>
        public void PartWays(Company c, Staff s)
        {
            LifePlayer player = life.Player(life.ClientOf(s.account));
            if (player != null && player.duty == c.Duty)
            {
                life.EndDuty(player);
            }
            LifeChange change = new LifeChange();
            SetKeys(change, c, s.account, 0);
            if (life.HasOpenDuty(s.account, c.Duty))
            {
                s.state = StaffState.Left;
                s.rights = 0;
                WriteStaff(change, c, s);
            }
            else
            {
                c.staff.Remove(s);
                change.Delete(LifeTables.CompanyStaff, c.id, s.account);
            }
            life.Store(change);
            Refresh(c);
            life.Notify(s.account, LifeView.Phone);
        }

        // ---------------------------------------------------------------- the job board

        private MenuPage LookingPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Companies that look for people", text = "You can work for companies next to a job of the town. They pay for a day from " + life.config.jobs.minutes_needed + " minutes on." };
            InviteRows(player, page);
            foreach (Company c in companies.Values)
            {
                Staff s = c.StaffOf(player.owner);
                if (!c.listed || c.frozen || c.closed || c.owner == player.owner || s != null && s.state != StaffState.Left && s.state != StaffState.Asked)
                {
                    continue;
                }
                string where = c.premises != null ? " (" + ShopFloor.Address(c.premises.building) + ")" : string.Empty;
                if (s != null && s.state == StaffState.Asked)
                {
                    page.Line(c.name + where + ": you asked for work. Wait for the answer.");
                }
                else
                {
                    page.Button("Ask for work at " + c.name + where + ": " + c.Newcomer.name.ToLowerInvariant() + ", " + Money.Format(c.Newcomer.pay) + " a day", "ask " + c.id);
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("No company is looking for people now.");
            }
            return page.Button("Back to the job board", "back");
        }

        private void InviteRows(LifePlayer player, MenuPage page)
        {
            foreach (Company c in companies.Values)
            {
                Staff s = c.StaffOf(player.owner);
                if (s != null && s.state == StaffState.Invited)
                {
                    page.Button("Say yes: work for " + c.name + " as " + RoleName(c, s).ToLowerInvariant() + " for " + Money.Format(s.pay) + " a day", "yes " + c.id);
                    page.Button("Say no to " + c.name, "nothanks " + c.id);
                }
            }
        }

        private string LookingAct(LifePlayer player, string act)
        {
            if (act == "back")
            {
                life.GoTo("jobs");
                return null;
            }
            Company c = Chosen(act, "ask ");
            if (c == null)
            {
                return InviteAct(player, act);
            }
            Staff s = c.StaffOf(player.owner);
            if (!c.listed || c.closed || c.owner == player.owner || s != null && s.state != StaffState.Left || c.staff.Count >= MostStaff)
            {
                return "That is not possible now.";
            }
            if (s != null && life.HasOpenDuty(player.owner, c.Duty))
            {
                return c.name + " still pays you for today. Ask again after midnight.";
            }
            Join(c, player.owner, s, StaffState.Asked);
            life.TellOwner(c.owner, life.NameOf(player.owner) + " wants to work for " + c.name + ". Answer in the Company app.");
            return "You asked " + c.name + " for work. You hear from them.";
        }

        private string InviteAct(LifePlayer player, string act)
        {
            Company yes = Chosen(act, "yes ");
            Company no = Chosen(act, "nothanks ");
            Staff s = no?.StaffOf(player.owner);
            return yes != null ? Accept(yes, player.owner, StaffState.Invited) : s != null && s.state == StaffState.Invited ? SayNo(no, player.owner) : null;
        }

        // ---------------------------------------------------------------- work and pay

        private string StartWork(LifePlayer player, Company c)
        {
            return !c.Works(player.owner) ? "You do not work here." : c.frozen ? "The town froze this company." : life.BeginDuty(player, c.Duty, 0);
        }

        /// <summary>
        /// The pay for one day of company work, as part of the change that closes the day. Returns the cents; with not enough in the account they are written
        /// down as owed.
        /// </summary>
        public long PayWage(string duty, long account, string day, LifeChange change, out bool owed)
        {
            owed = false;
            Company c = OfDuty(duty);
            Staff s = c?.StaffOf(account);
            // A day that is written down as owed never counts again, also when its hours are still open.
            long cents = s == null || s.state < StaffState.Works || c.owed.Exists(o => o.account == account && o.day == day) ? 0 : Math.Max(s.pay, s.dayPay);
            if (cents <= 0)
            {
                return 0;
            }
            if (s.dayPay > 0)
            {
                s.dayPay = 0;
                WriteStaff(change, c, s);
            }
            owed = !PayPerson(c, account, day, cents, change);
            if (owed)
            {
                c.owed.Add(new OwedPay { account = account, day = day, cents = cents });
                change.Write(LifeTables.Owed, c.id, account, day, cents);
                Book(change, c, "owed", 0, 0, account, "Pay of " + Money.Format(cents) + " for " + life.NameOf(account) + " (" + day + ") could not be paid");
                life.TellOwner(c.owner, c.name + " could not pay " + life.NameOf(account) + " " + Money.Format(cents) + ". Put money in its account: after " + Rules.wage_unpaid_days
                    + " days the company closes and its goods are auctioned.");
                life.TellOwner(account, c.name + " could not pay you " + Money.Format(cents) + " yet. It is written down.");
            }
            Refresh(c);
            return cents;
        }

        private bool PayPerson(Company c, long account, string day, long cents, LifeChange change)
        {
            if (c.frozen || Funds(c) < cents || !Move(c.Account, MoneyKind.Bank, life.OpenAccount(account), MoneyKind.Bank, cents, "Pay from " + c.name, change))
            {
                return false;
            }
            change.Write(LifeTables.Pay, account, c.Duty, day, cents, life.Now(), string.Empty);
            Book(change, c, "pay", -cents, 0, account, life.NameOf(account) + ", " + day);
            life.Tax.Earned(account, cents, day, change);
            CompanyDay total = DayOf(c.id, Today);
            total.wages += cents;
            WriteDay(change, total);
            return true;
        }

        /// <summary>What the people and the town workers of a company earned today: they get it at midnight.</summary>
        private long EarnedToday(Company c)
        {
            long cents = c.workers.Bill;
            for (int i = 0; i < c.staff.Count; i++)
            {
                Staff s = c.staff[i];
                cents += s.state >= StaffState.Works && life.HasOpenDuty(s.account, c.Duty) ? Math.Max(s.pay, s.dayPay) : 0;
            }
            return cents;
        }

        /// <summary>Why this much cannot go to the owner now, or null: the pay of today stays in the account.</summary>
        internal string KeptForPay(Company c, long cents)
        {
            long earned = EarnedToday(c);
            long there = Funds(c);
            return earned > 0 && there >= cents && there - cents < earned ? Money.Format(earned) + " has to stay in the account of " + c.name + ": that is the pay of today." : null;
        }

        /// <summary>Pays what is still owed, the oldest first, as far as there is money. Returns how many.</summary>
        private int PayOwed(Company c, LifeChange change)
        {
            int paid = 0;
            c.owed.Sort((a, b) => string.CompareOrdinal(a.day, b.day));
            while (c.owed.Count > 0 && PayPerson(c, c.owed[0].account, c.owed[0].day, c.owed[0].cents, change))
            {
                OwedPay o = c.owed[0];
                c.owed.RemoveAt(0);
                change.Delete(LifeTables.Owed, c.id, o.account, o.day);
                life.TellOwner(o.account, c.name + " paid you the " + Money.Format(o.cents) + " of " + o.day + ".");
                paid++;
            }
            return paid;
        }
    }
}
