using System;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;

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
            return SalePage(player, arg, StorePrice, "Furniture store", "We have everything, today. Furniture shops of players are a lot cheaper.", "furniturestore", null);
        }

        private string StoreAct(LifePlayer player, string arg, string act, string typed)
        {
            return SaleAct(player, arg, act, StorePrice, "furniturestore", "Furniture store: ");
        }

        // ---------------------------------------------------------------- a desk of the town that sells furniture

        private MenuPage SalePage(LifePlayer player, string arg, Func<FurnitureDesign, long> price, string title, string text, string menu, string back)
        {
            FurnitureDesign d = arg.Length > 0 ? FurnitureBook.Of(arg) : null;
            if (price(d) == 0)
            {
                MenuPage list = new MenuPage { title = title, text = text };
                GroupRows(player, list, o => price(o) > 0, o => list.Item(o.name + "   " + Money.Format(price(o)), "see " + o.id, Items.Find(o.id)));
                return back != null ? list.Button("Back", "go " + back) : list;
            }
            MenuPage page = new MenuPage { title = d.name, text = Money.Format(price(d)) + ". " + About(d, 1) };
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
            string[] parts = act.Split(' ');
            FurnitureDesign d = FurnitureBook.Of(arg);
            if (parts.Length != 3 || parts[0] != "buy" || !int.TryParse(parts[1], out int home) || !long.TryParse(parts[2], out long seen))
            {
                return Go(act);
            }
            long price = priceOf(d);
            string no = price == 0 || d.id != arg ? "That is not sold here." : seen != price ? "The price has changed. Have another look." : home == 0 ? life.Freight.WhyNoBox(player) : WhyNotBring(player.owner, home);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            no = life.Companies.PlayerPays(player, price + (home != 0 ? Trade.delivery_cents : 0), player.payCash, WalletAccounts.External, reason + d.name.ToLowerInvariant(), change, out _);
            if (no != null)
            {
                return no;
            }
            if (home == 0)
            {
                life.Freight.GiveBox(player, d.id, 1, 0, change);
            }
            else
            {
                Bring(player.owner, home, d.id, change);
            }
            life.Store(change);
            return home == 0 ? "You carry the box. Take it to your car or home." : BroughtText(home);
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
