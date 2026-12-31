using System.Collections.Generic;
using CityGame.Core.EditorTools;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Steering wheels without hardware: pretend USB wheels with real HID descriptions go through the whole input code. Checks every
    /// profile, that Unity's own deadzone is gone, the steering at several rotation ranges, the pedals (turned round, combined, separate USB),
    /// the guided setup, the choice between devices and plugging in and out. The player's own wheel settings are put back afterwards.
    /// </summary>
    public static class SelfTestsWheelInput
    {
        private const string KeyChoice = "vehicles.wheel.device";

        public static void Run()
        {
            string choice = PlayerPrefs.GetString(KeyChoice, string.Empty);
            bool ignore = VehicleClientSettings.WheelIgnoresControllers;
            List<InputDevice> real = SetRealDevicesAside();
            try
            {
                VehicleWheelInput.Instance.ChooseAutomatic();
                Maths();
                Profiles();
                Steering();
                Pedals();
                Setup();
                CombinedPedals();
                SeparatePedals();
                Devices();
                Merging();
                SelfTestsGearStick.Run();
                SelfTestsClutch.Pedal();
            }
            finally
            {
                VehicleInputProcessing.Forget();
                PlayerPrefs.SetString(KeyChoice, choice);
                VehicleClientSettings.WheelIgnoresControllers = ignore;
                PlayerPrefs.Save();
                foreach (InputDevice device in real)
                {
                    InputSystem.AddDevice(device);
                }
                VehicleWheelInput.Instance.Attach();
            }
        }

        /// <summary>A wheel or controller that is really plugged in would be chosen instead of the pretend ones.</summary>
        private static List<InputDevice> SetRealDevicesAside()
        {
            List<InputDevice> real = new List<InputDevice>();
            foreach (InputDevice device in InputSystem.devices)
            {
                if (!(device is Keyboard) && !(device is Pointer))
                {
                    real.Add(device);
                }
            }
            foreach (InputDevice device in real)
            {
                InputSystem.RemoveDevice(device);
            }
            return real;
        }

        private static bool Near(float a, float b, float tolerance = 0.005f)
        {
            return Mathf.Abs(a - b) <= tolerance;
        }

        private static WheelReading Read()
        {
            VehicleWheelInput.Instance.TryRead(0.016f, out WheelReading reading);
            return reading;
        }

        // ---------------------------------------------------------------- sums

        private static void Maths()
        {
            SelfTests.Check(new WheelSettings().deadzone <= 0.01f && Near(new WheelSettings().smoothing, 0f), "wheel: default deadzone at most 1 %, smoothing off");
            bool smooth = true;
            foreach (float zone in new[] { 0f, 0.005f, 0.05f, 0.1f })
            {
                float before = -1f;
                for (int i = -1000; i <= 1000; i++)
                {
                    float v = WheelMath.Deadzone(i / 1000f, zone);
                    smooth &= v >= before - 1e-6f && v - before < 0.0025f;
                    before = v;
                }
                smooth &= Near(before, 1f, 1e-5f) && Near(WheelMath.Deadzone(zone, zone), 0f, 1e-5f) && Near(WheelMath.Deadzone(-1f, zone), -1f, 1e-5f);
            }
            SelfTests.Check(smooth, "wheel: the deadzone has no jump at its edge and the ends still reach 100 %");

            bool oneToOne = true;
            foreach (float range in new[] { 270f, 540f, 900f, 1080f })
            {
                WheelSettings s = new WheelSettings { range = range, deadzone = 0f };
                for (int degrees = -(int)range / 2; degrees <= range / 2; degrees += 15)
                {
                    float raw = degrees / (range * 0.5f);
                    float angle = WheelMath.Angle(WheelMath.Steer(raw, -1f, 0f, 1f), range);
                    oneToOne &= Near(angle, degrees, 0.01f) && Near(WheelMath.Lock(angle, s), raw, 1e-4f);
                }
            }
            SelfTests.Check(oneToOne, "wheel: at 270, 540, 900 and 1080 degrees the angle is the real one and the steering a straight line");

            WheelSettings soft = new WheelSettings { range = 1080f, carRange = 540f };
            SelfTests.Check(Near(WheelMath.Lock(135f, soft), 0.5f) && Near(WheelMath.Lock(270f, soft), 1f) && Near(WheelMath.Lock(540f, soft), 1f),
                "wheel: a car range of 540 on a 1080 wheel steers fully at 270 degrees and stays there (soft lock)");
            WheelSettings curve = new WheelSettings { range = 900f, steerCurve = 2f };
            SelfTests.Check(Near(WheelMath.Lock(-225f, curve), -0.25f) && Near(WheelMath.Lock(450f, curve), 1f), "wheel: the curve calms the middle and keeps the ends and the side");
            WheelSettings strong = new WheelSettings { range = 900f, sensitivity = 2f };
            SelfTests.Check(Near(WheelMath.Lock(90f, strong), 0.4f), "wheel: the sensitivity multiplies");

            bool falls = true;
            float last = 1f;
            for (int kmh = 0; kmh <= 300; kmh += 5)
            {
                float f = WheelMath.SpeedFactor(kmh / 3.6f, 0.5f);
                falls &= f <= last + 1e-6f && last - f < 0.05f;
                last = f;
            }
            SelfTests.Check(falls && Near(WheelMath.SpeedFactor(50f / 3.6f, 0.5f), 1f) && Near(WheelMath.SpeedFactor(250f / 3.6f, 0.5f), 0.7f)
                && Near(WheelMath.SpeedFactor(250f / 3.6f, 0f), 1f), "wheel: all the lock in town, 70 % at 250 km/h by default, adjustable to off");

            bool ranges = true;
            foreach (float range in WheelMath.CommonRanges)
            {
                ranges &= Near(WheelMath.RangeFromQuarterTurn(180f / range * 1.02f), range, 0.1f) && Near(WheelMath.RangeFromQuarterTurn(180f / range * 0.98f), range, 0.1f);
            }
            SelfTests.Check(ranges && Near(WheelMath.RangeFromQuarterTurn(0f), 0f), "wheel: a quarter turn (2 % off) measures every common rotation range");

            WheelSettings wild = new WheelSettings { range = 99999f, deadzone = 5f, smoothing = -1f, brakeCurve = 99f };
            wild.Clamp();
            SelfTests.Check(wild.range <= WheelSettings.MaxRange && Near(wild.deadzone, 0.1f) && wild.smoothing >= 0f && wild.brakeCurve <= 3f,
                "wheel: settings outside the sliders are clamped (deadzone at most 10 %)");
            SelfTests.Check(WheelCalibration.Parse("{\"steerPath\":\"stick/x\",\"version\":1}") == null && WheelCalibration.Parse("{broken") == null,
                "wheel: old calibrations (measured through Unity's deadzone) and broken text are not used");
        }

        // ---------------------------------------------------------------- every known wheel

        private static void Profiles()
        {
            foreach (WheelProfile profile in WheelProfiles.All)
            {
                foreach (int product in profile.products)
                {
                    for (int layout = 0; layout < profile.layouts.Length; layout++)
                    {
                        Profile(profile, product, profile.layouts[layout]);
                    }
                }
            }
            SelfTests.Check(WheelProfiles.Find(0x044F, 0xB677).name.Contains("T150") && WheelProfiles.Find(0x044F, 0xB696).name.Contains("T248")
                && WheelProfiles.Find(0x046D, 0xC24F).name.Contains("G29") && WheelProfiles.Find(0x346E, 0x0004).name.Contains("R5")
                && WheelProfiles.Find(0x046D, 0xC216) == null, "wheel: T150, T248, G29 and Moza R5 are found by their USB ids, a Logitech gamepad is not a wheel");
        }

        private static void Profile(WheelProfile profile, int product, WheelAxes axes)
        {
            float rest = axes.pedalsRestHigh ? 1f : 0f;
            string label = "wheel " + profile.name + " " + product.ToString("X4") + " (" + axes.throttle + "/" + axes.brake + "): ";
            using (TestWheelDevice wheel = new TestWheelDevice("Profile test " + product.ToString("X4") + " " + axes.throttle + axes.brake, profile.vendor, product, rest, 0, axes.steer, axes.throttle, axes.brake))
            {
                string key = WheelDevices.KeyOf(wheel.Device);
                WheelCalibration.Delete(key);
                VehicleWheelInput input = VehicleWheelInput.Instance;
                input.Attach();
                SelfTests.Check(input.Device == wheel.Device && input.NeedsSetup && Near(input.Calibration.settings.range, 900f), label + "found by itself, 900 degrees, setup offered");
                SelfTests.Check(!input.TryRead(0.016f, out _), label + "silent until its first report (no half pressed pedals)");
                wheel.Send(("x", 0.5f));
                WheelReading r = Read();
                SelfTests.Check(Near(r.steer, 0f) && Near(r.throttle, 0f) && Near(r.brake, 0f), label + "at rest everything is 0");
                wheel.Send((axes.throttle, 1f - rest));
                r = Read();
                SelfTests.Check(Near(r.throttle, 1f) && Near(r.brake, 0f), label + "a full throttle is 100 %, the brake 0");
                wheel.Send((axes.throttle, rest), (axes.brake, 1f - rest), ("x", 1f));
                r = Read();
                SelfTests.Check(Near(r.throttle, 0f) && Near(r.brake, 1f) && Near(r.steer, 1f) && Near(r.angle, 450f, 0.5f), label + "full brake and full right");
            }
        }

        // ---------------------------------------------------------------- steering

        private static void Steering()
        {
            using (TestWheelDevice wheel = new TestWheelDevice("Steering test", 0x044F, 0xB677, 1f, 0, "x", "y", "rz", "slider"))
            {
                VehicleWheelInput input = VehicleWheelInput.Instance;
                WheelCalibration.Delete(WheelDevices.KeyOf(wheel.Device));
                input.Attach();
                wheel.Send(("x", 0.5f));
                Read();
                AxisControl axis = WheelDevices.FindAxis(wheel.Device, "x");
                wheel.Steer(0.12f);
                SelfTests.Check(Near(axis.ReadValue(), 0f, 1e-4f) && Near(axis.ReadUnprocessedValue(), 0.12f, 0.001f),
                    "wheel: Unity alone swallows 12 % of the wheel (the old fault is still in the package: " + axis.ReadValue().ToString("0.000") + ")");
                SelfTests.Check(Near(Read().angle, 54f, 3f), "wheel: 54 degrees of wheel now arrive as " + Read().angle.ToString("0.0") + " degrees");
                wheel.Steer(0.0112f);
                SelfTests.Check(Read().angle > 2f, "wheel: 5 degrees from the middle already steers (" + Read().angle.ToString("0.0") + ")");

                input.Calibration.settings.smoothing = 0.1f;
                wheel.Steer(0f);
                input.TryRead(1f, out _);
                wheel.Steer(1f);
                input.TryRead(0.05f, out WheelReading slow);
                input.Calibration.settings.smoothing = 0f;
                input.TryRead(0.05f, out WheelReading direct);
                SelfTests.Check(slow.steer > 0.3f && slow.steer < 0.5f && Near(direct.steer, 1f), "wheel: smoothing delays only when switched on (" + slow.steer.ToString("0.00") + ")");
            }
            using (TestWheelDevice wheel = new TestWheelDevice("Degrees test", 0x1234, 0x0001, 1f, 1080, "x", "y", "rz"))
            {
                SelfTests.Check(Near(WheelProfiles.ReportedRange(wheel.Device), 1080f) && Near(WheelDevices.Guess(wheel.Device).settings.range, 1080f),
                    "wheel: a rotation range the device reports itself is used");
            }
            using (TestWheelDevice wheel = new TestWheelDevice("Unknown Wheel", 0x1234, 0x0002, 1f, 0, "x", "y", "rz"))
            {
                WheelCalibration guess = WheelDevices.Guess(wheel.Device);
                SelfTests.Check(Near(WheelProfiles.ReportedRange(wheel.Device), 0f) && Near(guess.settings.range, 540f) && !guess.throttle.Used && !guess.brake.Used,
                    "wheel: an unknown wheel gets 540 degrees and no guessed pedals");
            }
        }

        // ---------------------------------------------------------------- pedals

        private static void Pedals()
        {
            bool ends = true;
            foreach (float curve in new[] { 0.5f, 1f, 1.2f, 3f })
            {
                foreach (bool turned in new[] { false, true })
                {
                    float rest = turned ? 0.97f : -0.97f;
                    float full = turned ? -0.6f : 0.6f;
                    ends &= Near(WheelMath.Pedal(rest, rest, full, 0.02f, curve), 0f, 1e-5f) && Near(WheelMath.Pedal(full, rest, full, 0.02f, curve), 1f, 1e-5f);
                    float before = -1f;
                    for (int i = 0; i <= 100; i++)
                    {
                        float v = WheelMath.Pedal(Mathf.Lerp(rest, full, i / 100f), rest, full, 0.02f, curve);
                        ends &= v >= before;
                        before = v;
                    }
                }
            }
            SelfTests.Check(ends, "wheel: pedals reach exactly 0 and 100 %, also turned round, with a short way and with every curve");
            SelfTests.Check(Near(WheelMath.Pedal(0f, -1f, 1f, 0.02f, 1f), 0.5f) && WheelMath.Pedal(0f, -1f, 1f, 0.02f, 1.2f) < 0.48f, "wheel: throttle is a straight line, the brake starts a little gentler");
            using (TestWheelDevice wheel = new TestWheelDevice("Pedal test", 0x044F, 0xB677, 1f, 0, "x", "y", "rz"))
            {
                WheelCalibration.Delete(WheelDevices.KeyOf(wheel.Device));
                VehicleWheelInput.Instance.Attach();
                // The first report already has the throttle half way down: it must not count until it was let go once.
                wheel.Send(("rz", 0.5f));
                SelfTests.Check(Near(Read().throttle, 0f), "wheel: a pedal that is down when the wheel connects does nothing until it is released");
                wheel.Send(("rz", 1f));
                Read();
                wheel.Send(("rz", 0.5f));
                SelfTests.Check(Near(Read().throttle, 0.5f, 0.01f), "wheel: after that half way is half throttle (no flat spot in the middle)");
            }
        }

        // ---------------------------------------------------------------- guided setup

        /// <summary>Goes through the setup like a player; the wheel really turns <paramref name="range"/> degrees.</summary>
        private static WheelCalibrator Walk(TestWheelDevice wheel, float range, (string axis, float rest, float full) throttle, (string axis, float rest, float full) brake,
            TestWheelDevice pedals = null)
        {
            TestWheelDevice feet = pedals ?? wheel;
            WheelCalibrator setup = new WheelCalibrator(wheel.Device, null);
            wheel.Send(("x", 0.5f));
            feet.Send((throttle.axis, throttle.rest), (brake.axis, brake.rest));
            setup.Next();
            Move(setup, wheel, "x", 0.5f, 0f, 0.5f);
            setup.Next();
            Move(setup, wheel, "x", 0.5f, 1f, 0.5f);
            setup.Next();
            wheel.Steer(180f / range);
            setup.Next();
            wheel.Steer(0f);
            Move(setup, feet, throttle.axis, throttle.rest, throttle.full, throttle.rest);
            setup.Next();
            Move(setup, feet, brake.axis, brake.rest, brake.full, brake.rest);
            setup.Next();
            return setup;
        }

        private static void Move(WheelCalibrator setup, TestWheelDevice device, string axis, params float[] through)
        {
            for (int i = 0; i < through.Length; i++)
            {
                device.Send((axis, through[i]));
                setup.Sample();
            }
        }

        private static void Setup()
        {
            using (TestWheelDevice wheel = new TestWheelDevice("Setup test", 0x044F, 0xB677, 1f, 0, "x", "y", "rz", "slider"))
            {
                VehicleWheelInput input = VehicleWheelInput.Instance;
                string key = WheelDevices.KeyOf(wheel.Device);
                WheelCalibration.Delete(key);
                input.Attach();
                WheelCalibrator silent = new WheelCalibrator(wheel.Device, null);
                SelfTests.Check(!silent.Next() && silent.Problem.Length > 0, "setup: waits for a wheel that has not sent anything");
                // Pedals that never reach their ends: the real lowest and highest value count.
                WheelCalibrator setup = Walk(wheel, 1080f, ("rz", 0.95f, 0.1f), ("y", 0.9f, 0.2f));
                SelfTests.Check(setup.Current == WheelCalibrator.Step.Done && Near(setup.MeasuredRange, 1080f), "setup: six steps, 1080 degrees measured (" + setup.Current + ", "
                    + setup.MeasuredRange + ") " + setup.Problem);
                input.Use(wheel.Device, setup.Result);
                wheel.Send(("rz", 0.95f), ("y", 0.9f), ("x", 0.75f));
                WheelReading r = Read();
                SelfTests.Check(Near(r.angle, 270f, 3f) && Near(r.throttle, 0f) && Near(r.brake, 0f) && !input.NeedsSetup, "setup: afterwards half right is 270 degrees and nothing is pressed");
                wheel.Send(("rz", 0.1f), ("y", 0.2f));
                r = Read();
                SelfTests.Check(Near(r.throttle, 1f) && Near(r.brake, 1f), "setup: pedals that stop early still reach 100 %");
                input.Attach();
                SelfTests.Check(input.Calibration.measured && Near(input.Calibration.settings.range, 1080f), "setup: kept when the wheel is found again");

                WheelCalibrator wrong = new WheelCalibrator(wheel.Device, null);
                wheel.Send(("x", 0.5f), ("rz", 0.95f), ("y", 0.9f));
                wrong.Next();
                SelfTests.Check(!wrong.Next() && wrong.Current == WheelCalibrator.Step.Left, "setup: a step without movement is not accepted");
                Move(wrong, wheel, "x", 0f);
                wrong.Next();
                SelfTests.Check(!wrong.Next() && wrong.Current == WheelCalibrator.Step.Right, "setup: turning left twice is not accepted");
                Move(wrong, wheel, "x", 1f, 0.5f);
                wrong.Next();
                wrong.Skip();
                Move(wrong, wheel, "rz", 0.1f);
                SelfTests.Check(!wrong.Next() && wrong.Current == WheelCalibrator.Step.Throttle, "setup: a pedal that is still held down is not accepted");
                Move(wrong, wheel, "rz", 0.95f);
                wheel.Send(("rz", 0.95f));
                wrong.Skip();
                Move(wrong, wheel, "y", 0.2f, 0.9f);
                SelfTests.Check(wrong.Next() && !wrong.Result.throttle.Used && wrong.Result.brake.Used, "setup: a pedal can be skipped");
                input.Forget(wheel.Device);
                SelfTests.Check(WheelCalibration.Load(key) == null && input.NeedsSetup, "setup: forgetting goes back to the typical values");
            }
        }

        private static void CombinedPedals()
        {
            using (TestWheelDevice wheel = new TestWheelDevice("Combined Wheel", 0x1234, 0x0003, 0.5f, 0, "x", "y"))
            {
                VehicleWheelInput input = VehicleWheelInput.Instance;
                WheelCalibration.Delete(WheelDevices.KeyOf(wheel.Device));
                input.Attach();
                WheelCalibrator setup = Walk(wheel, 270f, ("y", 0.5f, 0f), ("y", 0.5f, 1f));
                SelfTests.Check(setup.Current == WheelCalibrator.Step.Done && setup.Result.throttle.path == setup.Result.brake.path, "combined pedals: both found on one axis " + setup.Problem);
                input.Use(wheel.Device, setup.Result);
                wheel.Send(("y", 0.5f));
                WheelReading rest = Read();
                wheel.Send(("y", 0f));
                WheelReading gas = Read();
                wheel.Send(("y", 1f));
                WheelReading brake = Read();
                SelfTests.Check(Near(rest.throttle, 0f) && Near(rest.brake, 0f) && Near(gas.throttle, 1f) && Near(gas.brake, 0f) && Near(brake.throttle, 0f) && Near(brake.brake, 1f),
                    "combined pedals: one way is throttle, the other brake, the middle nothing");
                WheelCalibrator twice = new WheelCalibrator(wheel.Device, null);
                wheel.Send(("y", 0.5f));
                twice.Next();
                Move(twice, wheel, "x", 0f, 0.5f);
                twice.Next();
                Move(twice, wheel, "x", 1f, 0.5f);
                twice.Next();
                twice.Skip();
                Move(twice, wheel, "y", 0f, 0.5f);
                twice.Next();
                Move(twice, wheel, "y", 0f, 0.5f);
                SelfTests.Check(!twice.Next() && twice.Current == WheelCalibrator.Step.Brake, "combined pedals: pressing the throttle again is not taken for the brake");
                WheelCalibration.Delete(WheelDevices.KeyOf(wheel.Device));
            }
        }

        private static void SeparatePedals()
        {
            using (TestWheelDevice wheel = new TestWheelDevice("Base Wheel", 0x346E, 0x0004, 0f, 0, "x", "z", "rz"))
            using (TestWheelDevice pedals = new TestWheelDevice("USB Pedals", 0x1234, 0x0004, 0f, 0, "rx", "ry"))
            {
                VehicleWheelInput input = VehicleWheelInput.Instance;
                WheelCalibration.Delete(WheelDevices.KeyOf(wheel.Device));
                input.Choose(wheel.Device);
                WheelCalibrator setup = Walk(wheel, 900f, ("rx", 0f, 1f), ("ry", 0f, 1f), pedals);
                input.Use(wheel.Device, setup.Result);
                pedals.Send(("rx", 0f), ("ry", 0f));
                Read();
                pedals.Send(("rx", 1f), ("ry", 0.5f));
                WheelReading r = Read();
                SelfTests.Check(Near(r.throttle, 1f) && r.brake > 0.4f && r.brake < 0.5f, "separate pedals: a pedal set with its own USB plug works with the wheel " + setup.Problem);
                pedals.Dispose();
                r = Read();
                SelfTests.Check(Near(r.throttle, 0f) && Near(r.brake, 0f) && input.Device == wheel.Device, "separate pedals: unplugging them releases both, the wheel goes on");
                WheelCalibration.Delete(WheelDevices.KeyOf(wheel.Device));
                input.ChooseAutomatic();
            }
        }

        // ---------------------------------------------------------------- which device, plugging in and out

        private static void Devices()
        {
            VehicleWheelInput input = VehicleWheelInput.Instance;
            using (TestWheelDevice stick = new TestWheelDevice("Flight Stick", 0x1234, 0x0005, 0.5f, 0, "x", "y", "rz"))
            {
                SelfTests.Check(input.Device == null, "devices: a flight stick is not taken for a wheel by itself");
                using (TestWheelDevice first = new TestWheelDevice("First Wheel", 0x044F, 0xB677, 1f, 0, "x", "y", "rz"))
                using (TestWheelDevice second = new TestWheelDevice("Second Wheel", 0x044F, 0xB696, 1f, 0, "x", "y", "rz"))
                {
                    SelfTests.Check(input.Device == first.Device, "hot-plug: a wheel is used as soon as it is plugged in");
                    input.Choose(second.Device);
                    first.Send(("x", 1f), ("rz", 1f));
                    second.Send(("x", 0.25f), ("rz", 1f));
                    stick.Send(("x", 1f));
                    SelfTests.Check(input.Device == second.Device && Near(Read().steer, -0.5f, 0.01f), "devices: only the chosen wheel steers, the others are ignored");
                    second.Dispose();
                    SelfTests.Check(input.Device == null && !input.TryRead(0.016f, out _), "hot-plug: unplugging the chosen wheel does not hand over to another device");
                    using (TestWheelDevice again = new TestWheelDevice("Second Wheel", 0x044F, 0xB696, 1f, 0, "x", "y", "rz"))
                    {
                        again.Send(("x", 0.75f));
                        SelfTests.Check(input.Device == again.Device && Near(Read().steer, 0.5f, 0.01f), "hot-plug: plugged in again it works at once");
                    }
                    input.ChooseNone();
                    SelfTests.Check(input.Device == null, "devices: \"No wheel\" uses none");
                    input.ChooseAutomatic();
                    SelfTests.Check(input.Device == first.Device, "devices: automatic finds the wheel again");
                }
                SelfTests.Check(input.Device == null, "hot-plug: without wheels there is none, the stick stays ignored");
            }
            string report = WheelReport.Build();
            SelfTests.Check(report.Contains("No wheel"), "report: says when nothing is connected");
            using (TestWheelDevice wheel = new TestWheelDevice("Report Wheel", 0x044F, 0xB677, 1f, 0, "x", "y", "rz"))
            {
                wheel.Send(("x", 0.6f));
                report = WheelReport.Build();
                SelfTests.Check(report.Contains("044F:B677") && report.Contains("Thrustmaster T150") && report.Contains("Report Wheel") && report.Contains("stick/x")
                    && report.Contains("range 900") && report.Length < 2000, "report: has the name, USB ids, profile, axes and range in " + report.Length + " characters");
            }
        }

        // ---------------------------------------------------------------- keyboard and wheel together

        private static void Merging()
        {
            using (TestWheelDevice wheel = new TestWheelDevice("Merge Wheel", 0x044F, 0xB677, 1f, 0, "x", "y", "rz"))
            {
                VehicleInputProcessing.Forget();
                wheel.Send(("x", 0.6f));
                DrivingInput d = VehicleInputProcessing.Merge(0f, false, 0f, false, 0f, 10f, 0.016f);
                SelfTests.Check(d.direct && Near(d.steer, 0.196f, 0.005f) && Near(VehicleInputProcessing.WheelAngle, 88f, 2f), "merge: the wheel goes straight to the front wheels, the drawn wheel shows its angle ("
                    + d.steer.ToString("0.000") + ", " + VehicleInputProcessing.WheelAngle.ToString("0.0") + ")");
                DrivingInput fast = VehicleInputProcessing.Merge(0f, false, 0f, false, 0f, 250f / 3.6f, 0.016f);
                SelfTests.Check(Near(fast.steer, d.steer * 0.7f, 0.005f) && Near(VehicleInputProcessing.WheelAngle, 88f, 2f), "merge: at 250 km/h less lock, but the drawn wheel stays with the real one");
                d = VehicleInputProcessing.Merge(0f, false, 0f, false, -1f, 10f, 0.016f);
                SelfTests.Check(!d.direct && d.steer < -0.4f, "merge: a steering key takes over from the wheel");
                wheel.Send(("rz", 0f));
                d = VehicleInputProcessing.Merge(0f, false, 0f, false, 0f, 10f, 0.016f);
                SelfTests.Check(Near(d.throttle, 1f), "merge: the wheel's pedals are not slowed down");
            }
            VehicleInputProcessing.Forget();
            DrivingInput key = VehicleInputProcessing.Merge(1f, true, 0f, false, 0f, 10f, 0.016f);
            DrivingInput trigger = VehicleInputProcessing.Merge(0f, false, 0.8f, false, 0f, 10f, 0.016f);
            SelfTests.Check(key.throttle > 0.05f && key.throttle < 0.2f && Near(trigger.brake, 0.8f) && !key.direct && float.IsNaN(VehicleInputProcessing.WheelAngle),
                "merge: a key ramps the pedal up, a trigger passes at once");
            VehicleCommand fine = new VehicleCommand(1, 0.016f, 0f, 0f, 0.0005f, false, true);
            SelfTests.Check(fine.Steer > 0.0004f && fine.Direct && fine.IsValid && !fine.Handbrake, "merge: steering is sent finely enough for a quarter of a degree of wheel");
        }
    }
}
