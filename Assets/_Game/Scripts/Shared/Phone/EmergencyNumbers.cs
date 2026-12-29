using System;

namespace CityGame.Phones
{
    /// <summary>The numbers for help. They are not somebody's phone: the server answers them.</summary>
    public static class EmergencyNumbers
    {
        /// <summary>112 and 911, also with spaces or dashes in it.</summary>
        public static bool Is(string typed)
        {
            if (string.IsNullOrEmpty(typed) || typed.Length > 12)
            {
                return false;
            }
            string digits = typed.Replace(" ", string.Empty).Replace("-", string.Empty);
            return string.Equals(digits, "112", StringComparison.Ordinal) || string.Equals(digits, "911", StringComparison.Ordinal);
        }
    }
}
