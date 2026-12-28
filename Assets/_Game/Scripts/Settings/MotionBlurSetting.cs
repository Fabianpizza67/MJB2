using UnityEngine;

namespace CityGame.Settings
{
    /// <summary>Motion blur is a matter of taste, so it has its own switch. Off until somebody turns it on; it only exists on High and Ultra.</summary>
    public static class MotionBlurSetting
    {
        private const string Key = "graphics.motionBlur";
        private static int on = -1;

        public static bool On
        {
            get
            {
                on = on < 0 ? PlayerPrefs.GetInt(Key, 0) : on;
                return on == 1;
            }
            set
            {
                on = value ? 1 : 0;
                PlayerPrefs.SetInt(Key, on);
            }
        }
    }
}
