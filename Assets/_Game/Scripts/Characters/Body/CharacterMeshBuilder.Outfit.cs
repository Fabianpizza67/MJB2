using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>The clothes of a look as plain choices, for the rounded body of <see cref="FineBody"/>. The colours are those of the simple body.</summary>
    public static partial class CharacterMeshBuilder
    {
        public enum Over
        {
            Nothing,
            Coat,
            Scarf
        }

        public struct Outfit
        {
            public byte uniform;
            public Color32 shirt;
            public Color32 trousers;
            public Color32 shoes;
            public Color32 sole;
            public Color32 belt;
            public bool longSleeves;
            public bool buttons;
            public Over over;
            public Color32 overColour;
            public Color32 scarf;

            /// <summary>Own clothes that are things (see <see cref="WornClothes"/>); else the fields above say all there is.</summary>
            public bool dressed;
            public WornClothes clothes;
            public Color32 underwear;
        }

        private static readonly Color32 Dust = new Color32(150, 144, 132, 255);

        /// <summary>The colour of what is worn in a slot: cloth fades when it gets old.</summary>
        public static Color32 ColourOf(WornClothes worn, ClothesSlot slot)
        {
            Color32 colour = ClothesCatalog.Colours[worn.Colour(slot)];
            int state = worn.State(slot);
            return state == 0 ? colour : BodyMeshKit.Mix(colour, Dust, state == 1 ? 0.08f : state == 2 ? 0.22f : 0.32f);
        }

        private static readonly byte[] HatHair = { 0, 1, 2, 2, 2, 5, 6, 7, 2, 5 };

        /// <summary>Hair that fits under a hat: a quiff, a bun and curls would stick out through it.</summary>
        public static byte HairUnderHat(WornClothes worn, byte style)
        {
            int hat = worn.Kind(ClothesSlot.Hat);
            return hat == 0 || hat == (int)Hats.Headband || style >= HatHair.Length ? style : HatHair[style];
        }

        private static readonly Color32 PlainUnderwear = new Color32(196, 194, 190, 255);

        private static bool LongSleeves(Tops top)
        {
            return top == Tops.Longsleeve || top == Tops.Shirt || top == Tops.StripedShirt || top == Tops.Turtleneck || top == Tops.Sweater || top == Tops.Hoodie;
        }

        private static Outfit DressedOutfit(CharacterLooks looks)
        {
            WornClothes w = looks.clothes;
            Tops top = (Tops)w.Kind(ClothesSlot.Top);
            Jackets jacket = (Jackets)w.Kind(ClothesSlot.Jacket);
            return new Outfit
            {
                dressed = true, clothes = w, underwear = PlainUnderwear, belt = Belt, sole = new Color32(44, 40, 38, 255),
                shirt = top == Tops.None ? PlainUnderwear : ColourOf(w, ClothesSlot.Top), trousers = w.Kind(ClothesSlot.Bottom) == 0 ? PlainUnderwear : ColourOf(w, ClothesSlot.Bottom),
                shoes = ColourOf(w, ClothesSlot.Shoes), overColour = ColourOf(w, ClothesSlot.Jacket), longSleeves = LongSleeves(top) || jacket != Jackets.None && jacket != Jackets.BodyWarmer,
                buttons = top == Tops.Shirt || top == Tops.SummerShirt
            };
        }

        private static readonly Color32[] ShoeColours =
        {
            new Color32(58, 44, 36, 255), new Color32(30, 30, 33, 255), new Color32(206, 204, 198, 255), new Color32(104, 70, 46, 255), new Color32(64, 72, 92, 255)
        };

        public static Build BuildOf(byte bodyType)
        {
            return Builds[Mathf.Min(bodyType, (byte)(Builds.Length - 1))];
        }

        public static Outfit OutfitOf(CharacterLooks looks)
        {
            if (looks.uniform == 0 && looks.clothes.Dressed)
            {
                return DressedOutfit(looks);
            }
            Dress(looks.uniform);
            Outfit o = new Outfit { uniform = looks.uniform, shirt = Shirt, trousers = Trousers, shoes = Shoes, sole = new Color32(44, 40, 38, 255), belt = Belt };
            if (looks.uniform == 0)
            {
                o.shirt = Shirts[looks.top % Shirts.Length];
                o.trousers = Bottoms[looks.bottom % Bottoms.Length];
                o.longSleeves = looks.top % 2 == 1;
                o.buttons = looks.top % 3 == 1;
                return o;
            }
            if (looks.uniform < TownClothes)
            {
                o.longSleeves = looks.uniform != Cafe && looks.uniform != Market;
                o.buttons = looks.uniform == Bus || looks.uniform == Police || looks.uniform == Cafe;
                o.shoes = ShoeColours[1];
                return o;
            }
            int number = looks.uniform - TownClothes;
            int kind = number / (Shirts.Length * Bottoms.Length) % 3;
            o.over = kind == 1 ? Over.Coat : kind == 2 ? Over.Scarf : Over.Nothing;
            o.overColour = Bottoms[(number * 5 + 1) % Bottoms.Length];
            o.scarf = Shirts[(number * 7 + 3) % Shirts.Length];
            o.longSleeves = o.over != Over.Nothing || number % 3 != 0;
            o.buttons = number % 4 == 1;
            o.shoes = ShoeColours[(number * 3 + looks.hairStyle) % ShoeColours.Length];
            o.sole = number % 2 == 0 ? new Color32(214, 208, 196, 255) : new Color32(44, 40, 38, 255);
            return o;
        }
    }
}
