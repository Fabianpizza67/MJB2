using System.Globalization;
using System.Text;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The force feedback tab: the sliders, two tests, and everything needed to find out why a wheel feels nothing.</summary>
    public sealed partial class VehicleControlsWindow
    {
        private const int ForceTab = 3;
        private static readonly StringBuilder ForceText = new StringBuilder(1024);

        /// <summary>Opens on the force feedback tab (from Settings).</summary>
        public static void OpenForce()
        {
            Open();
            instance.tab = ForceTab;
        }

        private static void DrawForce()
        {
            bool on = VehicleForceFeedback.On;
            if (GUILayout.Toggle(on, on ? " Force feedback and rumble are on" : " Force feedback and rumble are off") != on)
            {
                VehicleForceFeedback.On = !on;
            }
            VehicleForceFeedback.Strength = Force("All forces and rumble", VehicleForceFeedback.Strength);
            VehicleForceFeedback.SpringStrength = Force("Pull to the middle", VehicleForceFeedback.SpringStrength);
            VehicleForceFeedback.TyreStrength = Force("Front tyres (light when they slide)", VehicleForceFeedback.TyreStrength);
            VehicleForceFeedback.RoadStrength = Force("Road texture", VehicleForceFeedback.RoadStrength);
            VehicleForceFeedback.JoltStrength = Force("Kerbs and crashes", VehicleForceFeedback.JoltStrength);
            bool invert = VehicleForceFeedback.Invert;
            if (GUILayout.Toggle(invert, " Push the other way round (when the wheel pulls itself to the side)") != invert)
            {
                VehicleForceFeedback.Invert = !invert;
            }
            GUILayout.Space(8f);
            GUILayout.Label("Hold the wheel loosely with both hands. A test starts gently and stops by itself after a few seconds.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Test rumble", GUILayout.Height(30f)))
            {
                VehicleForceFeedback.Test(WheelForceTest.Rumble);
            }
            if (GUILayout.Button("Test spring", GUILayout.Height(30f)))
            {
                VehicleForceFeedback.Test(WheelForceTest.Spring);
            }
            if (GUILayout.Button("Stop", GUILayout.Height(30f), GUILayout.Width(90f)))
            {
                VehicleForceFeedback.Test(WheelForceTest.None);
            }
            if (GUILayout.Button("Connect again", GUILayout.Height(30f), GUILayout.Width(130f)))
            {
                VehicleForceFeedback.Reconnect();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            string report = ForceReport();
            Bar(Mathf.Clamp01(VehicleForceFeedback.Backend.Status.now * 0.5f + 0.5f), true);
            GUILayout.Label(report);
            GUILayout.Label("Log file: " + WheelForceLog.FilePath);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Open the folder with the log", GUILayout.Height(28f)))
            {
                Application.OpenURL("file:///" + Application.persistentDataPath);
            }
            if (GUILayout.Button("Copy this as text", GUILayout.Height(28f)))
            {
                GUIUtility.systemCopyBuffer = report;
            }
            GUILayout.EndHorizontal();
        }

        private static string ForceReport()
        {
            WheelForceStatus s = VehicleForceFeedback.Backend.Status;
            ForceText.Length = 0;
            ForceText.Append("State: ").Append(s.state)
                .Append("\nDevice: ").Append(s.device)
                .Append("\nForce feedback supported: ").Append(s.ready || s.supported ? "yes" : s.device == "-" ? "not known yet" : "no")
                .Append("\nEffects created: ").Append(s.effects)
                .Append("\nEffects playing: ").Append(s.playing)
                .Append("\nMotor: ").Append(s.motor)
                .Append("\nForce now: ").Append((s.now * 100f).ToString("0", CultureInfo.InvariantCulture)).Append(" %")
                .Append("\nLast error: ");
            if (s.error == 0)
            {
                ForceText.Append("none");
            }
            else
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                ForceText.Append(DirectInputErrors.Name(s.error));
#else
                ForceText.Append(s.error.ToString("X8"));
#endif
                ForceText.Append(" (").Append(s.errorAt).Append(')');
            }
            ForceText.Append("\nNewest lines of the log:\n");
            WheelForceLog.AppendRecent(ForceText);
            return ForceText.ToString();
        }

        private static float Force(string label, float value)
        {
            float result = Slider(label + " " + Mathf.RoundToInt(value * 100f) + " %", value, 0f, 1f);
            return Mathf.Abs(result - value) > 0.005f ? result : value;
        }
    }
}
