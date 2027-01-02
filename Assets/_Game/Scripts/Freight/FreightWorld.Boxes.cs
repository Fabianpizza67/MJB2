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
            return def == null || !def.big ? Rules.crate_items : IsFurniture(item) || FittingItem.Is(item) ? 1 : life.config.furniture.material_items;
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
        internal void GiveBox(LifePlayer player, string item, int amount, int mark, LifeChange change, long piece = 0, long owner = 0)
        {
            Carried(player, item, amount, mark, 0, -(owner != 0 ? owner : player.owner), change, piece);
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

        /// <summary>A crate with nothing in it is gone, wherever it is.</summary>
        internal void Empty(LifeChange change, Crate c)
        {
            LifePlayer holder = c.place == CratePlace.Carried ? life.Player(life.ClientOf(c.holder)) : null;
            Vector3? from = c.place == CratePlace.Ground ? c.at : (Vector3?)null;
            Remove(change, c);
            if (from.HasValue)
            {
                Settle(change, c, from.Value);
            }
            if (holder != null)
            {
                Show(holder);
            }
        }

        /// <summary>All crates of a person: in the arms, in vehicles and on the ground.</summary>
        public int CountOf(long person)
        {
            int n = 0;
            foreach (Crate c in crates.Values)
            {
                n += OwnerOf(c) == person ? 1 : 0;
            }
            return n;
        }

        /// <summary>Where the crates of a person stand, for the phone. Null when there are none outside.</summary>
        public string WhereText(long person)
        {
            CrateDoor door = DoorOf(person);
            int close = 0;
            int far = 0;
            foreach (Crate c in crates.Values)
            {
                if (OwnerOf(c) == person && c.Outside)
                {
                    bool here = (c.at - door.Place).sqrMagnitude < 40f * 40f;
                    close += here ? 1 : 0;
                    far += here ? 0 : 1;
                }
            }
            return close + far == 0 ? null : "Crates of yours outside: " + (close > 0 ? close + " at " + door.name : string.Empty) + (close > 0 && far > 0 ? ", " : string.Empty) + (far > 0 ? far + " somewhere else" : string.Empty) + ".";
        }
    }
}
