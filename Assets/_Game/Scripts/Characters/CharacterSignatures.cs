using System;

namespace CityGame.Characters
{
    /// <summary>The drawn signatures on ID cards. They are kept with the contracts (Papers), which fill this in; the text is explained at Papers.Strokes.</summary>
    public static class CharacterSignatures
    {
        /// <summary>Server: the signature of a client, or "" when they never drew one.</summary>
        public static Func<ulong, string> Source { get; set; }

        /// <summary>Client: the own signature, or "".</summary>
        public static string Own { get; set; } = string.Empty;

        public static string Of(ulong clientId)
        {
            return Source != null ? Source(clientId) ?? string.Empty : string.Empty;
        }
    }
}
