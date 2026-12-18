#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Force feedback through DirectInput, which the drivers of Thrustmaster, Logitech, Moza and most other wheels support.
    /// UNVERIFIED: written from the documentation, never tried on a real wheel. Everything runs on its own thread, because looking
    /// for devices can take seconds and some wheels answer slowly; the game only leaves the newest forces here. Every failure ends in
    /// "no force feedback" with the reason in the raw input view, never in an error for the player.
    /// </summary>
    public sealed class DirectInputForce : IWheelForce, IDisposable
    {
        private const int UpdateMilliseconds = 8;
        private const int Step = 40;
        private const int FailuresBeforeGivingUp = 50;
        private const int StopMilliseconds = 1000;
        private const uint AxisAnyInstance = 0x00FFFF03;
        private const int StillPeriod = 40000;

        private readonly object gate = new object();
        private readonly int vendor;
        private readonly int product;
        private readonly IntPtr window;
        private readonly Thread thread;
        private volatile bool stop;
        private volatile bool ready;
        private volatile string state = "starting";
        private WheelForces wanted;

        /// <summary>Starts looking for the wheel with these USB ids. Call on the main thread while the game has the focus.</summary>
        public DirectInputForce(int vendor, int product, IntPtr window)
        {
            this.vendor = vendor;
            this.product = product;
            this.window = window;
            thread = new Thread(Work) { IsBackground = true, Name = "Wheel force feedback" };
            thread.Start();
        }

        private delegate bool Found(in DirectInputApi.DeviceInstance device);

        public static IntPtr GameWindow => DirectInputApi.GetActiveWindow();

        public bool Available => ready;
        public string State => state;

        public void Apply(in WheelForces forces)
        {
            lock (gate)
            {
                wanted = forces;
            }
        }

        public void Stop()
        {
            Apply(default);
        }

        public void Dispose()
        {
            stop = true;
            thread.Join(StopMilliseconds);
        }

        /// <summary>Names of the force feedback devices Windows knows. Only looks, sends nothing. Returns DirectInput's result.</summary>
        public static int List(List<string> names)
        {
            int result = Open(out IntPtr input);
            if (result >= 0)
            {
                result = Enumerate(input, (in DirectInputApi.DeviceInstance d) =>
                {
                    names.Add(d.productName);
                    return false;
                });
            }
            DirectInputApi.Free(ref input);
            return result;
        }

        private static int Open(out IntPtr input)
        {
            return DirectInputApi.DirectInput8Create(DirectInputApi.GetModuleHandleW(null), DirectInputApi.Version, ref DirectInputApi.InterfaceInput8, out input, IntPtr.Zero);
        }

        private static int Enumerate(IntPtr input, Found found)
        {
            DirectInputApi.OnDevice callback = (pointer, reference) => found(Marshal.PtrToStructure<DirectInputApi.DeviceInstance>(pointer)) ? 0 : 1;
            int result = DirectInputApi.Function<DirectInputApi.EnumDevices>(input, DirectInputApi.InputEnumDevices)(input, DirectInputApi.GameControllers, callback, IntPtr.Zero,
                DirectInputApi.AttachedOnly | DirectInputApi.WithForceFeedback);
            GC.KeepAlive(callback);
            return result;
        }

        private void Work()
        {
            IntPtr input = IntPtr.Zero;
            IntPtr device = IntPtr.Zero;
            try
            {
                if (!Failed(Open(out input), "DirectInput does not start") && Connect(input, out device))
                {
                    Play(device);
                }
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is MarshalDirectiveException || e is ArgumentException)
            {
                state = "not possible on this computer (" + e.GetType().Name + ")";
            }
            finally
            {
                ready = false;
                if (device != IntPtr.Zero)
                {
                    DirectInputApi.Function<DirectInputApi.OneNumber>(device, DirectInputApi.DeviceSendCommand)(device, DirectInputApi.CommandStopAll);
                    DirectInputApi.Function<DirectInputApi.Plain>(device, DirectInputApi.DeviceUnacquire)(device);
                }
                DirectInputApi.Free(ref device);
                DirectInputApi.Free(ref input);
            }
        }

        private bool Failed(int result, string what)
        {
            if (result >= 0)
            {
                return false;
            }
            state = what + " (" + result.ToString("X8") + ")";
            return true;
        }

        private bool Connect(IntPtr input, out IntPtr device)
        {
            device = IntPtr.Zero;
            Guid instance = Guid.Empty;
            // The first four bytes of a USB device's product id: vendor in the low half, product in the high half.
            int wantedId = (product << 16) | vendor;
            int listed = Enumerate(input, (in DirectInputApi.DeviceInstance d) =>
            {
                if (BitConverter.ToInt32(d.product.ToByteArray(), 0) != wantedId)
                {
                    return false;
                }
                instance = d.instance;
                return true;
            });
            if (Failed(listed, "the devices cannot be listed"))
            {
                return false;
            }
            if (instance == Guid.Empty)
            {
                state = "Windows knows no force feedback for this wheel (is the maker's driver installed?)";
                return false;
            }
            return !Failed(DirectInputApi.Function<DirectInputApi.CreateDevice>(input, DirectInputApi.InputCreateDevice)(input, ref instance, out device, IntPtr.Zero),
                "the wheel cannot be opened") && SetUp(device);
        }

        private bool SetUp(IntPtr device)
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
                if (Failed(DirectInputApi.Function<DirectInputApi.SetDataFormat>(device, DirectInputApi.DeviceSetDataFormat)(device, ref format), "the steering axis was refused"))
                {
                    return false;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(axisFormat);
                Marshal.FreeHGlobal(axis);
            }
            if (Failed(DirectInputApi.Function<DirectInputApi.WindowAndFlags>(device, DirectInputApi.DeviceSetCooperativeLevel)(device, window,
                DirectInputApi.Exclusive | DirectInputApi.Background), "another program holds the wheel"))
            {
                return false;
            }
            // The driver's own centring off: the game gives the spring. Not every driver allows it, which does no harm.
            DirectInputApi.PropertyNumber off = new DirectInputApi.PropertyNumber { size = (uint)Marshal.SizeOf<DirectInputApi.PropertyNumber>(), headerSize = 16 };
            DirectInputApi.Function<DirectInputApi.SetProperty>(device, DirectInputApi.DeviceSetProperty)(device, (IntPtr)DirectInputApi.PropertyAutoCentre, ref off);
            if (Failed(DirectInputApi.Function<DirectInputApi.Plain>(device, DirectInputApi.DeviceAcquire)(device), "the wheel cannot be taken"))
            {
                return false;
            }
            DirectInputApi.OneNumber command = DirectInputApi.Function<DirectInputApi.OneNumber>(device, DirectInputApi.DeviceSendCommand);
            command(device, DirectInputApi.CommandReset);
            command(device, DirectInputApi.CommandActuatorsOn);
            return true;
        }

        private void Play(IntPtr device)
        {
            DirectInputEffect push = DirectInputEffect.Create(device, DirectInputApi.ConstantForce, 0);
            DirectInputEffect spring = DirectInputEffect.Create(device, DirectInputApi.Spring, 0, 0, 0, DirectInputApi.Full, DirectInputApi.Full, 0);
            DirectInputEffect damper = DirectInputEffect.Create(device, DirectInputApi.Damper, 0, 0, 0, DirectInputApi.Full, DirectInputApi.Full, 0);
            DirectInputEffect shake = DirectInputEffect.Create(device, DirectInputApi.Sine, 0, 0, 0, StillPeriod);
            try
            {
                if (push == null && spring == null)
                {
                    state = "the wheel refuses the effects";
                    return;
                }
                state = "on (push " + Known(push) + ", spring " + Known(spring) + ", damper " + Known(damper) + ", vibration " + Known(shake) + ")";
                ready = true;
                DirectInputApi.Plain acquire = DirectInputApi.Function<DirectInputApi.Plain>(device, DirectInputApi.DeviceAcquire);
                int failures = 0;
                while (!stop && failures < FailuresBeforeGivingUp)
                {
                    WheelForces f;
                    lock (gate)
                    {
                        f = wanted;
                    }
                    if (Send(push, spring, damper, shake, f))
                    {
                        failures = 0;
                    }
                    else
                    {
                        // Lost for a moment (another program, a driver reset): take it back and start the effects again.
                        failures++;
                        if (acquire(device) >= 0)
                        {
                            push?.Restart();
                            spring?.Restart();
                            damper?.Restart();
                            shake?.Restart();
                        }
                    }
                    Thread.Sleep(UpdateMilliseconds);
                }
                if (!stop)
                {
                    state = "the wheel stopped answering";
                }
            }
            finally
            {
                push?.Dispose();
                spring?.Dispose();
                damper?.Dispose();
                shake?.Dispose();
            }
        }

        private static string Known(DirectInputEffect effect)
        {
            return effect != null ? "yes" : "no";
        }

        private static bool Send(DirectInputEffect push, DirectInputEffect spring, DirectInputEffect damper, DirectInputEffect shake, in WheelForces f)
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
            return result >= 0;
        }

        private static int Size(float share)
        {
            return (int)(Math.Max(-1f, Math.Min(1f, share)) * DirectInputApi.Full);
        }
    }
}
#endif
