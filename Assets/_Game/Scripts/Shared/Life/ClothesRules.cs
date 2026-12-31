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
