using System;
using System.Collections.Generic;
using CityGame.World.Interiors;

namespace CityGame.Homes
{
    /// <summary>What the locks have to know about homes that are rented and bought (Housing/HousingWorld).</summary>
    public interface IHouses
    {
        /// <summary>This account lives in a home of its own choice, so it needs no starter apartment.</summary>
        bool LivesElsewhere(long account);

        /// <summary>The home where this account lives, or 0. Never a starter apartment.</summary>
        int MainHome(long account);

        /// <summary>Everybody who lives at a number now.</summary>
        List<long> People(int number);

        /// <summary>May come in now without a key: a viewing, or a visit of the landlord that the agreement allows.</summary>
        bool MayEnter(ulong client, int number);
    }

    /// <summary>
    /// The locks and keys of homes with a number of 1000 or more. They are stored in the same tables as those of the starter apartments, without an owner:
    /// who owns or rents them is in the tables of HousingWorld.
    /// </summary>
    public sealed partial class HomeService
    {
        /// <summary>Set by the world of the homes. Null in the tests of the starter apartments.</summary>
        public IHouses Houses { get; set; }

        private static string Capital(string text)
        {
            return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
        }

        /// <summary>The number of the home where somebody lives: rented or bought, or else the starter apartment. 0 = none.</summary>
        public int HomeOf(long account)
        {
            int house = Houses != null ? Houses.MainHome(account) : 0;
            return house != 0 ? house : OfOwner(account)?.number ?? 0;
        }

        /// <summary>A new lock for a home; everybody in the list gets the only keys. An empty list: the lock goes and the home belongs to nobody.</summary>
        public void Relock(int number, List<long> holders)
        {
            if (HomeBook.Of(number) == null)
            {
                return;
            }
            SavedApartment old = At(number);
            SavedApartment home = old != null ? old.Copy() : new SavedApartment { id = nextApartment++, number = number };
            home.ownerAccountId = 0;
            home.ownerName = string.Empty;
            home.serial = old != null ? old.serial + 1 : 1;
            home.locked = true;
            home.assignedAt = DateTime.UtcNow;
            NewLock(home, new HomeChange());
            for (int i = 0; i < holders.Count; i++)
            {
                GiveKey(number, holders[i]);
            }
        }

        /// <summary>One more key of a home, for free.</summary>
        public void GiveKey(int number, long account)
        {
            SavedApartment home = At(number);
            if (home != null && account != 0)
            {
                Commit(null, new HomeChange { key = NewKey(home, account) });
                KeysChanged?.Invoke(account);
            }
        }

        /// <summary>All keys that somebody has of a home are gone.</summary>
        public void TakeKeys(int number, long account)
        {
            SavedHomeKey key;
            while ((key = FindKey(account, At(number))) != null)
            {
                keys.Remove(key);
                Commit(null, new HomeChange { removeKeyId = key.id });
            }
            KeysChanged?.Invoke(account);
        }

        /// <summary>The town takes a starter apartment back. False when there was none.</summary>
        public bool TakeBack(long account)
        {
            SavedApartment home = OfOwner(account);
            if (home == null)
            {
                return false;
            }
            Log("Apartment " + home.number + " of " + home.ownerName + " goes back: they live somewhere else.");
            Empty(home);
            return true;
        }

        /// <summary>The home where somebody lives changed: their own computer hears it.</summary>
        public void Moved(long account)
        {
            KeysChanged?.Invoke(account);
        }
    }
}
