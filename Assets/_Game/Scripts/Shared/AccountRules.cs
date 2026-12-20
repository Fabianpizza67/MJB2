namespace CityGame.Net
{
    /// <summary>
    /// What a valid username, password and email look like. The client uses it for quick feedback; the server
    /// runs the same checks again and is the one that counts. Every method returns null when the value is fine.
    /// </summary>
    public static class AccountRules
    {
        public const int MinUsername = 3;
        public const int MaxUsername = 16;
        public const int MinPassword = 8;
        public const int MaxPassword = 128;
        public const int MaxEmail = 254;

        public static string CheckUsername(string value)
        {
            if (value == null || value.Length < MinUsername || value.Length > MaxUsername)
            {
                return "The username must have 3 to 16 characters.";
            }
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool allowed = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
                if (!allowed)
                {
                    return "The username may only have letters, digits and underscores.";
                }
            }
            return null;
        }

        /// <summary>Only the shape, for a quick answer about a typing mistake. Whether a code is good is only known on the server.</summary>
        public static string CheckInviteCode(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Enter your invite code.";
            }
            return InviteCodes.Normalize(value) == null ? "An invite code has 12 letters and digits. It never has 0, O, 1, I or L." : null;
        }

        public static string CheckPassword(string value)
        {
            if (value == null || value.Length < MinPassword)
            {
                return "The password must have at least 8 characters.";
            }
            return value.Length > MaxPassword ? "The password is too long (128 characters at most)." : null;
        }

        /// <summary>Basic shape only: something@domain.tld without spaces or control characters.</summary>
        public static string CheckEmail(string value)
        {
            const string Error = "Enter a valid email address.";
            if (string.IsNullOrEmpty(value) || value.Length > MaxEmail)
            {
                return Error;
            }
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] <= ' ' || value[i] == 127 || value[i] == '<' || value[i] == '>' || value[i] == ',')
                {
                    return Error;
                }
            }
            int at = value.IndexOf('@');
            if (at < 1 || at > 64 || at != value.LastIndexOf('@'))
            {
                return Error;
            }
            string domain = value.Substring(at + 1);
            int dot = domain.LastIndexOf('.');
            bool valid = dot > 0 && dot < domain.Length - 2 && domain[0] != '.' && !domain.Contains("..");
            return valid ? null : Error;
        }
    }
}
