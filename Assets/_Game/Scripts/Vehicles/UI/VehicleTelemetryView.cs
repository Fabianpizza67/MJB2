using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Numbers for tuning the cars (F11): speed, input against what the front wheels do, slip and load per tyre, grip per axle, pedals,
    /// forces and frame time. Only for the own car. While it is closed it costs nothing and the simulation skips the extra sums.
    /// </summary>
    public sealed class VehicleTelemetryView : MonoBehaviour
    {
        private const float Refresh = 0.1f;
        private const float Width = 430f;
        private const float MinScale = 0.7f;
        private const float ReferenceHeight = 1080f;
        private const float FrameBlend = 0.05f;

        private static readonly string[] TyreNames = { "front left ", "front right", "rear left  ", "rear right " };

        private readonly StringBuilder text = new StringBuilder(1024);
        private readonly GUIContent content = new GUIContent(string.Empty);
        private InputAction toggle;
        private float nextText;
        private float frame;
        private float worstFrame;
        private float shownWorst;

        /// <summary>True while the overlay is open: the own car then works out the numbers per tyre.</summary>
        public static bool Visible { get; private set; }

        public void Init(InputActionAsset controls)
        {
            toggle = controls.FindAction("Vehicle/Telemetry", true);
            toggle.Enable();
            useGUILayout = false;
        }

        private void Update()
        {
            if (toggle == null)
            {
                return;
            }
            if (toggle.WasPressedThisFrame())
            {
                Visible = !Visible;
                nextText = 0f;
            }
            if (!Visible)
            {
                return;
            }
            float ms = Time.unscaledDeltaTime * 1000f;
            frame = Mathf.Lerp(frame, ms, FrameBlend);
            worstFrame = Mathf.Max(worstFrame, ms);
            if (Time.unscaledTime < nextText)
            {
                return;
            }
            nextText = Time.unscaledTime + Refresh;
            shownWorst = worstFrame;
            worstFrame = 0f;
            VehicleNet car = VehicleNet.LocalVehicle;
            content.text = car != null && car.IsLocalDriver && car.Simulator != null ? Build(car) : "Drive a car to see its numbers.";
        }

        private string Build(VehicleNet car)
        {
            VehicleSimulator sim = car.Simulator;
            VehicleTuning t = sim.Tuning;
            VehicleSnapshot shown = car.Shown;
            DrivingInput input = VehicleInputProcessing.Last;
            text.Length = 0;
            Add("speed        ", shown.speed * 3.6f, "0", " km/h   level ");
            text.Append(t.level).Append('\n');
            Add("steer input  ", input.steer * 100f, "0.0", input.direct ? " % (wheel)" : " % (keys/stick)");
            if (!float.IsNaN(VehicleInputProcessing.WheelAngle))
            {
                Add("   real wheel ", VehicleInputProcessing.WheelAngle, "0", " deg");
            }
            text.Append('\n');
            Add("front wheels ", shown.steer * t.maxSteer * Mathf.Rad2Deg, "0.00", " deg\n");
            Add("throttle     ", input.throttle * 100f, "0", " %");
            Add("   brake ", input.brake * 100f, "0", " %\n\n");
            text.Append("tyre          slip deg   load N\n");
            for (int i = 0; i < TyreNames.Length; i++)
            {
                Add(TyreNames[i], sim.TyreSlipDeg[i], "  0.0; -0.0", "        ");
                Add(string.Empty, sim.TyreLoad[i], "0", "\n");
            }
            text.Append("\naxle          grip    used   of best slip\n");
            Axle("front       ", sim, 0);
            Axle("rear        ", sim, 1);
            Add("\nbest slip     ", t.peakFront * Mathf.Rad2Deg, "0.0", " / ");
            Add(string.Empty, t.peakRear * Mathf.Rad2Deg, "0.0", " deg\n");
            Add("wheel force   ", sim.AlignTorque, "0.00", "\n");
            Add("frame         ", frame, "0.0", " ms");
            Add("   worst ", shownWorst, "0.0", " ms");
            return text.ToString();
        }

        private void Axle(string label, VehicleSimulator sim, int axle)
        {
            Add(label, sim.AxleGrip[axle], "0.00", "    ");
            Add(string.Empty, sim.AxleUse[axle] * 100f, "0", " %    ");
            Add(string.Empty, sim.AxleSlip[axle] * 100f, "0", " %\n");
        }

        private void Add(string label, float value, string format, string after)
        {
            text.Append(label).Append(value.ToString(format, CultureInfo.InvariantCulture)).Append(after);
        }

        private void OnGUI()
        {
            if (!Visible)
            {
                return;
            }
            CityGame.Core.UiTheme.Begin();
            float scale = Mathf.Max(MinScale, Screen.height / ReferenceHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = GUI.skin.label.CalcHeight(content, Width - 20f);
            GUI.Box(new Rect(10f, 120f, Width, height + 34f), "Telemetry (F11 closes)");
            GUI.Label(new Rect(20f, 146f, Width - 20f, height), content);
            GUI.matrix = previous;
        }

        private void OnDisable()
        {
            Visible = false;
        }
    }
}
