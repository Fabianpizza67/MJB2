using System;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Which doors are open: one bit per door, kept by the server and copied to every client by CityDoorsNet.</summary>
    [Serializable]
    public struct DoorBits : Unity.Netcode.INetworkSerializeByMemcpy, IEquatable<DoorBits>
    {
        public ulong a;
        public ulong b;
        public ulong c;

        public bool Get(int index)
        {
            ulong word = index < 64 ? a : index < 128 ? b : c;
            return (word >> (index & 63) & 1UL) != 0UL;
        }

        public DoorBits With(int index, bool on)
        {
            DoorBits next = this;
            ulong bit = 1UL << (index & 63);
            if (index < 64)
            {
                next.a = on ? a | bit : a & ~bit;
            }
            else if (index < 128)
            {
                next.b = on ? b | bit : b & ~bit;
            }
            else
            {
                next.c = on ? c | bit : c & ~bit;
            }
            return next;
        }

        public bool Equals(DoorBits other)
        {
            return a == other.a && b == other.b && c == other.c;
        }

        public override bool Equals(object other)
        {
            return other is DoorBits bits && Equals(bits);
        }

        public override int GetHashCode()
        {
            return (a ^ b * 31UL ^ c * 961UL).GetHashCode();
        }
    }

    /// <summary>The doors as this machine knows them.</summary>
    public static class CityDoors
    {
        public static DoorBits Open { get; private set; }

        /// <summary>A door opened (true) or closed. Not raised for the first state after joining.</summary>
        public static event Action<DoorSpec, bool> Moved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Open = default;
            Moved = null;
        }

        public static bool IsOpen(DoorSpec door)
        {
            return Open.Get(door.index);
        }

        /// <summary>The front door of a building is open.</summary>
        public static bool EntranceOpen(Island.IslandBuilding building)
        {
            for (int i = 0; i < DoorPlan.All.Count; i++)
            {
                DoorSpec d = DoorPlan.All[i];
                if (d.kind == DoorKind.Entrance && d.building == building)
                {
                    return IsOpen(d);
                }
            }
            return false;
        }

        public static void Set(DoorBits next, bool first)
        {
            DoorBits before = Open;
            Open = next;
            if (first || before.Equals(next))
            {
                return;
            }
            for (int i = 0; i < DoorPlan.All.Count; i++)
            {
                bool now = next.Get(i);
                if (now != before.Get(i))
                {
                    Moved?.Invoke(DoorPlan.All[i], now);
                }
            }
        }
    }
}
