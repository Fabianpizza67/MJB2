#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CityGame.Voice.EditorTools
{
    /// <summary>One scenario after the other, driven by Update like the game is.</summary>
    public sealed class VoiceAudioProbeRunner : MonoBehaviour
    {
        private struct Scenario
        {
            public string name;
            public int outputRate;
            public int dspSize;
            public int captureRate;
            public bool speech;
            public bool realMic;
            public int fps;
            public float seconds;
        }

        private static readonly Scenario[] Scenarios =
        {
            new Scenario { name = "device default, 48k capture, 60 fps", outputRate = 0, dspSize = 1024, captureRate = 48000, fps = 60, seconds = 30 },
            new Scenario { name = "output 44100, DSP 1024, 44.1k capture, 60 fps", outputRate = 44100, dspSize = 1024, captureRate = 44100, fps = 60, seconds = 30 },
            new Scenario { name = "output 48000, DSP 1024, 48k capture, 60 fps", outputRate = 48000, dspSize = 1024, captureRate = 48000, fps = 60, seconds = 30 },
            new Scenario { name = "output 48000, DSP 256, 16k capture, 30 fps", outputRate = 48000, dspSize = 256, captureRate = 16000, fps = 30, seconds = 30 },
            new Scenario { name = "output 16000 (Bluetooth headset), DSP 512, 48k capture, 60 fps", outputRate = 16000, dspSize = 512, captureRate = 48000, fps = 60, seconds = 30 },
            new Scenario { name = "REAL microphone of this PC into the real speakers path, device default output, 60 fps", outputRate = 0, dspSize = 1024, realMic = true, fps = 60, seconds = 30 },
            new Scenario { name = "output 44100, DSP 2048, speech-like, 45 fps", outputRate = 44100, dspSize = 2048, captureRate = 48000, speech = true, fps = 45, seconds = 30 },
        };

        internal static readonly List<string> Failures = new List<string>();
        internal static int Checks;

        internal static void Check(bool ok, string text)
        {
            Checks++;
            if (!ok)
            {
                Failures.Add(text);
                Debug.LogError("VOICEAUDIO FAIL: " + text);
            }
            else
            {
                Debug.Log("VOICEAUDIO ok: " + text);
            }
        }

        private int index = -1;
        private double scenarioStart;
        private double warmUntil;
        private bool warmed;
        private Scenario current;
        private VoiceTalker talker;
        private VoiceAudioTap tap;
        private MicSource mic;
        private ToneSource tone;
        private FakeMicDevice fake;
        private IVoiceSource source;
        private VoiceResampler resampler;
        private VoiceEncoder encoder;
        private float[] frame;
        private byte[] packet;
        private ushort sequence;
        private readonly StringBuilder report = new StringBuilder();
        private double maxFrame;
        private int frames;
        private long framesTaken;
        private GameObject listener;
        private bool waiting;
        private double waitUntil;

        private void Start()
        {
            Failures.Clear();
            Checks = 0;
            AudioListener existing = FindFirstObjectByType<AudioListener>();
            if (existing == null)
            {
                listener = new GameObject("Listener");
                listener.AddComponent<AudioListener>();
            }
            QualitySettings.vSyncCount = 0;
            DontDestroyOnLoad(gameObject);
            Next();
        }

        private void Next()
        {
            Teardown();
            index++;
            if (index >= Scenarios.Length)
            {
                Finish();
                return;
            }
            current = Scenarios[index];
            Application.targetFrameRate = current.fps;
            AudioConfiguration config = AudioSettings.GetConfiguration();
            if (current.outputRate > 0)
            {
                config.sampleRate = current.outputRate;
            }
            config.dspBufferSize = current.dspSize;
            AudioSettings.Reset(config);
            waiting = true;
            waitUntil = Time.realtimeSinceStartupAsDouble + 1.0;
        }

        private void Begin()
        {
            waiting = false;
            resampler = new VoiceResampler();
            encoder = new VoiceEncoder();
            frame = new float[VoiceFormat.FrameSamples];
            packet = new byte[VoiceFormat.MaxPacket];
            sequence = 0;
            if (current.realMic)
            {
                mic = new MicSource();
                if (!mic.Start(null))
                {
                    report.AppendLine(current.name + " | SKIPPED: this PC has no usable microphone");
                    Debug.Log("VOICEAUDIO " + current.name + " skipped: no usable microphone");
                    Next();
                    return;
                }
                source = mic;
            }
            else if (current.speech)
            {
                tone = new ToneSource { SpeechLike = true };
                tone.Start(null);
                source = tone;
            }
            else
            {
                fake = new FakeMicDevice { deviceRate = current.captureRate, honourRequest = false, jitterSeconds = 0.004d, Clock = () => Time.unscaledTimeAsDouble };
                mic = new MicSource(fake);
                if (!mic.Start(null))
                {
                    Check(false, "the fake microphone could not be started");
                    Finish();
                    return;
                }
                source = mic;
            }
            talker = VoiceTalker.Create(25f, VoiceAcoustics.Rolloff());
            talker.root.hideFlags = HideFlags.None;
            talker.source.spatialBlend = 0f;
            tap = talker.root.AddComponent<VoiceAudioTap>();
            tap.OutputRate = AudioSettings.outputSampleRate;
            talker.Begin(uint.MaxValue, VoiceKind.Call, 0, Time.unscaledTime);
            talker.source.Play();
            scenarioStart = Time.unscaledTimeAsDouble;
            warmUntil = scenarioStart + 2d;
            warmed = false;
            maxFrame = 0d;
            frames = 0;
            framesTaken = 0;
        }

        private void Update()
        {
            if (waiting)
            {
                if (Time.realtimeSinceStartupAsDouble >= waitUntil)
                {
                    Begin();
                }
                return;
            }
            if (talker == null)
            {
                return;
            }
            double now = Time.unscaledTimeAsDouble;
            maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
            frames++;
            source.Pump(resampler);
            while (resampler.TakeFrame(frame))
            {
                framesTaken++;
                int length = encoder.Encode(frame, 0, packet);
                if (length > 0)
                {
                    talker.Receive(sequence++, packet, length, Time.unscaledTime);
                }
            }
            talker.Pump(Time.unscaledTime);
            if (!warmed && now >= warmUntil)
            {
                warmed = true;
                tap.Clear();
                tap.Measuring = true;
            }
            if (now - scenarioStart >= current.seconds + 2d)
            {
                tap.Measuring = false;
                Record();
                Next();
            }
        }

        private void Record()
        {
            double rate = tap.OutputRate;
            double seconds = tap.Frames / rate;
            double voiced = tap.Frames > 0 ? 100d * (tap.Frames - tap.DropoutFrames) / tap.Frames : 0d;
            double longestMs = tap.LongestRun * 1000d / rate;
            AudioConfiguration cfg = AudioSettings.GetConfiguration();
            string line = current.name + " | real output " + AudioSettings.outputSampleRate + " Hz, DSP " + cfg.dspBufferSize + " (" + tap.ChunkFrames + " frames per call), "
                + seconds.ToString("0.0") + " s measured | voiced " + voiced.ToString("0.0") + " % | longest gap " + longestMs.ToString("0") + " ms | dropouts >=5 ms: " + tap.Dropouts
                + ", >=20 ms: " + tap.Dropouts20 + " | audio calls " + talker.ReadCalls + " (" + talker.ReadMin + " to " + talker.ReadMax + " frames), underruns " + talker.Underruns
                + ", missing samples " + talker.UnderrunSamples + " | decoded " + talker.Decoded + ", concealed " + talker.Concealed + " | frames taken " + framesTaken + " (about "
                + ((current.seconds + 2d) * 50d).ToString("0") + " expected) | slowest game frame " + (maxFrame * 1000d).ToString("0") + " ms";
            report.AppendLine(line);
            Debug.Log("VOICEAUDIO " + line);
            Check(seconds > current.seconds * 0.9d, current.name + ": the audio thread really ran (" + seconds.ToString("0.0") + " s of output measured)");
            if (current.realMic)
            {
                // Room noise is not a continuous signal, so the output is judged by what the audio thread lacked, not by silence.
                double expected = (current.seconds + 2d) * 50d;
                Check(framesTaken >= expected * 0.97d && framesTaken <= expected * 1.03d && mic.Skips == 0, current.name + ": the real microphone gave every frame (" + framesTaken + " of about " + expected.ToString("0")
                    + ", device " + mic.DeviceName + " " + mic.DeviceRate + " Hz, skips " + mic.Skips + ", wraps " + mic.Wraps + ")");
                Check(talker.UnderrunSamples == 0, current.name + ": the audio thread never ran short (" + talker.UnderrunSamples + " samples missing)");
                return;
            }
            Check(voiced >= 95d, current.name + ": at least 95 % voiced (" + voiced.ToString("0.0") + " %)");
            Check(longestMs <= 60d, current.name + ": no gap longer than 60 ms (" + longestMs.ToString("0") + " ms)");
        }

        private void Teardown()
        {
            if (mic != null)
            {
                mic.Stop();
            }
            if (talker != null)
            {
                talker.End();
                talker.source.Stop();
                Destroy(talker.root);
            }
            talker = null;
            mic = null;
            tone = null;
            source = null;
        }

        private void Finish()
        {
            Teardown();
            string text = report.ToString();
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "voice-audio-probe.txt");
            try
            {
                File.WriteAllText(path, text);
            }
            catch (Exception)
            {
            }
            Debug.Log("VOICEAUDIO DONE: " + Checks + " checks, " + Failures.Count + " failed\n" + text);
            int code = Failures.Count == 0 ? 0 : 1;
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
            else
            {
                EditorApplication.isPlaying = false;
            }
            Destroy(gameObject);
        }
    }
}
#endif
