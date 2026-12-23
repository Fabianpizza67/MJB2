using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Boats
{
    /// <summary>The helm of the local player: the same pedals, wheel and enter key as a car.</summary>
    public sealed class BoatControls : MonoBehaviour
    {
        private const float StaySeconds = 0.4f;
        private static BoatControls instance;

        /// <summary>Push and turn of a play test, instead of the keys.</summary>
        public static Vector2? TestHelm;

        private InputAction forward;
        private InputAction back;
        private InputAction steer;
        private InputAction enterExit;
        private BoatNet last;
        private float enteredAt;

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
                }
            }
            if (boat != null && Listens && enterExit.WasPressedThisFrame() && Time.unscaledTime - enteredAt > StaySeconds)
            {
                boat.RequestExit();
            }
        }
    }

    /// <summary>Aiming at a boat: F gets on board.</summary>
    [RequireComponent(typeof(BoatNet))]
    public sealed class BoatInteractable : Interactable
    {
        private BoatNet net;
        private int promptFor = -1;
        private string enter;
        private string closed;

        private void Awake()
        {
            net = GetComponent<BoatNet>();
        }

        public override bool UsesEnterKey => true;

        public override string Prompt
        {
            get
            {
                if (!net.IsSpawned || net.Capsized)
                {
                    return null;
                }
                if (promptFor != InputLabels.Version)
                {
                    promptFor = InputLabels.Version;
                    string key = InputLabels.Key("Player/EnterExit");
                    enter = key + "  Get on board";
                    closed = "Locked  (" + key + " with the key)";
                }
                return net.Seats.Count >= net.Spec.seats.Length ? "No free place" : net.Locked ? closed : enter;
            }
        }

        public override void Interact(bool repeat)
        {
            if (!repeat)
            {
                net.RequestEnter();
            }
        }
    }
}
