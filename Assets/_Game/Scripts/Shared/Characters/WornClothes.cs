using System;

namespace CityGame.Characters
{
    /// <summary>The places on a body where something can be worn. The order is stored and sent, so it never changes.</summary>
    public enum ClothesSlot : byte
    {
        Hat = 0,
        Glasses = 1,
        Top = 2,
        Jacket = 3,
        Bottom = 4,
        Shoes = 5,
        Jewellery = 6,
        Bag = 7
    }

    /// <summary>
    /// What somebody wears, as others see it: for every slot the kind, the colour and how worn out it is, and the own design on it. Sent with the look. Without
    /// <see cref="Dressed"/> it says nothing, and the basic outfit of <see cref="CharacterLooks"/> is drawn.
    /// </summary>
    public struct WornClothes : IEquatable<WornClothes>
    {
        public const int Slots = 8;
        private const int DressedBit = 15;

        public ulong first;
        public ulong second;

        /// <summary>The numbers of the own designs, 20 bits each: three, three and two.</summary>
        public ulong designsA;
        public ulong designsB;
        public ulong designsC;

        public bool HasDesign => (designsA | designsB | designsC) != 0;

        /// <summary>The number of the picture that is drawn on it, or 0.</summary>
        public int Design(ClothesSlot slot)
        {
            int at = (int)slot;
            ulong word = at < 3 ? designsA : at < 6 ? designsB : designsC;
            return (int)(word >> at % 3 * 20 & ClothesMark.MostDesign);
        }

        public void SetDesign(ClothesSlot slot, int design)
        {
            int at = (int)slot;
            int shift = at % 3 * 20;
            ulong off = ~((ulong)ClothesMark.MostDesign << shift);
            ulong on = (ulong)(design & ClothesMark.MostDesign) << shift;
            if (at < 3)
            {
                designsA = designsA & off | on;
            }
            else if (at < 6)
            {
                designsB = designsB & off | on;
            }
            else
            {
                designsC = designsC & off | on;
            }
        }

        /// <summary>False: nobody decided yet what they wear (then the old outfit counts). An empty slot of somebody who is dressed is really empty.</summary>
        public bool Dressed
        {
            get => (first >> DressedBit & 1UL) != 0;
            set => first = value ? first | 1UL << DressedBit : first & ~(1UL << DressedBit);
        }

        private int Bits(ClothesSlot slot)
        {
            int at = (int)slot;
            return (int)((at < 4 ? first >> at * 16 : second >> (at - 4) * 16) & 0x7FFF);
        }

        /// <summary>The number of the kind in its slot (see <see cref="ClothesCatalog"/>); 0 is nothing.</summary>
        public int Kind(ClothesSlot slot)
        {
            return Bits(slot) & 31;
        }

        public int Colour(ClothesSlot slot)
        {
            return Bits(slot) >> 5 & 31;
        }

        /// <summary>0 new, 1 used, 2 shabby, 3 torn.</summary>
        public int State(ClothesSlot slot)
        {
            return Bits(slot) >> 10 & 3;
        }

        public void Set(ClothesSlot slot, int kind, int colour, int state)
        {
            ulong bits = kind <= 0 ? 0UL : (ulong)(uint)(kind & 31 | (colour & 31) << 5 | (state & 3) << 10);
            int at = (int)slot;
            if (at < 4)
            {
                first = first & ~(0x7FFFUL << at * 16) | bits << at * 16;
            }
            else
            {
                second = second & ~(0x7FFFUL << (at - 4) * 16) | bits << (at - 4) * 16;
            }
        }

        /// <summary>A piece of clothing with its mark. The item may be one from a shop, that says itself which design it has (see <see cref="DesignItem"/>).</summary>
        public void Set(ClothesSlot slot, string item, int mark)
        {
            ClothesKind kind = ClothesCatalog.Of(item);
            bool fits = kind != null && kind.slot == slot;
            Set(slot, fits ? kind.number : 0, ClothesCatalog.ColourOf(item), ClothesMark.State(mark));
            SetDesign(slot, !fits ? 0 : Math.Max(ClothesMark.Design(mark), DesignItem.Of(item)));
        }

        public ulong Hash => first * 0x9E3779B97F4A7C15UL ^ second * 0xC2B2AE3D27D4EB4FUL ^ designsA * 0x165667B19E3779F9UL ^ designsB * 0x27D4EB2F165667C5UL ^ designsC * 0x85EBCA77C2B2AE63UL;

        /// <summary>Everything but how worn out it is: what somebody is recognised by.</summary>
        public WornClothes Plain
        {
            get
            {
                WornClothes plain = this;
                plain.first &= 0xF3FFF3FFF3FFF3FFUL;
                plain.second &= 0xF3FFF3FFF3FFF3FFUL;
                return plain;
            }
        }

        public bool Equals(WornClothes other)
        {
            return first == other.first && second == other.second && designsA == other.designsA && designsB == other.designsB && designsC == other.designsC;
        }

        public override bool Equals(object obj)
        {
            return obj is WornClothes other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Hash.GetHashCode();
        }
    }

    /// <summary>
    /// The number that stays with a piece of clothing wherever it goes (the "mark" of the item): how worn out it is, and which own design is on it. A new piece
    /// from a shop has 0, or only the number of its design.
    /// </summary>
    public static class ClothesMark
    {
        /// <summary>Worn out as far as this: it falls apart.</summary>
        public const int Gone = 1000;
        public const int Used = 300;
        public const int Shabby = 600;
        public const int Torn = 850;
        public const int MostDesign = (1 << 20) - 1;

        public static int Make(int wear, int design = 0)
        {
            return Clamp(wear, Gone) | Clamp(design, MostDesign) << 10;
        }

        private static int Clamp(int value, int most)
        {
            return value < 0 ? 0 : value > most ? most : value;
        }

        /// <summary>0 is new, <see cref="Gone"/> is nothing left.</summary>
        public static int Wear(int mark) => Math.Min(mark & 1023, Gone);

        /// <summary>The number of the picture on it; 0: as it came from the factory.</summary>
        public static int Design(int mark) => mark >> 10 & MostDesign;

        public static int WithWear(int mark, int wear)
        {
            return Make(wear, Design(mark));
        }

        public static int State(int mark)
        {
            int wear = Wear(mark);
            return wear >= Torn ? 3 : wear >= Shabby ? 2 : wear >= Used ? 1 : 0;
        }

        public static string StateName(int mark)
        {
            int wear = Wear(mark);
            return wear == 0 ? "new" : wear < Used ? "good" : wear < Shabby ? "used" : wear < Torn ? "shabby" : wear < 960 ? "torn" : "almost falling apart";
        }
    }

    /// <summary>
    /// Clothes with an own design, as the racks and crates of a shop know them: the item, a # and the number of the design. So every design has its own place and
    /// its own price. In pockets and wardrobes the number is in the mark.
    /// </summary>
    public static class DesignItem
    {
        public const char Sign = '#';

        /// <summary>The number of the design, or 0.</summary>
        public static int Of(string item)
        {
            int at = item != null ? item.IndexOf(Sign) : -1;
            return at > 0 && int.TryParse(item.Substring(at + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) && n <= ClothesMark.MostDesign ? n : 0;
        }

        /// <summary>The ordinary item.</summary>
        public static string Plain(string item)
        {
            int at = item != null ? item.IndexOf(Sign) : -1;
            return at > 0 ? item.Substring(0, at) : item;
        }

        /// <summary>The mark that a piece has in pockets, when it was this in a shop.</summary>
        public static int Mark(string item, int mark)
        {
            int design = Of(item);
            return design == 0 ? mark : ClothesMark.Make(ClothesMark.Wear(mark), design);
        }

        public static string With(string item, int design)
        {
            return design <= 0 ? Plain(item) : Plain(item) + Sign + design.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
