using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Furniture;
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

        /// <summary>"eat", "drink", "wear" (the backpack), "hold" (police gear), "read" (a contract), "clothes", or empty.</summary>
        public string use = string.Empty;
        public float hunger;
        public float thirst;
        public bool police;
        public bool weapon;

        /// <summary>The police takes it away: drugs and what they are made of.</summary>
        public bool illegal;

        /// <summary>A weapon or a tool for thieves: no shop may sell it, and the police takes it from somebody who has no business with it.</summary>
        public bool contraband;

        /// <summary>Hours that food stays good outside a fridge; 0 = it never goes off.</summary>
        public float keeps;

        /// <summary>Comes in one, two and three stars. The better ones are items of their own with the name "tomato.2".</summary>
        public bool stars;

        /// <summary>Too big for a pocket or a backpack: it only goes in boxes, from hand to hand and in cars.</summary>
        public bool big;

        /// <summary>How many the harbour packs in one crate; 0 = the usual number.</summary>
        public int crate;

        [NonSerialized] public int index;

        /// <summary>1 to 3; everything without stars counts as one.</summary>
        [NonSerialized] public int star = 1;

        /// <summary>The name of the same thing with one star.</summary>
        [NonSerialized] public string plain;

        /// <summary>What sort of clothing it is; null for everything else.</summary>
        [NonSerialized] public ClothesKind clothes;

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
        public const string Knife = "knife";
        public const string Bat = "bat";
        public const string Crowbar = "crowbar";
        public const string Hammer = "hammer";
        public const string Rope = "rope";
        public const string Gloves = "gloves";
        public const string Drill = "lockdrill";
        public const string DockPistol = "dock_pistol";
        public const string Shotgun = "shotgun";
        public const string Rifle = "rifle";
        public const string Carbine = "carbine";
        public const string Shells = "shells";
        public const string RifleRounds = "rifle_rounds";
        public const string FirstAidKit = "first_aid_kit";
        public const string Bandage = "bandage";
        public const string Pills = "pills";
        public const string IdCard = "id_card";

        /// <summary>For moving several crates at once; see FreightWorld.MostOnCart.</summary>
        public const string HandTruck = "hand_truck";
        public const string PalletCart = "pallet_cart";

        /// <summary>What food becomes when it goes off.</summary>
        public const string Spoiled = "spoiled";
        public const int MostStars = 3;

        /// <summary>Better food fills more: this much for every star above the first.</summary>
        private const float StarFills = 0.2f;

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
            List<ItemDef> made = new List<ItemDef>(JsonUtility.FromJson<File>(text.text).items);
            // Every design of furniture is an item too: its flat-pack box.
            FurnitureDesign[] designs = FurnitureBook.All;
            AddFurniture(made, designs, 0, FurnitureBook.Early);
            AddStars(made, 0);
            AddClothes(made);
            int more = made.Count;
            AddFurniture(made, designs, FurnitureBook.Early, designs.Length);
            AddStars(made, more);
            CityGame.Companies.FittingItem.AddTo(made);
            all = made.ToArray();
            byId = new Dictionary<string, ItemDef>(StringComparer.Ordinal);
            for (int i = 0; i < all.Length; i++)
            {
                all[i].index = i;
                all[i].plain = all[i].plain ?? all[i].id;
                byId.Add(all[i].id, all[i]);
            }
        }

        private static void AddFurniture(List<ItemDef> made, FurnitureDesign[] designs, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                made.Add(new ItemDef { id = designs[i].id, name = designs[i].name, icon = designs[i].icon, colour = designs[i].colour, stack = 2, big = true, stars = FurnitureBook.Made(designs[i]) });
            }
        }

        /// <summary>The better ones of everything from this place on.</summary>
        private static void AddStars(List<ItemDef> made, int from)
        {
            int to = made.Count;
            for (int star = 2; star <= MostStars; star++)
            {
                for (int i = from; i < to; i++)
                {
                    if (made[i].stars)
                    {
                        made.Add(Better(made[i], star));
                    }
                }
            }
        }

        /// <summary>Every kind of clothing in every colour it comes in. After what can be in a hand, because that has to keep a low number.</summary>
        private static void AddClothes(List<ItemDef> made)
        {
            for (int k = 0; k < ClothesCatalog.Kinds.Length; k++)
            {
                ClothesKind kind = ClothesCatalog.Kinds[k];
                for (int c = 0; c < kind.colours.Length; c++)
                {
                    int colour = kind.colours[c];
                    made.Add(new ItemDef
                    {
                        id = ClothesCatalog.ItemOf(kind, colour), name = ClothesCatalog.NameOf(kind, colour), icon = kind.Icon, colour = "#" + ColorUtility.ToHtmlStringRGB(ClothesCatalog.Colours[colour]),
                        use = "clothes", clothes = kind
                    });
                }
            }
        }

        private static ItemDef Better(ItemDef d, int star)
        {
            float more = 1f + StarFills * (star - 1);
            return new ItemDef
            {
                id = d.id + "." + star, plain = d.id, star = star, stars = true, name = d.name + " (" + star + " stars)", icon = d.icon, colour = d.colour, stack = d.stack, use = d.use,
                hunger = Mathf.Round(d.hunger * more), thirst = Mathf.Round(d.thirst * more), keeps = d.keeps, big = d.big, illegal = d.illegal
            };
        }

        /// <summary>The same thing with this many stars. What does not come in stars stays what it is.</summary>
        public static ItemDef WithStars(string id, int star)
        {
            ItemDef def = Find(id);
            if (def == null || !def.stars)
            {
                return def;
            }
            star = Mathf.Clamp(star, 1, MostStars);
            return star == def.star ? def : star == 1 ? Find(def.plain) : Find(def.plain + "." + star);
        }

        /// <summary>Clothes with an own design are found too, as the thing that they are without it.</summary>
        public static ItemDef Find(string id)
        {
            Load();
            return id == null ? null : byId.TryGetValue(id, out ItemDef item) ? item : id.IndexOf(Characters.DesignItem.Sign) > 0 && byId.TryGetValue(Characters.DesignItem.Plain(id), out item) ? item : null;
        }

        /// <summary>The name that a player gave to a design. Set by the server; on a client the name of the clothing is enough.</summary>
        public static Func<int, string> DesignName { get; set; }

        /// <summary>The name of a thing, with the name of the own design that is on it. In a shop the number is in the key, in pockets in the mark.</summary>
        public static string NameOf(string id, int mark = 0, bool small = false)
        {
            ItemDef def = Find(id);
            if (def == null)
            {
                return id ?? string.Empty;
            }
            string name = small ? def.name.ToLowerInvariant() : def.name;
            int design = def.clothes == null ? 0 : Math.Max(Characters.DesignItem.Of(id), Characters.ClothesMark.Design(mark));
            string own = design != 0 ? DesignName?.Invoke(design) : null;
            return string.IsNullOrEmpty(own) ? name : name + " \"" + own + "\"";
        }

        public static bool IsCart(ItemDef def)
        {
            return def != null && (def.id == HandTruck || def.id == PalletCart);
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
