#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The few parts of DirectInput 8 that force feedback needs. dinput8.dll is part of Windows, so nothing has to be added to the game.
    /// DirectInput is COM: every object starts with a pointer to its function table, and the functions are called through it by number
    /// (the order in dinput.h).
    /// </summary>
    internal static class DirectInputApi
    {
        public const uint Version = 0x0800;
        public const uint GameControllers = 4;
        public const uint AttachedOnly = 1;
        public const uint WithForceFeedback = 0x100;
        public const uint Exclusive = 1;
        public const uint Foreground = 4;
        public const uint Background = 8;
        public const uint ApartmentThreaded = 2;
        public const uint CommandReset = 1;
        public const uint CommandStopAll = 2;
        public const uint CommandActuatorsOn = 0x10;
        public const uint EffectObjectOffsets = 2;
        public const uint EffectCartesian = 0x10;
        public const uint ParametersTypeSpecific = 0x100;
        public const uint Infinite = 0xFFFFFFFF;
        public const int Full = 10000;
        public const int PropertyGain = 7;
        public const int PropertyAutoCentre = 9;

        // Function numbers.
        public const int Release = 2;
        public const int InputCreateDevice = 3;
        public const int InputEnumDevices = 4;
        public const int DeviceGetCapabilities = 3;
        public const int DeviceSetProperty = 6;
        public const int DeviceAcquire = 7;
        public const int DeviceUnacquire = 8;
        public const int DeviceSetDataFormat = 11;
        public const int DeviceSetCooperativeLevel = 13;
        public const int DeviceCreateEffect = 18;
        public const int DeviceGetForceState = 21;
        public const int DeviceSendCommand = 22;
        public const int EffectSetParameters = 6;
        public const int EffectStart = 7;
        public const int EffectGetStatus = 9;
        public const uint StatusPlaying = 1;

        public static Guid InterfaceInput8 = new Guid("BF798031-483A-4DA2-AA99-5D64ED369700");
        public static Guid AxisX = new Guid("A36D02E0-C9F3-11CF-BFC7-444553540000");
        public static Guid ConstantForce = new Guid("13541C20-8E33-11D0-9AD0-00A0C9A06E35");
        public static Guid Sine = new Guid("13541C23-8E33-11D0-9AD0-00A0C9A06E35");
        public static Guid Spring = new Guid("13541C27-8E33-11D0-9AD0-00A0C9A06E35");
        public static Guid Damper = new Guid("13541C28-8E33-11D0-9AD0-00A0C9A06E35");

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DeviceInstance
        {
            public uint size;
            public Guid instance;
            public Guid product;
            public uint type;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string instanceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string productName;
            public Guid forceDriver;
            public ushort usagePage;
            public ushort usage;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct ObjectFormat
        {
            public IntPtr guid;
            public uint offset;
            public uint type;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DataFormat
        {
            public uint size;
            public uint objectSize;
            public uint flags;
            public uint dataSize;
            public uint objectCount;
            public IntPtr objects;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Effect
        {
            public uint size;
            public uint flags;
            public uint duration;
            public uint samplePeriod;
            public uint gain;
            public uint triggerButton;
            public uint triggerRepeat;
            public uint axisCount;
            public IntPtr axes;
            public IntPtr directions;
            public IntPtr envelope;
            public uint parametersSize;
            public IntPtr parameters;
            public uint startDelay;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PropertyNumber
        {
            public uint size;
            public uint headerSize;
            public uint target;
            public uint how;
            public uint value;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Capabilities
        {
            public uint size;
            public uint flags;
            public uint type;
            public uint axes;
            public uint buttons;
            public uint hats;
            public uint forceSamplePeriod;
            public uint forceResolution;
            public uint firmware;
            public uint hardware;
            public uint forceDriver;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowMessage
        {
            public IntPtr window;
            public uint message;
            public IntPtr first;
            public IntPtr second;
            public uint time;
            public int x;
            public int y;
        }

        [DllImport("ole32.dll", ExactSpelling = true)]
        public static extern int CoInitializeEx(IntPtr reserved, uint mode);

        [DllImport("ole32.dll", ExactSpelling = true)]
        public static extern void CoUninitialize();

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int PeekMessageW(out WindowMessage message, IntPtr window, uint first, uint last, uint remove);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr DispatchMessageW(ref WindowMessage message);

        /// <summary>A thread that uses COM like this one has to handle its window messages, or other programs can wait for it.</summary>
        public static void Pump()
        {
            while (PeekMessageW(out WindowMessage message, IntPtr.Zero, 0, 0, 1) != 0)
            {
                DispatchMessageW(ref message);
            }
        }

        [DllImport("dinput8.dll", ExactSpelling = true)]
        public static extern int DirectInput8Create(IntPtr module, uint version, ref Guid wanted, out IntPtr input, IntPtr outer);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        public static extern IntPtr GetModuleHandleW(string name);

        [DllImport("user32.dll", ExactSpelling = true)]
        public static extern IntPtr GetActiveWindow();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int OnDevice(IntPtr deviceInstance, IntPtr reference);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int Plain(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int CreateDevice(IntPtr self, ref Guid instance, out IntPtr device, IntPtr outer);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int EnumDevices(IntPtr self, uint deviceClass, OnDevice callback, IntPtr reference, uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int SetProperty(IntPtr self, IntPtr property, ref PropertyNumber value);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int SetDataFormat(IntPtr self, ref DataFormat format);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int WindowAndFlags(IntPtr self, IntPtr window, uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int CreateEffect(IntPtr self, ref Guid kind, IntPtr effect, out IntPtr created, IntPtr outer);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int OneNumber(IntPtr self, uint value);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int PointerAndFlags(IntPtr self, IntPtr pointer, uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int GetCapabilities(IntPtr self, ref Capabilities capabilities);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int GetState(IntPtr self, out uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate int TwoNumbers(IntPtr self, uint first, uint second);

        /// <summary>A function of a COM object by its number.</summary>
        public static T Function<T>(IntPtr self, int number) where T : Delegate
        {
            IntPtr table = Marshal.ReadIntPtr(self);
            return Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(table, number * IntPtr.Size));
        }

        public static void Free(ref IntPtr self)
        {
            if (self != IntPtr.Zero)
            {
                Function<Plain>(self, Release)(self);
                self = IntPtr.Zero;
            }
        }
    }
}
#endif
