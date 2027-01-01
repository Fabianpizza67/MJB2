using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Characters
{
    public enum Hats : byte
    {
        None = 0,
        Cap = 1,
        CapBack = 2,
        Beanie = 3,
        BobbleHat = 4,
        BucketHat = 5,
        SunHat = 6,
        FlatCap = 7,
        Fedora = 8,
        Beret = 9,
        Headband = 10
    }

    public enum Eyewear : byte
    {
        None = 0,
        GlassesRound = 1,
        GlassesSquare = 2,
        GlassesReading = 3,
        GlassesCat = 4,
        SunAviator = 5,
        SunBig = 6,
        SunRound = 7,
        SunSport = 8,
        Visor = 9,
        Goggles = 10
    }

    public enum Tops : byte
    {
        None = 0,
        Tshirt = 1,
        Longsleeve = 2,
        Shirt = 3,
        SummerShirt = 4,
        TankTop = 5,
        Polo = 6,
        StripedShirt = 7,
        Turtleneck = 8,
        Sweater = 9,
        Hoodie = 10
    }

    public enum Jackets : byte
    {
        None = 0,
        DenimJacket = 1,
        LeatherJacket = 2,
        Bomber = 3,
        Blazer = 4,
        LongCoat = 5,
        Raincoat = 6,
        Puffer = 7,
        BodyWarmer = 8,
        Cardigan = 9,
        TrackJacket = 10
    }

    public enum Bottoms : byte
    {
        None = 0,
        Trousers = 1,
        Jeans = 2,
        Cargo = 3,
        Joggers = 4,
        Shorts = 5,
        SportShorts = 6,
        Skirt = 7,
        LongSkirt = 8,
        Leggings = 9,
        WideTrousers = 10
    }

    public enum Footwear : byte
    {
        None = 0,
        Shoes = 1,
        Sneakers = 2,
        HighTops = 3,
        AnkleBoots = 4,
        RubberBoots = 5,
        Sandals = 6,
        Loafers = 7,
        RunningShoes = 8,
        WinterBoots = 9,
        Clogs = 10
    }

    public enum Jewels : byte
    {
        None = 0,
        Necklace = 1,
        Pendant = 2,
        Pearls = 3,
        Chain = 4,
        Studs = 5,
        Hoops = 6,
        Watch = 7,
        Bracelets = 8,
        Brooch = 9,
        Choker = 10
    }

    public enum Bags : byte
    {
        None = 0,
        ShoulderBag = 1,
        Rucksack = 2,
        HipBag = 3,
        Tote = 4,
        SportsBag = 5,
        Handbag = 6,
        SlingBag = 7,
        GymBag = 8,
        Basket = 9,
        LaptopBag = 10
    }

    /// <summary>One sort of clothing: where it goes, what it is called, which colours it comes in, and what it costs and lasts when life.config.json says nothing else.</summary>
    public sealed class ClothesKind
    {
        public const string Prefix = "wear_";

        public readonly ClothesSlot slot;

        /// <summary>1 and up in its slot. Sent with the look, so it never changes.</summary>
        public readonly int number;

        /// <summary>The first part of the name of the item; the colour comes behind it. Stored, so it never changes.</summary>
        public readonly string id;
        public readonly string name;

        /// <summary>What town people pay at most for a normal new one, in cents.</summary>
        public readonly int cents;

        /// <summary>Hours of wearing until a normal one falls apart.</summary>
        public readonly int hours;

        /// <summary>Numbers of <see cref="ClothesCatalog.Colours"/>.</summary>
        public readonly int[] colours;

        public ClothesKind(ClothesSlot slot, int number, string id, string name, int cents, int hours, int[] colours)
        {
            this.slot = slot;
            this.number = number;
            this.id = Prefix + id;
            this.name = name;
            this.cents = cents;
            this.hours = hours;
            this.colours = colours;
        }

        /// <summary>The picture in the pockets and in lists.</summary>
        public string Icon
        {
            get
            {
                switch (slot)
                {
                    case ClothesSlot.Hat: return number <= 2 ? "cap" : number <= 4 ? "beanie" : number == 10 ? "headband" : "hat";
                    case ClothesSlot.Glasses: return number <= 4 ? "glasses" : "sunglasses";
                    case ClothesSlot.Top: return number == 5 ? "tanktop" : number == 1 || number == 4 || number == 6 ? "tshirt" : "sweater";
                    case ClothesSlot.Jacket: return number == 8 ? "tanktop" : number == 5 || number == 6 ? "coat" : "jacket";
                    case ClothesSlot.Bottom: return number == 5 || number == 6 ? "shorts" : number == 7 || number == 8 ? "skirt" : "trousers";
                    case ClothesSlot.Shoes: return number == 4 || number == 5 || number == 9 ? "boot" : "shoe";
                    case ClothesSlot.Jewellery: return number == 7 ? "watch" : number == 5 || number == 6 || number == 8 ? "earrings" : "necklace";
                    default: return number == 2 || number == 8 ? "rucksack" : "handbag";
                }
            }
        }

        public bool Comes(int colour)
        {
            return Array.IndexOf(colours, colour) >= 0;
        }
    }

    /// <summary>Every sort of clothing in the game, the same for the server and every client.</summary>
    public static class ClothesCatalog
    {
        public static readonly string[] SlotNames = { "Hat", "Glasses", "Top", "Jacket", "Trousers or skirt", "Shoes", "Jewellery", "Bag" };

        public static readonly string[] ColourNames =
        {
            "blue-grey", "brick red", "cream", "dark green", "black", "mustard", "blue", "dusty pink",
            "olive", "white", "plum", "rust", "navy", "charcoal", "taupe", "denim blue",
            "grey", "dark brown", "leather brown", "red", "orange", "yellow", "green", "teal",
            "sky blue", "royal blue", "violet", "pink", "tan", "burgundy", "gold", "silver"
        };

        /// <summary>The first eighteen are those of the clothes that everybody had before there were clothes to buy.</summary>
        public static readonly Color32[] Colours =
        {
            new Color32(92, 116, 134, 255), new Color32(148, 62, 58, 255), new Color32(214, 208, 194, 255), new Color32(58, 74, 62, 255), new Color32(40, 42, 48, 255), new Color32(198, 156, 74, 255),
            new Color32(76, 108, 156, 255), new Color32(156, 118, 134, 255), new Color32(118, 126, 98, 255), new Color32(226, 226, 222, 255), new Color32(92, 70, 98, 255), new Color32(178, 104, 66, 255),
            new Color32(50, 58, 78, 255), new Color32(34, 36, 42, 255), new Color32(94, 84, 70, 255), new Color32(72, 92, 122, 255), new Color32(112, 112, 112, 255), new Color32(66, 50, 44, 255),
            new Color32(58, 44, 36, 255), new Color32(204, 44, 44, 255), new Color32(232, 126, 44, 255), new Color32(240, 206, 70, 255), new Color32(64, 150, 84, 255), new Color32(30, 130, 134, 255),
            new Color32(120, 180, 222, 255), new Color32(40, 74, 180, 255), new Color32(126, 78, 180, 255), new Color32(236, 138, 176, 255), new Color32(190, 150, 104, 255), new Color32(104, 30, 46, 255),
            new Color32(212, 172, 72, 255), new Color32(198, 202, 208, 255)
        };

        public const int LeatherBrown = 18;
        public const int Silver = 31;

        private static readonly int[] All = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29 };
        private static readonly int[] Natural = { 2, 3, 4, 8, 12, 13, 14, 16, 17, 28, 29 };
        private static readonly int[] Denim = { 15, 12, 6, 0, 4, 13, 16, 9 };
        private static readonly int[] Leather = { 18, 17, 4, 28, 11, 29, 9, 12 };
        private static readonly int[] Frames = { 4, 17, 28, 9, 19, 25, 23, 27, 30, 31 };
        private static readonly int[] Metals = { 30, 31, 11, 4 };
        private static readonly int[] Pearls = { 9, 2, 27, 4 };
        private static readonly int[] Straw = { 28, 5, 2, 21, 25, 19 };

        public static readonly ClothesKind[] Kinds =
        {
            new ClothesKind(ClothesSlot.Hat, 1, "cap", "Cap", 1200, 24, All),
            new ClothesKind(ClothesSlot.Hat, 2, "cap_back", "Backwards cap", 1200, 24, All),
            new ClothesKind(ClothesSlot.Hat, 3, "beanie", "Beanie", 900, 22, All),
            new ClothesKind(ClothesSlot.Hat, 4, "bobble_hat", "Bobble hat", 1300, 25, All),
            new ClothesKind(ClothesSlot.Hat, 5, "bucket_hat", "Bucket hat", 1500, 28, All),
            new ClothesKind(ClothesSlot.Hat, 6, "sun_hat", "Sun hat", 1900, 28, Natural),
            new ClothesKind(ClothesSlot.Hat, 7, "flat_cap", "Flat cap", 2400, 42, Natural),
            new ClothesKind(ClothesSlot.Hat, 8, "fedora", "Fedora", 4200, 55, Natural),
            new ClothesKind(ClothesSlot.Hat, 9, "beret", "Beret", 2100, 38, All),
            new ClothesKind(ClothesSlot.Hat, 10, "headband", "Headband", 700, 18, All),
            new ClothesKind(ClothesSlot.Glasses, 1, "glasses_round", "Round glasses", 3500, 50, Frames),
            new ClothesKind(ClothesSlot.Glasses, 2, "glasses_square", "Square glasses", 3500, 50, Frames),
            new ClothesKind(ClothesSlot.Glasses, 3, "glasses_reading", "Reading glasses", 1800, 40, Frames),
            new ClothesKind(ClothesSlot.Glasses, 4, "glasses_cat", "Cat-eye glasses", 4200, 55, Frames),
            new ClothesKind(ClothesSlot.Glasses, 5, "sun_aviator", "Aviator sunglasses", 4800, 60, Metals),
            new ClothesKind(ClothesSlot.Glasses, 6, "sun_big", "Big sunglasses", 2900, 45, Frames),
            new ClothesKind(ClothesSlot.Glasses, 7, "sun_round", "Round sunglasses", 2600, 40, Frames),
            new ClothesKind(ClothesSlot.Glasses, 8, "sun_sport", "Sports sunglasses", 3900, 55, Frames),
            new ClothesKind(ClothesSlot.Glasses, 9, "visor", "Shield sunglasses", 5200, 60, Frames),
            new ClothesKind(ClothesSlot.Glasses, 10, "goggles", "Goggles", 4400, 60, Frames),
            new ClothesKind(ClothesSlot.Top, 1, "tshirt", "T-shirt", 1000, 14, All),
            new ClothesKind(ClothesSlot.Top, 2, "longsleeve", "Long-sleeved shirt", 1500, 18, All),
            new ClothesKind(ClothesSlot.Top, 3, "shirt", "Buttoned shirt", 2600, 26, All),
            new ClothesKind(ClothesSlot.Top, 4, "summer_shirt", "Short-sleeved buttoned shirt", 2200, 22, All),
            new ClothesKind(ClothesSlot.Top, 5, "tank_top", "Tank top", 800, 12, All),
            new ClothesKind(ClothesSlot.Top, 6, "polo", "Polo shirt", 2300, 26, All),
            new ClothesKind(ClothesSlot.Top, 7, "striped_shirt", "Striped shirt", 2000, 20, All),
            new ClothesKind(ClothesSlot.Top, 8, "turtleneck", "Turtleneck", 3200, 34, All),
            new ClothesKind(ClothesSlot.Top, 9, "sweater", "Knitted sweater", 3900, 40, All),
            new ClothesKind(ClothesSlot.Top, 10, "hoodie", "Hoodie", 3600, 34, All),
            new ClothesKind(ClothesSlot.Jacket, 1, "denim_jacket", "Denim jacket", 6500, 60, Denim),
            new ClothesKind(ClothesSlot.Jacket, 2, "leather_jacket", "Leather jacket", 16000, 120, Leather),
            new ClothesKind(ClothesSlot.Jacket, 3, "bomber", "Bomber jacket", 7500, 60, All),
            new ClothesKind(ClothesSlot.Jacket, 4, "blazer", "Blazer", 9500, 65, All),
            new ClothesKind(ClothesSlot.Jacket, 5, "long_coat", "Long coat", 12500, 80, All),
            new ClothesKind(ClothesSlot.Jacket, 6, "raincoat", "Raincoat", 5500, 50, All),
            new ClothesKind(ClothesSlot.Jacket, 7, "puffer", "Puffer jacket", 9000, 60, All),
            new ClothesKind(ClothesSlot.Jacket, 8, "body_warmer", "Body warmer", 5200, 50, All),
            new ClothesKind(ClothesSlot.Jacket, 9, "cardigan", "Cardigan", 4200, 38, All),
            new ClothesKind(ClothesSlot.Jacket, 10, "track_jacket", "Track jacket", 4800, 42, All),
            new ClothesKind(ClothesSlot.Bottom, 1, "trousers", "Trousers", 2800, 28, All),
            new ClothesKind(ClothesSlot.Bottom, 2, "jeans", "Jeans", 4500, 46, Denim),
            new ClothesKind(ClothesSlot.Bottom, 3, "cargo", "Cargo trousers", 4800, 48, All),
            new ClothesKind(ClothesSlot.Bottom, 4, "joggers", "Joggers", 2600, 24, All),
            new ClothesKind(ClothesSlot.Bottom, 5, "shorts", "Shorts", 2200, 24, All),
            new ClothesKind(ClothesSlot.Bottom, 6, "sport_shorts", "Sports shorts", 1500, 16, All),
            new ClothesKind(ClothesSlot.Bottom, 7, "skirt", "Skirt", 2600, 24, All),
            new ClothesKind(ClothesSlot.Bottom, 8, "long_skirt", "Long skirt", 3600, 34, All),
            new ClothesKind(ClothesSlot.Bottom, 9, "leggings", "Leggings", 1600, 18, All),
            new ClothesKind(ClothesSlot.Bottom, 10, "wide_trousers", "Wide trousers", 3800, 34, All),
            new ClothesKind(ClothesSlot.Shoes, 1, "shoes", "Leather shoes", 5500, 45, Leather),
            new ClothesKind(ClothesSlot.Shoes, 2, "sneakers", "Sneakers", 5000, 40, All),
            new ClothesKind(ClothesSlot.Shoes, 3, "high_tops", "High-top sneakers", 6200, 50, All),
            new ClothesKind(ClothesSlot.Shoes, 4, "ankle_boots", "Ankle boots", 8500, 75, Leather),
            new ClothesKind(ClothesSlot.Shoes, 5, "rubber_boots", "Rubber boots", 3200, 36, All),
            new ClothesKind(ClothesSlot.Shoes, 6, "sandals", "Sandals", 2200, 24, Leather),
            new ClothesKind(ClothesSlot.Shoes, 7, "loafers", "Loafers", 7000, 50, Leather),
            new ClothesKind(ClothesSlot.Shoes, 8, "running_shoes", "Running shoes", 7800, 70, All),
            new ClothesKind(ClothesSlot.Shoes, 9, "winter_boots", "Winter boots", 9000, 90, Leather),
            new ClothesKind(ClothesSlot.Shoes, 10, "clogs", "Wooden clogs", 3000, 34, Straw),
            new ClothesKind(ClothesSlot.Jewellery, 1, "necklace", "Thin necklace", 5500, 150, Metals),
            new ClothesKind(ClothesSlot.Jewellery, 2, "pendant", "Necklace with a pendant", 7500, 150, Metals),
            new ClothesKind(ClothesSlot.Jewellery, 3, "pearls", "Pearl necklace", 14000, 180, Pearls),
            new ClothesKind(ClothesSlot.Jewellery, 4, "chain", "Thick chain", 18000, 250, Metals),
            new ClothesKind(ClothesSlot.Jewellery, 5, "studs", "Ear studs", 3500, 140, Metals),
            new ClothesKind(ClothesSlot.Jewellery, 6, "hoops", "Hoop earrings", 4500, 140, Metals),
            new ClothesKind(ClothesSlot.Jewellery, 7, "watch", "Watch", 12000, 160, Metals),
            new ClothesKind(ClothesSlot.Jewellery, 8, "bracelets", "Bracelets", 3000, 90, Metals),
            new ClothesKind(ClothesSlot.Jewellery, 9, "brooch", "Brooch", 4000, 140, Metals),
            new ClothesKind(ClothesSlot.Jewellery, 10, "choker", "Choker", 1500, 50, All),
            new ClothesKind(ClothesSlot.Bag, 1, "shoulder_bag", "Shoulder bag", 4200, 55, Leather),
            new ClothesKind(ClothesSlot.Bag, 2, "rucksack", "Small rucksack", 3800, 45, All),
            new ClothesKind(ClothesSlot.Bag, 3, "hip_bag", "Hip bag", 2200, 35, All),
            new ClothesKind(ClothesSlot.Bag, 4, "tote", "Cotton bag", 900, 18, All),
            new ClothesKind(ClothesSlot.Bag, 5, "sports_bag", "Sports bag", 4600, 55, All),
            new ClothesKind(ClothesSlot.Bag, 6, "handbag", "Handbag", 7500, 70, Leather),
            new ClothesKind(ClothesSlot.Bag, 7, "sling_bag", "Sling bag", 3200, 42, All),
            new ClothesKind(ClothesSlot.Bag, 8, "gym_bag", "Drawstring bag", 1200, 20, All),
            new ClothesKind(ClothesSlot.Bag, 9, "basket", "Wicker basket", 2600, 40, Straw),
            new ClothesKind(ClothesSlot.Bag, 10, "laptop_bag", "Laptop bag", 5800, 65, Leather)
        };

        private static readonly Dictionary<string, ClothesKind> ById = Index();

        private static Dictionary<string, ClothesKind> Index()
        {
            Dictionary<string, ClothesKind> index = new Dictionary<string, ClothesKind>(StringComparer.Ordinal);
            for (int i = 0; i < Kinds.Length; i++)
            {
                index.Add(Kinds[i].id, Kinds[i]);
            }
            return index;
        }

        private const string ColourMark = "_c";

        /// <summary>The name of the item: every colour of a kind is an item of its own, like "wear_cap_c12".</summary>
        public static string ItemOf(ClothesKind kind, int colour)
        {
            return kind.id + ColourMark + colour;
        }

        private static bool Split(string item, out string id, out int colour)
        {
            item = DesignItem.Plain(item);
            int at = item != null && item.StartsWith(ClothesKind.Prefix, StringComparison.Ordinal) ? item.LastIndexOf(ColourMark, StringComparison.Ordinal) : -1;
            colour = 0;
            id = at > 0 ? item.Substring(0, at) : null;
            return id != null && int.TryParse(item.Substring(at + ColourMark.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out colour);
        }

        /// <summary>By the name of the item; null when it is no clothing.</summary>
        public static ClothesKind Of(string item)
        {
            return Split(item, out string id, out _) && ById.TryGetValue(id, out ClothesKind kind) ? kind : null;
        }

        public static int ColourOf(string item)
        {
            return Split(item, out _, out int colour) ? Mathf.Clamp(colour, 0, Colours.Length - 1) : 0;
        }

        public static ClothesKind At(ClothesSlot slot, int number)
        {
            for (int i = 0; i < Kinds.Length; i++)
            {
                if (Kinds[i].slot == slot && Kinds[i].number == number)
                {
                    return Kinds[i];
                }
            }
            return null;
        }

        public static string ColourName(int colour)
        {
            return ColourNames[Mathf.Clamp(colour, 0, ColourNames.Length - 1)];
        }

        /// <summary>"Hoodie, navy".</summary>
        public static string NameOf(ClothesKind kind, int colour)
        {
            return kind.name + ", " + ColourName(colour);
        }

        // ---------------------------------------------------------------- what everybody had before

        /// <summary>The shirts that everybody could choose at home until now: sleeves and buttons came with the colour.</summary>
        public static ClothesKind OldTop(int top)
        {
            top %= OldTops;
            bool sleeves = top % 2 == 1;
            bool buttons = top % 3 == 1;
            return At(ClothesSlot.Top, (int)(sleeves ? buttons ? Tops.Shirt : Tops.Longsleeve : buttons ? Tops.SummerShirt : Tops.Tshirt));
        }

        public const int OldTops = 12;
        public const int OldBottoms = 6;

        /// <summary>The clothes of a look from before: exactly the same to see, but now they are things.</summary>
        public static WornClothes Old(CharacterLooks looks)
        {
            WornClothes worn = new WornClothes { Dressed = true };
            worn.Set(ClothesSlot.Top, OldTop(looks.top).number, looks.top % OldTops, 0);
            worn.Set(ClothesSlot.Bottom, (int)Bottoms.Trousers, OldTops + looks.bottom % OldBottoms, 0);
            worn.Set(ClothesSlot.Shoes, (int)Footwear.Shoes, LeatherBrown, 0);
            return worn;
        }
    }
}
