using System;
using CityGame.Economy;
using CityGame.Freight;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;

namespace CityGame.Housing
{
    /// <summary>The furniture store of the town: everything there is, for a high price. And the lists of furniture by room, for every desk that has them.</summary>
    public sealed partial class HousingWorld
    {
        private string AtStore(LifePlayer player, string arg)
        {
            return life.CanReach(player.client, DeskKind.FurnitureStore) ? life.Blocked(player.client) : "Walk up to the counter of the furniture store first.";
        }

        public long StorePrice(FurnitureDesign d)
        {
            return FurnitureBook.Made(d) ? Math.Max(1, CompanyRules.Part(life.config.goods.ValueOf(d.id), Trade.store_percent)) : 0;
        }

        private MenuPage StorePage(LifePlayer player, string arg)
        {
            return SalePage(player, arg, StorePrice, "Furniture store", "We have everything, today. Furniture shops of players are a lot cheaper.", StoreMenu, null);
        }

        private string StoreAct(LifePlayer player, string arg, string act, string typed)
        {
            return SaleAct(player, arg, act, StorePrice, StoreMenu, "Furniture store: ");
        }

        // ---------------------------------------------------------------- a desk of the town that sells furniture

        private MenuPage SalePage(LifePlayer player, string arg, Func<FurnitureDesign, long> price, string title, string text, string menu, string back)
        {
            FurnitureDesign d = arg.Length > 0 ? FurnitureBook.Of(arg) : null;
            if (price(d) == 0)
            {
                MenuPage list = new MenuPage { title = title, text = text };
                LoadRow(player, list, menu);
                GroupRows(player, list, o => price(o) > 0, o => list.Item(o.name + "   " + Money.Format(price(o)), "see " + o.id, Items.Find(o.id)));
                return back != null ? list.Button("Back", "go " + back) : list;
            }
            MenuPage page = new MenuPage { title = d.name, text = Money.Format(price(d)) + ". " + About(d, 1) };
            LoadRow(player, page, menu);
            CargoSpace? parked = Loads(player, menu) ? Parked(player) : null;
            if (parked.HasValue && life.Freight.Fits(parked.Value))
            {
                page.Button("Buy it, straight into " + parked.Value.name + ": " + Money.Format(price(d)), "buy " + IntoVehicle + " " + price(d), true);
            }
            BuyRows(player, page, "buy", price(d), true);
            return page.Button("Back", "go " + menu);
        }

        private string SaleAct(LifePlayer player, string arg, string act, Func<FurnitureDesign, long> priceOf, string menu, string reason)
        {
            if (PickGroup(player, act))
            {
                return null;
            }
            if (act.StartsWith("see ", StringComparison.Ordinal))
            {
                life.GoTo(menu + ":" + act.Substring(4));
                return null;
            }
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            if (act == "loads" && menu == StoreMenu)
            {
                player.loadBought = !player.loadBought;
                return null;
            }
            string[] parts = act.Split(' ');
            FurnitureDesign d = FurnitureBook.Of(arg);
            if (parts.Length != 3 || parts[0] != "buy" || !int.TryParse(parts[1], out int home) || !long.TryParse(parts[2], out long seen))
            {
                return Go(act);
            }
            long price = priceOf(d);
            bool load = home == IntoVehicle;
            CargoSpace? parked = load && Loads(player, menu) ? Parked(player) : null;
            string no = load && (!parked.HasValue || !life.Freight.Fits(parked.Value)) ? "No vehicle of yours with room stands outside now." : price == 0 || d.id != arg ? "That is not sold here." : seen != price ? "The price has changed. Have another look." : load ? null : home == 0 ? life.Freight.WhyNoBox(player) : WhyNotBring(player.owner, home);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            no = life.Companies.PlayerPays(player, price + (home > 0 ? Trade.delivery_cents : 0), player.payCash, WalletAccounts.External, reason + d.name.ToLowerInvariant(), change, out _);
            if (no != null)
            {
                return no;
            }
            if (load)
            {
                life.Freight.LoadNew(change, player, parked.Value, d.id);
            }
            else if (home == 0)
            {
                life.Freight.GiveBox(player, d.id, 1, 0, change);
            }
            else
            {
                Bring(player.owner, home, d.id, change);
            }
            life.Store(change);
            return load ? "It is in " + life.Freight.SpaceText(parked.Value) + "." : home == 0 ? "You carry the crate. Take it to your car or home." : BroughtText(home);
        }

        // ---------------------------------------------------------------- straight into the vehicle outside: only here

        private const string StoreMenu = "furniturestore";
        private const int IntoVehicle = -1;

        private static bool Loads(LifePlayer player, string menu)
        {
            return menu == StoreMenu && player.loadBought;
        }

        private CargoSpace? Parked(LifePlayer player)
        {
            return life.Freight.ParkedNear(player, StoreDoor.Place);
        }

        private static CrateDoor StoreDoor => new CrateDoor(CityPlaces.Named(CityPlaces.FurnitureStore), "the furniture store");

        private void LoadRow(LifePlayer player, MenuPage page, string menu)
        {
            if (menu != StoreMenu)
            {
                return;
            }
            page.Button("Load what I buy into my vehicle outside: " + (player.loadBought ? "ON" : "OFF"), "loads");
            if (player.loadBought)
            {
                CargoSpace? parked = Parked(player);
                page.Line(!parked.HasValue ? "No vehicle of yours that takes crates stands within " + UnityEngine.Mathf.RoundToInt(FreightWorld.ParkedMetres) + " metres of the door."
                    : life.Freight.Fits(parked.Value) ? "Goes into " + life.Freight.SpaceText(parked.Value) + "." : "Full: " + life.Freight.SpaceText(parked.Value) + ".");
            }
        }

        // ---------------------------------------------------------------- lists by room

        /// <summary>Furniture on a page: first the rooms, and after a choice the things for that room. Every desk shares the last choice of a player.</summary>
        internal MenuPage GroupRows(LifePlayer player, MenuPage page, Predicate<FurnitureDesign> has, Action<FurnitureDesign> row)
        {
            int group = player.furnitureGroup;
            if (group < 0 || group >= FurnitureBook.Groups.Length || CountIn(group, has) == 0)
            {
                for (int i = 0; i < FurnitureBook.Groups.Length; i++)
                {
                    int number = CountIn(i, has);
                    if (number > 0)
                    {
                        page.Button(FurnitureBook.GroupNames[i] + " (" + number + ")", "group " + i);
                    }
                }
                return page;
            }
            page.Button("Other furniture than: " + FurnitureBook.GroupNames[group].ToLowerInvariant(), "group");
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                if (d.group == FurnitureBook.Groups[group] && has(d))
                {
                    row(d);
                }
            }
            return page;
        }

        private static int CountIn(int group, Predicate<FurnitureDesign> has)
        {
            int number = 0;
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                number += d.group == FurnitureBook.Groups[group] && has(d) ? 1 : 0;
            }
            return number;
        }

        /// <summary>A room was chosen on such a page, or the list of rooms. False when it is something else.</summary>
        internal static bool PickGroup(LifePlayer player, string act)
        {
            if (act == "group")
            {
                player.furnitureGroup = -1;
                return true;
            }
            if (act.StartsWith("group ", StringComparison.Ordinal) && int.TryParse(act.Substring(6), out int group))
            {
                player.furnitureGroup = group;
                return true;
            }
            return false;
        }
    }
}
