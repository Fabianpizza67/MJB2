using System;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// Flat-pack boxes: furniture, and other big things, of one person instead of a company. They are ordinary crates with the account of the owner, below
    /// zero, where a delivery has its number. So they are carried, loaded and stolen like all others, but never lost: what nobody fetches goes to the
    /// storage of the town.
    /// </summary>
    public sealed partial class FreightWorld
    {
        private const float HelpMetres = 15f;

        public static bool IsFurniture(string item)
        {
            return FurnitureBook.Made(FurnitureBook.Of(item));
        }

        /// <summary>The most in one crate: one piece of furniture, and less of what is big.</summary>
        public int CrateMost(string item)
        {
            ItemDef def = Items.Find(item);
            return def == null || !def.big ? Rules.crate_items : IsFurniture(item) ? 1 : life.config.furniture.material_items;
        }

        /// <summary>The person whose box it is, 0 for the goods of a company.</summary>
        public static long OwnerOf(Crate c)
        {
            return c.company == 0 && c.freight < 0 ? -c.freight : 0;
        }

        private string Whose(Crate c)
        {
            return OwnerOf(c) != 0 ? life.NameOf(OwnerOf(c)) : NameOf(c.company);
        }

        /// <summary>The owner is close by, or lives in the same home: helping somebody move is no theft.</summary>
        private bool Helps(LifePlayer player, long owner)
        {
            if (player.owner == owner)
            {
                return true;
            }
            LifePlayer other = life.Player(life.ClientOf(owner));
            Vector3? here = life.Where(player.client);
            Vector3? there = other != null ? life.Where(other.client) : null;
            return here.HasValue && there.HasValue && (here.Value - there.Value).sqrMagnitude < HelpMetres * HelpMetres || life.Housing.HomesOf(owner).Exists(h => h.Lives(player.owner));
        }

        private int BoxesOf(long owner)
        {
            int n = 0;
            foreach (Crate c in crates.Values)
            {
                n += OwnerOf(c) == owner ? 1 : 0;
            }
            return n;
        }

        /// <summary>Why this player cannot get a box in the arms now, or null.</summary>
        public string WhyNoBox(LifePlayer player)
        {
            return Free(player) ?? (crates.Count >= Rules.most_crates ? TooMany : BoxesOf(player.owner) >= life.config.furniture.most_boxes ? "You have " + BoxesOf(player.owner) + " boxes around already. Unpack some first." : null);
        }

        /// <summary>A box for a player, as part of a change with the reason for it. The caller asked <see cref="WhyNoBox"/> first.</summary>
        internal void GiveBox(LifePlayer player, string item, int amount, int mark, LifeChange change)
        {
            Carried(player, item, amount, mark, 0, -player.owner, change);
        }

        private void Carried(LifePlayer player, string item, int amount, int mark, long company, long freight, LifeChange change)
        {
            Crate c = new Crate
            {
                id = nextCrate++, company = company, item = item, amount = amount, mark = mark, place = CratePlace.Carried, holder = player.owner, at = life.Where(player.client) ?? Vector3.zero,
                freight = freight, made = life.Now()
            };
            crates.Add(c.id, c);
            Write(change, c);
            Show(player, true);
        }

        /// <summary>What somebody carries is used up, as part of a change.</summary>
        internal void UseUp(LifePlayer player, Crate c, LifeChange change)
        {
            Remove(change, c);
            Show(player, false);
        }

        /// <summary>Big things that wait for a company at the harbour, in a crate of the company.</summary>
        public string PackBox(LifePlayer player, Company c, string item)
        {
            string no = Free(player) ?? (crates.Count >= Rules.most_crates || CratesOf(c.id) >= Rules.most_crates_company ? TooMany : null);
            if (no != null || c.closed || !c.May(player.owner, Handles) || !c.boxes[1].TryGetValue(item, out Pile pile))
            {
                return no ?? "There is none of that here for you.";
            }
            int number = Math.Min(pile.amount, CrateMost(item));
            LifeChange change = new LifeChange();
            int mark = CompanyWorld.TakeFromBox(change, c, 1, item, number);
            Carried(player, item, number, mark, c.id, 0, change);
            life.Store(change);
            return "You carry a crate with " + ItemService.Amount(item, number) + ".";
        }

        /// <summary>A box that nobody wants on the street: furniture goes to the storage of the town. False for other things.</summary>
        private bool Keep(Crate c, LifeChange change)
        {
            if (!IsFurniture(c.item))
            {
                return false;
            }
            long owner = OwnerOf(c);
            Remove(change, c);
            for (int i = 0; i < c.amount; i++)
            {
                life.Housing.KeepFor(owner, c.item, change);
            }
            life.Store(change);
            life.TellOwner(owner, "The town cleared away your " + FurnitureBook.NameOf(c.item).ToLowerInvariant() + ". It waits in the storage.");
            return true;
        }
    }
}
