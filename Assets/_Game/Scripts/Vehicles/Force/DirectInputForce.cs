#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Force feedback through DirectInput, which the drivers of Thrustmaster, Logitech, Moza and most other wheels support.
    /// UNVERIFIED: written from the documentation, never tried on a real wheel. Everything runs on its own thread, because looking
    /// for devices can take seconds and some wheels answer slowly; the game only leaves the newest forces here. Every step and every error
    /// goes to force-feedback.log. After an error it keeps trying, every few seconds, for as long as the wheel is in use.
    /// </summary>
    public sealed class DirectInputForce : IWheelForce, IDisposable
    {
        private const int UpdateMilliseconds = 6;
        private const int Step = 25;
        private const int FailuresBeforeReopening = 40;
        private const int RetryMilliseconds = 3000;
        private const int QuitMilliseconds = 1500;
        private const int StaleMilliseconds = 300;
        private const int SummaryMilliseconds = 5000;
        private const uint AxisAnyInstance = 0x00FFFF03;
        private const int StillPeriod = 40000;
        private const double TwoPi = Math.PI * 2.0;

        /// <summary>Only one thread may hold the wheel: after another wheel was chosen the new one waits for the old one to let go.</summary>
        private static readonly object DeviceGate = new object();

        private readonly object gate = new object();
        private readonly int vendor;
        private readonly int product;
        private readonly IntPtr window;
        private readonly Thread thread;
        private readonly WheelForceStatus status = new WheelForceStatus();
        private volatile bool stop;
        private WheelForces wanted;
        private int wantedAt;
        private WheelForceProfile profile;

        /// <summary>Starts looking for the wheel with these USB ids (0 when unknown). Call on the main thread while the game has the focus.</summary>
        public DirectInputForce(int vendor, int product, IntPtr window)
        {
            this.vendor = vendor;
            this.product = product;
            this.window = window;
            profile = WheelForceProfile.For(vendor);
            status.state = "starting";
            thread = new Thread(Work) { IsBackground = true, Name = "Wheel force feedback" };
            thread.Start();
        }

        public static IntPtr GameWindow => DirectInputApi.GetActiveWindow();

        public bool Available => status.ready;
        public string State => status.state;
        public WheelForceStatus Status => status;

        public void Apply(in WheelForces forces)
        {
            lock (gate)
            {
                wanted = forces;
                wantedAt = Environment.TickCount;
            }
        }

        public void Stop()
        {
            Apply(default);
        }

        /// <summary>Lets go of the wheel without making the game wait.</summary>
        public void Dispose()
        {
            stop = true;
        }

        /// <summary>For when the game closes: waits until the wheel is really free.</summary>
        public void Quit()
        {
            stop = true;
            thread.Join(QuitMilliseconds);
        }

        private void Work()
        {
            lock (DeviceGate)
            {
                int com = DirectInputApi.CoInitializeEx(IntPtr.Zero, DirectInputApi.ApartmentThreaded);
                WheelForceLog.Result("start COM on the force thread", com);
                try
                {
                    WheelForceLog.Write("wanted wheel " + WheelForceLog.Ids(vendor, product) + ", force profile: " + profile.name);
                    while (!stop)
                    {
                        Session();
                        for (int waited = 0; !stop && waited < RetryMilliseconds; waited += 50)
                        {
                            Thread.Sleep(50);
                        }
                    }
                }
                catch (Exception e)
                {
                    // Nothing on this thread may ever reach the game: without the wheel forces everything else still works.
                    status.state = "not possible on this computer (" + e.GetType().Name + ")";
                    WheelForceLog.Write(status.state + ": " + e.Message);
                }
                finally
                {
                    status.ready = false;
                    status.playing = string.Empty;
                    if (com >= 0)
                    {
                        DirectInputApi.CoUninitialize();
                    }
                    WheelForceLog.Write("force thread ended");
                }
            }
        }

        /// <summary>From looking for the wheel until it stops answering or is no longer wanted.</summary>
        private void Session()
        {
            IntPtr input = IntPtr.Zero;
            IntPtr device = IntPtr.Zero;
            try
            {
                if (!Failed(DirectInputDevices.Open(out input), "start DirectInput", "DirectInput does not start") && Connect(input, out device))
                {
                    Play(device);
                }
            }
            finally
            {
                status.ready = false;
                status.now = 0f;
                if (device != IntPtr.Zero)
                {
                    Command(device, DirectInputApi.CommandStopAll, "stop all forces");
                    WheelForceLog.Result("let go of the wheel", DirectInputApi.Function<DirectInputApi.Plain>(device, DirectInputApi.DeviceUnacquire)(device));
                }
                DirectInputApi.Free(ref device);
                DirectInputApi.Free(ref input);
            }
        }

        private bool Failed(int result, string step, string told)
        {
            WheelForceLog.Result(step, result);
            if (result >= 0)
            {
                return false;
            }
            status.Error(step, result);
            status.state = told + " (" + DirectInputErrors.Name(result) + ")";
            return true;
        }

        private static int Command(IntPtr device, uint command, string step)
        {
            int result = DirectInputApi.Function<DirectInputApi.OneNumber>(device, DirectInputApi.DeviceSendCommand)(device, command);
            WheelForceLog.Result(step, result);
            return result;
        }

        private bool Connect(IntPtr input, out IntPtr device)
        {
            device = IntPtr.Zero;
            if (Failed(DirectInputDevices.Find(input, out System.Collections.Generic.List<DirectInputDevices.Found> found), "list the game controllers", "the devices cannot be listed"))
            {
                return false;
            }
            for (int i = 0; i < found.Count; i++)
            {
                WheelForceLog.Write("  Windows knows: " + found[i]);
            }
            int chosen = DirectInputDevices.Choose(found, vendor, product, out string why);
            status.supported = chosen >= 0;
            if (chosen < 0)
            {
                status.device = DirectInputDevices.NameOf(found, vendor, product);
                status.state = why;
                WheelForceLog.Write(why);
                return false;
            }
            DirectInputDevices.Found wheel = found[chosen];
            profile = WheelForceProfile.For(wheel.vendor);
            status.device = wheel.name + " (" + WheelForceLog.Ids(wheel.vendor, wheel.product) + ")";
            WheelForceLog.Write("chosen: " + wheel + ", " + why + ", force profile: " + profile.name);
            Guid instance = wheel.instance;
            return !Failed(DirectInputApi.Function<DirectInputApi.CreateDevice>(input, DirectInputApi.InputCreateDevice)(input, ref instance, out device, IntPtr.Zero),
                "open the wheel", "the wheel cannot be opened") && SetUp(device);
        }

        /// <summary>The order matters: format, window, the driver's spring off and gain while the wheel is not yet taken, and only then take it.</summary>
        private bool SetUp(IntPtr device)
        {
            DirectInputApi.Capabilities can = new DirectInputApi.Capabilities { size = (uint)Marshal.SizeOf<DirectInputApi.Capabilities>() };
            int known = DirectInputApi.Function<DirectInputApi.GetCapabilities>(device, DirectInputApi.DeviceGetCapabilities)(device, ref can);
            WheelForceLog.Result("ask what it can (flags " + can.flags.ToString("X") + ", axes " + can.axes + ", force driver " + can.forceDriver.ToString("X") + ")", known);
            if (Failed(SetFormat(device), "choose the steering axis", "the steering axis was refused"))
            {
                return false;
            }
            WheelForceLog.Write("window handle " + (window != IntPtr.Zero ? "present" : "MISSING"));
            DirectInputApi.WindowAndFlags level = DirectInputApi.Function<DirectInputApi.WindowAndFlags>(device, DirectInputApi.DeviceSetCooperativeLevel);
            int exclusive = level(device, window, DirectInputApi.Exclusive | DirectInputApi.Background);
            WheelForceLog.Result("ask exclusive access, also in the background", exclusive);
            if (exclusive < 0 && Failed(level(device, window, DirectInputApi.Exclusive | DirectInputApi.Foreground), "ask exclusive access in the foreground", "no exclusive access to the wheel"))
            {
                return false;
            }
            SetNumber(device, DirectInputApi.PropertyAutoCentre, 0, "turn the driver's own spring off");
            SetNumber(device, DirectInputApi.PropertyGain, DirectInputApi.Full, "set the gain to full");
            if (Failed(DirectInputApi.Function<DirectInputApi.Plain>(device, DirectInputApi.DeviceAcquire)(device), "take the wheel", "another program holds the wheel"))
            {
                return false;
            }
            Command(device, DirectInputApi.CommandReset, "reset the forces");
            Command(device, DirectInputApi.CommandActuatorsOn, "switch the motor on");
            // A reset can put the gain back to what the device starts with.
            SetNumber(device, DirectInputApi.PropertyGain, DirectInputApi.Full, "set the gain to full again");
            return true;
        }

        private static int SetFormat(IntPtr device)
        {
            IntPtr axis = Marshal.AllocHGlobal(Marshal.SizeOf<Guid>());
            IntPtr axisFormat = Marshal.AllocHGlobal(Marshal.SizeOf<DirectInputApi.ObjectFormat>());
            try
            {
                Marshal.StructureToPtr(DirectInputApi.AxisX, axis, false);
                Marshal.StructureToPtr(new DirectInputApi.ObjectFormat { guid = axis, type = AxisAnyInstance }, axisFormat, false);
                DirectInputApi.DataFormat format = new DirectInputApi.DataFormat
                {
                    size = (uint)Marshal.SizeOf<DirectInputApi.DataFormat>(), objectSize = (uint)Marshal.SizeOf<DirectInputApi.ObjectFormat>(), flags = 1, dataSize = 4,
                    objectCount = 1, objects = axisFormat
                };
                return DirectInputApi.Function<DirectInputApi.SetDataFormat>(device, DirectInputApi.DeviceSetDataFormat)(device, ref format);
            }
            finally
            {
                Marshal.FreeHGlobal(axisFormat);
                Marshal.FreeHGlobal(axis);
            }
        }

        /// <summary>Not every driver allows every property, which does no harm.</summary>
        private static void SetNumber(IntPtr device, int property, int value, string step)
        {
            DirectInputApi.PropertyNumber number = new DirectInputApi.PropertyNumber { size = (uint)Marshal.SizeOf<DirectInputApi.PropertyNumber>(), headerSize = 16, value = (uint)value };
            WheelForceLog.Result(step, DirectInputApi.Function<DirectInputApi.SetProperty>(device, DirectInputApi.DeviceSetProperty)(device, (IntPtr)property, ref number));
        }

        private DirectInputEffect Make(IntPtr device, string name, Guid kind, params int[] first)
        {
            DirectInputEffect effect = DirectInputEffect.Create(device, kind, out int result, first);
            WheelForceLog.Result("create and start the effect " + name, result);
            if (effect == null)
            {
                status.Error("effect " + name, result);
            }
            return effect;
        }

        private void Play(IntPtr device)
        {
            DirectInputEffect push = Make(device, "constant force", DirectInputApi.ConstantForce, 0);
            DirectInputEffect spring = profile.springInForce && push != null ? null : Make(device, "spring", DirectInputApi.Spring, 0, 0, 0, DirectInputApi.Full, DirectInputApi.Full, 0);
            DirectInputEffect damper = Make(device, "damper", DirectInputApi.Damper, 0, 0, 0, DirectInputApi.Full, DirectInputApi.Full, 0);
            DirectInputEffect shake = Make(device, "sine", DirectInputApi.Sine, 0, 0, 0, StillPeriod);
            try
            {
                status.effects = "constant force " + Known(push) + ", spring " + (spring == null && push != null ? "as part of the constant force" : Known(spring)) + ", damper " + Known(damper)
                    + ", vibration " + (shake == null && push != null ? "as part of the constant force" : Known(shake));
                WheelForceLog.Write("effects: " + status.effects);
                if (push == null && spring == null)
                {
                    status.state = "the wheel refuses the effects (" + DirectInputErrors.Name(status.error) + ")";
                    return;
                }
                status.state = "connected";
                status.ready = true;
                Loop(device, push, spring, damper, shake);
            }
            finally
            {
                push?.Dispose();
                spring?.Dispose();
                damper?.Dispose();
                shake?.Dispose();
            }
        }

        private void Loop(IntPtr device, DirectInputEffect push, DirectInputEffect spring, DirectInputEffect damper, DirectInputEffect shake)
        {
            DirectInputApi.Plain acquire = DirectInputApi.Function<DirectInputApi.Plain>(device, DirectInputApi.DeviceAcquire);
            DirectInputApi.GetState motor = DirectInputApi.Function<DirectInputApi.GetState>(device, DirectInputApi.DeviceGetForceState);
            WheelForceLimiter limiter = default;
            Stopwatch clock = Stopwatch.StartNew();
            double before = 0.0;
            double turn = 0.0;
            double nextSummary = 0.0;
            float strongest = 0f;
            int failures = 0;
            while (!stop && failures < FailuresBeforeReopening)
            {
                double time = clock.Elapsed.TotalSeconds;
                float dt = (float)Math.Min(0.05, time - before);
                before = time;
                WheelForces target;
                lock (gate)
                {
                    // When the game hangs or loads, the wheel must not keep the last force.
                    target = unchecked(Environment.TickCount - wantedAt) < StaleMilliseconds ? wanted : default;
                }
                WheelForces f = limiter.Next(target, dt, spring == null, profile.most);
                if (shake == null)
                {
                    turn = (turn + f.vibrationHz * dt) % 1.0;
                    f.push = Math.Max(-profile.most, Math.Min(profile.most, f.push + f.vibration * (float)Math.Sin(turn * TwoPi)));
                }
                status.now = f.push;
                strongest = Math.Max(strongest, Math.Max(Math.Abs(f.push), Math.Max(f.spring, f.vibration)));
                int result = Send(push, spring, damper, shake, f);
                if (result >= 0)
                {
                    failures = 0;
                }
                else
                {
                    // Lost for a moment (another program, a driver reset): take it back and start the effects again.
                    failures++;
                    status.Error("send a force", result);
                    if (failures == 1)
                    {
                        WheelForceLog.Result("send a force", result);
                    }
                    int taken = acquire(device);
                    if (taken >= 0)
                    {
                        push?.Restart();
                        spring?.Restart();
                        damper?.Restart();
                        shake?.Restart();
                    }
                    else if (failures == 1)
                    {
                        WheelForceLog.Result("take the wheel again", taken);
                    }
                }
                if (time >= nextSummary)
                {
                    nextSummary = time + SummaryMilliseconds / 1000.0;
                    Summary(device, motor, push, spring, damper, shake, strongest);
                    strongest = 0f;
                }
                DirectInputApi.Pump();
                Thread.Sleep(UpdateMilliseconds);
            }
            status.ready = false;
            if (!stop)
            {
                status.state = "the wheel stopped answering, trying again (" + DirectInputErrors.Name(status.error) + ")";
                WheelForceLog.Write(status.state);
            }
        }

        private void Summary(IntPtr device, DirectInputApi.GetState motor, DirectInputEffect push, DirectInputEffect spring, DirectInputEffect damper, DirectInputEffect shake, float strongest)
        {
            int asked = motor(device, out uint flags);
            string motorText = asked >= 0 ? DirectInputErrors.Motor(flags) : "unknown (" + DirectInputErrors.Name(asked) + ")";
            string playing = "constant force " + Playing(push) + ", spring " + Playing(spring) + ", damper " + Playing(damper) + ", vibration " + Playing(shake);
            bool changed = playing != status.playing || motorText != status.motor;
            status.playing = playing;
            status.motor = motorText;
            if (changed || strongest > 0.01f)
            {
                WheelForceLog.Write("strongest force in the last seconds " + (strongest * 100f).ToString("0") + " %, motor: " + motorText + "; " + playing);
            }
        }

        private static string Known(DirectInputEffect effect)
        {
            return effect != null ? "yes" : "no";
        }

        private static string Playing(DirectInputEffect effect)
        {
            return effect == null ? "-" : effect.IsPlaying ? "playing" : "STOPPED";
        }

        private static int Send(DirectInputEffect push, DirectInputEffect spring, DirectInputEffect damper, DirectInputEffect shake, in WheelForces f)
        {
            int result = 0;
            if (push != null)
            {
                // DirectInput's direction is where the force comes from, so a push to the right has a negative size.
                result = Math.Min(result, push.Send(Step, -Size(f.push)));
            }
            if (spring != null)
            {
                int k = Size(f.spring);
                result = Math.Min(result, spring.Send(Step, 0, k, k, DirectInputApi.Full, DirectInputApi.Full));
            }
            if (damper != null)
            {
                int k = Size(f.damper);
                result = Math.Min(result, damper.Send(Step, 0, k, k, DirectInputApi.Full, DirectInputApi.Full));
            }
            if (shake != null)
            {
                // The speed of the vibration is only sent while there is something to feel, in steps of 2 ms.
                int period = (int)(1000000f / Math.Max(1f, f.vibrationHz)) / 2000 * 2000;
                int size = Size(f.vibration);
                result = Math.Min(result, size >= Step ? shake.Send(Step, size, 0, 0, period) : shake.Send(1, 0, 0, 0, StillPeriod));
            }
            return result;
        }

        private static int Size(float share)
        {
            return (int)(Math.Max(-1f, Math.Min(1f, share)) * DirectInputApi.Full);
        }
    }
}
#endif
