using System;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// Flat-pack boxes: furniture, and other big things, of one person instead of a company. They are ordinary crates with the account of the owner, below
    /// zero, where a delivery has its number. So they are carried, loaded and stolen like all others. A piece that was used before keeps its colours and
    /// what is in it: the crate has its number.
    /// </summary>
    public sealed partial class FreightWorld
    {
        private const float HelpMetres = 15f;

        public static bool IsFurniture(string item)
        {
            return FurnitureBook.Of(item) != null;
        }

        /// <summary>It comes in a flat carton instead of a wooden crate.</summary>
        public static bool IsFlat(string item)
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

        /// <summary>Why this player cannot get a box in the arms now, or null.</summary>
        public string WhyNoBox(LifePlayer player)
        {
            return Free(player);
        }

        /// <summary>A box for a player, as part of a change with the reason for it. The caller asked <see cref="WhyNoBox"/> first.</summary>
        internal void GiveBox(LifePlayer player, string item, int amount, int mark, LifeChange change, long piece = 0)
        {
            Carried(player, item, amount, mark, 0, -player.owner, change, piece);
        }

        private void Carried(LifePlayer player, string item, int amount, int mark, long company, long freight, LifeChange change, long piece = 0)
        {
            Crate c = Make(change, item, amount, mark, company, freight, CratePlace.Carried, player.owner, life.Where(player.client) ?? Vector3.zero);
            if (piece != 0)
            {
                c.piece = piece;
                Write(change, c);
            }
            Show(player);
        }

        /// <summary>What somebody carries is used up, as part of a change.</summary>
        internal void UseUp(LifePlayer player, Crate c, LifeChange change)
        {
            Remove(change, c);
            Show(player);
        }

        /// <summary>Big things that wait for a company at the harbour, in a crate of the company.</summary>
        public string PackBox(LifePlayer player, Company c, string item)
        {
            string no = Free(player);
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

    }
}
