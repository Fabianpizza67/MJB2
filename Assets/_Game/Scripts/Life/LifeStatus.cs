using System;
using CityGame.Characters.Animation;
using Unity.Netcode;

namespace CityGame.Life
{
    /// <summary>What everybody sees of a player: a few bytes, only sent when it changes.</summary>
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

        /// <summary>How the body is: see the Marks below.</summary>
        public byte marks;

        /// <summary>Percent that somebody walks slower (negative) or faster because of their body. Below zero there is no running.</summary>
        public sbyte paceChange;

        /// <summary>Two bits for every part of the body, see BodyState.Look.</summary>
        public ushort wounds;

        /// <summary>0 = none, else the number of the hospital bed plus one.</summary>
        public byte bed;

        /// <summary>The officer, medic or car of the town that somebody goes along with, and how (see RideSeat).</summary>
        public ushort rideId;
        public Town.RideSeat rideSeat;

        public const byte LimpLeftMark = 1;
        public const byte LimpRightMark = 2;

        /// <summary>Carried on a stretcher instead of in somebody's arms.</summary>
        public const byte StretcherMark = 4;

        /// <summary>Lies on the ground and needs help.</summary>
        public const byte HelpMark = 8;

        /// <summary>Not a crate in the arms but a pallet on a pallet truck.</summary>
        public const byte PalletMark = 16;

        public bool Has(byte flag) => (flags & flag) != 0;
        public bool Marked(byte mark) => (marks & mark) != 0;

        public Stance Stance
        {
            get
            {
                if (bed != 0 || Marked(StretcherMark) || rideSeat == Town.RideSeat.Stretcher || rideSeat == Town.RideSeat.Rolled)
                {
                    return Stance.Bed;
                }
                if (Has(DownFlag))
                {
                    return escortPlusOne != 0 ? Stance.Bed : Stance.Down;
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
        public float Pace => Has(DownFlag) || bed != 0 ? 0f : (Has(CuffedFlag) ? 0.5f : Has(CrateFlag) ? 0.55f : Has(HandsUpFlag) ? 0.6f : 1f) * (1f + paceChange * 0.01f);

        public bool Equals(LifeStatus other)
        {
            return escortPlusOne == other.escortPlusOne && item == other.item && flags == other.flags && uniform == other.uniform && action == other.action
                && marks == other.marks && paceChange == other.paceChange && wounds == other.wounds && bed == other.bed
                && rideId == other.rideId && rideSeat == other.rideSeat;
        }
    }
}
