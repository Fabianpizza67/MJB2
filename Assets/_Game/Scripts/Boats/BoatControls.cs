using CityGame.Core;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Boats
{
    /// <summary>The helm of the local player: the same pedals, wheel and enter key as a car.</summary>
    public sealed class BoatControls : MonoBehaviour
    {
        private const float StaySeconds = 0.4f;
        private const string AnchorAction = "Vehicle/Handbrake";
        private static BoatControls instance;

        /// <summary>Push and turn of a play test, instead of the keys.</summary>
        public static Vector2? TestHelm;

        private InputAction forward;
        private InputAction back;
        private InputAction steer;
        private InputAction enterExit;
        private InputAction anchor;
        private BoatNet last;
        private float enteredAt;
        private bool steered;

        public static void Ensure(InputActionAsset controls)
        {
            if (instance != null || controls == null)
            {
                return;
            }
            GameObject go = new GameObject("BoatControls");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BoatControls>();
            instance.forward = Find(controls, "Vehicle/Throttle");
            instance.back = Find(controls, "Vehicle/Brake");
            instance.steer = Find(controls, "Vehicle/Steer");
            instance.enterExit = Find(controls, "Player/EnterExit");
            instance.anchor = Find(controls, AnchorAction);
        }

        private static InputAction Find(InputActionAsset controls, string name)
        {
            InputAction action = controls.FindAction(name, true);
            action.Enable();
            return action;
        }

        private static bool Listens => Cursor.lockState == CursorLockMode.Locked && !UiFocus.IsOpen && !PhoneFocus.Active;

        public static void Read(out float push, out float turn)
        {
            push = 0f;
            turn = 0f;
            if (TestHelm.HasValue)
            {
                push = TestHelm.Value.x;
                turn = TestHelm.Value.y;
            }
            else if (instance != null && Listens)
            {
                push = Mathf.Clamp(instance.forward.ReadValue<float>() - instance.back.ReadValue<float>(), -1f, 1f);
                turn = Mathf.Clamp(instance.steer.ReadValue<float>(), -1f, 1f);
                VehicleWheelInput.Mix(ref push, ref turn);
            }
        }

        private void Update()
        {
            BoatNet boat = BoatNet.Local;
            if (boat != last)
            {
                last = boat;
                enteredAt = Time.unscaledTime;
                if (boat != null)
                {
                    // Cars switch these off when somebody gets out.
                    forward.Enable();
                    back.Enable();
                    steer.Enable();
                    anchor.Enable();
                }
            }
            bool steers = boat != null && boat.IsSpawned && boat.Crew.Driver == boat.NetworkManager.LocalClientId;
            if (steers && !steered && boat.Walkable)
            {
                GameMessages.Show("You are at the helm.  " + InputLabels.Key(AnchorAction) + ": anchor   " + InputLabels.Key("Player/EnterExit") + ": stand up");
            }
            steered = steers;
            if (steers && boat.Spec.UsesFuel && VehicleWheelInput.Instance.Device != null)
            {
                WheelReading wheel = VehicleWheelInput.LastMix;
                VehicleForceFeedback.Tell(boat.Feels(wheel.angle, wheel.lockAngle));
            }
            if (steers && boat.Walkable && Listens && anchor.WasPressedThisFrame())
            {
                boat.RequestAnchor();
            }
            if (boat != null && Listens && enterExit.WasPressedThisFrame() && Time.unscaledTime - enteredAt > StaySeconds)
            {
                boat.RequestExit();
            }
        }
    }
}
