namespace CityGame.Core
{
    /// <summary>
    /// The phone's hold on the mouse. While it is active the cursor is free and looking and interacting are off, but the player can keep
    /// walking (and driving) with the keyboard. Only while typing, or while a controller moves through the phone, everything stops: that
    /// part goes through <see cref="UiFocus"/> like every other window.
    /// </summary>
    public static class PhoneFocus
    {
        private static bool active;
        private static bool holdsKeys;

        /// <summary>The phone has the mouse.</summary>
        public static bool Active => active;

        /// <summary>Walking and driving still work although the cursor is free.</summary>
        public static bool CanMove => active && !UiFocus.IsOpen;

        /// <summary>Another window than the phone is open.</summary>
        public static bool OtherWindowOpen => holdsKeys ? UiFocus.Count > 1 : UiFocus.Count > 0;

        public static void Set(bool on, bool takeKeys)
        {
            active = on;
            bool take = on && takeKeys;
            if (take == holdsKeys)
            {
                return;
            }
            holdsKeys = take;
            if (take)
            {
                UiFocus.Open();
            }
            else
            {
                UiFocus.Close();
            }
        }
    }
}
