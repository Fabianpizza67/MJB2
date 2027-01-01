using System.Collections.Generic;

namespace CityGame.Tv
{
    /// <summary>
    /// What everybody knows about shows that are on air: which cameras and microphones have their red light on, in which rooms the signs on the wall are lit, and who holds
    /// a camera or microphone that is on.
    /// </summary>
    public static class TvLights
    {
        private static readonly HashSet<long> Pieces = new HashSet<long>();
        private static readonly HashSet<ulong> Hands = new HashSet<ulong>();

        /// <summary>A room has to draw its lights again.</summary>
        public static int Version { get; private set; }

        public static bool Has(long piece)
        {
            return Pieces.Contains(piece);
        }

        /// <summary>A show is made in this home or business now.</summary>
        public static bool OnAirIn(int place)
        {
            return place != 0 && Pieces.Contains(-place);
        }

        public static bool Holds(ulong client)
        {
            return Hands.Contains(client);
        }

        public static void Set(long[] pieces, ulong[] hands)
        {
            Pieces.Clear();
            Hands.Clear();
            Pieces.UnionWith(pieces);
            Hands.UnionWith(hands);
            Version++;
        }

        public static void Clear()
        {
            if (Pieces.Count > 0 || Hands.Count > 0)
            {
                Set(new long[0], new ulong[0]);
            }
        }
    }
}
