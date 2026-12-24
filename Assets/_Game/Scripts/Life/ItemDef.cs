using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Life
{
    [Serializable]
    public sealed class ItemDef
    {
        public string id;
        public string name;
        public string icon;
        public string colour;
        public int stack = 1;

        /// <summary>"eat", "drink", "wear" (the backpack), "hold" (police gear), "read" (a contract), or empty.</summary>
        public string use = string.Empty;
        public float hunger;
        public float thirst;
        public bool police;
        public bool weapon;

        /// <summary>Hours that food stays good outside a fridge; 0 = it never goes off.</summary>
        public float keeps;

        [NonSerialized] public int index;

        public bool Eatable => use == "eat" || use == "drink";

        /// <summary>Can be taken in the hand, and then used with the left mouse button or E.</summary>
        public bool Holdable => Eatable || use == "hold";
    }

    /// <summary>All kinds of items, from Resources/Life/Items.json. The same on every computer.</summary>
    public static class Items
    {
        public const string Backpack = "backpack";
        public const string RepairKit = "repair_kit";
        public const string Handcuffs = "handcuffs";
        public const string Taser = "taser";
        public const string Baton = "baton";
        public const string Pistol = "pistol";
        public const string Ammo = "ammo";
        public const string Radar = "radar";

        [Serializable]
        private sealed class File
        {
            public ItemDef[] items;
        }

        private static ItemDef[] all;
        private static Dictionary<string, ItemDef> byId;

        public static ItemDef[] All
        {
            get
            {
                Load();
                return all;
            }
        }

        private static void Load()
        {
            if (all != null)
            {
                return;
            }
            TextAsset text = Resources.Load<TextAsset>("Life/Items");
            all = JsonUtility.FromJson<File>(text.text).items;
            byId = new Dictionary<string, ItemDef>(StringComparer.Ordinal);
            for (int i = 0; i < all.Length; i++)
            {
                all[i].index = i;
                byId.Add(all[i].id, all[i]);
            }
        }

        public static ItemDef Find(string id)
        {
            Load();
            return id != null && byId.TryGetValue(id, out ItemDef item) ? item : null;
        }

        /// <summary>By the number that is sent; null for one that does not exist.</summary>
        public static ItemDef At(int index)
        {
            Load();
            return index >= 0 && index < all.Length ? all[index] : null;
        }

        /// <summary>What an admin types: the id or the name.</summary>
        public static ItemDef Search(string text)
        {
            Load();
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].id, text, StringComparison.OrdinalIgnoreCase) || string.Equals(all[i].name, text, StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }
            return null;
        }
    }
}
