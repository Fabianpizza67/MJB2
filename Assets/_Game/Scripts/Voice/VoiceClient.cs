using CityGame.Core;
using CityGame.Phones;
using CityGame.Player;
using CityGame.Settings;
using CityGame.Vehicles;
using CityGame.Vehicles.Screens;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Voice
{
    /// <summary>
    /// The voice on this computer: reads the microphone, decides when to send (push to talk, open mic or voice activation, with an optional
    /// noise gate), encodes with Opus and sends. Voices that come back are decoded and played by <see cref="VoiceTalker"/>s, positioned at the head
    /// of the talker (or at the phone), made duller and quieter behind walls and closed car windows (Medium and High) or not heard at all (Low).
    /// Nothing is made per frame once the talkers exist. A dedicated server never creates it.
    /// </summary>
    public sealed partial class VoiceClient : MonoBehaviour
    {
        private const float MicWatchSeconds = 2f;
        private const int LoopbackFrames = 25;

        private static VoiceClient instance;

        private readonly VoiceResampler resampler = new VoiceResampler();
        private readonly NoiseGate noiseGate = new NoiseGate();
        private readonly VoiceGate gate = new VoiceGate();
        private readonly VoiceGate callGate = new VoiceGate();
        private readonly float[] frame = new float[VoiceFormat.FrameSamples];
        private readonly byte[] packet = new byte[VoiceFormat.MaxPacket];
        private readonly byte[] upBuffer = new byte[VoiceFormat.MaxClientMessage + 4];
        private readonly byte[] downBuffer = new byte[VoiceFormat.MaxServerMessage + 32];
        private readonly byte[] downPayload = new byte[VoiceFormat.MaxPacket];
        private readonly byte[][] loopData = new byte[LoopbackFrames][];
        private readonly int[] loopLength = new int[LoopbackFrames];
        private readonly VoiceTalker[] pool = new VoiceTalker[8];
        private readonly AnimationCurve rolloff = VoiceAcoustics.Rolloff();
        private readonly RaycastHit[] hits = new RaycastHit[8];

        private IVoiceSource source;
        private VoiceEncoder encoder;
        private FastBufferWriter writer;
        private NetworkManager hooked;
        private InputAction talkAction;
        private InputAction menuAction;
        private ushort sequence;
        private bool talking;
        private float micStarted;
        private float lastMicPosition;
        private bool micChecked;
        private string device;
        private float range = 25f;
        private int loopWrite;
        private ushort loopSequence;
        private VoiceTalker loopTalker;
        private float nextLoop;
        private float levelSmooth;

        public static VoiceClient Instance => instance;

        /// <summary>The microphone is open and giving sound.</summary>
        public bool MicOpen => source != null && source.Running;

        /// <summary>Why there is no voice, ready to show; empty when all is well.</summary>
        public string Problem { get; private set; } = string.Empty;

        /// <summary>The loudness of the microphone as a 0 to 1 meter (before the gate).</summary>
        public float Level { get; private set; }

        /// <summary>The microphone is being sent right now.</summary>
        public bool Transmitting => talking;

        /// <summary>The settings screen plays your own voice back with a short delay.</summary>
        public bool HearMyself { get; set; }

        public bool Connected => hooked != null && hooked.IsClient && hooked.IsConnectedClient || hooked != null && hooked.IsServer && hooked.IsListening;

        /// <summary>Saved mutes and the answer of the last request, from the server.</summary>
        public VoiceInfoView Info { get; private set; } = new VoiceInfoView { mutes = new VoiceMuteView[0], groupMax = 8, voiceOn = true, range = 25f };

        /// <summary>For the tests and the measurements.</summary>
        public int ActiveTalkers
        {
            get
            {
                int count = 0;
                for (int i = 0; i < pool.Length; i++)
                {
                    count += pool[i] != null && pool[i].Active ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>For the tests: the voice number <paramref name="index"/> of the pool when it is playing, else null.</summary>
        public VoiceTalker ActiveTalker(int index)
        {
            int seen = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null && pool[i].Active && seen++ == index)
                {
                    return pool[i];
                }
            }
            return null;
        }

        public VoiceTalker TalkerOf(uint sender)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null && pool[i].Active && pool[i].Sender == sender)
                {
                    return pool[i];
                }
            }
            return null;
        }

        public static long PacketsSent { get; private set; }
        public static long PacketsReceived { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            // A screenless test client (started with -voicetone) takes part, so tests with two real client programs can measure what is heard.
            if (instance != null || HeadlessMode.Active && !TestMic)
            {
                return;
            }
            GameObject go = new GameObject("VoiceClient");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<VoiceClient>();
            go.AddComponent<VoiceUi>();
        }

        private void Awake()
        {
            writer = new FastBufferWriter(VoiceFormat.MaxClientMessage + 32, Allocator.Persistent);
            for (int i = 0; i < LoopbackFrames; i++)
            {
                loopData[i] = new byte[VoiceFormat.MaxPacket];
            }
            VoiceSettings.Changed += OnSettingsChanged;
            VoiceLocal.Deliver = Receive;
            VoiceLocal.Told = OnTold;
        }

        private void OnDestroy()
        {
            VoiceSettings.Changed -= OnSettingsChanged;
            VoiceLocal.Deliver = null;
            VoiceLocal.Told = null;
            StopMic();
            Unhook();
            if (writer.IsInitialized)
            {
                writer.Dispose();
            }
            if (instance == this)
            {
                instance = null;
            }
        }

        private void OnSettingsChanged()
        {
            micChecked = false;
            if (source != null)
            {
                StopMic();
            }
        }

        // ---------------------------------------------------------------- update

        private void Update()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != hooked)
            {
                Unhook();
                if (manager != null)
                {
                    Hook(manager);
                }
            }
            if (!Connected || !LocalPlayerThere())
            {
                if (source != null)
                {
                    StopMic();
                }
                StopAllTalkers();
                return;
            }
            FindActions();
            UpdateMic();
            UpdateTalkers();
        }

        private static bool LocalPlayerThere()
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.LocalClient != null && manager.LocalClient.PlayerObject != null;
        }

        private void Hook(NetworkManager manager)
        {
            hooked = manager;
            manager.OnClientStarted += RegisterHandlers;
            if (manager.IsListening || manager.IsClient)
            {
                RegisterHandlers();
            }
        }

        private void RegisterHandlers()
        {
            if (hooked != null && hooked.CustomMessagingManager != null)
            {
                hooked.CustomMessagingManager.RegisterNamedMessageHandler(VoiceCommands.Down, OnDown);
                hooked.CustomMessagingManager.RegisterNamedMessageHandler(VoiceCommands.Tell, OnTellMessage);
            }
        }

        private void Unhook()
        {
            if (hooked != null)
            {
                hooked.OnClientStarted -= RegisterHandlers;
                if (hooked.CustomMessagingManager != null)
                {
                    hooked.CustomMessagingManager.UnregisterNamedMessageHandler(VoiceCommands.Down);
                    hooked.CustomMessagingManager.UnregisterNamedMessageHandler(VoiceCommands.Tell);
                }
            }
            hooked = null;
        }

        private void FindActions()
        {
            if (talkAction != null || VehicleControlsWindow.Controls == null)
            {
                return;
            }
            talkAction = VehicleControlsWindow.Controls.FindAction("Player/PushToTalk", false);
            menuAction = VehicleControlsWindow.Controls.FindAction("Player/PlayerMenu", false);
            talkAction?.Enable();
            menuAction?.Enable();
        }

        public bool MenuPressed => menuAction != null && menuAction.WasPressedThisFrame();

        // ---------------------------------------------------------------- microphone

        private static bool TestMic => HasArgument("-voicetone");

        private static bool HasArgument(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == name)
                {
                    return true;
                }
            }
            return false;
        }

        private static float ArgumentNumber(string name, float fallback)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value))
                {
                    return value;
                }
            }
            return fallback;
        }

        /// <summary>The test microphone (a tone) when the game was started with -voicetone, else null. Tests switch it on and off.</summary>
        public ToneSource TestTone => source as ToneSource;

        /// <summary>Tests: use this source instead of the microphone.</summary>
        public void UseSource(IVoiceSource replacement)
        {
            StopMic();
            source = replacement;
            micChecked = true;
        }

        private void StartMic()
        {
            micChecked = true;
            Problem = string.Empty;
            encoder = encoder ?? new VoiceEncoder();
            if (TestMic)
            {
                ToneSource tone = new ToneSource { Frequency = ArgumentNumber("-voicetone", 220f), Quiet = HasArgument("-voicequiet") };
                tone.Start(null);
                source = tone;
                return;
            }
            MicSource mic = new MicSource();
            if (MicSource.Devices().Length == 0)
            {
                Problem = "No microphone found. Voice is off, you can still hear others.";
                return;
            }
            device = VoiceSettings.Device;
            if (!mic.Start(device))
            {
                Problem = "The microphone could not be opened. Voice is off, you can still hear others.";
                return;
            }
            source = mic;
            micStarted = Time.unscaledTime;
            lastMicPosition = -1f;
        }

        public void RestartMic()
        {
            StopMic();
            micChecked = false;
        }

        private void StopMic()
        {
            if (talking)
            {
                SendEnd();
            }
            if (source != null)
            {
                source.Stop();
                source = null;
            }
            resampler.Reset();
            noiseGate.Reset();
            gate.Reset();
            callGate.Reset();
            Level = 0f;
        }

        private void UpdateMic()
        {
            bool wanted = VoiceSettings.VoiceOn && (VoiceSettings.SetupDone || TestMic || VoiceUi.SetupOpen || HearMyself);
            if (!wanted)
            {
                if (source != null)
                {
                    StopMic();
                }
                Problem = VoiceSettings.VoiceOn ? string.Empty : "Voice is off: you only listen.";
                return;
            }
            if (source == null)
            {
                if (micChecked)
                {
                    return;
                }
                StartMic();
                if (source == null)
                {
                    return;
                }
            }
            source.Pump(resampler);
            WatchMic();
            while (resampler.TakeFrame(frame))
            {
                ProcessFrame();
            }
            if (!HearMyself && loopTalker != null && loopTalker.Active)
            {
                loopTalker.End();
                loopTalker.source.Stop();
            }
        }

        /// <summary>A microphone that never moves is blocked (the system's privacy setting) or broken.</summary>
        private void WatchMic()
        {
            if (!(source is MicSource) || Time.unscaledTime - micStarted < MicWatchSeconds || Problem.Length > 0)
            {
                return;
            }
            float now = Microphone.GetPosition(VoiceSettings.Device.Length > 0 ? VoiceSettings.Device : null);
            if (lastMicPosition < 0f)
            {
                lastMicPosition = now;
                micStarted = Time.unscaledTime;
                return;
            }
            if (now == lastMicPosition && now <= 0f)
            {
                Problem = "The microphone gives no sound. Is it allowed in the system's privacy settings? Voice is off, you can still hear others.";
                StopMic();
                micChecked = true;
            }
            lastMicPosition = now;
        }

        private bool HasControl
        {
            get
            {
                bool free = Cursor.lockState == CursorLockMode.Locked && !UiFocus.IsOpen || PhoneFocus.CanMove;
                CarScreenController screen = CarScreenController.Instance;
                return free && (screen == null || !screen.Typing);
            }
        }

        private void ProcessFrame()
        {
            float gain = VoiceSettings.InputVolume;
            for (int i = 0; i < frame.Length; i++)
            {
                float v = frame[i] * gain;
                frame[i] = v > 1f ? 1f : v < -1f ? -1f : v;
            }
            float rms = VoiceLevel.Rms(frame, 0, frame.Length);
            levelSmooth = Mathf.Max(VoiceLevel.Meter(rms), levelSmooth - 0.04f);
            Level = levelSmooth;
            bool key = talkAction != null && talkAction.IsPressed() && HasControl;
            MicMode mode = VoiceSettings.Mode;
            bool near = gate.Decide(mode, key, rms, VoiceSettings.Threshold);
            bool inCall = PhoneClient.Phase == CallPhase.Connected && !PhoneClient.Call.micOff;
            bool call = inCall && (mode == MicMode.PushToTalk ? callGate.Decide(MicMode.VoiceActivation, false, rms, 0.3f) : near);
            if (HearMyself)
            {
                near = call = false;
            }
            bool wantSend = near || call;
            if (VoiceSettings.NoiseGate)
            {
                noiseGate.Process(frame, 0, frame.Length);
            }
            if (wantSend || HearMyself)
            {
                int length = encoder.Encode(frame, 0, packet);
                if (length > 0)
                {
                    if (HearMyself)
                    {
                        Loopback(length);
                    }
                    if (wantSend)
                    {
                        Send((byte)((near ? VoiceUp.NearFlag : 0) | (call ? VoiceUp.CallFlag : 0)), length);
                        talking = true;
                    }
                }
            }
            else if (talking)
            {
                SendEnd();
            }
        }

        private void Send(byte flags, int length)
        {
            if (!Connected)
            {
                return;
            }
            int size = VoiceUp.Write(upBuffer, flags, sequence++, packet, length);
            Transmit(size);
        }

        private void SendEnd()
        {
            talking = false;
            int size = VoiceUp.Write(upBuffer, VoiceUp.EndFlag, sequence++, packet, 0);
            if (Connected)
            {
                Transmit(size);
            }
            encoder?.Reset();
        }

        private void Transmit(int size)
        {
            PacketsSent++;
            if (hooked.IsServer)
            {
                VoiceServerRunner server = VoiceServerRunner.Instance;
                server?.Relay(NetworkManager.ServerClientId, upBuffer, size);
                return;
            }
            writer.Seek(0);
            writer.Truncate(0);
            writer.WriteBytesSafe(upBuffer, size);
            hooked.CustomMessagingManager.SendNamedMessage(VoiceCommands.Up, NetworkManager.ServerClientId, writer, NetworkDelivery.Unreliable);
        }

        /// <summary>Hear myself: the encoded frames come back after half a second, through the same decoder as everybody else.</summary>
        private void Loopback(int length)
        {
            System.Buffer.BlockCopy(packet, 0, loopData[loopWrite % LoopbackFrames], 0, length);
            loopLength[loopWrite % LoopbackFrames] = length;
            loopWrite++;
            if (loopWrite >= LoopbackFrames)
            {
                int read = loopWrite - LoopbackFrames;
                EnsureLoopTalker();
                loopTalker.Receive(loopSequence++, loopData[read % LoopbackFrames], loopLength[read % LoopbackFrames], Time.unscaledTime);
            }
        }

        private void EnsureLoopTalker()
        {
            if (loopTalker == null)
            {
                loopTalker = NewTalker();
            }
            if (!loopTalker.Active)
            {
                loopTalker.Begin(uint.MaxValue, VoiceKind.Call, 0, Time.unscaledTime);
                loopTalker.source.spatialBlend = 0f;
                loopTalker.source.Play();
            }
        }
    }
}
