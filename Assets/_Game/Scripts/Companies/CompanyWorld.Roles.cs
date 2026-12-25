using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>Roles: the boss makes them, ticks what they may do, sets the pay for a day, and chooses which one a newcomer gets.</summary>
    public sealed partial class CompanyWorld
    {
        private const int LongestRole = 24;

        /// <summary>Rows that the server had to make while it was loading. Stored at the first second.</summary>
        private LifeChange starting = new LifeChange();

        private void AddRoleMenus()
        {
            life.AddMenu("coroles", For(Rights.Manage), RolesPage, RolesAct);
            life.AddMenu("corole", For(Rights.Manage), RolePage, RoleAct);
        }

        // ---------------------------------------------------------------- the first roles

        /// <summary>The roles a new company of this kind starts with. The boss can change all of them.</summary>
        private void FirstRoles(Company c, LifeChange change)
        {
            for (int i = 0; i < c.type.roles.Length; i++)
            {
                FirstRole first = c.type.roles[i];
                long pay = Math.Min(CompanyRules.Part(Rules.wage_cents, first.pay), Rules.max_wage_cents);
                c.roles.Add(new CompanyRole { id = i + 1, name = first.name, rights = first.rights, pay = pay });
                WriteRole(change, c, c.roles[i]);
            }
        }

        /// <summary>
        /// While loading. People from before there were roles keep exactly the pay and the rights they had: every combination becomes a role.
        /// </summary>
        private void MakeRoles(Company c)
        {
            if (c.roles.Count == 0)
            {
                FirstRoles(c, starting);
                c.oldDebt = c.owed.Count > 0;
            }
            for (int i = 0; i < c.staff.Count; i++)
            {
                Staff s = c.staff[i];
                if (s.state == StaffState.Left)
                {
                    // Only waits for the last pay, with the numbers of then.
                    continue;
                }
                CompanyRole role = c.RoleOf(s.role);
                if (role != null)
                {
                    s.pay = role.pay;
                    s.rights = role.rights;
                    continue;
                }
                role = c.roles.Find(r => r.pay == s.pay && r.rights == s.rights);
                if (role == null)
                {
                    role = new CompanyRole { id = NextRole(c), name = FreeRoleName(c, (s.rights & Rights.Manage) != 0 ? "Manager" : "Helper"), rights = s.rights, pay = s.pay };
                    c.roles.Add(role);
                    WriteRole(starting, c, role);
                }
                s.role = role.id;
                WriteStaff(starting, c, s);
            }
        }

        private static long NextRole(Company c)
        {
            long next = 1;
            for (int i = 0; i < c.roles.Count; i++)
            {
                next = Math.Max(next, c.roles[i].id + 1);
            }
            return next;
        }

        private static string FreeRoleName(Company c, string wish)
        {
            string name = wish;
            for (int n = 2; c.roles.Exists(r => string.Equals(r.name, name, StringComparison.OrdinalIgnoreCase)); n++)
            {
                name = wish + " " + n;
            }
            return name;
        }

        // ---------------------------------------------------------------- the list

        /// <summary>Only the owner hands out boxes with which somebody could give themselves more.</summary>
        private static bool MayGive(long account, Company c, int rights)
        {
            return account == c.owner || (rights & Rights.OwnerOnly) == 0;
        }

        private static string RoleText(CompanyRole r)
        {
            return r.name + "   " + Money.Format(r.pay) + " a day   (" + Rights.Text(r.rights) + ")";
        }

        private MenuPage RolesPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Roles of " + c.name, text = "What people may do and what they earn. Newcomers start as " + c.Newcomer.name + "." };
            for (int i = 0; i < c.roles.Count; i++)
            {
                page.Button(RoleText(c.roles[i]), "see " + c.roles[i].id);
            }
            if (c.roles.Count < Rules.most_roles)
            {
                page.input = "Name of a new role";
                page.Button("Make this role", "typed make");
            }
            return page.Button("Back", "back");
        }

        private string RolesAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            if (act == "typed make")
            {
                return MakeRole(c, typed);
            }
            life.GoTo(act.StartsWith("see ", StringComparison.Ordinal) ? "corole:" + c.id + "." + act.Substring(4) : "costaff:" + c.id);
            return null;
        }

        private string RoleNameProblem(Company c, ref string name, CompanyRole self)
        {
            name = System.Text.RegularExpressions.Regex.Replace((name ?? string.Empty).Trim(), "\\s+", " ");
            if (name.Length < 2 || name.Length > LongestRole)
            {
                return "A name has 2 to " + LongestRole + " characters.";
            }
            for (int i = 0; i < name.Length; i++)
            {
                if (!char.IsLetterOrDigit(name[i]) && name[i] != ' ' && name[i] != '-' || name[i] > 0x24F)
                {
                    return "Use only letters, digits and spaces.";
                }
            }
            if (NameFilter.FromResources().IsBad(name))
            {
                return "That name is not allowed.";
            }
            string wish = name;
            return c.roles.Exists(r => r != self && string.Equals(r.name, wish, StringComparison.OrdinalIgnoreCase)) ? "There is already a role with that name." : null;
        }

        public string MakeRole(Company c, string name)
        {
            if (c.roles.Count >= Rules.most_roles)
            {
                return "A company has at most " + Rules.most_roles + " roles.";
            }
            string no = RoleNameProblem(c, ref name, null);
            if (no != null)
            {
                return no;
            }
            CompanyRole role = new CompanyRole { id = NextRole(c), name = name, pay = Rules.wage_cents };
            c.roles.Add(role);
            LifeChange change = new LifeChange();
            WriteRole(change, c, role);
            life.Store(change);
            life.GoTo("corole:" + c.id + "." + role.id);
            return "Tick what a " + name.ToLowerInvariant() + " may do.";
        }

        // ---------------------------------------------------------------- one role

        private CompanyRole RoleFrom(Company c, string arg)
        {
            string[] parts = arg.Split('.');
            return parts.Length == 2 && IdOf(parts[1], out long id) ? c.RoleOf(id) : null;
        }

        private MenuPage RolePage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg.Split('.')[0]);
            CompanyRole r = RoleFrom(c, arg);
            MenuPage page = new MenuPage { title = r != null ? r.name : c.name };
            if (r == null)
            {
                return page.Line("This role is gone.").Button("Back", "back");
            }
            int people = 0;
            for (int i = 0; i < c.staff.Count; i++)
            {
                people += c.staff[i].role == r.id && c.staff[i].state == StaffState.Works ? 1 : 0;
            }
            page.text = "Pay: " + Money.Format(r.pay) + " a day. " + (people == 0 ? "Nobody has this role." : people == 1 ? "1 person has this role." : people + " people have this role.");
            if (!MayGive(player.owner, c, r.rights))
            {
                return page.Line("Only the owner can change this role.").Button("Back", "back");
            }
            for (int i = 0; i < Rights.Boxes.Length; i++)
            {
                Rights.Box box = Rights.Boxes[i];
                if (MayGive(player.owner, c, box.right))
                {
                    page.Button(((r.rights & box.right) != 0 ? "[x]  " : "[  ]  ") + box.name + ": " + box.about, "box " + box.right);
                }
            }
            if (c.Newcomer == r)
            {
                page.Line("Newcomers start with this role.");
            }
            else
            {
                page.Button("Newcomers start with this role", "newcomer");
            }
            page.input = "New pay per day, or a new name";
            page.Button("Set this pay", "typed pay");
            page.Button("Set this name", "typed name");
            page.Button("Take this role away", "remove", true);
            return page.Button("Back", "back");
        }

        private string RoleAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg.Split('.')[0]);
            CompanyRole r = RoleFrom(c, arg);
            if (r == null || act == "back")
            {
                life.GoTo("coroles:" + c.id);
                return null;
            }
            if (!MayGive(player.owner, c, r.rights))
            {
                return "Only the owner can change this role.";
            }
            LifeChange change = new LifeChange();
            string answer = "Changed.";
            if (act == "typed pay")
            {
                if (!Money.TryParseEuros(typed, out long cents) || cents < 0 || cents > Rules.max_wage_cents)
                {
                    return "Type an amount up to " + Money.Format(Rules.max_wage_cents) + ".";
                }
                if (cents > r.pay && !c.May(player.owner, Rights.Money))
                {
                    return "Only the owner, or somebody with the box for money, can raise the pay.";
                }
                r.pay = cents;
                answer = "The pay is " + Money.Format(cents) + " a day now." + (cents == 0 ? " Nobody works for nothing for long." : string.Empty);
            }
            else if (act == "typed name")
            {
                string no = RoleNameProblem(c, ref typed, r);
                if (no != null)
                {
                    return no;
                }
                r.name = typed;
            }
            else if (act == "newcomer")
            {
                c.newcomer = r.id;
                WriteCompany(change, c);
            }
            else if (act == "remove")
            {
                return RemoveRole(c, r);
            }
            else if (act.StartsWith("box ", StringComparison.Ordinal) && int.TryParse(act.Substring(4), out int box) && Rights.IsBox(box) && MayGive(player.owner, c, box))
            {
                r.rights ^= box;
                answer = null;
            }
            else
            {
                return null;
            }
            WriteRole(change, c, r);
            for (int i = 0; i < c.staff.Count; i++)
            {
                if (c.staff[i].role == r.id && c.staff[i].state != StaffState.Left)
                {
                    TakeRole(change, c, c.staff[i], r);
                }
            }
            life.Store(change);
            Refresh(c);
            return answer;
        }

        private string RemoveRole(Company c, CompanyRole r)
        {
            if (c.roles.Count == 1 || c.Newcomer == r)
            {
                return "Newcomers start with this role. Choose another one for them first.";
            }
            if (c.staff.Exists(s => s.role == r.id && s.state != StaffState.Left))
            {
                return "Somebody still has this role. Give them another one first.";
            }
            c.roles.Remove(r);
            LifeChange change = new LifeChange();
            change.Delete(LifeTables.CompanyRoles, c.id, r.id);
            life.Store(change);
            life.GoTo("coroles:" + c.id);
            return "The role " + r.name.ToLowerInvariant() + " is gone.";
        }

        /// <summary>
        /// Gives somebody a role, or what changed in it. A day that is already worked is still paid with the best pay it had: nobody loses today's money
        /// because the boss changes something in the evening.
        /// </summary>
        private void TakeRole(LifeChange change, Company c, Staff s, CompanyRole r)
        {
            long before = s.pay;
            bool told = s.role == r.id && before != r.pay && s.state == StaffState.Works;
            if (r.pay < before && s.state == StaffState.Works && life.HasOpenDuty(s.account, c.Duty))
            {
                s.dayPay = Math.Max(s.dayPay, before);
            }
            s.role = r.id;
            s.pay = r.pay;
            s.rights = r.rights;
            WriteStaff(change, c, s);
            if (told)
            {
                life.TellOwner(s.account, "Your pay at " + c.name + " is " + Money.Format(r.pay) + " a day now.");
            }
        }
    }
}
