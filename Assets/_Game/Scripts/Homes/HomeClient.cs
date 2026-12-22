using System;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Homes
{
    /// <summary>What this player knows about their own apartment and keys, and which doors are locked. Only to show; the server decides.</summary>
    public static class HomeClient
    {
        private static readonly int[] None = new int[0];

        /// <summary>The number on the own door, or 0.</summary>
        public static int OwnFlat { get; private set; }

        /// <summary>The door number of every key in the pocket.</summary>
        public static int[] Keys { get; private set; } = None;

        public static DoorBits Locked { get; private set; }

        /// <summary>Goes up when any of this changes, so windows know when to make their texts again.</summary>
        public static int Version { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            OwnFlat = 0;
            Keys = None;
            Locked = default;
            Version++;
        }

        public static void Set(int own, int[] keys)
        {
            OwnFlat = own;
            Keys = keys ?? None;
            Version++;
        }

        public static void SetLocks(DoorBits locked)
        {
            Locked = locked;
            Version++;
        }

        public static bool HasKey(int number)
        {
            return Array.IndexOf(Keys, number) >= 0;
        }

        public static bool IsLocked(DoorSpec door)
        {
            return door.kind == DoorKind.Flat && Locked.Get(door.index);
        }
    }
}
