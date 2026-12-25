using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// A way to send forces to a steering wheel. On Windows this is DirectInput (<c>DirectInputForce</c>); everywhere else
    /// <see cref="NoWheelForce"/>. UNVERIFIED on real hardware. A maker's own SDK would plug in here as another implementation.
    /// </summary>
    public interface IWheelForce
    {
        /// <summary>True while a wheel really takes the forces.</summary>
        bool Available { get; }

        /// <summary>One line about what it is doing or why it does not work, for the raw input view.</summary>
        string State { get; }

        /// <summary>The details for the force feedback page.</summary>
        WheelForceStatus Status { get; }

        void Apply(in WheelForces forces);
        void Stop();
    }

    /// <summary>The backend used when no wheel force feedback is available: does nothing.</summary>
    public sealed class NoWheelForce : IWheelForce
    {
        public NoWheelForce(string state)
        {
            Status.state = state;
        }

        public bool Available => false;
        public string State => Status.state;
        public WheelForceStatus Status { get; } = new WheelForceStatus();
        public void Apply(in WheelForces forces) { }
        public void Stop() { }
    }

    /// <summary>The two tests on the force feedback page.</summary>
    public enum WheelForceTest
    {
        None,
        Rumble,
        Spring
    }

    /// <summary>
    /// Works out the forces from the own car each frame and sends them to the wheel; with a controller it rumbles on crashes, kerbs and
    /// when the tyres slide. Fades in over a second, and gives nothing while a menu is open or the game is in the background.
    /// </summary>
    public sealed class VehicleForceFeedback : MonoBehaviour
    {
        private const string KeyStrength = "vehicles.forceFeedback";
        private const string KeySpring = "vehicles.force.spring";
        private const string KeyTyres = "vehicles.force.tyres";
        private const string KeyRoad = "vehicles.force.road";
        private const string KeyJolts = "vehicles.force.jolts";
        private const string KeyOn = "vehicles.force.on";
        private const string KeyInvert = "vehicles.force.invert";
        private const float KnockFade = 4f;
        private const float SlideRumble = 0.4f;
        private const float FadeInSeconds = 1.5f;
        private const float TestSeconds = 5f;

        private static readonly string[] SettingKeys = { KeyStrength, KeySpring, KeyTyres, KeyRoad, KeyJolts };
        private static readonly float[] Defaults = { 0.6f, 0.5f, 0.8f, 0.4f, 0.6f };
        private static readonly float[] Settings = { -1f, -1f, -1f, -1f, -1f };

        public static IWheelForce Backend { get; set; } = new NoWheelForce("starts when you drive with a wheel");

        /// <summary>0..1, multiplies every force and rumble. 0 turns everything off.</summary>
        public static float Strength
        {
            get => Read(0);
            set => Write(0, value);
        }

        /// <summary>The spring toward straight ahead.</summary>
        public static float SpringStrength
        {
            get => Read(1);
            set => Write(1, value);
        }

        /// <summary>What the front tyres give back; this is what goes light when they slide.</summary>
        public static float TyreStrength
        {
            get => Read(2);
            set => Write(2, value);
        }

        /// <summary>Asphalt, cobbles and grass.</summary>
        public static float RoadStrength
        {
            get => Read(3);
            set => Write(3, value);
        }

        /// <summary>Kerbs and crashes.</summary>
        public static float JoltStrength
        {
            get => Read(4);
            set => Write(4, value);
        }

        /// <summary>The switch for every force and rumble.</summary>
        public static bool On
        {
            get => on ??= PlayerPrefs.GetInt(KeyOn, 1) == 1;
            set
            {
                on = value;
                PlayerPrefs.SetInt(KeyOn, value ? 1 : 0);
            }
        }

        /// <summary>For a wheel whose driver pushes the other way round.</summary>
        public static bool Invert
        {
            get => inverted ??= PlayerPrefs.GetInt(KeyInvert, 0) == 1;
            set
            {
                inverted = value;
                PlayerPrefs.SetInt(KeyInvert, value ? 1 : 0);
            }
        }

        /// <summary>The last forces worked out (shown in the raw input view so they can be checked without a wheel).</summary>
        public static WheelForces Last { get; private set; }

        /// <summary>The forces of something else with a wheel (a boat), told every frame while somebody steers it.</summary>
        public static void Tell(in WheelForceSituation now)
        {
            other = now;
            otherFrame = Time.frameCount;
        }

        private static WheelForceSituation other;
        private static int otherFrame = -10;
        private static VehicleForceFeedback instance;
        private static bool? on;
        private static bool? inverted;
        private static WheelForceTest test;
        private static float testUntil;

        private readonly float[] heights = new float[2];
        private readonly bool[] hadHeight = new bool[2];
        private int lastHealth = -1;
        private float knock;
        private float fade;
        private bool rumbling;
        private InputDevice openFor;

        private static float Read(int setting)
        {
            if (Settings[setting] < 0f)
            {
                Settings[setting] = Mathf.Clamp01(PlayerPrefs.GetFloat(SettingKeys[setting], Defaults[setting]));
            }
            return Settings[setting];
        }

        private static void Write(int setting, float value)
        {
            if (!Mathf.Approximately(value, Read(setting)))
            {
                Settings[setting] = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SettingKeys[setting], Settings[setting]);
            }
        }

        /// <summary>One line for the raw input view.</summary>
        public static string Describe()
        {
            WheelForces f = Last;
            return Backend.State + "; spring " + f.spring.ToString("0.00") + ", push " + f.push.ToString("0.00") + ", vibration " + f.vibration.ToString("0.00") + " at "
                + f.vibrationHz.ToString("0") + " Hz";
        }

        /// <summary>Starts a short test without a car (None stops it). Gives the same gentle force whatever the sliders say.</summary>
        public static void Test(WheelForceTest kind)
        {
            test = kind;
            testUntil = Time.unscaledTime + TestSeconds;
            WheelForceLog.Open();
            WheelForceLog.Write("test: " + (kind == WheelForceTest.None ? "stopped" : kind.ToString().ToLowerInvariant()));
            if (kind != WheelForceTest.None && instance != null)
            {
                instance.OpenBackend();
            }
        }

        /// <summary>Lets go of the wheel and looks for it again.</summary>
        public static void Reconnect()
        {
            if (instance != null)
            {
                instance.CloseBackend(false);
                instance.OpenBackend();
            }
        }

        private void Awake()
        {
            instance = this;
            WheelForceLog.Open();
        }

        private void Update()
        {
            if (openFor != null && openFor != VehicleWheelInput.Instance.Device)
            {
                // Unplugged, or another wheel was chosen.
                WheelForceLog.Write("the wheel was unplugged or changed");
                CloseBackend(false);
            }
            if (test != WheelForceTest.None)
            {
                RunTest();
                return;
            }
            VehicleNet car = VehicleNet.LocalVehicle;
            float strength = On ? Strength : 0f;
            if (strength <= 0f && openFor != null)
            {
                CloseBackend(false);
            }
            bool elsewhere = Time.frameCount - otherFrame <= 1;
            bool drives = car != null && car.IsLocalDriver && car.Simulator != null;
            if (!drives && !elsewhere || strength <= 0f || !Application.isFocused || Core.UiFocus.IsOpen)
            {
                Release();
                return;
            }
            OpenBackend();
            fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / FadeInSeconds);
            Send(WheelForceModel.Compute(drives ? Situation(car, car.Shown) : other, new WheelForceStrengths
            {
                overall = strength * fade, spring = SpringStrength, tyres = TyreStrength, road = RoadStrength, jolts = JoltStrength
            }));
            Rumble(Mathf.Clamp01(Mathf.Max(Last.vibration, drives ? Mathf.Clamp01(car.Shown.slip - 0.3f) * SlideRumble * strength : 0f)));
        }

        private void RunTest()
        {
            if (Time.unscaledTime > testUntil || !Application.isFocused)
            {
                test = WheelForceTest.None;
                Release();
                return;
            }
            OpenBackend();
            VehicleWheelInput.Instance.TryRead(0f, out WheelReading wheel);
            float left = testUntil - Time.unscaledTime;
            Send(WheelForceModel.Test(test, TestSeconds - left, left, wheel.angle));
            Rumble(Last.vibration);
        }

        private void Send(WheelForces forces)
        {
            if (Invert)
            {
                forces.push = -forces.push;
                forces.centre = -forces.centre;
            }
            Last = forces;
            Backend.Apply(forces);
        }

        private WheelForceSituation Situation(VehicleNet car, in VehicleSnapshot shown)
        {
            VehicleSimulator sim = car.Simulator;
            VehicleConfig config = VehicleConfigStore.Current;
            WheelForceSituation now = new WheelForceSituation
            {
                speed = shown.speed, align = sim.AlignTorque, frontSlip = sim.AxleSlip[0], wheelAngle = VehicleInputProcessing.LastWheel.angle,
                lockAngle = VehicleInputProcessing.LastWheel.lockAngle
            };
            float distance = Mathf.Abs(shown.speed) * Time.deltaTime;
            for (int i = 0; i < heights.Length; i++)
            {
                int surface = sim.SurfaceUnder(i);
                bool on = surface >= 0 && surface < config.surfaces.Length;
                if (on)
                {
                    now.roughness += WheelForceModel.Roughness(config.surfaces[surface].name) * 0.5f;
                    float height = sim.GroundUnder(i);
                    if (hadHeight[i])
                    {
                        knock = Mathf.Max(knock, WheelForceModel.Kerb(height - heights[i], distance));
                    }
                    heights[i] = height;
                }
                hadHeight[i] = on;
            }
            knock = Mathf.Max(knock, Crash(car));
            now.knock = knock;
            knock = Mathf.MoveTowards(knock, 0f, Time.unscaledDeltaTime * KnockFade);
            return now;
        }

        /// <summary>A knock when the car was damaged since the last frame.</summary>
        private float Crash(VehicleNet car)
        {
            VehicleStatus status = car.Status;
            int health = 0;
            for (int i = 0; i < VehicleParts.Count; i++)
            {
                health += status.Part(i);
            }
            float hit = lastHealth >= 0 && health < lastHealth - 2 ? Mathf.Clamp01((lastHealth - health) / 40f + 0.3f) : 0f;
            lastHealth = health;
            return hit;
        }

        /// <summary>Starts the Windows backend for the wheel in use, once each time another wheel comes into use.</summary>
        private void OpenBackend()
        {
            InputDevice wheel = VehicleWheelInput.Instance.Device;
            if (wheel == openFor)
            {
                return;
            }
            CloseBackend(false);
            if (wheel == null)
            {
                Backend.Status.state = "no steering wheel is in use";
                return;
            }
            // Without ids the only steering wheel with force feedback is taken.
            WheelProfiles.ReadIds(wheel, out int vendor, out int product);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            System.IntPtr window = DirectInputForce.GameWindow;
            if (window == System.IntPtr.Zero)
            {
                Backend.Status.state = "waiting for the window of the game";
                return;
            }
            WheelForceLog.Write("wheel in use: " + WheelDevices.NameOf(wheel) + ", " + WheelForceLog.Ids(vendor, product));
            Backend = new DirectInputForce(vendor, product, window);
#else
            Backend = new NoWheelForce("only on Windows (" + WheelForceLog.Ids(vendor, product) + ")");
#endif
            openFor = wheel;
        }

        private void CloseBackend(bool wait)
        {
            openFor = null;
            Backend.Stop();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (wait)
            {
                (Backend as DirectInputForce)?.Quit();
            }
#endif
            (Backend as System.IDisposable)?.Dispose();
            if (!(Backend is NoWheelForce))
            {
                Backend = new NoWheelForce("starts when you drive with a wheel");
            }
        }

        private void Rumble(float size)
        {
            Gamepad pad = Gamepad.current;
            if (pad != null && (size > 0.02f || rumbling))
            {
                rumbling = size > 0.02f;
                pad.SetMotorSpeeds(size * 0.8f, size);
            }
        }

        private void Release()
        {
            Last = default;
            fade = 0f;
            knock = 0f;
            lastHealth = -1;
            hadHeight[0] = false;
            hadHeight[1] = false;
            if (rumbling)
            {
                rumbling = false;
                Gamepad.current?.SetMotorSpeeds(0f, 0f);
            }
            Backend.Stop();
        }

        private void OnDisable()
        {
            Release();
            CloseBackend(true);
        }
    }
}
