using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// ABS and traction control as the driver sees them: the lamps, and the switch that some cars have. The server only listens to the switch
    /// when the car has one (see VehicleSimulator.Wheels.cs). Whoever gets in finds the aids on.
    /// </summary>
    public sealed partial class VehicleNet
    {
        /// <summary>A lamp stays on this long, so one short help can be seen.</summary>
        private const float LampSeconds = 0.35f;

        private bool aidsOff;
        private float absUntil;
        private float tractionUntil;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Automatic tests: the driver switched the aids off.</summary>
        public static bool TestAidsOff { get; set; }
#endif

        /// <summary>The aids this car has now, for its driver: those of the car itself or of an easy handling level.</summary>
        public bool HasAbs => simulator != null && simulator.Tuning.abs;
        public bool HasTraction => simulator != null && simulator.Tuning.tractionControl;

        /// <summary>The driver on this computer switched them off.</summary>
        public bool AidsOff => aidsOff && Model.aids_switch && IsLocalDriver;

        /// <summary>They work at this moment (only known to the driver).</summary>
        public bool AbsWorks => IsLocalDriver && Time.unscaledTime < absUntil;
        public bool TractionWorks => IsLocalDriver && Time.unscaledTime < tractionUntil;

        /// <summary>The key, and the switch on the car's screen.</summary>
        public void SwitchAids()
        {
            if (!IsLocalDriver)
            {
                return;
            }
            if (!Model.aids_switch)
            {
                Say(HasAbs || HasTraction ? "The driving aids of this car cannot be switched off." : "This car has no driving aids.");
                return;
            }
            aidsOff = !aidsOff;
            Say(aidsOff ? "ABS and traction control are off. Be gentle with the pedals." : "ABS and traction control are on.");
        }

        private void AskAids(ref DrivingInput input)
        {
            input.aidsOff = AidsOff;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            input.aidsOff |= TestAidsOff;
#endif
        }

        private void ShowAids()
        {
            absUntil = simulator.AbsActive ? Time.unscaledTime + LampSeconds : absUntil;
            tractionUntil = simulator.TractionActive ? Time.unscaledTime + LampSeconds : tractionUntil;
        }
    }
}
