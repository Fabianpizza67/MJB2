using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CityGame.Characters
{
    /// <summary>
    /// Bad-word check for names, from an easy to edit word list (Resources/NameFilter.txt). Before comparing, a name is
    /// lower-cased, stripped of accents and separators, simple leetspeak is undone (0 = o, 1 = i, 3 = e, 4 = a, 5 = s,
    /// 7 = t, 8 = b, @ = a, $ = s, ph = f, ck = k) and repeated letters are squeezed ("fuuuck"). List lines:
    /// <c>*word</c> is refused anywhere in a name; <c>word</c> only as a whole name part (so "Cassandra" is fine while
    /// "Ass" is not). Lines starting with # are comments.
    /// </summary>
    public sealed class NameFilter
    {
        public const string ResourceName = "NameFilter";

        private readonly List<string> anywhere = new List<string>();
        private readonly HashSet<string> wholeParts = new HashSet<string>(StringComparer.Ordinal);

        public NameFilter(string wordList)
        {
            string[] lines = (wordList ?? string.Empty).Replace("\r", string.Empty).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }
                bool everywhere = line[0] == '*';
                string word = Simplify(everywhere ? line.Substring(1) : line);
                if (word.Length == 0)
                {
                    continue;
                }
                if (everywhere)
                {
                    if (!anywhere.Contains(word))
                    {
                        anywhere.Add(word);
                    }
                }
                else
                {
                    wholeParts.Add(word);
                }
            }
        }

        public int Count => anywhere.Count + wholeParts.Count;

        /// <summary>The filter from Resources/NameFilter.txt (loaded once). Empty when the file is missing.</summary>
        public static NameFilter FromResources()
        {
            if (shared == null)
            {
                UnityEngine.TextAsset file = UnityEngine.Resources.Load<UnityEngine.TextAsset>(ResourceName);
                shared = new NameFilter(file != null ? file.text : string.Empty);
            }
            return shared;
        }

        private static NameFilter shared;

        public bool IsBad(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            string whole = Simplify(name);
            for (int i = 0; i < anywhere.Count; i++)
            {
                if (whole.Contains(anywhere[i]))
                {
                    return true;
                }
            }
            string[] parts = name.Split(new[] { ' ', '-', '\'', '’' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                if (wholeParts.Contains(Simplify(parts[i])))
                {
                    return true;
                }
            }
            return wholeParts.Contains(whole);
        }

        /// <summary>Lower case, no accents, no separators, leetspeak undone, repeated letters squeezed.</summary>
        public static string Simplify(string text)
        {
            string decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            StringBuilder plain = new StringBuilder(decomposed.Length);
            for (int i = 0; i < decomposed.Length; i++)
            {
                char c = decomposed[i];
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
                if (category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark)
                {
                    continue;
                }
                char mapped = Unleet(c);
                if (char.IsLetter(mapped))
                {
                    plain.Append(mapped);
                }
            }
            string joined = plain.ToString().Replace("ph", "f").Replace("ck", "k").Replace("ß", "ss");
            StringBuilder squeezed = new StringBuilder(joined.Length);
            for (int i = 0; i < joined.Length; i++)
            {
                if (i == 0 || joined[i] != joined[i - 1])
                {
                    squeezed.Append(joined[i]);
                }
            }
            return squeezed.ToString();
        }

        private static char Unleet(char c)
        {
            switch (c)
            {
                case '0': return 'o';
                case '1': return 'i';
                case '!': return 'i';
                case '|': return 'i';
                case '3': return 'e';
                case '4': return 'a';
                case '@': return 'a';
                case '5': return 's';
                case '$': return 's';
                case '7': return 't';
                case '+': return 't';
                case '8': return 'b';
                case '9': return 'g';
                case 'ı': return 'i';
                case 'ø': return 'o';
                case 'æ': return 'a';
                case 'đ': return 'd';
                case 'ł': return 'l';
                default: return c;
            }
        }
    }
}
