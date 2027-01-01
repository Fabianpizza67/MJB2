using System;
using System.Collections.Generic;
using CityGame.Characters;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What a kind of clothing is worth and how long it lasts.</summary>
    [Serializable]
    public sealed class ClothesEntry
    {
        /// <summary>The id of a <see cref="ClothesKind"/>, like "wear_cap".</summary>
        public string item;

        /// <summary>What town people pay in a shop without complaining. The harbour asks a part of it.</summary>
        public int cents;

        /// <summary>Hours of wearing until it falls apart.</summary>
        public float hours;
    }

    /// <summary>Clothes: the "clothes" block of life.config.json. Every kind of the game is in the list; one that is missing in the file gets its normal numbers.</summary>
    [Serializable]
    public sealed class ClothesRules
    {
        [Rule(0d, 100d, "Clothes: how fast they wear out; 1 is normal, 0 is never")] public float wear_speed = 1f;

        /// <summary>Pieces of clothing that one person can have in the wardrobe, and outfits that can be kept.</summary>
        public int most_pieces = 60;
        public int most_outfits = 8;

        /// <summary>What the harbour asks of a clothing shop, and how many pieces are in a crate.</summary>
        [Rule(1d, 500d, "Clothes: what the harbour asks a shop for them, in percent of what town people pay at most")] public float import_percent = 50f;
        public int crate_pieces = 5;

        /// <summary>For clothing shops.</summary>
        public int rack_cents = 5000;
        public int mannequin_cents = 7500;
        public int fitting_room_cents = 12000;
        public int rack_place_amount = 10;
        [Rule(0d, 100d, "Clothes: percent more customers from the town for every mannequin that wears at least three things")] public float mannequin_pull_percent = 10f;

        /// <summary>Own designs. Drawing one costs nothing; the pieces are paid, and town people pay something more for them than for clothes from the factory.</summary>
        [Rule(0d, 1000d, "Clothes: how many own designs one player may have")] public int most_designs = 40;
        [Rule(1d, 1000d, "Clothes: what a shop pays to have a piece of a design made, in percent of what the plain piece costs")] public float design_cost_percent = 65f;
        [Rule(1d, 1000d, "Clothes: what town people pay at most for a piece with an own design, in percent of the plain piece")] public float design_town_percent = 130f;
        [Rule(1d, 5000d, "Clothes: what a shop asks somebody for one piece of their own design, in percent of the plain piece")] public float design_order_percent = 150f;

        /// <summary>The most that somebody can ask for the right to use a design.</summary>
        public int design_right_most_cents = 10000000;
        public ClothesEntry[] kinds = Normal();

        [NonSerialized] private Dictionary<string, ClothesEntry> byItem;

        private static ClothesEntry[] Normal()
        {
            ClothesEntry[] all = new ClothesEntry[ClothesCatalog.Kinds.Length];
            for (int i = 0; i < all.Length; i++)
            {
                ClothesKind kind = ClothesCatalog.Kinds[i];
                all[i] = new ClothesEntry { item = kind.id, cents = kind.cents, hours = kind.hours };
            }
            return all;
        }

        public ClothesEntry Of(ClothesKind kind)
        {
            if (byItem == null)
            {
                Limit();
            }
            return byItem[kind.id];
        }

        public void Limit()
        {
            wear_speed = Mathf.Clamp(wear_speed, 0f, 100f);
            most_pieces = Mathf.Clamp(most_pieces, 8, 500);
            import_percent = Mathf.Clamp(import_percent, 1f, 500f);
            crate_pieces = Mathf.Clamp(crate_pieces, 1, 100);
            rack_cents = Mathf.Clamp(rack_cents, 0, 10000000);
            mannequin_cents = Mathf.Clamp(mannequin_cents, 0, 10000000);
            fitting_room_cents = Mathf.Clamp(fitting_room_cents, 0, 10000000);
            rack_place_amount = Mathf.Clamp(rack_place_amount, 1, 200);
            mannequin_pull_percent = Mathf.Clamp(mannequin_pull_percent, 0f, 100f);
            most_outfits = Mathf.Clamp(most_outfits, 0, 30);
            most_designs = Mathf.Clamp(most_designs, 0, 1000);
            design_cost_percent = Mathf.Clamp(design_cost_percent, 1f, 1000f);
            design_town_percent = Mathf.Clamp(design_town_percent, 1f, 1000f);
            design_order_percent = Mathf.Clamp(design_order_percent, design_cost_percent, 5000f);
            design_right_most_cents = Mathf.Clamp(design_right_most_cents, 100, 1000000000);
            Dictionary<string, ClothesEntry> known = new Dictionary<string, ClothesEntry>(StringComparer.Ordinal);
            for (int i = 0; kinds != null && i < kinds.Length; i++)
            {
                if (kinds[i] != null && kinds[i].item != null)
                {
                    known[kinds[i].item] = kinds[i];
                }
            }
            kinds = Normal();
            for (int i = 0; i < kinds.Length; i++)
            {
                if (known.TryGetValue(kinds[i].item, out ClothesEntry own))
                {
                    // The same object stays in use: the admin tools hold on to it.
                    own.cents = Mathf.Clamp(own.cents, 1, 10000000);
                    own.hours = Mathf.Clamp(own.hours, 0.1f, 100000f);
                    kinds[i] = own;
                }
                known[kinds[i].item] = kinds[i];
            }
            byItem = known;
        }
    }
}
