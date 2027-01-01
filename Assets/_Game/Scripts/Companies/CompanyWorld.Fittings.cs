using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>Buying shelves, registers, crates and a sign at the locksmith, putting them in the shop, and copies of the shop key.</summary>
    public sealed partial class CompanyWorld
    {
        /// <summary>The most fittings a company can own, also the ones that are not placed.</summary>
        private const int MostFittings = 60;
        private const int MostKeys = 12;

        /// <summary>Somebody wants to put a fitting somewhere: their screen shows where it would stand.</summary>
        public event Action<ulong, Company, Fitting> PlacingWanted;

        private void AddFittingMenus()
        {
            life.AddMenu("hardware", (p, a) => life.CanReach(p.client, DeskKind.KeyCounter) ? life.Blocked(p.client) : "Walk up to the counter first.", HardwarePage, HardwareAct);
            life.AddMenu("fit", MayFit, FitPage, FitAct);
        }

        public long PriceOf(FittingKind kind)
        {
            switch (kind)
            {
                case FittingKind.Shelf: return Rules.shelf_cents;
                case FittingKind.Register: return Rules.register_cents;
                case FittingKind.Crate: return Rules.crate_cents;
                case FittingKind.Worktop: return Kitchens.worktop_cents;
                case FittingKind.Oven: return Kitchens.oven_cents;
                case FittingKind.Stove: return Kitchens.stove_cents;
                case FittingKind.Fridge: return Kitchens.fridge_cents;
                case FittingKind.Table: return Kitchens.table_cents;
                case FittingKind.Mixer: return Kitchens.mixer_cents;
                case FittingKind.Workbench: return Furnish.workbench_cents;
                case FittingKind.Showroom: return Furnish.showroom_cents;
                case FittingKind.ClothesRack: return Fashion.rack_cents;
                case FittingKind.MannequinMan:
                case FittingKind.MannequinWoman: return Fashion.mannequin_cents;
                case FittingKind.FittingRoom: return Fashion.fitting_room_cents;
                case FittingKind.SelfCheckout: return Rules.self_checkout_cents;
                default: return Rules.sign_cents;
            }
        }

        private MenuPage HardwarePage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Locksmith and hardware" };
            Company c = FromArg(arg);
            if (c == null)
            {
                page.text = "Carts to move crates with, and for companies: fittings for a shop and copies of its key.";
                CartRow(page, Items.HandTruck);
                CartRow(page, Items.PalletCart);
                page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
                foreach (Company mine in companies.Values)
                {
                    if (mine.May(player.owner, Rights.Manage) || HasKey(player.owner, mine))
                    {
                        page.Button("For " + mine.name, "for " + mine.id);
                    }
                }
                return page;
            }
            page.text = "For " + c.name + ". Paid from its account (" + Money.Format(Funds(c)) + "), or by you when that has too little. Delivered to the shop at once: put it in its place there.";
            if (c.May(player.owner, Rights.Manage))
            {
                for (FittingKind kind = FittingKind.Shelf; kind <= ShopFloor.Last; kind++)
                {
                    if (!FitsType(c, kind))
                    {
                        continue;
                    }
                    if (kind == FittingKind.Sign && c.Has(kind, false))
                    {
                        page.Line("Shop sign: you have one. The logo is changed at the town hall.");
                        continue;
                    }
                    page.Button(ShopFloor.NameOf(kind) + "   " + Money.Format(PriceOf(kind)), "buy " + (int)kind);
                }
            }
            if (HasKey(player.owner, c))
            {
                page.Button("Copy of the shop key   " + Money.Format(Rules.key_copy_cents), "key");
            }
            return page.Button("Back", "back");
        }

        private string HardwareAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            if (act.StartsWith("cart ", StringComparison.Ordinal))
            {
                return BuyCart(player, act.Substring(5));
            }
            if (act.StartsWith("for ", StringComparison.Ordinal))
            {
                life.GoTo("hardware:" + act.Substring(4));
                return null;
            }
            Company c = FromArg(arg);
            if (c == null || act == "back")
            {
                life.GoTo("hardware");
                return null;
            }
            if (act == "key")
            {
                return CopyKey(player, c);
            }
            return act.StartsWith("buy ", StringComparison.Ordinal) && int.TryParse(act.Substring(4), out int kind) && kind >= 0 && kind <= (int)ShopFloor.Last && FitsType(c, (FittingKind)kind)
                ? BuyFitting(player, c, (FittingKind)kind) : null;
        }

        private void CartRow(MenuPage page, string item)
        {
            page.Item(Items.Find(item).name + ", " + CityGame.Freight.FreightWorld.MostOnCart(item) + " crates at once   " + Money.Format(CartCents(item)), "cart " + item, Items.Find(item));
        }

        private long CartCents(string item)
        {
            return item == Items.HandTruck ? life.config.freight.hand_truck_cents : life.config.freight.pallet_cart_cents;
        }

        private string BuyCart(LifePlayer player, string item)
        {
            if (CityGame.Freight.FreightWorld.MostOnCart(item) == 0)
            {
                return null;
            }
            LifeChange change = new LifeChange();
            Pack pack = life.Items.PackOf(player.owner);
            if (pack.Room(Items.Find(item)) < 1)
            {
                return "Your pockets are full.";
            }
            string no = PlayerPays(player, CartCents(item), player.payCash, WalletAccounts.External, "Hardware: " + Items.Find(item).name.ToLowerInvariant(), change, out _);
            if (no != null)
            {
                return no;
            }
            pack.Put(Items.Find(item), 1, change);
            life.Items.Done(player.owner, change);
            return "Yours. Take it in your hands and pick up crates with it.";
        }

        /// <summary>Kitchen things are for companies that cook, tables for those that serve, workbenches for those that make furniture. A fridge is for everybody.</summary>
        private static bool FitsType(Company c, FittingKind kind)
        {
            if (kind > FittingKind.Showroom)
            {
                return c.Can(kind == FittingKind.SelfCheckout ? Ability.Counter : Ability.Dresses);
            }
            return kind <= FittingKind.Sign || kind == FittingKind.Fridge || kind != FittingKind.Stall && c.Can(kind == FittingKind.Workbench || kind == FittingKind.Showroom ? Ability.Builds
                : kind == FittingKind.Table ? Ability.Serves : Ability.Cooks);
        }

        public string BuyFitting(LifePlayer player, Company c, FittingKind kind)
        {
            if (!c.May(player.owner, Rights.Manage))
            {
                return "You may not buy things for " + c.name + ".";
            }
            if (c.fittings.Count >= MostFittings || kind == FittingKind.Sign && c.Has(kind, false))
            {
                return kind == FittingKind.Sign ? "You already have a sign." : "You have enough of these.";
            }
            LifeChange change = new LifeChange();
            string what = "Hardware: " + ShopFloor.NameOf(kind).ToLowerInvariant();
            bool company = !c.frozen && Funds(c) >= PriceOf(kind);
            string no = company ? Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, PriceOf(kind), what, change) ? null : NotEnough(c, PriceOf(kind))
                : PlayerPays(player, PriceOf(kind), false, WalletAccounts.External, what, change, out _);
            if (no != null)
            {
                return no;
            }
            Fitting f = new Fitting { id = nextFitting++, kind = kind, places = new StockPlace[ShopFloor.PlacesOf(kind)], placed = kind == FittingKind.Sign && c.premises != null };
            c.fittings.Add(f);
            WriteFitting(change, c, f);
            Book(change, c, "fitting", company ? -PriceOf(kind) : 0, 0, player.owner, ShopFloor.NameOf(kind) + (company ? string.Empty : ", paid by " + life.NameOf(player.owner)));
            life.Store(change);
            if (f.placed)
            {
                Fronted(c.premises.building);
            }
            return kind == FittingKind.Sign ? "The sign hangs above your shop." : "Bought. In the shop, use the register or the Company app to put it in its place.";
        }

        private string CopyKey(LifePlayer player, Company c)
        {
            if (!HasKey(player.owner, c))
            {
                return "Bring the key you want copied.";
            }
            int all = 0;
            foreach (int n in c.keys.Values)
            {
                all += n;
            }
            if (all >= MostKeys)
            {
                return "There are already " + MostKeys + " keys of this shop.";
            }
            LifeChange change = new LifeChange();
            string no = PlayerPays(player, Rules.key_copy_cents, false, WalletAccounts.External, "Copy of a shop key", change, out _);
            if (no != null)
            {
                return no;
            }
            SetKeys(change, c, player.owner, c.keys[player.owner] + 1);
            life.Store(change);
            return "Here is the copy. You have " + c.keys[player.owner] + " keys of " + c.name + ". Give one away with the Company app.";
        }

        private static void SetKeys(LifeChange change, Company c, long holder, int amount)
        {
            if (amount > 0)
            {
                c.keys[holder] = amount;
                change.Write(LifeTables.CompanyKeys, c.id, holder, amount);
            }
            else if (c.keys.Remove(holder))
            {
                change.Delete(LifeTables.CompanyKeys, c.id, holder);
            }
        }

        /// <summary>Gives a key to the person in front of you.</summary>
        public string GiveKey(LifePlayer player, Company c)
        {
            LifePlayer other = life.Player(life.InFrontOf(player.client));
            if (!HasKey(player.owner, c) || other == null)
            {
                return other == null ? "Stand in front of the person who gets the key." : "You have no key of this shop.";
            }
            if (player.owner == c.owner && c.keys[player.owner] < 2)
            {
                return "That is your only key. Have it copied at the locksmith first.";
            }
            LifeChange change = new LifeChange();
            SetKeys(change, c, player.owner, c.keys[player.owner] - 1);
            SetKeys(change, c, other.owner, (c.keys.TryGetValue(other.owner, out int before) ? before : 0) + 1);
            life.Store(change);
            life.Tell(other.client, life.NameOf(player.owner) + " gave you a key of " + c.name + ".");
            life.Notify(other.owner, LifeView.Phone);
            return "You gave a key to " + life.NameOf(other.owner) + ".";
        }

        // ---------------------------------------------------------------- in the shop

        private string MayFit(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            if (c == null || !c.May(player.owner, Rights.Manage))
            {
                return "That is not your company.";
            }
            return !InShop(player.client, c) ? "Do this inside the shop." : life.Blocked(player.client);
        }

        private MenuPage FitPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            int placed = 0;
            MenuPage page = new MenuPage { title = "Fittings of " + c.name };
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                if (!ShopFloor.Stands(f.kind))
                {
                    continue;
                }
                placed += f.placed ? 1 : 0;
                page.Button((f.placed ? "Move: " : "Put down: ") + ShopFloor.NameOf(f.kind).ToLowerInvariant() + (f.placed ? " (" + Where(ShopFloor.Of(c.premises.building), f) + ")" : string.Empty), "place " + f.id);
                if (f.placed)
                {
                    page.Button("Pick up the same one", "up " + f.id);
                }
            }
            page.text = placed + " of at most " + ShopFloor.Most(ShopFloor.Of(c.premises.building)) + " stand in the shop. More are sold at the locksmith in Lindenkade.";
            return page;
        }

        private static string Where(IslandBuilding b, Fitting f)
        {
            Rect room = ShopFloor.Room(b);
            return (f.z > room.center.y ? "front" : "back") + (f.x < b.door ? " left" : " right");
        }

        private string FitAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            Fitting f = Chosen(c, act, "place ") ?? Chosen(c, act, "up ");
            if (f == null || !ShopFloor.Stands(f.kind))
            {
                return null;
            }
            if (act.StartsWith("up ", StringComparison.Ordinal))
            {
                return PickUp(player, c, f);
            }
            life.GoTo(string.Empty);
            PlacingWanted?.Invoke(player.client, c, f);
            return "Choose a place on the floor.";
        }

        private static Fitting Chosen(Company c, string act, string verb)
        {
            return act.StartsWith(verb, StringComparison.Ordinal) && IdOf(act.Substring(verb.Length), out long id) ? c.FittingOf(id) : null;
        }

        /// <summary>Puts a fitting somewhere, or moves one with all that is on it. Null when it was done.</summary>
        public string Place(ulong client, long fitting, float x, float z, int turn)
        {
            LifePlayer player = life.Player(client);
            Company c = null;
            Fitting f = null;
            foreach (Company o in companies.Values)
            {
                f = o.FittingOf(fitting);
                if (f != null)
                {
                    c = o;
                    break;
                }
            }
            if (player == null || f == null || c.premises == null || !ShopFloor.Stands(f.kind))
            {
                return "That is not possible here.";
            }
            string no = MayFit(player, c.id.ToString());
            IslandBuilding b = ShopFloor.Of(c.premises.building);
            no = no ?? ShopFloor.WhyNot(b, c.fittings, f.kind, x, z, turn, f.id) ?? life.Housing.WhyNoFitting(c.premises.building, f.kind, x, z, turn);
            if (no != null)
            {
                return no;
            }
            int placed = 0;
            for (int i = 0; i < c.fittings.Count; i++)
            {
                placed += c.fittings[i].placed && c.fittings[i].kind != FittingKind.Sign ? 1 : 0;
            }
            if (!f.placed && placed >= ShopFloor.Most(b))
            {
                return "The shop is full: it has room for " + ShopFloor.Most(b) + " fittings.";
            }
            Rect foot = ShopFloor.Foot(f.kind, x, z, turn);
            for (int i = 0; i < life.Players.Count; i++)
            {
                Vector3? at = life.Where(life.Players[i].client);
                Vector3 p = at.HasValue ? b.Local(at.Value) : Vector3.one * 1000f;
                if (p.x > foot.xMin - 0.3f && p.x < foot.xMax + 0.3f && p.z > foot.yMin - 0.3f && p.z < foot.yMax + 0.3f && Mathf.Abs(p.y) < 1.5f)
                {
                    return "Somebody is standing there.";
                }
            }
            f.x = x;
            f.z = z;
            f.turn = turn;
            f.placed = true;
            LifeChange change = new LifeChange();
            WriteFitting(change, c, f);
            life.Store(change);
            Floored(c);
            Fronted(c.premises.building);
            life.Housing.FittingsMoved(c.premises.building);
            return null;
        }

        public string PickUp(LifePlayer player, Company c, Fitting f)
        {
            if (!f.placed)
            {
                return "That one is not in the shop.";
            }
            if (!f.Empty)
            {
                return "Empty it first.";
            }
            if (f.kind == FittingKind.Crate && c.fittings.FindAll(o => o.kind == FittingKind.Crate && o.placed).Count == 1)
            {
                return "Every building keeps one storage crate, so goods can always be brought. You can move it.";
            }
            EndVisits(v => v.company == c && v.stall == null);
            f.placed = false;
            LifeChange change = new LifeChange();
            for (int i = 0; i < f.places.Length; i++)
            {
                if (f.places[i] != null)
                {
                    f.places[i] = null;
                    WritePlace(change, f, i);
                }
            }
            WriteFitting(change, c, f);
            life.Store(change);
            Floored(c);
            Fronted(c.premises.building);
            return ShopFloor.NameOf(f.kind) + " picked up. It waits here until you put it down again.";
        }
    }
}
