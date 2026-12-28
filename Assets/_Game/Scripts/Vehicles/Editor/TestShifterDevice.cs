using System;
using System.Runtime.InteropServices;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// A pretend USB joystick with eight buttons for the self-tests, one of them pressed at most, like an H-shifter on its own cable. With the
    /// usb ids of a wheel the game takes it for that wheel.
    /// </summary>
    public sealed class TestShifterDevice : IDisposable
    {
        public const int Buttons = 8;
        private const int ReportSize = 8;
        private const int ButtonByte = 7;
        private const ushort Middle = 32768;

        [StructLayout(LayoutKind.Explicit, Size = ReportSize)]
        private struct Report : IInputStateTypeInfo
        {
            [FieldOffset(0)] public byte id;
            [FieldOffset(1)] public ushort x;
            [FieldOffset(3)] public ushort y;
            [FieldOffset(5)] public ushort rz;
            [FieldOffset(ButtonByte)] public byte buttons;

            public FourCC format => new FourCC('H', 'I', 'D');
        }

        public TestShifterDevice(string product, int vendor, int productId)
        {
            HID.GenericDesktop[] axes = { HID.GenericDesktop.X, HID.GenericDesktop.Y, HID.GenericDesktop.Rz };
            HID.HIDDeviceDescriptor descriptor = new HID.HIDDeviceDescriptor
            {
                vendorId = vendor, productId = productId, usagePage = HID.UsagePage.GenericDesktop, usage = (int)HID.GenericDesktop.Joystick,
                inputReportSize = ReportSize, elements = new HID.HIDElementDescriptor[axes.Length + Buttons], collections = new HID.HIDCollectionDescriptor[0]
            };
            for (int i = 0; i < axes.Length; i++)
            {
                descriptor.elements[i] = new HID.HIDElementDescriptor
                {
                    usagePage = HID.UsagePage.GenericDesktop, usage = (int)axes[i], logicalMin = 0, logicalMax = 65535, physicalMin = 0, physicalMax = 65535,
                    reportType = HID.HIDReportType.Input, reportId = 1, reportSizeInBits = 16, reportOffsetInBits = (1 + i * 2) * 8
                };
            }
            for (int i = 0; i < Buttons; i++)
            {
                descriptor.elements[axes.Length + i] = new HID.HIDElementDescriptor
                {
                    usagePage = HID.UsagePage.Button, usage = i + 1, logicalMin = 0, logicalMax = 1, reportType = HID.HIDReportType.Input, reportId = 1,
                    reportSizeInBits = 1, reportOffsetInBits = ButtonByte * 8 + i
                };
            }
            Device = InputSystem.AddDevice(new InputDeviceDescription
            {
                interfaceName = "HID", manufacturer = "Test", product = product, capabilities = descriptor.ToJson()
            });
        }

        public InputDevice Device { get; }

        /// <summary>The binding path of a button, counted from 1.</summary>
        public string Path(int button)
        {
            return WheelPaddles.Button(Device, button).path;
        }

        /// <summary>Holds this button (from 1) and lets go of the others; 0 lets go of all. Arrives with the next input update.</summary>
        public void Hold(int button)
        {
            InputSystem.QueueStateEvent(Device, new Report { id = 1, x = Middle, y = Middle, rz = Middle, buttons = (byte)(button > 0 ? 1 << (button - 1) : 0) });
        }

        public void Dispose()
        {
            if (Device.added)
            {
                InputSystem.RemoveDevice(Device);
            }
        }
    }
}
