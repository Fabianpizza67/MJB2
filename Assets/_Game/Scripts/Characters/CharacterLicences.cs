using System;

namespace CityGame.Characters
{
    /// <summary>Server: the ID card shows the driving licence, but only the driving school knows who has one. It fills this in.</summary>
    public static class CharacterLicences
    {
        /// <summary>For a client: when the licence was given (UTC ticks), or 0 without one.</summary>
        public static Func<ulong, long> Since { get; set; }

        public static long Of(ulong clientId)
        {
            return Since != null ? Since(clientId) : 0;
        }
    }
}
