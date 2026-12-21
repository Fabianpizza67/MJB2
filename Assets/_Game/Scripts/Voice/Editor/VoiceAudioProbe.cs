using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CityGame.Voice.EditorTools
{
    /// <summary>
    /// The voice chain with a REAL audio thread: the real capture code (MicSource on a fake device that behaves like the real one), the real
    /// resampler, Opus encoder and decoder, the real jitter buffer and talker, the real AudioSource with its streaming clip, through the real
    /// audio device. What comes out of the audio thread is measured with OnAudioFilterRead: how much of the time there is sound, the longest
    /// gap and how many dropouts. It runs for several output sample rates and DSP buffer sizes (the Mac is 44100 or 48000 Hz).
    /// Batch: Unity -batchmode -executeMethod CityGame.Voice.EditorTools.VoiceAudioProbe.RunBatch (without -quit; it exits by itself).
    /// </summary>
    public static class VoiceAudioProbe
    {
        private const string RunningKey = "CityGame.VoiceAudioProbe.Running";

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("City/Run Voice Audio Thread Test", priority = 104)]
        public static void RunBatch()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode first.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunningKey, false))
            {
                return;
            }
            SessionState.SetBool(RunningKey, false);
            Application.runInBackground = true;
            GameObject go = new GameObject("VoiceAudioProbe");
            go.AddComponent<VoiceAudioProbeRunner>();
        }
    }
}
