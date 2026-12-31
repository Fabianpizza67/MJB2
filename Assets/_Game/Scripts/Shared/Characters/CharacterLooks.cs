using System;

namespace CityGame.Characters
{
    /// <summary>
    /// How a character looks, as small numbers that index the lists in <see cref="CharacterCatalog"/>.
    /// What is worn is in <see cref="clothes"/>; the older clothing slots (top, bottom, shoes) are only what somebody started with.
    /// </summary>
    [Serializable]
    public struct CharacterLooks : IEquatable<CharacterLooks>
    {
        public byte bodyType;
        public byte skinTone;
        public byte faceShape;
        public byte hairStyle;
        public byte hairColor;
        public byte eyeColor;
        public byte facialHair;

        /// <summary>Step on the height slider, 0 (shortest) to <see cref="CharacterCatalog.HeightSteps"/> - 1.</summary>
        public byte height;

        /// <summary>Width of the body in percent, <see cref="CharacterCatalog.NarrowestPercent"/> to <see cref="CharacterCatalog.WidestPercent"/>. Like the height it only scales the model.</summary>
        public byte width;

        /// <summary>Shown on the ID card; changes nothing about the body.</summary>
        public byte gender;

        // Clothing slots (0 = the basic outfit everyone wears now).
        public byte top;
        public byte bottom;
        public byte shoes;

        // Accessory slots (0 = nothing). Earrings and other jewellery come later.
        public byte ears;
        public byte neck;
        public byte wrist;
        public byte face;

        /// <summary>A job uniform drawn over the clothing slots (0 = none). No uniforms exist yet.</summary>
        public byte uniform;

        /// <summary>What is worn now. Kept with the things of a player and not with the character (see ClothingWorld).</summary>
        public WornClothes clothes;

        /// <summary>A plain, valid character: average build, middle height, basic outfit.</summary>
        public static CharacterLooks Default => new CharacterLooks
        {
            bodyType = 1, skinTone = 2, faceShape = 1, hairStyle = 2, hairColor = 1, eyeColor = 0, facialHair = 0,
            height = CharacterCatalog.DefaultHeight, width = CharacterCatalog.DefaultWidth, gender = 0
        };

        /// <summary>Body, face and hair in one number (also the key of the shared mesh cache). The width does not fit in it and travels beside it.</summary>
        public ulong PackBody()
        {
            return bodyType | ((ulong)skinTone << 8) | ((ulong)faceShape << 16) | ((ulong)hairStyle << 24) | ((ulong)hairColor << 32)
                | ((ulong)eyeColor << 40) | ((ulong)facialHair << 48) | ((ulong)height << 56);
        }

        /// <summary>Gender, clothing, accessories and uniform in one number.</summary>
        public ulong PackOutfit()
        {
            return gender | ((ulong)top << 8) | ((ulong)bottom << 16) | ((ulong)shoes << 24) | ((ulong)ears << 32)
                | ((ulong)neck << 40) | ((ulong)wrist << 48) | ((ulong)face << 56);
        }

        public static CharacterLooks Unpack(ulong body, ulong outfit, byte uniform, byte width)
        {
            return new CharacterLooks
            {
                bodyType = (byte)body, skinTone = (byte)(body >> 8), faceShape = (byte)(body >> 16), hairStyle = (byte)(body >> 24),
                hairColor = (byte)(body >> 32), eyeColor = (byte)(body >> 40), facialHair = (byte)(body >> 48), height = (byte)(body >> 56),
                gender = (byte)outfit, top = (byte)(outfit >> 8), bottom = (byte)(outfit >> 16), shoes = (byte)(outfit >> 24),
                ears = (byte)(outfit >> 32), neck = (byte)(outfit >> 40), wrist = (byte)(outfit >> 48), face = (byte)(outfit >> 56),
                uniform = uniform, width = width
            };
        }

        /// <summary>The same body, face and hair (what the barber changes); gender and clothing are ignored.</summary>
        public bool SameBody(CharacterLooks other)
        {
            return PackBody() == other.PackBody() && width == other.width;
        }

        public bool Equals(CharacterLooks other)
        {
            return PackBody() == other.PackBody() && PackOutfit() == other.PackOutfit() && uniform == other.uniform && width == other.width && clothes.Equals(other.clothes);
        }

        public override bool Equals(object obj)
        {
            return obj is CharacterLooks other && Equals(other);
        }

        public override int GetHashCode()
        {
            return PackBody().GetHashCode() ^ (PackOutfit().GetHashCode() * 31) ^ uniform ^ (width << 8) ^ clothes.GetHashCode();
        }

        /// <summary>The accessory slots as JSON for the database, e.g. {"ears":0,"neck":0,"wrist":0,"face":0}.</summary>
        public string AccessoriesJson()
        {
            return "{\"ears\":" + ears + ",\"neck\":" + neck + ",\"wrist\":" + wrist + ",\"face\":" + face + "}";
        }

        /// <summary>The clothing slots and uniform as JSON for the database.</summary>
        public string OutfitJson()
        {
            return "{\"top\":" + top + ",\"bottom\":" + bottom + ",\"shoes\":" + shoes + ",\"uniform\":" + uniform + "}";
        }

        /// <summary>Reads the JSON written by <see cref="AccessoriesJson"/> and <see cref="OutfitJson"/>; missing or bad values become 0.</summary>
        public void ReadSlots(string outfitJson, string accessoriesJson)
        {
            top = JsonByte(outfitJson, "top");
            bottom = JsonByte(outfitJson, "bottom");
            shoes = JsonByte(outfitJson, "shoes");
            uniform = JsonByte(outfitJson, "uniform");
            ears = JsonByte(accessoriesJson, "ears");
            neck = JsonByte(accessoriesJson, "neck");
            wrist = JsonByte(accessoriesJson, "wrist");
            face = JsonByte(accessoriesJson, "face");
        }

        private static byte JsonByte(string json, string key)
        {
            if (string.IsNullOrEmpty(json))
            {
                return 0;
            }
            int at = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (at < 0)
            {
                return 0;
            }
            int colon = json.IndexOf(':', at);
            if (colon < 0)
            {
                return 0;
            }
            int value = 0;
            int i = colon + 1;
            while (i < json.Length && json[i] == ' ')
            {
                i++;
            }
            int digits = 0;
            while (i < json.Length && json[i] >= '0' && json[i] <= '9' && digits < 3)
            {
                value = value * 10 + (json[i] - '0');
                i++;
                digits++;
            }
            return value > 255 ? (byte)0 : (byte)value;
        }
    }
}
