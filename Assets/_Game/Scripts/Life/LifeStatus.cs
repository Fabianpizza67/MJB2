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

        /// <summary>Both arms in front of the face.</summary>
        public const byte BlockFlag = 64;

        /// <summary>0 nobody.</summary>
        public ulong escortPlusOne;

        /// <summary>0 = nothing in the hand, else the number of the item plus one.</summary>
        public byte item;
        public byte flags;

        /// <summary>The work clothes: 0 own clothes, 1 police, 2 port.</summary>
        public byte uniform;

        /// <summary>Counts up with every shot or stroke, so everybody sees and hears it.</summary>
        public byte action;

        /// <summary>The same for a punch, a stroke, a throw and reloading; <see cref="blowKind"/> says which.</summary>
        public byte blow;
        public CityGame.Crime.BlowKind blowKind;

        /// <summary>How the body is: see the Marks below.</summary>
        public byte marks;

        /// <summary>Percent that somebody walks slower (negative) or faster because of their body. Below zero there is no running.</summary>
        public sbyte paceChange;

        /// <summary>How many crates are in the arms or on the hand truck.</summary>
        public byte load;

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

        /// <summary>Tied up with a rope.</summary>
        public const byte TiedMark = 32;

        /// <summary>A hand truck or a pallet cart in the hands, with or without crates.</summary>
        public bool Pushes => item != 0 && Items.IsCart(Items.At(item - 1));

        /// <summary>How many crates the cart takes.</summary>
        public int Room => Pushes ? CityGame.Freight.FreightWorld.MostOnCart(Items.At(item - 1).id) : 1;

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
                if (Has(CuffedFlag) || Marked(TiedMark))
                {
                    return Stance.Cuffed;
                }
                if (Has(CrateFlag) || Has(ParcelFlag) || Has(PlateFlag) || Pushes)
                {
                    return Stance.Carry;
                }
                if (Has(HandsUpFlag))
                {
                    return Stance.HandsUp;
                }
                if (Has(BlockFlag))
                {
                    return Stance.Block;
                }
                ItemDef held = item == 0 ? null : Items.At(item - 1);
                return held == null ? Stance.None : CityGame.Crime.Weapons.IsLong(held.id) ? Stance.LongGun
                    : held.id == Items.Pistol || held.id == Items.DockPistol || held.id == Items.Taser || held.id == Items.Radar ? Stance.Aim : Stance.None;
            }
        }

        /// <summary>See PlayerController.Pace.</summary>
        public float Pace => Has(DownFlag) || bed != 0 ? 0f : (Has(CuffedFlag) ? 0.5f : Marked(TiedMark) ? 0f : Has(BlockFlag) ? 0.65f : Has(CrateFlag) ? Pushes ? 0.72f : 0.55f : Has(HandsUpFlag) ? 0.6f : 1f) * (1f + paceChange * 0.01f);

        public bool Equals(LifeStatus other)
        {
            return escortPlusOne == other.escortPlusOne && item == other.item && flags == other.flags && uniform == other.uniform && action == other.action && blow == other.blow && blowKind == other.blowKind
                && marks == other.marks && paceChange == other.paceChange && load == other.load && wounds == other.wounds && bed == other.bed
                && rideId == other.rideId && rideSeat == other.rideSeat;
        }
    }
}
