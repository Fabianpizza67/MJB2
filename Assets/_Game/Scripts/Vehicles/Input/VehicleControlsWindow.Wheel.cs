using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>The wheel tabs: which device is the wheel, the guided setup, how it feels, and the raw input with a report to copy.</summary>
    public sealed partial class VehicleControlsWindow
    {
        private static readonly string[] RangeLabels = { "360", "540", "720", "900", "1080" };
        private static readonly float[] RangeValues = { 360f, 540f, 720f, 900f, 1080f };

        private readonly List<InputDevice> devices = new List<InputDevice>();
        private WheelCalibrator setup;
        private string setupMessage = string.Empty;
        private bool settingsChanged;
        private string rangeText;

        private void StartSetup()
        {
            VehicleWheelInput wheel = VehicleWheelInput.Instance;
            if (wheel.Device != null)
            {
                setup = new WheelCalibrator(wheel.Device, wheel.Calibration.settings);
                setupMessage = string.Empty;
            }
        }

        private void StopSetup()
        {
            setup = null;
            ClutchPedal.StopLearning();
            setupMessage = string.Empty;
            rangeText = null;
            if (settingsChanged)
            {
                settingsChanged = false;
                VehicleWheelInput.Instance.SaveSettings();
            }
        }

        private void SampleSetup()
        {
            setup?.Sample();
            ClutchPedal.Learn();
        }

        private void DrawWheel()
        {
            VehicleWheelInput wheel = VehicleWheelInput.Instance;
            DrawDevicePicker(wheel);
            if (wheel.Device == null)
            {
                GUILayout.Label(wheel.IsOff ? "No steering wheel is used." : "No steering wheel is connected. Plug it in (with its own driver installed); it appears here by itself.");
                return;
            }
            GUILayout.Space(6f);
            if (setup != null && setup.Wheel == wheel.Device)
            {
                DrawSetup(wheel);
                DrawBars(wheel);
                return;
            }
            GUILayout.Label(wheel.NeedsSetup
                ? "Typical values for this wheel are used. Run the setup once so that the game knows your wheel and pedals exactly."
                : "Set up and in use.");
            if (GUILayout.Button(wheel.NeedsSetup ? "Set up the wheel (about a minute)" : "Set up again", GUILayout.Height(30f)))
            {
                StartSetup();
            }
            if (!string.IsNullOrEmpty(setupMessage))
            {
                GUILayout.Label(setupMessage);
            }
            DrawBars(wheel);
            DrawFeel(wheel);
        }

        private void DrawDevicePicker(VehicleWheelInput wheel)
        {
            WheelDevices.Candidates(devices);
            GUILayout.Label("Which device is your wheel? Other wheels and joysticks are ignored.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(wheel.IsAutomatic, "Automatic", GUI.skin.button) && !wheel.IsAutomatic)
            {
                StopSetup();
                wheel.ChooseAutomatic();
            }
            for (int i = 0; i < devices.Count; i++)
            {
                bool used = !wheel.IsAutomatic && wheel.Device == devices[i];
                string name = WheelDevices.NameOf(devices[i]) + (wheel.Device == devices[i] ? " (in use)" : string.Empty);
                if (GUILayout.Toggle(used, name, GUI.skin.button) && !used)
                {
                    StopSetup();
                    wheel.Choose(devices[i]);
                }
            }
            if (GUILayout.Toggle(wheel.IsOff, "No wheel", GUI.skin.button) && !wheel.IsOff)
            {
                StopSetup();
                wheel.ChooseNone();
            }
            GUILayout.EndHorizontal();
            bool ignore = VehicleClientSettings.WheelIgnoresControllers;
            bool newIgnore = GUILayout.Toggle(ignore, " Ignore controllers for steering and pedals while the wheel is in use");
            if (newIgnore != ignore)
            {
                VehicleClientSettings.WheelIgnoresControllers = newIgnore;
            }
        }

        private void DrawSetup(VehicleWheelInput wheel)
        {
            GUILayout.Box("Step " + Mathf.Min((int)setup.Current + 1, (int)WheelCalibrator.Step.Done) + " of " + (int)WheelCalibrator.Step.Done);
            GUILayout.Label(setup.Text);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Movement seen", GUILayout.Width(110f));
            Bar(setup.Progress, false);
            GUILayout.EndHorizontal();
            GUILayout.Label(setup.Problem);
            GUILayout.BeginHorizontal();
            bool next = GUILayout.Button("Next", GUILayout.Height(30f));
            bool skip = GUILayout.Button(setup.CanSkip ? "Skip" : "-", GUILayout.Height(30f), GUILayout.Width(90f)) && setup.CanSkip;
            bool cancel = GUILayout.Button("Cancel", GUILayout.Height(30f), GUILayout.Width(90f));
            GUILayout.EndHorizontal();
            if (cancel)
            {
                StopSetup();
                setupMessage = "Setup cancelled, nothing was changed.";
                return;
            }
            if (next)
            {
                setup.Next();
            }
            else if (skip)
            {
                setup.Skip();
            }
            if (setup.Current == WheelCalibrator.Step.Done)
            {
                WheelCalibration result = setup.Result;
                float measured = setup.MeasuredRange;
                wheel.Use(setup.Wheel, result);
                StopSetup();
                setupMessage = "Saved. " + (measured > 0f
                    ? "Measured rotation: " + Mathf.RoundToInt(measured) + " degrees. If your wheel's own driver says something else, type that below."
                    : "Check that the rotation range below is the same as in your wheel's own driver.");
            }
        }

        /// <summary>Live values of what the car gets.</summary>
        private static void DrawBars(VehicleWheelInput wheel)
        {
            bool live = wheel.TryRead(0f, out WheelReading now);
            GUILayout.Label(live ? string.Empty : "Move the wheel a little: it has not sent anything yet.");
            BarRow("Wheel " + Mathf.RoundToInt(now.angle) + " deg", now.steer * 0.5f + 0.5f, true);
            BarRow("Throttle " + Mathf.RoundToInt(now.throttle * 100f) + " %", now.throttle, false);
            BarRow("Brake " + Mathf.RoundToInt(now.brake * 100f) + " %", now.brake, false);
        }

        private static void BarRow(string label, float value, bool centred)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(130f));
            Bar(value, centred);
            GUILayout.EndHorizontal();
        }

        private static void Bar(float value, bool centred)
        {
            Rect rect = GUILayoutUtility.GetRect(100f, 16f, GUILayout.ExpandWidth(true));
            Bar(rect, value, centred);
        }

        /// <summary>A filled bar; a centred one fills from the middle.</summary>
        internal static void Bar(Rect rect, float value, bool centred)
        {
            Color before = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(0.35f, 0.75f, 0.45f, 1f);
            float from = centred ? Mathf.Min(0.5f, value) : 0f;
            float to = centred ? Mathf.Max(0.5f, value) : value;
            GUI.DrawTexture(new Rect(rect.x + rect.width * Mathf.Clamp01(from), rect.y + 2f, rect.width * Mathf.Clamp01(to - from), rect.height - 4f), Texture2D.whiteTexture);
            GUI.color = before;
        }

        private void DrawFeel(VehicleWheelInput wheel)
        {
            WheelSettings s = wheel.Calibration.settings;
            GUILayout.Space(8f);
            GUILayout.Label("Rotation range of your wheel, the same as in its own driver (a T150 can go up to 1080)");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < RangeValues.Length; i++)
            {
                bool on = Mathf.Approximately(s.range, RangeValues[i]);
                if (GUILayout.Toggle(on, RangeLabels[i], GUI.skin.button) && !on)
                {
                    s.range = RangeValues[i];
                    rangeText = null;
                    settingsChanged = true;
                }
            }
            rangeText = GUILayout.TextField(rangeText ?? Mathf.RoundToInt(s.range).ToString(), 4, GUILayout.Width(60f));
            if (GUILayout.Button("Set", GUILayout.Width(50f)) && int.TryParse(rangeText, out int typed))
            {
                s.range = Mathf.Clamp(typed, WheelSettings.MinRange, WheelSettings.MaxRange);
                rangeText = null;
                settingsChanged = true;
            }
            GUILayout.EndHorizontal();

            bool auto = s.carRange < WheelSettings.MinRange;
            float car = s.EffectiveCarRange;
            float newCar = Slider("Car steers fully at " + Mathf.RoundToInt(car) + " deg" + (auto ? " (the same as the wheel)" : " (soft lock)"), car, WheelSettings.MinRange, s.range);
            if (Mathf.Abs(newCar - car) > 0.5f)
            {
                s.carRange = newCar > s.range - 5f ? 0f : Mathf.Round(newCar / 10f) * 10f;
                settingsChanged = true;
            }
            Set(ref s.deadzone, Slider("Steering deadzone " + (s.deadzone * 100f).ToString("0.0") + " %", s.deadzone, 0f, WheelSettings.MaxDeadzone));
            Set(ref s.sensitivity, Slider("Steering sensitivity " + Mathf.RoundToInt(s.sensitivity * 100f) + " % (100 = one to one)", s.sensitivity, 0.5f, 2f));
            Set(ref s.steerCurve, Slider("Steering curve " + s.steerCurve.ToString("0.00") + " (1 = straight)", s.steerCurve, 0.5f, 3f));
            Set(ref s.speedLock, Slider("Less steering at high speed " + Mathf.RoundToInt(s.speedLock * 100f) + " %", s.speedLock, 0f, 1f));
            Set(ref s.smoothing, Slider("Smoothing " + Mathf.RoundToInt(s.smoothing * 1000f) + " ms (0 = off, no delay)", s.smoothing, 0f, WheelSettings.MaxSmoothing));
            Set(ref s.throttleCurve, Slider("Throttle curve " + s.throttleCurve.ToString("0.00") + " (1 = straight)", s.throttleCurve, 0.5f, 3f));
            Set(ref s.brakeCurve, Slider("Brake curve " + s.brakeCurve.ToString("0.00") + " (higher = gentler start)", s.brakeCurve, 0.5f, 3f));
            Set(ref s.pedalDeadzone, Slider("Pedal deadzone at both ends " + (s.pedalDeadzone * 100f).ToString("0.0") + " %", s.pedalDeadzone, 0f, WheelSettings.MaxDeadzone));
            DrawClutch();
            GUILayout.Space(8f);
            DrawForce();
            GUILayout.BeginHorizontal();
            bool reset = GUILayout.Button("Default feel");
            bool forget = GUILayout.Button("Forget this setup");
            GUILayout.EndHorizontal();
            if (reset)
            {
                wheel.Calibration.settings = new WheelSettings { range = s.range };
                settingsChanged = true;
            }
            else if (forget)
            {
                settingsChanged = false;
                wheel.Forget(wheel.Device);
            }
        }

        /// <summary>The clutch pedal has its own small setup; the one of the wheel stays as it is.</summary>
        private static void DrawClutch()
        {
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(ClutchPedal.Learning ? "Press the clutch pedal to the floor once and let go."
                : ClutchPedal.IsSet ? "Clutch pedal " + Mathf.RoundToInt(ClutchPedal.Read() * 100f) + " % (used with Full manual gears)" : "Clutch pedal: not set (only for Full manual gears)");
            bool press = GUILayout.Button(ClutchPedal.Learning ? "Cancel" : ClutchPedal.IsSet ? "Set again" : "Set", GUILayout.Width(100f));
            bool remove = GUILayout.Button("Remove", GUILayout.Width(80f));
            GUILayout.EndHorizontal();
            if (remove)
            {
                ClutchPedal.Forget();
            }
            else if (press && ClutchPedal.Learning)
            {
                ClutchPedal.StopLearning();
            }
            else if (press)
            {
                ClutchPedal.StartLearning();
            }
        }

        private static float Slider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(330f));
            float result = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return result;
        }

        private void Set(ref float target, float value)
        {
            if (Mathf.Abs(target - value) > 0.0005f)
            {
                target = value;
                settingsChanged = true;
            }
        }

        private static void DrawForce()
        {
            GUILayout.Label("Force feedback: " + VehicleForceFeedback.Backend.State);
            VehicleForceFeedback.Strength = Force("All forces and rumble", VehicleForceFeedback.Strength);
            VehicleForceFeedback.SpringStrength = Force("Pull to the middle", VehicleForceFeedback.SpringStrength);
            VehicleForceFeedback.TyreStrength = Force("Front tyres (light when they slide)", VehicleForceFeedback.TyreStrength);
            VehicleForceFeedback.RoadStrength = Force("Road, kerbs and crashes", VehicleForceFeedback.RoadStrength);
            bool invert = VehicleForceFeedback.Invert;
            if (GUILayout.Toggle(invert, " Push the other way round (when the wheel pulls itself to the side)") != invert)
            {
                VehicleForceFeedback.Invert = !invert;
            }
        }

        private static float Force(string label, float value)
        {
            float result = Slider(label + " " + Mathf.RoundToInt(value * 100f) + " %", value, 0f, 1f);
            return Mathf.Abs(result - value) > 0.005f ? result : value;
        }

        private static void DrawRaw()
        {
            GUILayout.Label("The same view can stay open while you drive: press F2 (F12 copies the text; both can be changed on the first tab).");
            if (GUILayout.Button("Copy this as text", GUILayout.Height(28f)))
            {
                GUIUtility.systemCopyBuffer = WheelReport.Build();
            }
            GUILayout.Label(WheelReport.Build());
        }
    }
}
