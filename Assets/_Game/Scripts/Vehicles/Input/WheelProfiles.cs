using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.HID;

namespace CityGame.Vehicles
{
    /// <summary>Which HID axes steer, accelerate and brake. Names as in the HID descriptor: x, y, z, rx, ry, rz, slider.</summary>
    public readonly struct WheelAxes
    {
        public readonly string steer;
        public readonly string throttle;
        public readonly string brake;
        /// <summary>True when the pedals send their highest number while released (most Thrustmaster and Logitech pedals).</summary>
        public readonly bool pedalsRestHigh;

        public WheelAxes(string steer, string throttle, string brake, bool pedalsRestHigh)
        {
            this.steer = steer;
            this.throttle = throttle;
            this.brake = brake;
            this.pedalsRestHigh = pedalsRestHigh;
        }
    }

    /// <summary>What is known about a make of steering wheel before the player calibrated it.</summary>
    public sealed class WheelProfile
    {
        public const float LongRange = 900f;
        public const float OtherRange = 540f;

        public readonly string name;
        public readonly int vendor;
        public readonly int[] products;
        /// <summary>Rotation lock to lock in degrees that is assumed until the player sets or measures it.</summary>
        public readonly float range;
        /// <summary>Possible axis layouts, the likeliest first; the first one whose axes all exist on the device is used.</summary>
        public readonly WheelAxes[] layouts;

        public WheelProfile(string name, int vendor, int[] products, float range, params WheelAxes[] layouts)
        {
            this.name = name;
            this.vendor = vendor;
            this.products = products;
            this.range = range;
            this.layouts = layouts;
        }
    }

    /// <summary>
    /// The known steering wheels and how to recognise them. USB ids come from the Linux kernel (hid-ids.h) and SDL's wheel list, the axis
    /// layouts from Oversteer and hid-tmff2 (see docs/DECISIONS.md). They are typical values: the setup in the game always wins.
    /// </summary>
    public static class WheelProfiles
    {
        public const int Thrustmaster = 0x044F;
        public const int Logitech = 0x046D;
        public const int Moza = 0x346E;
        public const int Fanatec = 0x0EB7;

        private static readonly WheelAxes RzThrottle = new WheelAxes("x", "rz", "y", true);
        private static readonly WheelAxes ZThrottle = new WheelAxes("x", "z", "rz", true);
        private static readonly WheelAxes YThrottle = new WheelAxes("x", "y", "z", true);
        private static readonly WheelAxes YThrottleRzBrake = new WheelAxes("x", "y", "rz", true);
        private static readonly WheelAxes ZThrottleLow = new WheelAxes("x", "z", "rz", false);
        private static readonly WheelAxes YThrottleLow = new WheelAxes("x", "y", "rz", false);

        public static readonly WheelProfile[] All =
        {
            new WheelProfile("Thrustmaster T150", Thrustmaster, new[] { 0xB677 }, WheelProfile.LongRange, RzThrottle, ZThrottle),
            new WheelProfile("Thrustmaster TMX", Thrustmaster, new[] { 0xB67F }, WheelProfile.LongRange, RzThrottle, ZThrottle),
            new WheelProfile("Thrustmaster T248", Thrustmaster, new[] { 0xB696 }, WheelProfile.LongRange, RzThrottle, ZThrottle),
            new WheelProfile("Thrustmaster T300", Thrustmaster, new[] { 0xB66D, 0xB66E, 0xB66F }, WheelProfile.LongRange, RzThrottle, ZThrottle),
            new WheelProfile("Thrustmaster T500", Thrustmaster, new[] { 0xB65E }, WheelProfile.LongRange, RzThrottle, ZThrottle),
            new WheelProfile("Thrustmaster TX / TS", Thrustmaster, new[] { 0xB664, 0xB669, 0xB689, 0xB691, 0xB692 }, WheelProfile.LongRange, RzThrottle, ZThrottle),
            new WheelProfile("Logitech G29", Logitech, new[] { 0xC24F, 0xC260 }, WheelProfile.LongRange, ZThrottle, YThrottleRzBrake),
            new WheelProfile("Logitech G920", Logitech, new[] { 0xC261, 0xC262 }, WheelProfile.LongRange, YThrottle, YThrottleRzBrake),
            new WheelProfile("Logitech G923 (PlayStation)", Logitech, new[] { 0xC266, 0xC267 }, WheelProfile.LongRange, ZThrottle, YThrottleRzBrake),
            new WheelProfile("Logitech G923 (Xbox)", Logitech, new[] { 0xC26D, 0xC26E }, WheelProfile.LongRange, YThrottle, YThrottleRzBrake),
            new WheelProfile("Logitech G25 / G27", Logitech, new[] { 0xC299, 0xC29B }, WheelProfile.LongRange, ZThrottle, YThrottleRzBrake),
            new WheelProfile("Moza R3", Moza, new[] { 0x0005, 0x0015 }, WheelProfile.LongRange, ZThrottleLow, YThrottleLow),
            new WheelProfile("Moza R5", Moza, new[] { 0x0004, 0x0014 }, WheelProfile.LongRange, ZThrottleLow, YThrottleLow),
            new WheelProfile("Moza R9", Moza, new[] { 0x0002, 0x0012 }, WheelProfile.LongRange, ZThrottleLow, YThrottleLow),
            new WheelProfile("Moza R12", Moza, new[] { 0x0006, 0x0016 }, WheelProfile.LongRange, ZThrottleLow, YThrottleLow)
        };

        /// <summary>The profile for a USB vendor and product id, or null when the wheel is not known.</summary>
        public static WheelProfile Find(int vendor, int product)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].vendor == vendor && Array.IndexOf(All[i].products, product) >= 0)
                {
                    return All[i];
                }
            }
            return null;
        }

        public static WheelProfile Find(InputDevice device)
        {
            return ReadIds(device, out int vendor, out int product) ? Find(vendor, product) : null;
        }

        /// <summary>USB vendor and product id from the device description. False when it has none (an XInput controller).</summary>
        public static bool ReadIds(InputDevice device, out int vendor, out int product)
        {
            string caps = device.description.capabilities;
            vendor = ReadNumber(caps, "\"vendorId\":");
            product = ReadNumber(caps, "\"productId\":");
            return vendor >= 0 && product >= 0;
        }

        /// <summary>True for anything that is probably a steering wheel: a known id, an XInput wheel, or a telling name.</summary>
        public static bool LooksLikeWheel(InputDevice device)
        {
            if (Find(device) != null || IsXInputWheel(device))
            {
                return true;
            }
            if (ReadIds(device, out int vendor, out _) && (vendor == Moza || vendor == Fanatec))
            {
                return true;
            }
            string product = device.description.product ?? string.Empty;
            return product.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) >= 0
                || product.IndexOf("racing", StringComparison.OrdinalIgnoreCase) >= 0
                || product.IndexOf("racer", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Wheels in Xbox mode show up as a gamepad with XInput sub type 2 (wheel).</summary>
        public static bool IsXInputWheel(InputDevice device)
        {
            return device is Gamepad && device.description.interfaceName == "XInput"
                && ReadNumber(device.description.capabilities, "\"subType\":") == 2;
        }

        /// <summary>
        /// The rotation range the device itself reports, or 0. A few wheels describe their steering axis in degrees (physical
        /// minimum and maximum of the HID descriptor); most only repeat the raw numbers there, which says nothing.
        /// </summary>
        public static float ReportedRange(InputDevice device)
        {
            if (device.description.interfaceName != "HID" || string.IsNullOrEmpty(device.description.capabilities))
            {
                return 0f;
            }
            HID.HIDElementDescriptor[] elements = Elements(device);
            for (int i = 0; elements != null && i < elements.Length; i++)
            {
                HID.HIDElementDescriptor e = elements[i];
                if (e.usagePage == HID.UsagePage.GenericDesktop && e.usage == (int)HID.GenericDesktop.X)
                {
                    float span = e.physicalMax - (float)e.physicalMin;
                    bool sameAsRaw = e.physicalMin == e.logicalMin && e.physicalMax == e.logicalMax;
                    bool plausible = span >= WheelSettings.MinRange && span <= WheelSettings.MaxRange && Mathf.Approximately(span % 90f, 0f);
                    return plausible && !sameAsRaw ? span : 0f;
                }
            }
            return 0f;
        }

        /// <summary>The HID elements of a device, or null when its description cannot be read.</summary>
        public static HID.HIDElementDescriptor[] Elements(InputDevice device)
        {
            try
            {
                return HID.HIDDeviceDescriptor.FromJson(device.description.capabilities).elements;
            }
            catch (Exception)
            {
                // Not HID, or written by a driver in a way the package cannot read: simply unknown.
                return null;
            }
        }

        private static int ReadNumber(string text, string key)
        {
            int at = string.IsNullOrEmpty(text) ? -1 : text.IndexOf(key, StringComparison.Ordinal);
            if (at < 0)
            {
                return -1;
            }
            at += key.Length;
            while (at < text.Length && text[at] == ' ')
            {
                at++;
            }
            int value = 0;
            bool any = false;
            while (at < text.Length && char.IsDigit(text[at]))
            {
                value = value * 10 + (text[at] - '0');
                any = true;
                at++;
            }
            return any ? value : -1;
        }
    }
}
