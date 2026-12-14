using System;
using CityGame.Economy;
using CityGame.Net;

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
}
