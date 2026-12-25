using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Network;
using CityGame.Player;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Homes
{
    /// <summary>
    /// Server only: who lives where and who has which key. Every account with a character gets one apartment, the first time it is seen; asking again
    /// changes nothing. Clients only ask, and every rule is checked here. Works the same in host mode, where nothing is saved. The admin tools are in
    /// HomeService.Admin.cs.
    /// </summary>
    public sealed partial class HomeService
    {
        /// <summary>The first key and its copies together.</summary>
        public const int MostKeys = 8;

        private static HomeService current;

        private readonly IHomePersistence persistence;
        private readonly CharacterSettings settings;
        private readonly Dictionary<int, SavedApartment> byNumber = new Dictionary<int, SavedApartment>();
        private readonly Dictionary<long, SavedApartment> byOwner = new Dictionary<long, SavedApartment>();
        private readonly List<SavedHomeKey> keys = new List<SavedHomeKey>();
        private readonly List<int> numbers;
        private long nextApartment = 1;
        private long nextKey = 1;
        private bool fullLogged;

        public static event Action<string> Logged;

        /// <summary>Somebody's keys or apartment changed (account id).</summary>
        public event Action<long> KeysChanged;

        /// <summary>A door was locked or unlocked.</summary>
        public event Action LocksChanged;

        // Replaceable for the self-tests.
        public Func<ulong, long> OwnerOf = VehicleService.OwnerIdOf;
        public Func<ulong, DeskKind, bool> CanReach = RoomDesks.CanReach;
        public Func<ulong, int, bool> AtDoor = StandsAtDoor;
        public Func<ulong, int> InsideOf = FlatOf;
        public Func<ulong, ulong> InFrontOf = PlayerCharacter.PersonInFront;
        public Action<ulong, string> Tell = PlayerMessages.Send;

        public HomeService(IHomePersistence persistence, SavedHomes saved, CharacterSettings settings = null, List<int> numbers = null)
        {
            this.persistence = persistence;
            this.settings = settings ?? CharacterSettings.Current;
            this.numbers = numbers ?? DoorPlan.FlatNumbers();
            if (saved == null)
            {
                return;
            }
            for (int i = 0; i < saved.apartments.Count; i++)
            {
                SavedApartment home = saved.apartments[i];
                byNumber[home.number] = home;
                if (home.ownerAccountId != 0)
                {
                    byOwner[home.ownerAccountId] = home;
                }
                nextApartment = Math.Max(nextApartment, home.id + 1);
            }
            for (int i = 0; i < saved.keys.Count; i++)
            {
                keys.Add(saved.keys[i]);
                nextKey = Math.Max(nextKey, saved.keys[i].id + 1);
            }
        }

        /// <summary>The running service. Made on first use in host mode; the online server calls <see cref="Begin"/>.</summary>
        public static HomeService Current => current ?? (current = new HomeService(null, null));

        public static bool Exists => current != null;

        public static HomeService Begin(IHomePersistence persistence, SavedHomes saved)
        {
            current = new HomeService(persistence, saved);
            return current;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void End()
        {
            current = null;
        }

        private static void Log(string line)
        {
            if (Logged != null)
            {
                Logged(line);
            }
            else
            {
                Debug.Log("[Homes] " + line);
            }
        }

        /// <summary>"Wilgenkade 17-101" for apartment 101.</summary>
        public static string Address(int number)
        {
            return HomeBook.Address(number);
        }

        /// <summary>For a sentence: "apartment 101" or "Tulpenstraat 12".</summary>
        public static string Name(int number)
        {
            return HomeBook.IsStarter(number) ? "apartment " + number : HomeBook.Address(number);
        }

        private static bool StandsAtDoor(ulong clientId, int number)
        {
            DoorSpec door = DoorPlan.Flat(number);
            return door != null && CityDoorsNet.CanReach(clientId, door, CityDoorsNet.Reach);
        }

        private static int FlatOf(ulong clientId)
        {
            return ServerChecks.TryGetPlayer(clientId, out NetworkObject player) ? HomeBook.At(player.transform.position) : 0;
        }

        // ---------------------------------------------------------------- lookups

        public int Count => numbers.Count;
        public int Used => byOwner.Count;

        public SavedApartment OfOwner(long owner)
        {
            return byOwner.TryGetValue(owner, out SavedApartment home) ? home : null;
        }

        public SavedApartment At(int number)
        {
            return byNumber.TryGetValue(number, out SavedApartment home) ? home : null;
        }

        public bool HasKey(long holder, int number)
        {
            return FindKey(holder, At(number)) != null;
        }

        private SavedHomeKey FindKey(long holder, SavedApartment home)
        {
            for (int i = 0; home != null && i < keys.Count; i++)
            {
                if (keys[i].holderAccountId == holder && keys[i].apartmentId == home.id && keys[i].serial == home.serial)
                {
                    return keys[i];
                }
            }
            return null;
        }

        private int CountKeys(SavedApartment home)
        {
            int n = 0;
            for (int i = 0; i < keys.Count; i++)
            {
                n += keys[i].apartmentId == home.id ? 1 : 0;
            }
            return n;
        }

        /// <summary>The door numbers of the keys somebody carries, one entry per key.</summary>
        public int[] KeysOf(long holder)
        {
            List<int> found = new List<int>();
            foreach (SavedApartment home in byNumber.Values)
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    if (keys[i].holderAccountId == holder && keys[i].apartmentId == home.id && keys[i].serial == home.serial)
                    {
                        found.Add(home.number);
                    }
                }
            }
            found.Sort();
            return found.ToArray();
        }

        /// <summary>Which apartment doors are locked. A door of nobody is always locked.</summary>
        public DoorBits Locks()
        {
            DoorBits bits = default;
            IReadOnlyList<DoorSpec> doors = DoorPlan.All;
            for (int i = 0; i < doors.Count; i++)
            {
                int number = doors[i].flat;
                if (number != 0)
                {
                    SavedApartment home = At(number);
                    bits = bits.With(i, home == null || HomeBook.IsStarter(number) && home.ownerAccountId == 0 || home.locked);
                }
            }
            return bits;
        }

        // ---------------------------------------------------------------- getting an apartment

        /// <summary>The apartment of this account; hands out the first free one when it has none. Null when the block is full.</summary>
        public SavedApartment Ensure(long owner, string name)
        {
            if (owner == 0)
            {
                return null;
            }
            SavedApartment home = OfOwner(owner);
            if (home != null || Houses != null && Houses.LivesElsewhere(owner))
            {
                return home;
            }
            for (int i = 0; i < numbers.Count; i++)
            {
                SavedApartment old = At(numbers[i]);
                if (old == null || old.ownerAccountId == 0)
                {
                    return HandOut(numbers[i], owner, name);
                }
            }
            if (!fullLogged)
            {
                fullLogged = true;
                Log("WARNING: all " + numbers.Count + " apartments are taken, " + name + " got none. See \"More apartments\" in docs/SERVER.md.");
            }
            return null;
        }

        private SavedApartment HandOut(int number, long owner, string name)
        {
            SavedApartment old = At(number);
            SavedApartment home = old != null ? old.Copy() : new SavedApartment { id = nextApartment++, number = number };
            home.ownerAccountId = owner;
            home.ownerName = name ?? string.Empty;
            home.serial = old != null ? old.serial + 1 : 1;
            home.locked = true;
            home.assignedAt = DateTime.UtcNow;
            NewLock(home, new HomeChange());
            byOwner[owner] = home;
            Log(home.ownerName + " got apartment " + number + " (" + Used + " of " + Count + " taken).");
            return home;
        }

        /// <summary>Throws the keys of an apartment away, makes one for its owner (when there is one) and stores all of it with the change.</summary>
        private void NewLock(SavedApartment home, HomeChange change)
        {
            List<long> holders = new List<long>();
            for (int i = keys.Count - 1; i >= 0; i--)
            {
                if (keys[i].apartmentId == home.id)
                {
                    holders.Add(keys[i].holderAccountId);
                    keys.RemoveAt(i);
                }
            }
            change.clearKeysOf = home.id;
            if (home.ownerAccountId != 0)
            {
                change.key = NewKey(home, home.ownerAccountId);
                holders.Add(home.ownerAccountId);
            }
            Commit(home, change);
            for (int i = 0; i < holders.Count; i++)
            {
                KeysChanged?.Invoke(holders[i]);
            }
            LocksChanged?.Invoke();
        }

        private SavedHomeKey NewKey(SavedApartment home, long holder)
        {
            SavedHomeKey key = new SavedHomeKey { id = nextKey++, apartmentId = home.id, holderAccountId = holder, serial = home.serial };
            keys.Add(key);
            return key;
        }

        private void Commit(SavedApartment home, HomeChange change)
        {
            if (home != null)
            {
                byNumber[home.number] = home;
                change.apartment = home.Copy();
            }
            change.key = change.key?.Copy();
            persistence?.Store(change);
        }

        // ---------------------------------------------------------------- the door

        /// <summary>Null when this player may open the door now, else what to tell them. From the inside every door opens.</summary>
        public string WhyShut(ulong clientId, int number)
        {
            if (InsideOf(clientId) == number)
            {
                return null;
            }
            SavedApartment home = At(number);
            if (!HomeBook.IsStarter(number) && Houses != null)
            {
                if (Houses.MayEnter(clientId, number))
                {
                    return null;
                }
                if (home == null)
                {
                    return "Nobody lives here. Look in the Homes app on your phone.";
                }
            }
            else if (home == null || home.ownerAccountId == 0)
            {
                return "Nobody lives here yet.";
            }
            return !home.locked || HasKey(OwnerOf(clientId), number) ? null : "This door is locked. Ring the bell or knock.";
        }

        /// <summary>Turns the lock with the key.</summary>
        public string ToggleLock(ulong clientId, int number)
        {
            if (!AtDoor(clientId, number))
            {
                return "Stand at the door first.";
            }
            if (!HasKey(OwnerOf(clientId), number))
            {
                return "You have no key that fits this door.";
            }
            SavedApartment home = At(number).Copy();
            home.locked = !home.locked;
            Replace(home);
            Commit(home, new HomeChange());
            LocksChanged?.Invoke();
            return Capital(Name(number)) + (home.locked ? " is locked." : " is unlocked: anybody can open the door now.");
        }

        private void Replace(SavedApartment home)
        {
            byNumber[home.number] = home;
            if (home.ownerAccountId != 0)
            {
                byOwner[home.ownerAccountId] = home;
            }
        }

        // ---------------------------------------------------------------- keys

        /// <summary>A copy of a key you carry, at the locksmith. The money and the key are stored together.</summary>
        public string BuyCopy(ulong clientId, int number)
        {
            long holder = OwnerOf(clientId);
            SavedApartment home = At(number);
            if (!CanReach(clientId, DeskKind.KeyCounter))
            {
                return "Walk up to the counter of the locksmith first.";
            }
            if (FindKey(holder, home) == null)
            {
                return "You need the key itself to have it copied.";
            }
            if (CountKeys(home) >= MostKeys)
            {
                return "There are already " + MostKeys + " keys of this door. More are not made.";
            }
            HomeChange change = new HomeChange();
            long fee = settings.fee_key_copy_cents;
            if (fee > 0 && !Fees.TryPay(Wallets.PlayerAccount(clientId), fee, "key copy", move => change.money = move))
            {
                return Fees.NotEnough(fee);
            }
            change.key = NewKey(home, holder);
            Commit(null, change);
            Log("A copy of the key of " + Name(number) + " was made for account " + holder + " (" + Money.Format(fee) + ").");
            KeysChanged?.Invoke(holder);
            return "Here is your copy of the key of " + Name(number) + ". " + Money.Format(fee) + " paid.";
        }

        /// <summary>A new lock and key for your own apartment, at the town hall. All old keys and copies stop working.</summary>
        public string ReplaceLost(ulong clientId)
        {
            long owner = OwnerOf(clientId);
            SavedApartment old = OfOwner(owner) ?? At(Houses != null ? Houses.MainHome(owner) : 0);
            if (!CanReach(clientId, DeskKind.IdDesk))
            {
                return "Walk up to the ID desk of the town hall first.";
            }
            if (old == null)
            {
                return "You have no home of your own.";
            }
            HomeChange change = new HomeChange();
            long fee = settings.fee_lost_key_cents;
            if (fee > 0 && !Fees.TryPay(Wallets.PlayerAccount(clientId), fee, "fee: lost key", move => change.money = move))
            {
                return Fees.NotEnough(fee);
            }
            SavedApartment home = old.Copy();
            home.serial++;
            Replace(home);
            NewLock(home, change);
            if (home.ownerAccountId == 0)
            {
                List<long> people = Houses.People(home.number);
                for (int i = 0; i < people.Count; i++)
                {
                    GiveKey(home.number, people[i]);
                }
            }
            Log("Account " + owner + " got a new key for " + Name(home.number) + " (" + Money.Format(fee) + ").");
            return "Here is a new key for " + Name(home.number) + ". " + Money.Format(fee) + " paid. The old keys and all copies no longer fit.";
        }

        /// <summary>Hands one key to the person in front of you.</summary>
        public string Give(ulong clientId, int number)
        {
            SavedHomeKey key = FindKey(OwnerOf(clientId), At(number));
            if (key == null)
            {
                return "You have no such key.";
            }
            ulong other = InFrontOf(clientId);
            if (other == ulong.MaxValue || OwnerOf(other) == 0)
            {
                return "Nobody is standing in front of you.";
            }
            long from = key.holderAccountId;
            key.holderAccountId = OwnerOf(other);
            Commit(null, new HomeChange { key = key });
            Log("Account " + from + " gave a key of " + Name(number) + " to account " + key.holderAccountId + ".");
            KeysChanged?.Invoke(from);
            KeysChanged?.Invoke(key.holderAccountId);
            Tell(other, "You got a key of " + Address(number) + ".");
            return "You gave a key of " + Name(number) + " away.";
        }

        /// <summary>Throws one key away; it is gone.</summary>
        public string Drop(ulong clientId, int number)
        {
            long holder = OwnerOf(clientId);
            SavedHomeKey key = FindKey(holder, At(number));
            if (key == null)
            {
                return "You have no such key.";
            }
            keys.Remove(key);
            Commit(null, new HomeChange { removeKeyId = key.id });
            KeysChanged?.Invoke(holder);
            bool own = !HasKey(holder, number) && (OfOwner(holder)?.number == number || Houses != null && Houses.MainHome(holder) == number);
            return "You lost a key of " + Name(number) + "." + (own ? " A new one costs " + Money.Format(settings.fee_lost_key_cents) + " at the town hall." : string.Empty);
        }
    }
}
