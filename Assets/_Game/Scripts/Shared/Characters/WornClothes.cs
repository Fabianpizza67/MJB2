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
    /// What somebody wears, as others see it: for every slot the kind, the colour and how worn out it is. Sixteen bytes, sent with the look. Without
    /// <see cref="Dressed"/> it says nothing, and the basic outfit of <see cref="CharacterLooks"/> is drawn.
    /// </summary>
    public struct WornClothes : IEquatable<WornClothes>
    {
        public const int Slots = 8;
        private const int DressedBit = 15;

        public ulong first;
        public ulong second;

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

        public void Set(ClothesSlot slot, string item, int mark)
        {
            ClothesKind kind = ClothesCatalog.Of(item);
            Set(slot, kind != null && kind.slot == slot ? kind.number : 0, ClothesCatalog.ColourOf(item), ClothesMark.State(mark));
        }

        public ulong Hash => first * 0x9E3779B97F4A7C15UL ^ second * 0xC2B2AE3D27D4EB4FUL;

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
            return first == other.first && second == other.second;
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
    /// from a shop has 0. Nothing makes own designs yet; the place for their number is kept here, so that every piece in the game can get one later.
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

        /// <summary>0: as it came from the factory. Kept for later.</summary>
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
}
