#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;

namespace CityGame.Vehicles
{
    /// <summary>One effect on the steering axis that plays all the time; only its numbers change. Keeps its own unmanaged memory, so an
    /// update allocates nothing.</summary>
    internal sealed class DirectInputEffect : IDisposable
    {
        private readonly int count;
        private readonly int[] sent;
        private readonly DirectInputApi.PointerAndFlags setParameters;
        private readonly DirectInputApi.TwoNumbers start;
        private readonly DirectInputApi.GetState status;
        private IntPtr effect;
        private IntPtr block;
        private IntPtr numbers;
        private IntPtr axisAndDirection;

        private DirectInputEffect(IntPtr device, Guid kind, int[] first, out int result)
        {
            count = first.Length;
            sent = new int[count];
            numbers = Marshal.AllocHGlobal(count * 4);
            axisAndDirection = Marshal.AllocHGlobal(8);
            block = Marshal.AllocHGlobal(Marshal.SizeOf<DirectInputApi.Effect>());
            Marshal.WriteInt32(axisAndDirection, 0, 0);
            Marshal.WriteInt32(axisAndDirection, 4, 1);
            for (int i = 0; i < count; i++)
            {
                sent[i] = first[i];
                Marshal.WriteInt32(numbers, i * 4, first[i]);
            }
            Marshal.StructureToPtr(new DirectInputApi.Effect
            {
                size = (uint)Marshal.SizeOf<DirectInputApi.Effect>(), flags = DirectInputApi.EffectObjectOffsets | DirectInputApi.EffectCartesian,
                duration = DirectInputApi.Infinite, gain = DirectInputApi.Full, triggerButton = DirectInputApi.Infinite, axisCount = 1,
                axes = axisAndDirection, directions = IntPtr.Add(axisAndDirection, 4), parametersSize = (uint)(count * 4), parameters = numbers
            }, block, false);
            result = DirectInputApi.Function<DirectInputApi.CreateEffect>(device, DirectInputApi.DeviceCreateEffect)(device, ref kind, block, out effect, IntPtr.Zero);
            if (result >= 0 && effect != IntPtr.Zero)
            {
                setParameters = DirectInputApi.Function<DirectInputApi.PointerAndFlags>(effect, DirectInputApi.EffectSetParameters);
                start = DirectInputApi.Function<DirectInputApi.TwoNumbers>(effect, DirectInputApi.EffectStart);
                status = DirectInputApi.Function<DirectInputApi.GetState>(effect, DirectInputApi.EffectGetStatus);
                result = start(effect, 1, 0);
            }
        }

        /// <summary>Makes and starts an effect, or returns null when this wheel does not know it.</summary>
        public static DirectInputEffect Create(IntPtr device, Guid kind, out int result, params int[] first)
        {
            DirectInputEffect made = new DirectInputEffect(device, kind, first, out result);
            if (result >= 0 && made.start != null)
            {
                return made;
            }
            made.Dispose();
            return null;
        }

        /// <summary>What the driver says, not what we hope.</summary>
        public bool IsPlaying => status(effect, out uint flags) >= 0 && (flags & DirectInputApi.StatusPlaying) != 0;

        public void Restart()
        {
            start(effect, 1, 0);
        }

        /// <summary>Sends new numbers when one changed enough to feel. Returns DirectInput's result (negative = failed).</summary>
        public int Send(int step, int a, int b = 0, int c = 0, int d = 0, int e = 0, int f = 0)
        {
            bool changed = Put(0, a, step) | Put(1, b, step) | Put(2, c, step) | Put(3, d, step) | Put(4, e, step) | Put(5, f, step);
            return changed ? setParameters(effect, block, DirectInputApi.ParametersTypeSpecific) : 0;
        }

        private bool Put(int index, int value, int step)
        {
            if (index >= count || value == sent[index] || (Math.Abs(value - sent[index]) < step && value != 0))
            {
                return false;
            }
            sent[index] = value;
            Marshal.WriteInt32(numbers, index * 4, value);
            return true;
        }

        public void Dispose()
        {
            DirectInputApi.Free(ref effect);
            Marshal.FreeHGlobal(block);
            Marshal.FreeHGlobal(numbers);
            Marshal.FreeHGlobal(axisAndDirection);
            block = IntPtr.Zero;
            numbers = IntPtr.Zero;
            axisAndDirection = IntPtr.Zero;
        }
    }
}
#endif
