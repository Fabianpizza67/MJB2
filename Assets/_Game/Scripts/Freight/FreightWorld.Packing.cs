using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;

namespace CityGame.Freight
{
    /// <summary>Packing crates at a storage, and which goods are good enough for an order.</summary>
    public sealed partial class FreightWorld
    {
        /// <summary>
        /// The goods for an order: exactly what was ordered, else the same with more stars (a farm hardly ever harvests plain things). The least good that will do
        /// goes first. With <paramref name="atLeast"/> only a pile that is big enough counts. Null when there is none.
        /// </summary>
        private static string GoodEnough(Func<string, int> amountOf, string ordered, int atLeast)
        {
            ItemDef def = Items.Find(ordered);
            for (int star = def != null ? def.star : 1; def != null && star <= (def.stars ? Items.MostStars : def.star); star++)
            {
                string item = def.stars ? Items.WithStars(def.plain, star).id : def.id;
                if (amountOf(item) >= atLeast)
                {
                    return item;
                }
            }
            return null;
        }

        private MenuPage PackPage(LifePlayer player)
        {
            IGoodsStore store = StoreFor(player);
            MenuPage page = new MenuPage { title = "Pack a crate" };
            if (store == null)
            {
                return page.Line("There is no storage near you.").Button("Back", "back");
            }
            page.text = "From " + (store.Main ? "the storage of " : string.Empty) + store.Name + ". A crate holds " + Rules.crate_items + ", or one box of furniture.";
            foreach (FreightOrder f in orders.Values)
            {
                if (store.Main && f.seller == store.Company.id && Drives(player.owner, f) && f.Open > 0)
                {
                    page.Item("For " + NameOf(f.buyer) + ": " + ItemService.Amount(f.item, f.Open) + " to fetch", "fetch " + f.id, Items.Find(f.item));
                }
            }
            foreach (FreightOrder f in orders.Values)
            {
                // Whoever comes too early hears what it waits for, instead of an empty page.
                if (store.Main && f.seller == store.Company.id && f.state == FreightState.Asked && Companies.Find(f.buyer) != null && Companies.Find(f.buyer).May(player.owner, Handles | Rights.Order))
                {
                    page.Line("Your order of " + ItemService.Amount(f.item, f.amount) + " waits until somebody of " + store.Company.name + " accepts it on their phone.");
                }
            }
            if (page.rows.Count == 0 && !store.Company.May(player.owner, Handles))
            {
                page.Line("Nothing here waits for you.");
            }
            if (store.Company.May(player.owner, Handles))
            {
                foreach (KeyValuePair<string, int> pair in store.Goods)
                {
                    page.Item("Pack " + ItemService.Amount(pair.Key, Math.Min(pair.Value, CrateMost(pair.Key))) + " (" + pair.Value + " there)", "pack " + pair.Key, Items.Find(pair.Key));
                }
            }
            return page.Button("Back", "back");
        }

        private string PackAct(LifePlayer player, string act, string typed)
        {
            string answer = act.StartsWith("fetch ", StringComparison.Ordinal) ? Collect(player, Order(Number(act, 6)), StoreFor(player))
                : act.StartsWith("pack ", StringComparison.Ordinal) ? Pack(player, StoreFor(player), act.Substring(5), int.MaxValue) : null;
            life.GoTo("freight");
            return answer;
        }
    }
}
