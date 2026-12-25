using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Rides
{
    public enum RideKey
    {
        Exit, Bell, Lights, Lock, Announce, Sign, Swap,
        Count
    }

    /// <summary>
    /// The keys of the local player on a bike or a bus. They are the ones of a car (horn, lights, lock, ...), so everybody's own keys and controller
    /// work here too.
    /// </summary>
    public sealed class RideControls : MonoBehaviour
    {
        public static readonly string[] Actions =
        {
            "Player/EnterExit", "Vehicle/Horn", "Vehicle/Lights", "Vehicle/Lock", "Vehicle/Hazards", "Vehicle/IndicatorRight", "Vehicle/Handbrake"
        };

        private const float StaySeconds = 0.4f;
        private static RideControls instance;

        /// <summary>Push and turn of an automatic test, instead of the keys.</summary>
        public static Vector2? TestDrive;

        /// <summary>A key an automatic test presses: used once.</summary>
        public static RideKey? TestKey;

        private readonly InputAction[] keys = new InputAction[(int)RideKey.Count];
        private InputAction forward;
        private InputAction back;
        private InputAction steer;
        private RideNet last;
        private float enteredAt;

        public static void Ensure(InputActionAsset controls)
        {
            if (instance != null || controls == null)
            {
                return;
            }
            GameObject go = new GameObject("RideControls");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<RideControls>();
            instance.forward = controls.FindAction("Vehicle/Throttle", true);
            instance.back = controls.FindAction("Vehicle/Brake", true);
            instance.steer = controls.FindAction("Vehicle/Steer", true);
            for (int i = 0; i < Actions.Length; i++)
            {
                instance.keys[i] = controls.FindAction(Actions[i], true);
            }
            instance.EnableAll();
        }

        private void EnableAll()
        {
            forward.Enable();
            back.Enable();
            steer.Enable();
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].Enable();
            }
        }

        private static bool Listens => Cursor.lockState == CursorLockMode.Locked && !UiFocus.IsOpen && !PhoneFocus.Active;

        /// <summary>What the driver does now.</summary>
        public static RideCommand Read()
        {
            if (TestDrive.HasValue)
            {
                return new RideCommand { push = TestDrive.Value.x, turn = TestDrive.Value.y };
            }
            if (instance == null || !Listens)
            {
                return default;
            }
            float push = Mathf.Clamp(instance.forward.ReadValue<float>() - instance.back.ReadValue<float>(), -1f, 1f);
            float turn = Mathf.Clamp(instance.steer.ReadValue<float>(), -1f, 1f);
            if (instance.last is Transit.BusNet)
            {
                Vehicles.VehicleWheelInput.Mix(ref push, ref turn);
            }
            return new RideCommand
            {
                push = push, turn = turn, brake = instance.keys[(int)RideKey.Swap].IsPressed()
            };
        }

        public static string Label(RideKey key)
        {
            return InputLabels.Key(Actions[(int)key]);
        }

        private void Update()
        {
            RideNet ride = RideNet.Local;
            if (ride != last)
            {
                last = ride;
                enteredAt = Time.unscaledTime;
                if (ride != null)
                {
                    // Cars switch these off when somebody gets out.
                    EnableAll();
                }
            }
            if (TestKey.HasValue)
            {
                RideKey key = TestKey.Value;
                TestKey = null;
                Press(ride, key);
            }
            if (!Listens || ride != null && Time.unscaledTime - enteredAt < StaySeconds)
            {
                return;
            }
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i].WasPressedThisFrame())
                {
                    Press(ride, (RideKey)i);
                }
            }
        }

        private static void Press(RideNet ride, RideKey key)
        {
            if (ride != null)
            {
                ride.LocalKey(key);
            }
            else if (key == RideKey.Lock)
            {
                Bikes.BikeInteractable.LockAimed();
            }
        }
    }
}
