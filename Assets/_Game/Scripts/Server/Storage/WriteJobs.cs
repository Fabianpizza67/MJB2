using System;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Vehicles;

namespace CityGame.Server
{
    /// <summary>One change on its way to the store.</summary>
    public abstract class WriteJob
    {
        public DateTime at = DateTime.UtcNow;
    }

    /// <summary>Moves money between two accounts and writes the money log row.</summary>
    public sealed class MoneyJob : WriteJob
    {
        public string from;
        public MoneyKind fromKind;
        public string to;
        public MoneyKind toKind;
        public long amountCents;
        public string reason;
    }

    public sealed class PositionJob : WriteJob
    {
        public long accountId;
        public SavedPosition position;

        /// <summary>Saved together with the place. Below 0 = leave the stored health alone.</summary>
        public float health = -1f;
    }

    public sealed class ShopCreateJob : WriteJob
    {
        public string shopId;
    }

    public sealed class ShopOwnerJob : WriteJob
    {
        public string shopId;
        public long ownerAccountId;
        public string ownerName;
    }

    public sealed class ShopBoxJob : WriteJob
    {
        public string shopId;
        public string item;
        public int count;
        public int unitCost;
    }

    public sealed class ShopSlotJob : WriteJob
    {
        public string shopId;
        public int slot;
        public SavedSlot state;
    }

    public sealed class WorldJob : WriteJob
    {
        public SavedWorld world;
    }

    /// <summary>Everything admins changed in the tab "Town" until now.</summary>
    public sealed class TownJob : WriteJob
    {
        public SavedTown town;
    }

    public sealed class LoginLogJob : WriteJob
    {
        public string name;
        public string ip;
        public string result;
    }

    public sealed class AdminLogJob : WriteJob
    {
        public string admin;
        public string action;
    }

    /// <summary>
    /// A change to a character, stored as one unit with its fee, starting money, name history line and ID card change:
    /// the money moves only if the change is stored, and the other way round. Even when the store retries changes one
    /// by one after a refusal, this job stays whole. Every part except <see cref="accountId"/> is optional.
    /// </summary>
    public sealed class CharacterJob : WriteJob
    {
        public long accountId;

        /// <summary>The full character row to write (null = the row does not change).</summary>
        public CharacterRecord state;

        /// <summary>A fee (player to outside world) or the starting money (outside world to player).</summary>
        public MoneyJob money;

        /// <summary>True for the starting money: writes the guard row that makes paying it twice impossible.</summary>
        public bool startingGrant;

        public NameHistoryEntry history;

        /// <summary>A newly issued card; older cards of the account become Replaced.</summary>
        public IdCardRecord newCard;

        /// <summary>Marks the current card as lost (used without <see cref="newCard"/>).</summary>
        public bool cardLost;

        /// <summary>The current card stops being valid without a new one (it no longer matches the character).</summary>
        public bool invalidateCard;

        /// <summary>Admin deletechar: the character row goes back to "not made yet"; cards become invalid; history stays.</summary>
        public bool delete;
    }

    /// <summary>
    /// A car as it is now (new or changed: position, fuel, damage, lock, paint, plate), stored as one unit with an optional payment
    /// (fuel, charging, a garage repair): the money moves only if the car is stored, and the other way round.
    /// </summary>
    public sealed class VehicleJob : WriteJob
    {
        public SavedVehicle vehicle;
        public MoneyJob money;
    }

    /// <summary>Admin removecar: the car and its keys are deleted.</summary>
    public sealed class VehicleDeleteJob : WriteJob
    {
        public long vehicleId;
    }

    /// <summary>A key given to someone (or taken away with <see cref="delete"/>).</summary>
    public sealed class VehicleKeyJob : WriteJob
    {
        public SavedVehicleKey key;
        public bool delete;
    }

    /// <summary>A change to an apartment or its keys, stored as one unit with an optional fee.</summary>
    public sealed class HomeJob : WriteJob
    {
        public CityGame.Homes.HomeChange change;
        public MoneyJob money;
    }

    /// <summary>A picture of a player as the server made it.</summary>
    public sealed class PictureDataJob : WriteJob
    {
        public long id;

        /// <summary>Null = the picture goes away.</summary>
        public byte[] data;
    }

    /// <summary>Rows of daily life (items, jobs, fines, ...) and the money that belongs to them, stored as one unit.</summary>
    public sealed class LifeJob : WriteJob
    {
        public CityGame.Life.LifeChange change;
        public readonly System.Collections.Generic.List<MoneyJob> money = new System.Collections.Generic.List<MoneyJob>();
    }

    /// <summary>One change on a phone (a text, a contact, a call, a report...).</summary>
    public sealed class PhoneJob : WriteJob
    {
        public CityGame.Phones.PhoneChange change;
    }

    /// <summary>A player muted another player's voice (or took the mute away with <see cref="delete"/>).</summary>
    public sealed class VoiceMuteJob : WriteJob
    {
        public long accountId;
        public long mutedAccountId;
        public string name;
        public bool delete;
    }

    /// <summary>A moderator muted an account's voice until a time, or lifted it (null).</summary>
    public sealed class VoiceServerMuteJob : WriteJob
    {
        public long accountId;
        public DateTime? until;
    }

    /// <summary>An item stack of an account (count 0 removes it), stored as one unit with an optional purchase.</summary>
    public sealed class ItemJob : WriteJob
    {
        public SavedItem item;
        public MoneyJob money;
    }
}
