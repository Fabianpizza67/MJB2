using System;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>The player's own voice choices, kept on this computer (PlayerPrefs). The key for push to talk is an Input Action, changed on the Controls page.</summary>
    public static class VoiceSettings
    {
        private const string KeyMode = "voice.mode";
        private const string KeyDevice = "voice.device";
        private const string KeyThreshold = "voice.threshold";
        private const string KeyInput = "voice.input";
        private const string KeyOutput = "voice.output";
        private const string KeyGate = "voice.gate";
        private const string KeyOn = "voice.on";
        private const string KeySetup = "voice.setup";

        private static int cached;
        private static MicMode mode;
        private static string device;
        private static float threshold;
        private static float input;
        private static float output;
        private static bool gate;
        private static bool on;

        public static event Action Changed;

        private static void Load()
        {
            if (cached != 0)
            {
                return;
            }
            cached = 1;
            mode = (MicMode)Mathf.Clamp(PlayerPrefs.GetInt(KeyMode, 0), 0, 2);
            device = PlayerPrefs.GetString(KeyDevice, string.Empty);
            threshold = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyThreshold, 0.45f));
            input = Mathf.Clamp(PlayerPrefs.GetFloat(KeyInput, 1f), 0f, 3f);
            output = Mathf.Clamp(PlayerPrefs.GetFloat(KeyOutput, 1f), 0f, 2f);
            gate = PlayerPrefs.GetInt(KeyGate, 1) != 0;
            on = PlayerPrefs.GetInt(KeyOn, 1) != 0;
        }

        public static MicMode Mode
        {
            get { Load(); return mode; }
            set { Load(); mode = value; PlayerPrefs.SetInt(KeyMode, (int)value); Changed?.Invoke(); }
        }

        /// <summary>The microphone's name; empty = the system's default one.</summary>
        public static string Device
        {
            get { Load(); return device; }
            set { Load(); device = value ?? string.Empty; PlayerPrefs.SetString(KeyDevice, device); Changed?.Invoke(); }
        }

        /// <summary>Voice activation: how loud on the level meter (0 to 1) before the microphone is sent.</summary>
        public static float Threshold
        {
            get { Load(); return threshold; }
            set { Load(); threshold = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KeyThreshold, threshold); }
        }

        /// <summary>1 = as the microphone gives it. There is no automatic gain: loud stays loud and a whisper stays quiet.</summary>
        public static float InputVolume
        {
            get { Load(); return input; }
            set { Load(); input = Mathf.Clamp(value, 0f, 3f); PlayerPrefs.SetFloat(KeyInput, input); }
        }

        public static float OutputVolume
        {
            get { Load(); return output; }
            set { Load(); output = Mathf.Clamp(value, 0f, 2f); PlayerPrefs.SetFloat(KeyOutput, output); }
        }

        public static bool NoiseGate
        {
            get { Load(); return gate; }
            set { Load(); gate = value; PlayerPrefs.SetInt(KeyGate, value ? 1 : 0); }
        }

        /// <summary>False = listen only: the microphone is never opened.</summary>
        public static bool VoiceOn
        {
            get { Load(); return on; }
            set { Load(); on = value; PlayerPrefs.SetInt(KeyOn, value ? 1 : 0); Changed?.Invoke(); }
        }

        /// <summary>The first-start screen was done (or skipped).</summary>
        public static bool SetupDone
        {
            get { return PlayerPrefs.GetInt(KeySetup, 0) != 0; }
            set { PlayerPrefs.SetInt(KeySetup, value ? 1 : 0); }
        }

        /// <summary>Forgets the cached values (tests change PlayerPrefs underneath).</summary>
        public static void Reload()
        {
            cached = 0;
        }
    }
}
