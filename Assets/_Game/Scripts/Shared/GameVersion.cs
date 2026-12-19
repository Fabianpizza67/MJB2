namespace CityGame.Net
{
    /// <summary>Version numbers that the client and the server must agree on.</summary>
    public static class GameVersion
    {
        /// <summary>
        /// Raise this whenever old clients can no longer play on a new server (changed messages, prefabs, scene).
        /// The server refuses any other number with "Update the game".
        /// </summary>
        public const int Protocol = 12;

        /// <summary>
        /// Version of Resources/Rules.txt. Raise it when the rules text changes: every player must accept again.
        /// </summary>
        public const int Rules = 1;
    }
}
