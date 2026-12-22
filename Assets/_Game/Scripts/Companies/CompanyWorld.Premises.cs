using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;

namespace CityGame.Companies
{
    /// <summary>Renting a building, the rent at midnight, losing the building, and the storage box at the town hall.</summary>
    public sealed partial class CompanyWorld
    {
        private const int RowsPerPage = 8;

        /// <summary>After a long time without the server at most this many days of rent are counted.</summary>
        private const int MostRentDays = 31;

        private static readonly string[] Types = { "Shop", "Office", "Warehouse" };

        private void AddPremisesMenus()
        {
            life.AddMenu("premises", AtDesk, (p, a) => PremisesPage(a), (p, a, act, t) => PremisesAct(a, act));
            life.AddMenu("rent", AtDesk, RentPage, RentAct);
            life.AddMenu("cobox", AtDesk, (p, a) => BoxesPage(p), (p, a, act, t) => BoxesAct(p, act));
        }

        // ---------------------------------------------------------------- choosing and renting

        private static void ReadList(string arg, out int type, out int page)
        {
            string[] parts = arg.Split('.');
            type = parts.Length == 2 && int.TryParse(parts[0], out int t) && t >= 0 && t < Types.Length ? t : 0;
            page = parts.Length == 2 && int.TryParse(parts[1], out int p) && p >= 0 ? p : 0;
        }

        private List<int> FreeOf(int type)
        {
            List<int> list = new List<int>();
            for (int i = 0; i < ShopFloor.Rentable.Count; i++)
            {
                int building = ShopFloor.Rentable[i];
                if (At(building) == null && ShopFloor.TypeOf(building) == Types[type])
                {
                    list.Add(building);
                }
            }
            return list;
        }

        private MenuPage PremisesPage(string arg)
        {
            ReadList(arg, out int type, out int at);
            List<int> free = FreeOf(type);
            int pages = Math.Max(1, (free.Count + RowsPerPage - 1) / RowsPerPage);
            at = Math.Min(at, pages - 1);
            MenuPage page = new MenuPage
            {
                title = "Free buildings", text = "The rent is " + Money.Format(Rules.rent_per_day_cents) + " a day, taken from the company account at midnight. A shelf and a cash register come with it."
            };
            page.Button("Show: " + Types[type].ToLowerInvariant() + "s (" + free.Count + " free)", "type");
            for (int i = at * RowsPerPage; i < Math.Min(free.Count, (at + 1) * RowsPerPage); i++)
            {
                IslandBuilding b = ShopFloor.Of(free[i]);
                page.Button(ShopFloor.Address(free[i]) + "   (" + b.width.ToString("0") + " x " + b.depth.ToString("0") + " m)", "see " + free[i]);
            }
            if (pages > 1)
            {
                page.Button("More (" + (at + 1) + " of " + pages + ")", "more");
            }
            return page.Button("Back to the desk", "back");
        }

        private string PremisesAct(string arg, string act)
        {
            ReadList(arg, out int type, out int at);
            if (act == "type")
            {
                life.GoTo("premises:" + (type + 1) % Types.Length + ".0");
            }
            else if (act == "more")
            {
                int pages = Math.Max(1, (FreeOf(type).Count + RowsPerPage - 1) / RowsPerPage);
                life.GoTo("premises:" + type + "." + (at + 1) % pages);
            }
            else if (act.StartsWith("see ", StringComparison.Ordinal))
            {
                life.GoTo("rent:" + act.Substring(4));
            }
            else
            {
                life.GoTo("companydesk");
            }
            return null;
        }

        private MenuPage RentPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Rent a building" };
            if (!int.TryParse(arg, out int building) || !ShopFloor.CanRent(building))
            {
                return page.Line("There is no such building to rent.").Button("Back", "back");
            }
            page.title = ShopFloor.TypeOf(building) + " at " + ShopFloor.Address(building);
            page.text = "Rent: " + Money.Format(Rules.rent_per_day_cents) + " a day, the first day now. Room for " + ShopFloor.Most(ShopFloor.Of(building)) + " fittings.";
            if (At(building) != null)
            {
                return page.Line("Somebody else rents this one now.").Button("Back", "back");
            }
            int could = 0;
            foreach (Company c in OwnedBy(player.owner))
            {
                if (c.premises == null && !c.frozen)
                {
                    could++;
                    page.Button("Rent it for " + c.name, "rent " + c.id, true);
                }
            }
            if (could == 0)
            {
                page.Line("You need a company without a building. Every company can rent one.");
            }
            return page.Button("Back", "back");
        }

        private string RentAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = Chosen(act, "rent ");
            if (c == null || !int.TryParse(arg, out int building))
            {
                life.GoTo("premises");
                return null;
            }
            string no = Rent(player, c, building);
            if (no == null)
            {
                life.GoTo(string.Empty);
            }
            return no ?? "You have the keys of " + ShopFloor.Address(building) + ". Put things on the shelf with E, and open the shop at the register or on your phone.";
        }

        public string Rent(LifePlayer player, Company c, int building)
        {
            if (c.owner != player.owner)
            {
                return "That is not your company.";
            }
            if (!ShopFloor.CanRent(building))
            {
                return "That building is not for rent.";
            }
            if (At(building) != null)
            {
                return "Somebody was faster: that building is rented.";
            }
            if (c.premises != null || c.frozen)
            {
                return c.frozen ? "The town froze this company." : "This company already rents " + ShopFloor.Address(c.premises.building) + ".";
            }
            LifeChange change = new LifeChange();
            Ready(WalletAccounts.Government);
            string reason = "Rent " + ShopFloor.Address(building);
            bool company = Funds(c) >= Rules.rent_per_day_cents && Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, Rules.rent_per_day_cents, reason, change);
            if (!company)
            {
                string no = PlayerPays(player, Rules.rent_per_day_cents, false, WalletAccounts.Government, reason, change, out _);
                if (no != null)
                {
                    return no;
                }
            }
            c.premises = new Premises { building = building, since = life.Now(), rentDay = Today };
            byBuilding[building] = c;
            WritePremises(change, c);
            c.keys[c.owner] = 1;
            change.Write(LifeTables.CompanyKeys, c.id, c.owner, 1);
            StartKit(c, FittingKind.Shelf, change);
            StartKit(c, FittingKind.Register, change);
            Book(change, c, "rent", company ? -Rules.rent_per_day_cents : 0, 0, player.owner, "Rented " + ShopFloor.Address(building) + (company ? string.Empty : ", first day paid by the owner"));
            BookTown(change, "rent", Rules.rent_per_day_cents, c.id, ShopFloor.Address(building));
            CompanyDay day = DayOf(c.id, Today);
            day.rent += Rules.rent_per_day_cents;
            WriteDay(change, day);
            life.Store(change);
            Fronted(building);
            Floored(c);
            Refresh(c);
            LifeWorld.Log("Company " + c.id + " rents " + ShopFloor.Address(building) + ".");
            return null;
        }

        /// <summary>The free shelf and register: only when the company has none, so giving up a shop and renting again gives nothing extra.</summary>
        private void StartKit(Company c, FittingKind kind, LifeChange change)
        {
            Fitting f = c.fittings.Find(o => o.kind == kind);
            if (f == null)
            {
                f = new Fitting { id = nextFitting++, kind = kind, places = new StockPlace[ShopFloor.PlacesOf(kind)] };
                c.fittings.Add(f);
            }
            IslandBuilding b = ShopFloor.Of(c.premises.building);
            f.placed = ShopFloor.Start(b, c.fittings, kind, out f.x, out f.z, out f.turn);
            WriteFitting(change, c, f);
            Fitting sign = c.fittings.Find(o => o.kind == FittingKind.Sign);
            if (sign != null && !sign.placed)
            {
                sign.placed = true;
                WriteFitting(change, c, sign);
            }
        }

        // ---------------------------------------------------------------- midnight

        /// <summary>Rent for every day since the last time, and what else happens once a day. The day and the money are one stored change.</summary>
        public void NewDay(string today)
        {
            List<Company> all = new List<Company>(companies.Values);
            for (int i = 0; i < all.Count; i++)
            {
                Company c = all[i];
                LifeChange change = new LifeChange();
                PayOwed(c, change);
                for (int s = c.staff.Count - 1; s >= 0; s--)
                {
                    if (c.staff[s].state == StaffState.Left && !life.HasOpenDuty(c.staff[s].account, c.Duty))
                    {
                        change.Delete(LifeTables.CompanyStaff, c.id, c.staff[s].account);
                        c.staff.RemoveAt(s);
                    }
                }
                life.Store(change);
                if (c.premises != null)
                {
                    RentDay(c, today);
                }
            }
        }

        private void RentDay(Company c, string today)
        {
            Premises p = c.premises;
            int due = DaysBetween(p.rentDay, today);
            if (due <= 0)
            {
                return;
            }
            LifeChange change = new LifeChange();
            p.rentDay = today;
            p.unpaidDays += Math.Min(due, MostRentDays);
            PayRent(c, change);
            WritePremises(change, c);
            life.Store(change);
            if (p.unpaidDays >= Rules.rent_unpaid_days)
            {
                string place = ShopFloor.Address(p.building);
                GiveUp(c, "Lost " + place + ": " + p.unpaidDays + " days of rent were not paid");
                life.TellOwner(c.owner, c.name + " lost " + place + ": the rent was not paid. The goods are in the storage at the town hall.");
            }
            else if (p.unpaidDays > 0)
            {
                life.TellOwner(c.owner, c.name + " could not pay the rent (" + p.unpaidDays + " of " + Rules.rent_unpaid_days + " days). Put money in its account.");
            }
            Refresh(c);
        }

        private static int DaysBetween(string from, string to)
        {
            System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;
            bool ok = DateTime.TryParseExact(from, "yyyy-MM-dd", plain, System.Globalization.DateTimeStyles.None, out DateTime a);
            ok &= DateTime.TryParseExact(to, "yyyy-MM-dd", plain, System.Globalization.DateTimeStyles.None, out DateTime b);
            return ok ? (int)(b - a).TotalDays : 0;
        }

        /// <summary>Pays as many open days as there is money for, as part of a change.</summary>
        private void PayRent(Company c, LifeChange change)
        {
            Premises p = c.premises;
            long each = Rules.rent_per_day_cents;
            int days = each <= 0 ? p.unpaidDays : (int)Math.Min(p.unpaidDays, Funds(c) / each);
            if (days <= 0)
            {
                return;
            }
            Ready(WalletAccounts.Government);
            string place = ShopFloor.Address(p.building);
            if (!Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, each * days, "Rent " + place, change))
            {
                return;
            }
            p.unpaidDays -= days;
            Book(change, c, "rent", -each * days, 0, 0, place + (days > 1 ? ", " + days + " days" : string.Empty));
            BookTown(change, "rent", each * days, c.id, place);
            CompanyDay day = DayOf(c.id, Today);
            day.rent += each * days;
            WriteDay(change, day);
        }

        /// <summary>The owner ends the rent, or lost the building: goods go to the town hall, fittings are kept for a next building.</summary>
        public void GiveUp(Company c, string why)
        {
            EndVisits(c);
            EmptyBaskets(c, "This shop is closed now.");
            int building = c.premises.building;
            LifeChange change = new LifeChange();
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; p < f.places.Length; p++)
                {
                    if (f.places[p] == null)
                    {
                        continue;
                    }
                    AddToBox(change, c, 0, f.places[p].item, f.places[p].amount);
                    f.places[p] = null;
                    WritePlace(change, f, p);
                }
                f.placed = false;
                WriteFitting(change, c, f);
            }
            foreach (long holder in c.keys.Keys)
            {
                change.Delete(LifeTables.CompanyKeys, c.id, holder);
            }
            c.keys.Clear();
            change.Delete(LifeTables.Premises, building);
            byBuilding.Remove(building);
            c.premises = null;
            Book(change, c, "left", 0, 0, 0, why);
            life.Store(change);
            Fronted(building);
            FloorChanged?.Invoke(building);
            Refresh(c);
            LifeWorld.Log("Company " + c.id + ": " + why + ".");
        }

        public string EndRent(LifePlayer player, Company c)
        {
            if (c.owner != player.owner || c.premises == null)
            {
                return "Only the owner can do that.";
            }
            string place = ShopFloor.Address(c.premises.building);
            LifeChange change = new LifeChange();
            PayRent(c, change);
            life.Store(change);
            GiveUp(c, "Gave up " + place);
            return "You gave back the keys of " + place + ". Goods that were left are in the storage at the town hall.";
        }

        // ---------------------------------------------------------------- the storage box

        private MenuPage BoxesPage(LifePlayer player)
        {
            MenuPage page = new MenuPage
            {
                title = "Storage", text = "What was left in a shop waits here. Emptying a box costs " + Money.Format(Rules.storage_fee_cents) + ", once."
            };
            foreach (Company c in OwnedBy(player.owner))
            {
                if (c.boxes[0].Count == 0)
                {
                    continue;
                }
                page.Line(c.name + ": " + BoxText(c, 0));
                page.Button(c.boxPaid ? "Take out what fits in your pockets" : "Pay " + Money.Format(Rules.storage_fee_cents) + " and take out what fits in your pockets", "take " + c.id);
                if (c.premises != null)
                {
                    page.Button("Send all of it to the storage crates in the shop", "send " + c.id);
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("There is nothing here for you.");
            }
            return page.Button("Back to the desk", "back");
        }

        private static string BoxText(Company c, int box)
        {
            string text = string.Empty;
            foreach (KeyValuePair<string, int> pair in c.boxes[box])
            {
                text += (text.Length > 0 ? ", " : string.Empty) + ItemService.Amount(pair.Key, pair.Value);
            }
            return text.Length > 0 ? text : "nothing";
        }

        private string BoxesAct(LifePlayer player, string act)
        {
            Company c = Chosen(act, "take ") ?? Chosen(act, "send ");
            if (c == null)
            {
                life.GoTo("companydesk");
                return null;
            }
            return c.owner != player.owner ? "That is not yours." : EmptyBox(player, c, 0, act.StartsWith("send ", StringComparison.Ordinal));
        }

        /// <summary>Goods from the town hall or the harbour into the pockets of somebody, or into the crates of the shop.</summary>
        public string EmptyBox(LifePlayer player, Company c, int box, bool toShop)
        {
            if (c.boxes[box].Count == 0)
            {
                return "There is nothing left.";
            }
            if (toShop && (c.premises == null || !c.Has(FittingKind.Crate, true)))
            {
                return "The shop needs a storage crate first. The locksmith sells them.";
            }
            Pack pack = life.Items.PackOf(player.owner);
            List<string> items = new List<string>(c.boxes[box].Keys);
            int could = 0;
            for (int i = 0; i < items.Count; i++)
            {
                could += toShop ? CrateRoom(c, items[i]) : pack.Room(Items.Find(items[i]));
            }
            if (could == 0)
            {
                return toShop ? "The storage crates are full." : "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            if (box == 0 && !c.boxPaid)
            {
                string no = PlayerPays(player, Rules.storage_fee_cents, false, WalletAccounts.Government, "Town hall: storage", change, out _);
                if (no != null)
                {
                    return no;
                }
                c.boxPaid = true;
                BookTown(change, "storage", Rules.storage_fee_cents, c.id, c.name);
            }
            int moved = 0;
            for (int i = 0; i < items.Count; i++)
            {
                ItemDef def = Items.Find(items[i]);
                int part = Math.Min(c.boxes[box][items[i]], toShop ? CrateRoom(c, items[i]) : pack.Room(def));
                if (part <= 0)
                {
                    continue;
                }
                TakeFromBox(change, c, box, items[i], part);
                if (toShop)
                {
                    PutInCrates(change, c, items[i], part);
                }
                else
                {
                    pack.Put(def, part, change);
                }
                moved += part;
            }
            if (box == 0)
            {
                c.boxPaid = c.boxes[0].Count > 0;
                WriteCompany(change, c);
            }
            if (toShop)
            {
                life.Store(change);
                Floored(c);
            }
            else
            {
                life.Items.Done(player.owner, change);
            }
            return moved + " things " + (toShop ? "are in the crates of the shop." : "are in your pockets.") + (c.boxes[box].Count > 0 ? " The rest stays here." : string.Empty);
        }

        // ---------------------------------------------------------------- the door

        public bool HasKey(long account, Company c)
        {
            return c.keys.TryGetValue(account, out int n) && n > 0;
        }

        /// <summary>For the front door of a building: null when this player may open it now.</summary>
        public string WhyShut(ulong client, IslandBuilding building)
        {
            Company c = At(building);
            if (c == null || IsOpen(c) || HasKey(life.OwnerOf(client), c) || InShop(client, c, 0.1f))
            {
                return null;
            }
            return c.name + " is closed." + (c.premises.open && !c.frozen ? " Open from " + c.premises.from + " to " + c.premises.until + " o'clock." : string.Empty);
        }

        /// <summary>Open for customers now: the sign is turned, it is within the hours, and there is somewhere to pay.</summary>
        public bool IsOpen(Company c)
        {
            return c.premises != null && c.premises.open && !c.frozen && WithinHours(c.premises) && c.Has(FittingKind.Register, true);
        }

        private bool WithinHours(Premises p)
        {
            float now = Hour();
            return p.from == p.until || (p.from < p.until ? now >= p.from && now < p.until : now >= p.from || now < p.until);
        }

        public string SetOpen(LifePlayer player, Company c, bool open)
        {
            if (!c.May(player.owner, Rights.Register) || c.premises == null)
            {
                return "You may not do that.";
            }
            if (open && (c.frozen || !c.Has(FittingKind.Register, true)))
            {
                return c.frozen ? "The town froze this company." : "Put a cash register in the shop first.";
            }
            c.premises.open = open;
            LifeChange change = new LifeChange();
            WritePremises(change, c);
            life.Store(change);
            Fronted(c.premises.building);
            Refresh(c);
            return open ? "The sign says open" + (WithinHours(c.premises) ? "." : ", from " + c.premises.from + " o'clock.") : "The sign says closed.";
        }

        /// <summary>Hours as somebody types them: "9-18", or "0-0" for the whole day.</summary>
        public string SetHours(LifePlayer player, Company c, string typed)
        {
            string[] parts = (typed ?? string.Empty).Split('-');
            if (!c.May(player.owner, Rights.Manage) || c.premises == null)
            {
                return "You may not do that.";
            }
            if (parts.Length != 2 || !int.TryParse(parts[0].Trim(), out int from) || !int.TryParse(parts[1].Trim(), out int until) || from < 0 || from > 24 || until < 0 || until > 24)
            {
                return "Type the hours like 9-18, or 0-0 for the whole day.";
            }
            c.premises.from = from % 24;
            c.premises.until = until == 24 && from % 24 == 0 ? 0 : until;
            LifeChange change = new LifeChange();
            WritePremises(change, c);
            life.Store(change);
            Fronted(c.premises.building);
            Refresh(c);
            return "Open from " + from + " to " + until + " o'clock.";
        }
    }
}
