#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace CityGame.Vehicles
{
    /// <summary>Looks up the game controllers Windows knows and picks the one that gets the forces. Only looks, sends nothing.</summary>
    internal static class DirectInputDevices
    {
        private const uint TypeMask = 0xFF;
        private const uint TypeDriving = 0x16;

        private static readonly DirectInputApi.OnDevice Callback = OnDevice;

        [ThreadStatic] private static List<Found> filling;
        [ThreadStatic] private static bool force;

        public struct Found
        {
            public Guid instance;
            public string name;
            public int vendor;
            public int product;
            public bool driving;
            public bool force;

            public override string ToString()
            {
                return name + " (" + WheelForceLog.Ids(vendor, product) + (driving ? ", a steering wheel" : string.Empty) + (force ? ", force feedback" : ", no force feedback") + ")";
            }
        }

        public static int Open(out IntPtr input)
        {
            return DirectInputApi.DirectInput8Create(DirectInputApi.GetModuleHandleW(null), DirectInputApi.Version, ref DirectInputApi.InterfaceInput8, out input, IntPtr.Zero);
        }

        /// <summary>All connected game controllers; asks twice, because only the second question tells which have force feedback.</summary>
        public static int Find(IntPtr input, out List<Found> found)
        {
            found = new List<Found>();
            filling = found;
            force = false;
            DirectInputApi.EnumDevices list = DirectInputApi.Function<DirectInputApi.EnumDevices>(input, DirectInputApi.InputEnumDevices);
            int result = list(input, DirectInputApi.GameControllers, Callback, IntPtr.Zero, DirectInputApi.AttachedOnly);
            if (result >= 0)
            {
                force = true;
                result = list(input, DirectInputApi.GameControllers, Callback, IntPtr.Zero, DirectInputApi.AttachedOnly | DirectInputApi.WithForceFeedback);
            }
            filling = null;
            return result;
        }

        [AOT.MonoPInvokeCallback(typeof(DirectInputApi.OnDevice))]
        private static int OnDevice(IntPtr pointer, IntPtr reference)
        {
            DirectInputApi.DeviceInstance d = Marshal.PtrToStructure<DirectInputApi.DeviceInstance>(pointer);
            for (int i = 0; i < filling.Count; i++)
            {
                if (filling[i].instance == d.instance)
                {
                    Found known = filling[i];
                    known.force |= force;
                    filling[i] = known;
                    return 1;
                }
            }
            // The first four bytes of a USB device's product id: vendor in the low half, product in the high half.
            int ids = BitConverter.ToInt32(d.product.ToByteArray(), 0);
            filling.Add(new Found
            {
                instance = d.instance, name = d.productName, vendor = ids & 0xFFFF, product = (ids >> 16) & 0xFFFF, driving = (d.type & TypeMask) == TypeDriving, force = force
            });
            return 1;
        }

        /// <summary>
        /// Which device gets the forces: the wheel itself, or another device of the same maker that takes forces (a wheel base and its rim or
        /// pedals can be separate devices), or, when the
        /// wheel itself takes none or its ids are not known, the only steering wheel with force feedback. Never a gamepad.
        /// </summary>
        public static int Choose(List<Found> found, int vendor, int product, out string why)
        {
            int sameMaker = -1;
            int wheels = 0;
            int lastWheel = -1;
            bool seen = false;
            for (int i = 0; i < found.Count; i++)
            {
                Found d = found[i];
                bool same = d.vendor == vendor && d.product == product;
                seen |= same;
                if (!d.force)
                {
                    continue;
                }
                if (same)
                {
                    why = "it is the wheel in use";
                    return i;
                }
                if (d.vendor == vendor && (sameMaker < 0 || d.driving))
                {
                    sameMaker = i;
                }
                if (d.driving)
                {
                    wheels++;
                    lastWheel = i;
                }
            }
            if (sameMaker >= 0)
            {
                why = "the wheel in use takes no forces, this one of the same maker does";
                return sameMaker;
            }
            if (wheels == 1 && (seen || vendor == 0))
            {
                why = "it is the only steering wheel with force feedback";
                return lastWheel;
            }
            why = seen ? "Windows knows no force feedback for this wheel (is the maker's driver or program installed?)" : "Windows does not list this wheel as a game controller";
            return -1;
        }

        public static string NameOf(List<Found> found, int vendor, int product)
        {
            for (int i = 0; i < found.Count; i++)
            {
                if (found[i].vendor == vendor && found[i].product == product)
                {
                    return found[i].name + " (" + WheelForceLog.Ids(vendor, product) + ")";
                }
            }
            return WheelForceLog.Ids(vendor, product);
        }
    }

    /// <summary>DirectInput's numbers in words.</summary>
    internal static class DirectInputErrors
    {
        public static string Name(int result)
        {
            return result.ToString("X8") + " " + Meaning(result);
        }

        private static string Meaning(int result)
        {
            switch (unchecked((uint)result))
            {
                case 0: return "ok";
                case 1: return "ok, nothing changed";
                case 2: return "ok, the wheel is not attached yet";
                case 3: return "stored but not sent to the wheel";
                case 8: return "ok, some numbers were rounded";
                case 0x80004001: return "not supported by the driver";
                case 0x80004002: return "interface not supported";
                case 0x80004005: return "failed";
                case 0x80040154: return "the force driver is not registered";
                case 0x80040201: return "the wheel's memory is full";
                case 0x80040202: return "not all information fitted";
                case 0x80040203: return "the effect is not in the wheel";
                case 0x80040204: return "effects still exist";
                case 0x80040205: return "no exclusive access";
                case 0x80040206: return "the effect is incomplete";
                case 0x80040208: return "the effect is playing";
                case 0x80040209: return "the wheel is unplugged";
                case 0x8004020A: return "the report is full";
                case 0x800401F0: return "COM was not started";
                case 0x80070002: return "not found";
                case 0x80070005: return "another program has priority";
                case 0x80070006: return "wrong window handle";
                case 0x8007000C: return "the wheel is not taken";
                case 0x8007000E: return "out of memory";
                case 0x80070015: return "not ready";
                case 0x8007001E: return "the wheel was lost";
                case 0x80070057: return "wrong parameter";
                case 0x800700AA: return "already taken";
                case 0x80010106: return "COM already runs in another mode, which is fine";
                default: return result >= 0 ? "ok" : "unknown error";
            }
        }

        /// <summary>The state of the wheel's motor.</summary>
        public static string Motor(uint flags)
        {
            string text = (flags & 0x80000000) != 0 ? "LOST" : (flags & 0x10) != 0 ? "on" : (flags & 0x20) != 0 ? "OFF" : "unknown";
            text += (flags & 0x80) != 0 ? ", NO POWER" : (flags & 0x40) != 0 ? ", power" : string.Empty;
            text += (flags & 0x200) != 0 ? ", safety switch off" : string.Empty;
            text += (flags & 0x800) != 0 ? ", FORCE SWITCH OFF" : string.Empty;
            text += (flags & 0x4) != 0 ? ", paused" : string.Empty;
            text += (flags & 0x1) != 0 ? ", no effects" : string.Empty;
            return text + " (" + flags.ToString("X") + ")";
        }
    }
}
#endif
