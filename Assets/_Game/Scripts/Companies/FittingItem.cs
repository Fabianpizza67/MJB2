using System;
using System.Collections.Generic;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>A fitting of a shop that stands nowhere is a crate. This is the thing that is in it: "fit_shelf" and so on.</summary>
    public static class FittingItem
    {
        private const string Start = "fit_";

        /// <summary>A sign hangs above the door at once and a stall belongs to the market: those are never in a crate.</summary>
        private static readonly FittingKind[] Kinds =
        {
            FittingKind.Shelf, FittingKind.Register, FittingKind.Crate, FittingKind.Worktop, FittingKind.Oven, FittingKind.Stove, FittingKind.Fridge, FittingKind.Table, FittingKind.Mixer, FittingKind.Workbench,
            FittingKind.Showroom, FittingKind.ClothesRack, FittingKind.MannequinMan, FittingKind.MannequinWoman, FittingKind.FittingRoom, FittingKind.SelfCheckout
        };

        private static Dictionary<string, FittingKind> byItem;
        private static Dictionary<FittingKind, string> byKind;

        private static void Load()
        {
            if (byItem != null)
            {
                return;
            }
            Dictionary<string, FittingKind> items = new Dictionary<string, FittingKind>(StringComparer.Ordinal);
            byKind = new Dictionary<FittingKind, string>();
            for (int i = 0; i < Kinds.Length; i++)
            {
                string id = Start + Kinds[i].ToString().ToLowerInvariant();
                items.Add(id, Kinds[i]);
                byKind.Add(Kinds[i], id);
            }
            byItem = items;
        }

        /// <summary>Null for a sign and a stall.</summary>
        public static string Of(FittingKind kind)
        {
            Load();
            return byKind.TryGetValue(kind, out string id) ? id : null;
        }

        public static bool Is(string item, out FittingKind kind)
        {
            Load();
            kind = default;
            return item != null && byItem.TryGetValue(item, out kind);
        }

        public static bool Is(string item)
        {
            return Is(item, out _);
        }

        /// <summary>After all other things, so that nothing else gets another number.</summary>
        internal static void AddTo(List<ItemDef> made)
        {
            for (int i = 0; i < Kinds.Length; i++)
            {
                made.Add(new ItemDef { id = Of(Kinds[i]), name = ShopFloor.NameOf(Kinds[i]) + " for a shop", icon = "box", colour = "#8C7B62", stack = 1, big = true, crate = 1 });
            }
        }
    }
}
