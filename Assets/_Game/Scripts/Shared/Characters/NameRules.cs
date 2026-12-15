using System.Globalization;
using System.Text;

namespace CityGame.Characters
{
    /// <summary>
    /// Rules for a character's first and last name: 2 to 20 characters, letters of any language, single spaces,
    /// hyphens and apostrophes; it starts and ends with a letter and never has two separators in a row. The same
    /// first and last name may belong to several people (the citizen number tells them apart).
    /// </summary>
    public static class NameRules
    {
        public const int MinLength = 2;
        public const int MaxLength = 20;

        /// <summary>
        /// What the client sends: composed Unicode (NFC) with the outer spaces removed. The server checks the text it
        /// receives exactly as it is and does not repair anything.
        /// </summary>
        public static string Tidy(string name)
        {
            if (name == null)
            {
                return string.Empty;
            }
            string trimmed = name.Trim();
            return trimmed.IsNormalized(NormalizationForm.FormC) ? trimmed : trimmed.Normalize(NormalizationForm.FormC);
        }

        /// <summary>Null when the name is allowed, otherwise the reason (shown to the player).</summary>
        public static string Check(string name, string label, NameFilter filter)
        {
            if (string.IsNullOrEmpty(name))
            {
                return label + " is empty.";
            }
            if (!name.IsNormalized(NormalizationForm.FormC))
            {
                return label + " uses unusual characters.";
            }
            int length = new StringInfo(name).LengthInTextElements;
            if (length < MinLength || length > MaxLength)
            {
                return label + " must be " + MinLength + " to " + MaxLength + " characters long.";
            }
            bool previousSeparator = true;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsHighSurrogate(c) && i + 1 < name.Length)
                {
                    if (!char.IsLetter(name, i))
                    {
                        return label + " may only contain letters, spaces, - and '.";
                    }
                    i++;
                    previousSeparator = false;
                    continue;
                }
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
                if (char.IsLetter(c))
                {
                    previousSeparator = false;
                    continue;
                }
                if ((category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark) && !previousSeparator)
                {
                    // An accent that has no composed form (some scripts): belongs to the letter before it.
                    continue;
                }
                if (IsSeparator(c))
                {
                    if (i == 0)
                    {
                        return label + " must start with a letter.";
                    }
                    if (previousSeparator)
                    {
                        return c == ' ' && i > 0 && name[i - 1] == ' ' ? label + " has two spaces in a row." : label + " has two of - ' or space in a row.";
                    }
                    previousSeparator = true;
                    continue;
                }
                if (char.IsDigit(c))
                {
                    return label + " may not contain numbers.";
                }
                return label + " may only contain letters, spaces, - and '.";
            }
            if (previousSeparator)
            {
                return label + " must end with a letter.";
            }
            if (filter != null && filter.IsBad(name))
            {
                return label + " is not allowed. Pick another name.";
            }
            return null;
        }

        /// <summary>Both names, and also the two together (so a rude word cannot be split over them).</summary>
        public static string CheckFull(string firstName, string lastName, NameFilter filter)
        {
            string problem = Check(firstName, "First name", filter) ?? Check(lastName, "Last name", filter);
            if (problem != null)
            {
                return problem;
            }
            if (filter != null && filter.IsBad(firstName + lastName))
            {
                return "This name is not allowed. Pick another name.";
            }
            return null;
        }

        public static bool IsSeparator(char c)
        {
            return c == ' ' || c == '-' || c == '\'' || c == '’';
        }
    }
}
