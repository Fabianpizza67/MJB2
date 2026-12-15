namespace CityGame.Characters.Animation
{
    /// <summary>The emotes: ids on the wire, names in the menu, how long they play. The server checks ids and cooldown.</summary>
    public static class Emotes
    {
        public const byte None = 0;
        public const byte Wave = 1;
        public const byte Nod = 2;
        public const byte ShakeHead = 3;
        public const byte Shrug = 4;
        public const byte Point = 5;
        public const byte ThumbsUp = 6;
        public const byte Count = 6;

        /// <summary>Seconds between two emotes of one player (also enforced by the server).</summary>
        public const float Cooldown = 1.5f;

        public static readonly string[] Names = { "", "Wave", "Nod", "Shake head", "Shrug", "Point", "Thumbs up" };

        /// <summary>Seconds each emote plays.</summary>
        public static readonly float[] Durations = { 0f, 2.2f, 1.4f, 1.6f, 1.6f, 2.0f, 1.8f };

        public static bool IsValid(byte id)
        {
            return id >= 1 && id <= Count;
        }

        public static float Duration(byte id)
        {
            return IsValid(id) ? Durations[id] : 0f;
        }
    }
}
