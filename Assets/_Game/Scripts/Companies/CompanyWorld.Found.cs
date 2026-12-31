using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Companies
{
    /// <summary>The company desk in the town hall: founding, the logo, and stopping.</summary>
    public sealed partial class CompanyWorld
    {
        public const int ShortestName = 3;
        public const int LongestName = 24;

        private void AddFoundMenus()
        {
            life.AddMenu("companydesk", AtDesk, (p, a) => DeskPage(p), (p, a, act, t) => DeskAct(p, act));
            life.AddMenu("cofound", AtDesk, (p, a) => StartPage(p, a), (p, a, act, t) => StartAct(p, a, act, t));
            life.AddMenu("cologo", AtOwnDesk, LogoPage, LogoAct);
        }

        /// <summary>For the Help app: how a company works, with the numbers of now.</summary>
        internal void HelpRules(MenuPage page)
        {
            page.Line("Start one at the company desk in the town hall for " + Money.Format(Rules.founding_cents) + ". Choose the kind, a name and a logo. There you also find the free buildings; the first rent is due at once.");
            for (int i = 0; i < CompanyTypes.All.Length; i++)
            {
                page.Line(CompanyTypes.All[i].name + ": " + CompanyTypes.All[i].about);
            }
            page.Line("You run it with the Company app: prices, stock, people, vehicles and money. A company has its own bank account. Put money in it first; goods, rent and pay come out of it.");
            page.Line("Goods come by the crate from the wholesale at the harbour, from other companies, or you make them yourself. Put them on the shelves or on the menu.");
            page.Line("People of the town buy in shops too. They like fair prices, full shelves and good quality, and a new shop becomes known in about " + Rules.npc_known_after_days
                + " days. While nobody of the company is online they come much less.");
            page.Line("You can take on players: give them a role with rights and a daily wage. What you take out of the company is income; what you put in yourself comes back without tax.");
            page.Line("When the rent is not paid for " + Rules.rent_unpaid_days + " days the building is lost.");
        }

        private string AtDesk(LifePlayer player, string arg)
        {
            return life.CanReach(player.client, DeskKind.CompanyDesk) ? life.Blocked(player.client) : "Walk up to the company desk first.";
        }

        private string AtOwnDesk(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            return c == null || c.owner != player.owner ? "That is not your company." : AtDesk(player, arg);
        }

        private MenuPage DeskPage(LifePlayer player)
        {
            List<Company> mine = OwnedBy(player.owner);
            MenuPage page = new MenuPage
            {
                title = "Company desk", text = "Start a company, rent a building, and run it with the Company app on your phone. Starting one costs " + Money.Format(Rules.founding_cents)
                    + (Rules.most_per_player > 0 ? ". You can have " + Rules.most_per_player + "." : ". You can have as many as you like.")
            };
            for (int i = 0; i < mine.Count; i++)
            {
                Company c = mine[i];
                page.Line(c.name + ", " + c.type.name.ToLowerInvariant() + (c.frozen ? " (frozen by the town)" : c.closed ? " (closed: it owes its people money)" : string.Empty) + ": "
                    + (c.premises != null ? ShopFloor.Address(c.premises.building) : "no building yet"));
                page.Button("Logo of " + c.name, "logo " + c.id);
                page.Button("Stop " + c.name + " for good", "stop " + c.id, true);
            }
            page.Button("Free buildings to rent", "premises");
            page.Button("Storage of shops that were given up", "box");
            page.Button("Auction of closed companies", "auction");
            if (Rules.most_per_player == 0 || mine.Count < Rules.most_per_player)
            {
                for (int i = 0; i < CompanyTypes.All.Length; i++)
                {
                    page.Button("Start a new company: " + CompanyTypes.All[i].name.ToLowerInvariant(), "new " + CompanyTypes.All[i].id);
                }
            }
            return page;
        }

        private string DeskAct(LifePlayer player, string act)
        {
            if (act.StartsWith("new ", StringComparison.Ordinal))
            {
                life.GoTo("cofound:" + act.Substring(4));
                return null;
            }
            if (act == "premises" || act == "box" || act == "auction")
            {
                life.GoTo(act == "box" ? "cobox" : act);
                return null;
            }
            Company c = Chosen(act, "logo ") ?? Chosen(act, "stop ");
            if (c == null || c.owner != player.owner)
            {
                return null;
            }
            if (act.StartsWith("logo ", StringComparison.Ordinal))
            {
                life.GoTo("cologo:" + c.id);
                return null;
            }
            return Stop(player, c);
        }

        private MenuPage StartPage(LifePlayer player, string arg)
        {
            CompanyType type = CompanyTypes.Find(arg);
            MenuPage page = new MenuPage { title = "New company: " + type.name.ToLowerInvariant(), text = type.about + "\nIt costs " + Money.Format(Rules.founding_cents) + ", once. After this you choose a logo." };
            page.input = "Name of the new company";
            page.Button("Start the company with this name", "typed found", true);
            return page.Button("Back to the desk", "back");
        }

        private string StartAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "typed found")
            {
                return Found(player, typed, out Company made, arg) ?? Welcome(made);
            }
            life.GoTo("companydesk");
            return null;
        }

        private string Welcome(Company made)
        {
            life.GoTo("cologo:" + made.id);
            return made.name + " exists. Choose a logo, then " + (made.Can(Ability.Farms) ? "put money in its account with the Company app and rent a field in the polder." : "rent a building.");
        }

        private Company Chosen(string act, string verb)
        {
            return act.StartsWith(verb, StringComparison.Ordinal) ? FromArg(act.Substring(verb.Length)) : null;
        }

        /// <summary>Null when the name is fine; it is tidied first.</summary>
        public string NameProblem(ref string name)
        {
            name = System.Text.RegularExpressions.Regex.Replace((name ?? string.Empty).Trim(), "\\s+", " ");
            if (name.Length < ShortestName || name.Length > LongestName)
            {
                return "A name has " + ShortestName + " to " + LongestName + " characters.";
            }
            bool letter = false;
            for (int i = 0; i < name.Length; i++)
            {
                letter |= char.IsLetter(name[i]);
                if (!char.IsLetterOrDigit(name[i]) && name[i] != ' ' || name[i] > 0x24F)
                {
                    return "Use only letters, digits and spaces.";
                }
            }
            if (!letter)
            {
                return "A name needs a letter.";
            }
            if (NameFilter.FromResources().IsBad(name))
            {
                return "That name is not allowed.";
            }
            string plain = Plain(name);
            foreach (Company c in companies.Values)
            {
                if (Plain(c.name) == plain)
                {
                    return "There is already a company with that name.";
                }
            }
            return null;
        }

        private static string Plain(string name)
        {
            return name.Replace(" ", string.Empty).ToLowerInvariant();
        }

        /// <summary>Null when the company was made, else why not.</summary>
        public string Found(LifePlayer player, string name, out Company made, string kind = CompanyTypes.Shop)
        {
            made = null;
            if (Rules.most_per_player > 0 && OwnedBy(player.owner).Count >= Rules.most_per_player)
            {
                return "You already have " + Rules.most_per_player + " companies.";
            }
            if (!CompanyTypes.Exists(kind))
            {
                return "There is no such kind of company.";
            }
            string no = NameProblem(ref name);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            no = PlayerPays(player, Rules.founding_cents, false, WalletAccounts.Government, "Town hall: starting a company", change, out _);
            if (no != null)
            {
                return no;
            }
            made = new Company { id = nextCompany++, owner = player.owner, name = name, type = CompanyTypes.Find(kind), colour = (int)((nextCompany * 3) % 8), colourB = 9, founded = life.Now() };
            companies.Add(made.id, made);
            Ready(made.Account);
            made.own = 0;
            WriteCompany(change, made);
            change.Write(PayTables.CompanyOwn, made.id, 0L);
            FirstRoles(made, change);
            Book(change, made, "founded", 0, 0, player.owner, "Started by " + life.NameOf(player.owner));
            BookTown(change, "founding", Rules.founding_cents, made.id, made.name);
            life.Store(change);
            life.Notify(player.owner, LifeView.Phone);
            LifeWorld.Log(life.Person(player.owner).username + " started the " + made.type.id + " \"" + made.name + "\" (" + made.id + ").");
            return null;
        }

        private MenuPage LogoPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Logo of " + c.name, text = "It is on the sign of your shop. Choose a picture and two colours." };
            page.Button("Picture: " + CompanyLogos.Icons[c.icon % CompanyLogos.Icons.Length], "icon");
            page.Button("Colour of the sign: " + CompanyLogos.ColourNames[c.colour % CompanyLogos.ColourNames.Length], "colour");
            page.Button("Colour of the letters and the picture: " + CompanyLogos.ColourNames[c.colourB % CompanyLogos.ColourNames.Length], "letters");
            return page.Button("Back to the desk", "back");
        }

        private string LogoAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            switch (act)
            {
                case "icon": c.icon = (c.icon + 1) % CompanyLogos.Icons.Length; break;
                case "colour": c.colour = Next(c.colour, c.colourB); break;
                case "letters": c.colourB = Next(c.colourB, c.colour); break;
                default:
                    life.GoTo("companydesk");
                    return null;
            }
            LifeChange change = new LifeChange();
            WriteCompany(change, c);
            life.Store(change);
            if (c.premises != null)
            {
                Fronted(c.premises.building);
            }
            return null;
        }

        /// <summary>The next colour that is not the other one, so the sign can be read.</summary>
        private static int Next(int now, int other)
        {
            int next = (now + 1) % CompanyLogos.ColourNames.Length;
            return next == other ? (next + 1) % CompanyLogos.ColourNames.Length : next;
        }

        /// <summary>The owner stops: everything must be cleared away and paid first, then the money goes to the owner.</summary>
        public string Stop(LifePlayer player, Company c)
        {
            if (c.premises != null)
            {
                return "End the rent of " + ShopFloor.Address(c.premises.building) + " first.";
            }
            if (c.boxes[0].Count + c.boxes[1].Count + c.orders.Count > 0 || HasLots(c))
            {
                return HasLots(c) ? "Its goods are still at the auction." : "There are still goods in the storage, at the harbour or on their way.";
            }
            if (VehiclesOf(c).Count > 0)
            {
                return "It still has vehicles. Give them back first, on the phone or at the car dealer.";
            }
            if (life.Freight.Busy(c.id))
            {
                return "It still has orders or deliveries. Cancel them, or let them end first.";
            }
            if (life.Farms.Of(c).Count > 0)
            {
                return "It still rents fields. Give them back at their gates first.";
            }
            if (HasStall(c))
            {
                return "It still has a stall on the market. Give it back there first.";
            }
            if (c.frozen)
            {
                return "The town froze this company. Ask an admin.";
            }
            if (c.owed.Count > 0 || WorkedToday(c) || c.workers.Unpaid)
            {
                return c.closed ? ClosedText(c) : "There is still pay to come for your staff. That is settled at midnight.";
            }
            string name = c.name;
            Remove(c, life.NameOf(player.owner));
            return name + " has stopped. What was in its account is in your bank account.";
        }

        private bool WorkedToday(Company c)
        {
            for (int i = 0; i < c.staff.Count; i++)
            {
                if (c.staff[i].state >= StaffState.Works && life.HasOpenDuty(c.staff[i].account, c.Duty))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Takes a company away with all it has. The money goes to its owner, also when they are not here; goods in the shop are gone.</summary>
        public long Remove(Company c, string by)
        {
            EndVisits(v => v.company == c);
            EmptyBaskets(b => b.company == c, "This shop has closed for good.");
            LeaveMarket(c, "The company stopped");
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.Players[i].duty == c.Duty)
                {
                    life.EndDuty(life.Players[i]);
                }
            }
            LifeChange garage = new LifeChange();
            EndGarage(c, garage);
            life.Store(garage);
            EndDealer(c);
            TakeVehicles(c, "The company stopped");
            life.Farms.LeaveAll(c, "The company stopped");
            life.Freight.EndAll(c.id, "ended: " + c.name + " has stopped");
            LifeChange change = new LifeChange();
            DropLots(c, change);
            PayOwed(c, change);
            long money = Funds(c);
            if (money > 0 && !Move(c.Account, MoneyKind.Bank, life.OpenAccount(c.owner), MoneyKind.Bank, money, "Company stopped: " + c.name, change))
            {
                LifeWorld.Log("WARNING: the money of company " + c.id + " (" + money + " cents) could not go to its owner and stays in its account.");
            }
            else
            {
                TakeProfit(c, c.owner, money, change);
            }
            change.Delete(PayTables.CompanyOwn, c.id);
            Book(change, c, "stopped", -money, 0, c.owner, "Stopped by " + by);
            int building = c.premises != null ? c.premises.building : -1;
            // The other rows of the company go with it in the database; here the ones that would be left are named, for the store in memory.
            if (c.premises != null)
            {
                change.Delete(LifeTables.Premises, building);
                byBuilding.Remove(building);
                c.premises = null;
            }
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; p < c.fittings[i].places.Length; p++)
                {
                    if (c.fittings[i].places[p] != null)
                    {
                        change.Delete(LifeTables.Stock, c.fittings[i].id, p);
                    }
                }
                change.Delete(LifeTables.Fittings, c.fittings[i].id);
            }
            for (int i = 0; i < c.staff.Count; i++)
            {
                change.Delete(LifeTables.CompanyStaff, c.id, c.staff[i].account);
            }
            for (int i = 0; i < c.roles.Count; i++)
            {
                change.Delete(LifeTables.CompanyRoles, c.id, c.roles[i].id);
            }
            foreach (long holder in c.keys.Keys)
            {
                change.Delete(LifeTables.CompanyKeys, c.id, holder);
            }
            for (int box = 0; box < c.boxes.Length; box++)
            {
                foreach (string item in c.boxes[box].Keys)
                {
                    change.Delete(LifeTables.Boxes, c.id, box, item);
                }
            }
            change.Delete(LifeTables.Workers, c.id);
            change.Delete(LifeTables.Companies, c.id);
            life.Store(change);
            companies.Remove(c.id);
            if (building >= 0)
            {
                Fronted(building);
                FloorChanged?.Invoke(building);
            }
            life.TellOwner(c.owner, c.name + " has stopped.");
            Refresh(c);
            LifeWorld.Log("Company " + c.id + " \"" + c.name + "\" was stopped by " + by + ".");
            return money;
        }
    }
}
