namespace CityGame.Net
{
    /// <summary>Version numbers that the client and the server must agree on.</summary>
    public static class GameVersion
    {
        /// <summary>
        /// Raise this whenever old clients can no longer play on a new server (changed messages, prefabs, scene).
        /// The server refuses any other number with "Update the game".
        /// </summary>
        public const int Protocol = 31;

        /// <summary>Raise this by one for every update that is published (see docs/UPDATES.md). Game and server may have different ones.</summary>
        public const int PublishedBuild = 28;

#if CITY_UPDATE_TEST
        /// <summary>A client that says it is older than everything, for trying out the update.</summary>
        public const int Build = 0;
#else
        /// <summary>What this game says it is.</summary>
        public const int Build = PublishedBuild;
#endif

        /// <summary>
        /// Version of Resources/Rules.txt. Raise it when the rules text changes: every player must accept again.
        /// </summary>
        public const int Rules = 1;
    }
}
