using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// What a force feedback wheel would need to do. The Input System cannot send force feedback to HID wheels (that needs DirectInput
    /// or a maker's own SDK on each platform), so the only backend now is <see cref="NoWheelForce"/>. UNVERIFIED: no wheel was
    /// available to test with; a real backend plugs in through <see cref="VehicleForceFeedback.Backend"/>.
    /// </summary>
    public interface IWheelForce
    {
        bool Available { get; }

        /// <summary>Centring spring, 0..1 strength.</summary>
        void Spring(float strength);

        /// <summary>A steady push, -1 (left) .. 1 (right): the tyres' self-aligning force.</summary>
        void Constant(float force);

        /// <summary>A short knock (kerb, crash), 0..1.</summary>
        void Bump(float strength);

        void Stop();
    }

    /// <summary>The backend used when no wheel force feedback is available: does nothing.</summary>
    public sealed class NoWheelForce : IWheelForce
    {
        public bool Available => false;
        public void Spring(float strength) { }
        public void Constant(float force) { }
        public void Bump(float strength) { }
        public void Stop() { }
    }

    /// <summary>
    /// Works out the forces from the own car each frame and sends them to the wheel backend; with a controller it rumbles on crashes and
    /// when the tyres slide. Strength is a player setting (0 turns it off).
    /// </summary>
    public sealed class VehicleForceFeedback : MonoBehaviour
    {
        private const string KeyStrength = "vehicles.forceFeedback";

        public static IWheelForce Backend { get; set; } = new NoWheelForce();

        /// <summary>0..1, multiplies every force and rumble.</summary>
        public static float Strength
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyStrength, 0.7f));
            set => PlayerPrefs.SetFloat(KeyStrength, Mathf.Clamp01(value));
        }

        /// <summary>The last forces worked out (shown in the raw input view so they can be checked without a wheel).</summary>
        public static float LastSpring { get; private set; }
        public static float LastConstant { get; private set; }
        public static float LastRumble { get; private set; }

        /// <summary>One line for the raw input view.</summary>
        public static string Describe()
        {
            return (Backend.Available ? "on" : "no backend") + ", spring " + LastSpring.ToString("0.00") + ", push " + LastConstant.ToString("0.00") + ", rumble "
                + LastRumble.ToString("0.00");
        }

        private int lastHealth = -1;
        private float bump;
        private bool rumbling;

        private void Update()
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            float strength = Strength;
            if (car == null || !car.IsLocalDriver || strength <= 0f)
            {
                Release();
                lastHealth = -1;
                return;
            }
            VehicleSnapshot shown = car.Shown;
            VehicleStatus status = car.Status;
            int health = 0;
            for (int i = 0; i < VehicleParts.Count; i++)
            {
                health += status.Part(i);
            }
            if (lastHealth >= 0 && health < lastHealth - 2)
            {
                bump = Mathf.Clamp01((lastHealth - health) / 40f + 0.3f);
                Backend.Bump(bump * strength);
            }
            lastHealth = health;
            bump = Mathf.MoveTowards(bump, 0f, Time.unscaledDeltaTime * 3f);

            float speed = Mathf.Abs(shown.speed);
            LastSpring = Mathf.Clamp01(0.15f + speed / 30f) * strength;
            // Aligning force pulls toward the straight-ahead position and fades as the front tyres slide.
            LastConstant = -shown.steer * Mathf.Clamp01(speed / 15f) * (1f - Mathf.Clamp01(shown.slip)) * 0.6f * strength;
            Backend.Spring(LastSpring);
            Backend.Constant(LastConstant);

            LastRumble = Mathf.Clamp01(bump + Mathf.Clamp01(shown.slip - 0.3f) * 0.4f) * strength;
            Gamepad pad = Gamepad.current;
            if (pad != null && (LastRumble > 0.02f || rumbling))
            {
                rumbling = LastRumble > 0.02f;
                pad.SetMotorSpeeds(LastRumble * 0.8f, LastRumble);
            }
        }

        private void Release()
        {
            LastSpring = 0f;
            LastConstant = 0f;
            LastRumble = 0f;
            if (rumbling)
            {
                rumbling = false;
                Gamepad.current?.SetMotorSpeeds(0f, 0f);
            }
            Backend.Stop();
        }

        private void OnDisable()
        {
            Release();
        }
    }
}
