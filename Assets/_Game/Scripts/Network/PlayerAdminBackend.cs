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

        /// <summary>A new invite code: uses, days (or "never") and note. Also for inviters, like the two after it.</summary>
        InviteMake = 13,

        /// <summary>The codes the sender may see; target "all" also shows the ones that no longer work.</summary>
        InviteList = 14,
        InviteCancel = 15,
        InviterList = 16,

        /// <summary>Target: username or character name; duration: "true" or "false".</summary>
        InviterSet = 17,

        /// <summary>Looks up who is meant and asks. Target: name; duration: "give bank", "take cash" and so on; reason: the amount.</summary>
        MoneyCheck = 18,

        /// <summary>The same fields, and does it.</summary>
        MoneyMove = 19,

        /// <summary>Switches a player's voice off for the minutes in the duration field (empty = 60; "perm" = for good).</summary>
        VoiceMute = 20,

        /// <summary>Switches the player's voice on again.</summary>
        VoiceUnmute = 21,

        /// <summary>The last "spoke" marks of an online player (when they started and stopped talking). No sound is stored.</summary>
        VoiceMarks = 22,

        /// <summary>An apartment command line (apartments, apartment give/take/reset/open) in the target field.</summary>
        Apartment = 23,

        /// <summary>A command line about items, jobs or the law in the target field.</summary>
        Life = 24,

        /// <summary>The highest request; the server refuses anything above it.</summary>
        Last = Life
    }

    /// <summary>The server side of the admin panel; the implementation only exists in server builds.</summary>
    public interface IPlayerAdminBackend
    {
        /// <summary>Checks that the sender may ask this, does it and replies with lines of text (later, on the game thread).</summary>
        void Handle(ulong clientId, AdminRequest request, string target, string duration, string reason, Action<List<string>> reply);
    }

    public static class PlayerAdminBackend
    {
        /// <summary>Null on clients and in host mode.</summary>
        public static IPlayerAdminBackend Current { get; set; }
    }
}
