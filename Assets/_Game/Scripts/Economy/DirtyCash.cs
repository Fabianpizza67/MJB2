using System;

namespace CityGame.Economy
{
    /// <summary>Whether cash is stolen, for everybody who looks at the notes before they take them. The crime part of the server fills it in.</summary>
    public static class DirtyCash
    {
        /// <summary>From this account, this much in cash: would stolen notes be in it?</summary>
        public static Func<string, long, bool> Holds { get; set; }

        public static bool In(string account, long cents)
        {
            return Holds != null && Holds(account, cents);
        }
    }
}
