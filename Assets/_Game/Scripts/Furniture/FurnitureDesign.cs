using System;
using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>One sort of furniture, from Resources/Furniture/Designs.json: how big it is, what it is for, and how it is made.</summary>
    [Serializable]
    public sealed class FurnitureDesign
    {
        /// <summary>Also the name of its box as an item. Stored, so it never changes.</summary>
        public string id;
        public string name;

        /// <summary>"seat", "table", "bed", "closet", "fridge", "safe", "lamp", "music", "decor", "picture" for something that shows a picture of a player, or "box" for a moving box.</summary>
        public string kind;
        public string icon = "furniture";
        public string colour;
        public float width;
        public float depth;
        public float height;

        /// <summary>Places for things in it, with one star. Every star more gives two more.</summary>
        public int slots;
        public int seats;
        public float seatHeight;
        public int wood;
        public int metal;

        /// <summary>What the market pays for one star, in cents.</summary>
        public int price;

        /// <summary>How much town people want it: 1 is a lot for furniture.</summary>
        public float demand;

        /// <summary>What is done at the workbench: "saw", "weld" or "assemble".</summary>
        public string[] steps = new string[0];

        /// <summary>The harbour sells it too, plain and dear.</summary>
        public bool basic;

        /// <summary>Where a picture is on it: wide and high in metres, 0 when it shows none.</summary>
        public float pictureWidth;
        public float pictureHeight;

        [NonSerialized] public int index;

        /// <summary>Things can be put in it by who lives there.</summary>
        public bool Stores => slots > 0;

        public int SlotsFor(int star)
        {
            return slots <= 0 ? 0 : kind == "box" ? slots : slots + (Mathf.Clamp(star, 1, Items.MostStars) - 1) * 2;
        }
    }

    /// <summary>The set designs. The same on every computer.</summary>
    public static class FurnitureBook
    {
        /// <summary>What the town packs loose things in. Nobody sells it.</summary>
        public const string MovingBox = "moving_box";
        public const string Wood = "wood";
        public const string Metal = "metal";

        [Serializable]
        private sealed class File
        {
            public FurnitureDesign[] designs;
        }

        private static FurnitureDesign[] all;
        private static readonly Dictionary<string, FurnitureDesign> ById = new Dictionary<string, FurnitureDesign>(StringComparer.Ordinal);

        /// <summary>
        /// How many designs there were before update 32: those of the first file and the moving box. As items the ones after them stand behind the clothes, because what
        /// can be in a hand has to keep a low number.
        /// </summary>
        public static int Early { get; private set; }

        /// <summary>All furniture there is. What a company can make: see <see cref="Made"/>.</summary>
        public static FurnitureDesign[] All
        {
            get
            {
                if (all == null)
                {
                    Load();
                }
                return all;
            }
        }

        public static bool Made(FurnitureDesign d)
        {
            return d != null && d.steps.Length > 0;
        }

        private static void Load()
        {
            List<FurnitureDesign> list = new List<FurnitureDesign>(JsonUtility.FromJson<File>(Resources.Load<TextAsset>("Furniture/Designs").text).designs);
            list.Add(new FurnitureDesign { id = MovingBox, name = "Moving box", kind = "box", icon = "box", colour = "#B58A58", width = 0.55f, depth = 0.45f, height = 0.45f, slots = Pack.Most });
            Early = list.Count;
            list.AddRange(JsonUtility.FromJson<File>(Resources.Load<TextAsset>("Furniture/More").text).designs);
            for (int i = 0; i < list.Count; i++)
            {
                list[i].index = i;
                ById[list[i].id] = list[i];
            }
            all = list.ToArray();
        }

        /// <summary>By the item of its box, with or without stars. Null when it is no furniture.</summary>
        public static FurnitureDesign Of(string item)
        {
            if (item == null)
            {
                return null;
            }
            _ = All;
            if (ById.TryGetValue(item, out FurnitureDesign design))
            {
                return design;
            }
            int dot = item.LastIndexOf('.');
            return dot > 0 && ById.TryGetValue(item.Substring(0, dot), out design) ? design : null;
        }

        /// <summary>1 to 3, from the item.</summary>
        public static int StarOf(string item)
        {
            ItemDef def = Items.Find(item);
            return def != null ? def.star : 1;
        }

        public static string NameOf(string item)
        {
            FurnitureDesign d = Of(item);
            int star = StarOf(item);
            return d == null ? item : d.name + (star > 1 ? " (" + star + " stars)" : string.Empty);
        }
    }
}
