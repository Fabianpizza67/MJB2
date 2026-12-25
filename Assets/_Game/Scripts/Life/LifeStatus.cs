using System;
using CityGame.Characters.Animation;
using Unity.Netcode;

namespace CityGame.Life
{
    /// <summary>What everybody sees of a player: 13 bytes, only sent when it changes.</summary>
    public struct LifeStatus : INetworkSerializeByMemcpy, IEquatable<LifeStatus>
    {
        public const byte HandsUpFlag = 1;
        public const byte CuffedFlag = 2;
        public const byte DownFlag = 4;
        public const byte CrateFlag = 8;
        public const byte ParcelFlag = 16;

        /// <summary>A plate for a guest in both hands; <see cref="item"/> is what lies on it.</summary>
        public const byte PlateFlag = 32;

        /// <summary>0 nobody.</summary>
        public ulong escortPlusOne;

        /// <summary>0 = nothing in the hand, else the number of the item plus one.</summary>
        public byte item;
        public byte flags;

        /// <summary>The work clothes: 0 own clothes, 1 police, 2 port.</summary>
        public byte uniform;

        /// <summary>Counts up with every shot or stroke, so everybody sees and hears it.</summary>
        public byte action;

        public bool Has(byte flag) => (flags & flag) != 0;

        public Stance Stance
        {
            get
            {
                if (Has(DownFlag))
                {
                    return Stance.Down;
                }
                if (Has(CuffedFlag))
                {
                    return Stance.Cuffed;
                }
                if (Has(CrateFlag) || Has(ParcelFlag) || Has(PlateFlag))
                {
                    return Stance.Carry;
                }
                if (Has(HandsUpFlag))
                {
                    return Stance.HandsUp;
                }
                ItemDef held = item == 0 ? null : Items.At(item - 1);
                return held != null && (held.id == Items.Pistol || held.id == Items.Taser || held.id == Items.Radar) ? Stance.Aim : Stance.None;
            }
        }

        /// <summary>See PlayerController.Pace.</summary>
        public float Pace => Has(DownFlag) ? 0f : Has(CuffedFlag) ? 0.5f : Has(CrateFlag) ? 0.55f : Has(HandsUpFlag) ? 0.6f : 1f;

        public bool Equals(LifeStatus other)
        {
            return escortPlusOne == other.escortPlusOne && item == other.item && flags == other.flags && uniform == other.uniform && action == other.action;
        }
    }
}
