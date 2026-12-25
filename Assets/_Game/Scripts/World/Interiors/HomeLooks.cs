using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>What somebody changed about the rooms of a home. Never changed after it is made: the rooms are worked out on other threads.</summary>
    public sealed class HomeLook
    {
        public static readonly HomeLook Untouched = new HomeLook(false, 0, 0, 0);

        /// <summary>Somebody has this home: the furniture of the model home is gone.</summary>
        public readonly bool lived;

        /// <summary>0 = as the house was, else a choice from the lists in HomeStyle plus one.</summary>
        public readonly byte floor;
        public readonly byte wall;
        public readonly byte paper;

        public HomeLook(bool lived, int floor, int wall, int paper)
        {
            this.lived = lived;
            this.floor = (byte)Mathf.Clamp(floor, 0, HomeStyle.FloorNames.Length);
            this.wall = (byte)Mathf.Clamp(wall, 0, HomeStyle.PaintNames.Length);
            this.paper = (byte)Mathf.Clamp(paper, 0, HomeStyle.PaperNames.Length);
        }

        /// <summary>All of it in one number, for the network.</summary>
        public int Packed => (lived ? 1 : 0) | floor << 1 | wall << 9 | paper << 17;

        public static HomeLook Unpack(int packed)
        {
            return packed == 0 ? Untouched : new HomeLook((packed & 1) != 0, packed >> 1 & 0xff, packed >> 9 & 0xff, packed >> 17 & 0xff);
        }
    }

    /// <summary>The homes that look different from the model home. Set on the server and on every client; the list is never changed, only replaced.</summary>
    public static class HomeLooks
    {
        private static volatile Dictionary<int, HomeLook> looks = new Dictionary<int, HomeLook>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            looks = new Dictionary<int, HomeLook>();
        }

        /// <summary>Any thread. Never null.</summary>
        public static HomeLook Of(int number)
        {
            return looks.TryGetValue(number, out HomeLook look) ? look : HomeLook.Untouched;
        }

        /// <summary>Main thread. The rooms that are there now change at once.</summary>
        public static void Set(int number, HomeLook look)
        {
            HomeSpot spot = HomeBook.Of(number);
            if (spot == null || Of(number).Packed == look.Packed)
            {
                return;
            }
            looks = new Dictionary<int, HomeLook>(looks) { [number] = look };
            if (InteriorStreamer.Instance != null)
            {
                InteriorStreamer.Instance.Rebuild(spot.building);
            }
        }

        /// <summary>For the first list that somebody gets: all at once, without copying the list for every home.</summary>
        public static void SetAll(int[] numbers, int[] packed)
        {
            Dictionary<int, HomeLook> next = new Dictionary<int, HomeLook>();
            for (int i = 0; i < numbers.Length && i < packed.Length; i++)
            {
                if (HomeBook.Of(numbers[i]) != null)
                {
                    next[numbers[i]] = HomeLook.Unpack(packed[i]);
                }
            }
            Dictionary<int, HomeLook> before = looks;
            looks = next;
            if (InteriorStreamer.Instance == null)
            {
                return;
            }
            IReadOnlyList<HomeSpot> all = HomeBook.All;
            for (int i = 0; i < all.Count; i++)
            {
                int old = before.TryGetValue(all[i].number, out HomeLook was) ? was.Packed : 0;
                if (old != Of(all[i].number).Packed)
                {
                    InteriorStreamer.Instance.Rebuild(all[i].building);
                }
            }
        }
    }
}
