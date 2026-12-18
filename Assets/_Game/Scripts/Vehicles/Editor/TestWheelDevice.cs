using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// A pretend USB wheel for the self-tests. It is added with a real HID description (usb ids and 16 bit axes), so Unity builds exactly the
    /// layout it builds for real hardware, its deadzone included. Axes are set with the numbers the hardware would send (0..65535).
    /// </summary>
    public sealed class TestWheelDevice : IDisposable
    {
        private const int AxisMax = 65535;
        private const int FirstAxis = 2;
        private const int ReportSize = 12;

        /// <summary>The bytes the hardware sends: report number, up to four 16 bit axes, buttons.</summary>
        [StructLayout(LayoutKind.Explicit, Size = ReportSize)]
        private struct Report : IInputStateTypeInfo
        {
            [FieldOffset(0)] public byte id;
            [FieldOffset(FirstAxis)] public ushort axis0;
            [FieldOffset(FirstAxis + 2)] public ushort axis1;
            [FieldOffset(FirstAxis + 4)] public ushort axis2;
            [FieldOffset(FirstAxis + 6)] public ushort axis3;

            public FourCC format => new FourCC('H', 'I', 'D');
        }

        private readonly Dictionary<string, float> raw = new Dictionary<string, float>();
        private readonly string[] axes;

        public TestWheelDevice(string product, int vendor, int productId, float restPedals, int physicalDegrees, params string[] axes)
        {
            this.axes = axes;
            HID.HIDDeviceDescriptor descriptor = new HID.HIDDeviceDescriptor
            {
                vendorId = vendor, productId = productId, usagePage = HID.UsagePage.GenericDesktop, usage = (int)HID.GenericDesktop.Joystick,
                inputReportSize = ReportSize, elements = new HID.HIDElementDescriptor[axes.Length + 1], collections = new HID.HIDCollectionDescriptor[0]
            };
            for (int i = 0; i < axes.Length; i++)
            {
                bool steer = axes[i] == "x";
                descriptor.elements[i] = new HID.HIDElementDescriptor
                {
                    usagePage = HID.UsagePage.GenericDesktop, usage = (int)UsageOf(axes[i]), logicalMin = 0, logicalMax = AxisMax,
                    physicalMin = steer && physicalDegrees > 0 ? -physicalDegrees / 2 : 0, physicalMax = steer && physicalDegrees > 0 ? physicalDegrees / 2 : AxisMax,
                    reportType = HID.HIDReportType.Input, reportId = 1, reportSizeInBits = 16, reportOffsetInBits = (FirstAxis + i * 2) * 8
                };
                raw[axes[i]] = steer ? 0.5f : restPedals;
            }
            descriptor.elements[axes.Length] = new HID.HIDElementDescriptor
            {
                usagePage = HID.UsagePage.Button, usage = 1, logicalMin = 0, logicalMax = 1, reportType = HID.HIDReportType.Input, reportId = 1,
                reportSizeInBits = 1, reportOffsetInBits = (FirstAxis + 8) * 8
            };
            Device = InputSystem.AddDevice(new InputDeviceDescription
            {
                interfaceName = "HID", manufacturer = "Test", product = product, capabilities = descriptor.ToJson()
            });
        }

        public InputDevice Device { get; private set; }

        private static HID.GenericDesktop UsageOf(string axis)
        {
            return axis == "slider" ? HID.GenericDesktop.Slider : (HID.GenericDesktop)Enum.Parse(typeof(HID.GenericDesktop), char.ToUpperInvariant(axis[0]) + axis.Substring(1));
        }

        /// <summary>Sets axes to a share of their raw range (0 = lowest number, 1 = highest) and sends a report, like the hardware does.</summary>
        public void Send(params (string axis, float share)[] values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                raw[values[i].axis] = Mathf.Clamp01(values[i].share);
            }
            InputSystem.QueueStateEvent(Device, new Report { id = 1, axis0 = Raw(0), axis1 = Raw(1), axis2 = Raw(2), axis3 = Raw(3) });
            InputSystem.Update();
        }

        private ushort Raw(int index)
        {
            return index < axes.Length ? (ushort)Mathf.RoundToInt(raw[axes[index]] * AxisMax) : (ushort)0;
        }

        /// <summary>The steering as a share of its way: -1 full left, 1 full right.</summary>
        public void Steer(float share)
        {
            Send(("x", share * 0.5f + 0.5f));
        }

        public void Dispose()
        {
            if (Device != null && Device.added)
            {
                InputSystem.RemoveDevice(Device);
            }
        }
    }
}
