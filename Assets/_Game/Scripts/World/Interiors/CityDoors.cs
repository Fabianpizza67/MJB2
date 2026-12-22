using System;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Which doors are open: one bit per door (512), kept by the server and copied to every client by CityDoorsNet.</summary>
    [Serializable]
    public struct DoorBits : Unity.Netcode.INetworkSerializeByMemcpy, IEquatable<DoorBits>
    {
        public const int Count = 512;

        public ulong a;
        public ulong b;
        public ulong c;
        public ulong d;
        public ulong e;
        public ulong f;
        public ulong g;
        public ulong h;

        private ulong Word(int word)
        {
            switch (word)
            {
                case 0: return a;
                case 1: return b;
                case 2: return c;
                case 3: return d;
                case 4: return e;
                case 5: return f;
                case 6: return g;
                default: return h;
            }
        }

        public bool Get(int index)
        {
            return (Word(index >> 6) >> (index & 63) & 1UL) != 0UL;
        }

        public DoorBits With(int index, bool on)
        {
            DoorBits next = this;
            ulong bit = 1UL << (index & 63);
            ulong old = Word(index >> 6);
            ulong now = on ? old | bit : old & ~bit;
            switch (index >> 6)
            {
                case 0: next.a = now; break;
                case 1: next.b = now; break;
                case 2: next.c = now; break;
                case 3: next.d = now; break;
                case 4: next.e = now; break;
                case 5: next.f = now; break;
                case 6: next.g = now; break;
                default: next.h = now; break;
            }
            return next;
        }

        public bool Equals(DoorBits other)
        {
            return a == other.a && b == other.b && c == other.c && d == other.d && e == other.e && f == other.f && g == other.g && h == other.h;
        }

        public override bool Equals(object other)
        {
            return other is DoorBits bits && Equals(bits);
        }

        public override int GetHashCode()
        {
            return (a ^ b * 31UL ^ c * 961UL ^ d * 7UL ^ e * 13UL ^ f * 17UL ^ g * 19UL ^ h * 23UL).GetHashCode();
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
