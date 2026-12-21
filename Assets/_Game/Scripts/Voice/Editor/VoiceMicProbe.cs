using System.Text;
using UnityEditor;
using UnityEngine;

namespace CityGame.Voice.EditorTools
{
    /// <summary>
    /// Runs the real Microphone API of this computer for a while and writes what it really does (device rate, clip length, how the position moves
    /// and wraps, the level) to the log. Batch entry: -executeMethod CityGame.Voice.EditorTools.VoiceMicProbe.Run (no -quit, it exits itself).
    /// </summary>
    public static class VoiceMicProbe
    {
        private static MicSource source;
        private static string device;
        private static double started;
        private static double nextLog;
        private static int lastPos = -1;
        private static int wraps;
        private static int stalls;
        private static double lastMove;
        private static long total;
        private static float peak;
        private static readonly float[] Take = new float[4800];
        private static VoiceResampler resampler;
        private static float[] frame;
        private static double powerSum;
        private static int powerFrames;

        public static void Run()
        {
            string[] devices = MicSource.Devices();
            Debug.Log("MICPROBE devices: " + devices.Length + " [" + string.Join(" | ", devices) + "]");
            if (devices.Length == 0)
            {
                EditorApplication.Exit(2);
                return;
            }
            Microphone.GetDeviceCaps(null, out int min, out int max);
            Debug.Log("MICPROBE caps of the default device: " + min + " to " + max + " Hz");
            source = new MicSource();
            resampler = new VoiceResampler();
            frame = new float[VoiceFormat.FrameSamples];
            if (!source.Start(null))
            {
                Debug.Log("MICPROBE the microphone could not be started");
                EditorApplication.Exit(3);
                return;
            }
            Debug.Log("MICPROBE started, rate " + source.DeviceRate + " Hz");
            started = nextLog = lastMove = EditorApplication.timeSinceStartup;
            EditorApplication.update += Update;
        }

        private static void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            int pos = Microphone.GetPosition(null);
            if (pos != lastPos)
            {
                if (pos < lastPos)
                {
                    wraps++;
                }
                lastMove = now;
                lastPos = pos;
            }
            else if (now - lastMove > 0.5)
            {
                stalls++;
                lastMove = now;
            }
            source.Pump(resampler);
            while (resampler.TakeFrame(frame))
            {
                total += frame.Length;
                float rms = VoiceLevel.Rms(frame, 0, frame.Length);
                peak = Mathf.Max(peak, rms);
                powerSum += rms;
                powerFrames++;
            }
            if (now >= nextLog)
            {
                nextLog = now + 1d;
                Debug.Log("MICPROBE t=" + (now - started).ToString("0.0") + " pos=" + pos + " wraps=" + wraps + " stalls(>0.5s)=" + stalls + " frames16k=" + total + " (expected " + (int)((now - started) * 16000) + ") peakRms=" + peak.ToString("0.0000") + " meanRms=" + (powerFrames > 0 ? powerSum / powerFrames : 0).ToString("0.0000"));
                powerSum = 0;
                powerFrames = 0;
                peak = 0;
            }
            if (now - started > 14d)
            {
                EditorApplication.update -= Update;
                source.Stop();
                EditorApplication.Exit(0);
            }
        }
    }
}
