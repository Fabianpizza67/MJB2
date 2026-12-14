namespace CityGame.Net
{
    /// <summary>
    /// Where the game finds the online server. Edit the Domain line once; nothing else needs to change.
    /// Never show or log these values: players only see "the server".
    /// In the editor Assets/_Game/Settings/Local/server-endpoint.json (git-ignored) can point somewhere else.
    /// </summary>
    public static class ServerEndpoint
    {
        private const string Domain = "CHANGE-ME.usermc.com";

        /// <summary>Login and registration: always HTTPS on the normal port.</summary>
        public const string AuthUrl = "https://" + Domain;

        /// <summary>Game traffic: UDP on the same name.</summary>
        public const string GameHost = Domain;
        public const ushort GamePort = 7777;
    }
}
