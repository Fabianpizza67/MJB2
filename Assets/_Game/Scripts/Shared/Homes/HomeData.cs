using System;
using System.Collections.Generic;
using CityGame.Economy;

namespace CityGame.Homes
{
    /// <summary>One apartment that was handed out. Everything about its inside is the same for all; only who may enter differs.</summary>
    public sealed class SavedApartment
    {
        public long id;

        /// <summary>What is on the door: 101 and up.</summary>
        public int number;

        /// <summary>0 = nobody lives here (any more). Below 0 in host mode, where nothing is saved.</summary>
        public long ownerAccountId;

        /// <summary>Only for lists; kept with the account in the database.</summary>
        public string ownerName = string.Empty;

        /// <summary>The number of the lock. Keys with another number do not fit any more.</summary>
        public int serial = 1;
        public bool locked = true;
        public DateTime assignedAt = DateTime.UtcNow;

        public SavedApartment Copy()
        {
            return (SavedApartment)MemberwiseClone();
        }
    }

    /// <summary>A key in somebody's pocket.</summary>
    public sealed class SavedHomeKey
    {
        public long id;
        public long apartmentId;
        public long holderAccountId;
        public int serial;
        public DateTime madeAt = DateTime.UtcNow;

        public SavedHomeKey Copy()
        {
            return (SavedHomeKey)MemberwiseClone();
        }
    }

    public sealed class SavedHomes
    {
        public List<SavedApartment> apartments = new List<SavedApartment>();
        public List<SavedHomeKey> keys = new List<SavedHomeKey>();
    }

    /// <summary>One change that is stored whole or not at all: the apartment, keys that come and go, and what was paid for it.</summary>
    public sealed class HomeChange
    {
        /// <summary>Null = the apartment itself did not change.</summary>
        public SavedApartment apartment;

        /// <summary>All keys of this apartment go first (a new lock). 0 = none.</summary>
        public long clearKeysOf;
        public SavedHomeKey key;
        public long removeKeyId;
        public MoneyMove money;
    }

    /// <summary>Where the server stores apartments and keys. Null in host mode.</summary>
    public interface IHomePersistence
    {
        void Store(HomeChange change);

        void LogAdmin(string by, string action);
    }
}
