using System;

namespace CityGame.Voice
{
    /// <summary>Messages other than the audio itself: asking the server for a mute, a block or a report, and what the server tells back.</summary>
    public static class VoiceCommands
    {
        public const string Up = "CityVoiceUp";
        public const string Down = "CityVoiceDown";
        public const string Ask = "CityVoiceAsk";
        public const string Tell = "CityVoiceTell";

        /// <summary>How far away a player may stand for the menu to work on them (the server checks).</summary>
        public const float MenuReach = 30f;
    }

    public enum VoiceAsk : byte
    {
        /// <summary>The list of muted people again.</summary>
        List = 0,

        /// <summary>id = the connection of the player who is looked at.</summary>
        Mute = 1,

        /// <summary>id = the account in the list.</summary>
        UnmuteAccount = 2,
        Unmute = 3,

        /// <summary>Voice mute, phone block and texts: id = the connection.</summary>
        Block = 4,
        Report = 5,

        /// <summary>The settings page asks for the account's voice state at login.</summary>
        State = 6
    }

    [Serializable]
    public sealed class VoiceMuteView
    {
        public long account;
        public string name;

        /// <summary>The connection of this player when they are online (so the menu knows who is muted), else -1.</summary>
        public long client = -1;
    }

    /// <summary>What the server tells one client about voice: the answer to a request and the saved mutes.</summary>
    [Serializable]
    public sealed class VoiceInfoView
    {
        public string text;
        public VoiceMuteView[] mutes;
        public bool serverMuted;

        /// <summary>The most people in one call, so the call screen knows when "add" is full.</summary>
        public int groupMax;
        public bool voiceOn;
        public float range;
    }
}
