using System;
using System.Collections.Generic;
using CityGame.Homes;

namespace CityGame.Server
{
    /// <summary>Apartments and keys in memory, with the same rules as the tables: one owner per door and one door per owner.</summary>
    public sealed partial class MemoryStore
    {
        private Dictionary<long, SavedApartment> apartments = new Dictionary<long, SavedApartment>();
        private Dictionary<long, SavedHomeKey> homeKeys = new Dictionary<long, SavedHomeKey>();

        public SavedHomes LoadHomes()
        {
            Ping();
            lock (gate)
            {
                SavedHomes all = new SavedHomes();
                foreach (SavedApartment h in apartments.Values)
                {
                    SavedApartment copy = h.Copy();
                    copy.ownerName = byId.TryGetValue(h.ownerAccountId, out Account owner) ? owner.record.username : string.Empty;
                    all.apartments.Add(copy);
                }
                all.apartments.Sort((x, y) => x.number.CompareTo(y.number));
                foreach (SavedHomeKey k in homeKeys.Values)
                {
                    all.keys.Add(k.Copy());
                }
                return all;
            }
        }

        /// <summary>Does the whole change or nothing, and returns how to undo it.</summary>
        private Action ApplyHome(HomeJob job)
        {
            Dictionary<long, SavedApartment> homesBefore = apartments;
            Dictionary<long, SavedHomeKey> keysBefore = homeKeys;
            Action undo = () =>
            {
                apartments = homesBefore;
                homeKeys = keysBefore;
            };
            HomeChange c = job.change;
            apartments = new Dictionary<long, SavedApartment>(homesBefore);
            homeKeys = new Dictionary<long, SavedHomeKey>(keysBefore);
            try
            {
                if (c.apartment != null)
                {
                    foreach (SavedApartment other in apartments.Values)
                    {
                        if (other.id != c.apartment.id && (other.number == c.apartment.number || c.apartment.ownerAccountId > 0 && other.ownerAccountId == c.apartment.ownerAccountId))
                        {
                            throw new InvalidOperationException("Apartment " + c.apartment.number + ": the door or the owner is already used.");
                        }
                    }
                    apartments[c.apartment.id] = c.apartment.Copy();
                }
                if (c.clearKeysOf != 0)
                {
                    List<long> gone = new List<long>();
                    foreach (SavedHomeKey k in homeKeys.Values)
                    {
                        if (k.apartmentId == c.clearKeysOf)
                        {
                            gone.Add(k.id);
                        }
                    }
                    for (int i = 0; i < gone.Count; i++)
                    {
                        homeKeys.Remove(gone[i]);
                    }
                }
                if (c.removeKeyId != 0)
                {
                    homeKeys.Remove(c.removeKeyId);
                }
                if (c.key != null)
                {
                    if (!apartments.ContainsKey(c.key.apartmentId) || !byId.ContainsKey(c.key.holderAccountId))
                    {
                        throw new InvalidOperationException("A key for an apartment or a person that is not stored.");
                    }
                    homeKeys[c.key.id] = c.key.Copy();
                }
            }
            catch (Exception)
            {
                undo();
                throw;
            }
            return WithMoney(job.money, undo);
        }
    }
}
