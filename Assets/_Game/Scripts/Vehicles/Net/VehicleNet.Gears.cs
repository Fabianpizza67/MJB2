using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The gear lever on the driver's own computer: what the driver asks, and what to tell when nothing happens.</summary>
    public sealed partial class VehicleNet
    {
        private const float TellAfterSeconds = 0.5f;
        private const float TellSeconds = 3f;

        private GearInput gearInput;
        /// <summary>This frame's shift repeats an earlier one of the H-shifter, so a refusal is not told again.</summary>
        private bool askedAgain;
        /// <summary>Why the car is not in the gear of the H-shifter yet, or Fine.</summary>
        private GearAnswer stickWaits;
        private float pressedInVain;
        private string gearMessage;
        private float gearMessageUntil;
        private bool stalledShown;

        /// <summary>A line for the driver about the gears, or null ("The car is in P. Select D ...").</summary>
        public string GearMessage => Time.unscaledTime < gearMessageUntil ? gearMessage : null;

        /// <summary>For the sound: engine speed, gear (-1 reverse, 0 none) and how hard the engine works (0..1), on every computer.</summary>
        public float EngineRpm => Shown.rpm;
        public int EngineGear => Shown.gear;
        public float EngineLoad => Shown.load;

        /// <summary>The engine died with the clutch (known to the driver and the server; others see the engine go off).</summary>
        public bool EngineStalled => Stalled;

        private bool Stalled => authority != null ? authority.State.stalled : predictor != null && predictor.Current.stalled;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Automatic tests: the lever once, the clutch, and how they shift.</summary>
        public static GearShift TestShift { get; set; }
        public static float TestClutch { get; set; }
        public static GearMode TestMode { get; set; }

        /// <summary>Automatic tests that only press the throttle get D by themselves. Off for the tests of the lever.</summary>
        public static bool TestAutoDrive { get; set; } = true;
#endif

        private void ReadGears(ref DrivingInput input)
        {
            askedAgain = false;
            stickWaits = GearAnswer.Fine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!float.IsNaN(TestThrottle))
            {
                input.mode = TestMode;
                input.clutch = TestClutch;
                input.shift = TestShift;
                TestShift = GearShift.None;
                if (TestAutoDrive && input.shift == GearShift.None && input.throttle > 0f && Shown.gear == 0)
                {
                    input.shift = GearShift.Drive;
                }
                return;
            }
#endif
            input.mode = VehicleClientSettings.Gears;
            if (gearInput != null && actionsOn && HasControl)
            {
                input.shift = gearInput.Read(input.mode, PhoneFocus.Active);
                bool known = authority != null || predictor != null;
                VehicleState car = authority != null ? authority.State : known ? predictor.Current : default;
                bool drivingOff = car.gear != 0 && simulator.Tuning.Rpm(car.ForwardSpeed, car.gear) < simulator.Tuning.idleRpm;
                input.clutch = input.mode == GearMode.Manual ? gearInput.Clutch(Time.deltaTime, drivingOff) : 0f;
                if (input.shift == GearShift.None && known)
                {
                    input.shift = gearInput.Again(car, simulator.Tuning, input.mode, input.clutch, out stickWaits);
                    askedAgain = input.shift != GearShift.None;
                }
            }
        }

        /// <summary>After the car moved: says why a shift was refused, and what to press when the throttle does nothing.</summary>
        private void ExplainGears(in DrivingInput input)
        {
            if (input.shift != GearShift.None && !askedAgain && simulator.LastShift != GearAnswer.Fine)
            {
                Say(GearRules.Explain(simulator.LastShift));
            }
            bool inVain = input.throttle > 0.3f && Shown.gear == 0 && EngineOn;
            pressedInVain = inVain ? pressedInVain + Time.deltaTime : 0f;
            if (pressedInVain > TellAfterSeconds)
            {
                pressedInVain = 0f;
                Say(GearRules.Explain(stickWaits) ?? GearHint(Shown.Parked ? "The car is in P. " : "The car is in N. "));
            }
            bool stalled = Stalled;
            if (stalled && !stalledShown)
            {
                Say("The engine stalled. Press the clutch (" + InputLabels.Key("Vehicle/Clutch") + ") and start it with " + InputLabels.Key("Vehicle/EngineStart") + ".");
            }
            stalledShown = stalled;
        }

        /// <summary>"Select D (G) to drive, R (R) to reverse."</summary>
        public static string GearHint(string before)
        {
            return before + "Select D (" + InputLabels.Key("Vehicle/GearDrive") + ") to drive, R (" + InputLabels.Key("Vehicle/GearReverse") + ") to reverse.";
        }

        private void Say(string text)
        {
            gearMessage = text;
            gearMessageUntil = Time.unscaledTime + TellSeconds;
        }
    }
}
