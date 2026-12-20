using System.Text;

namespace CityGame.Net
{
    /// <summary>
    /// What an invite code looks like: 12 characters without look-alikes (no 0, O, 1, I or L), shown as XXXX-XXXX-XXXX. Capitals, spaces and
    /// dashes do not matter when typing one. Making codes and deciding whether one is valid happens only on the server.
    /// </summary>
    public static class InviteCodes
    {
        public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        public const int Length = 12;
        private const int Group = 4;

        /// <summary>The code as it is stored (capitals, no dashes), or null when the text cannot be a code.</summary>
        public static string Normalize(string typed)
        {
            string code = Letters(typed, Length + 1);
            if (code.Length != Length)
            {
                return null;
            }
            for (int i = 0; i < code.Length; i++)
            {
                if (Alphabet.IndexOf(code[i]) < 0)
                {
                    return null;
                }
            }
            return code;
        }

        /// <summary>XXXX-XXXX-XXXX, also for a code that is only half typed.</summary>
        public static string Format(string typed)
        {
            string code = Letters(typed, Length);
            StringBuilder text = new StringBuilder(Length + 2);
            for (int i = 0; i < code.Length; i++)
            {
                if (i > 0 && i % Group == 0)
                {
                    text.Append('-');
                }
                text.Append(code[i]);
            }
            return text.ToString();
        }

        /// <summary>Where the text cursor belongs after <see cref="Format"/>, when it was at <paramref name="cursor"/> in what was typed.</summary>
        public static int FormattedCursor(string typed, int cursor)
        {
            int before = Letters(typed.Substring(0, cursor < 0 ? 0 : cursor > typed.Length ? typed.Length : cursor), Length).Length;
            return before == 0 ? 0 : before + (before - 1) / Group;
        }

        /// <summary>For logs: only the last four characters.</summary>
        public static string Masked(string code)
        {
            return code != null && code.Length == Length ? "..." + code.Substring(Length - Group) : "...";
        }

        /// <summary>Only the letters and digits, as capitals. A character that no code has stays in, so the player can see the mistake.</summary>
        private static string Letters(string typed, int most)
        {
            StringBuilder letters = new StringBuilder(Length);
            for (int i = 0; typed != null && i < typed.Length && letters.Length < most; i++)
            {
                char c = typed[i];
                c = c >= 'a' && c <= 'z' ? (char)(c - 'a' + 'A') : c;
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    letters.Append(c);
                }
            }
            return letters.ToString();
        }
    }
}
