using System;
using System.Collections.Generic;

namespace CityGame.Network
{
    /// <summary>What the admin panel can ask the server.</summary>
    public enum AdminRequest : byte
    {
        Players = 0,
        Kick = 1,
        Ban = 2,
        Unban = 3,
        LoginLog = 4,
        MoneyLog = 5,
        AdminLog = 6,
        CharacterInfo = 7,
        ForceRename = 8,
        SetName = 9,
        DeleteCharacter = 10,

        /// <summary>A car command line (spawncar, removecar, ...), split over the target, duration and reason fields.</summary>
        Vehicle = 11,

        /// <summary>A clock or weather command line (settime, freezetime, unfreezetime, setweather).</summary>
        World = 12,

        /// <summary>The highest request; the server refuses anything above it.</summary>
        Last = World
    }

    /// <summary>The server side of the admin panel; the implementation only exists in server builds.</summary>
    public interface IPlayerAdminBackend
    {
        /// <summary>Checks that the sender is an admin, does it and replies with lines of text (later, on the game thread).</summary>
        void Handle(ulong clientId, AdminRequest request, string target, string duration, string reason, Action<List<string>> reply);
    }

    public static class PlayerAdminBackend
    {
        /// <summary>Null on clients and in host mode.</summary>
        public static IPlayerAdminBackend Current { get; set; }
    }
}
