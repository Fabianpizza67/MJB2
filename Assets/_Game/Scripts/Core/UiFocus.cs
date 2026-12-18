namespace CityGame.Core
{
    /// <summary>
    /// Tracks whether a menu window needs the mouse. While any window is open the player gets no look or
    /// movement input and the cursor stays free; PlayerView captures the cursor again when the last one closes.
    /// </summary>
    public static class UiFocus
    {
        private static int openWindows;

        public static bool IsOpen => openWindows > 0;

        public static int Count => openWindows;

        public static void Open()
        {
            openWindows++;
        }

        public static void Close()
        {
            if (openWindows > 0)
            {
                openWindows--;
            }
        }
    }
}
