using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The local player's car buttons: getting out, everything inside the car that also has a key (engine, wipers, windows, belt, cruise
    /// control, radio, calls, seat), and, outside too, locking the nearest car within key range and using a repair kit. The same
    /// things can be clicked on the dashboard; both go through <see cref="CabinButtons"/>. One per client, made by the first car that appears.
    /// </summary>
    public sealed class VehicleLocalControls : MonoBehaviour
    {
        private const float LockRange = 25f;
        /// <summary>The keys button of a controller locks a car this near, in metres from the camera to its middle.</summary>
        private const float KeysRange = 7f;
        private const float SeatSpeed = 0.08f;
        private const float StaySeconds = 0.4f;

        private static readonly string[] ButtonActions =
        {
            "EngineStart", "Wipers", "Seatbelt", "CruiseSet", "CruiseResume", "CruiseCancel", "CruiseUp", "CruiseDown", "VolumeUp", "VolumeDown", "NextTrack", "PreviousTrack", "Answer", "HangUp"
        };

        private static readonly CabinControl[] ButtonControls =
        {
            CabinControl.Engine, CabinControl.WiperStalk, CabinControl.Belt, CabinControl.CruiseSet, CabinControl.CruiseResume, CabinControl.CruiseCancel, CabinControl.CruiseUp,
            CabinControl.CruiseDown, CabinControl.VolumeUp, CabinControl.VolumeDown, CabinControl.NextTrack, CabinControl.PreviousTrack, CabinControl.Answer, CabinControl.HangUp
        };

        private static VehicleLocalControls instance;

        private readonly InputAction[] buttons = new InputAction[14];
        private InputAction enterExit;
        private InputAction lockAction;
        private InputAction repairKitAction;
        private InputAction shiftUp;
        private InputAction punch;
        private InputAction windowAction;
        private InputAction hazardsAction;
        private InputAction accessoryAction;
        private InputAction seatForward;
        private InputAction seatBack;
        private InputAction seatUp;
        private InputAction seatDown;
        private InputAction coupling;
        private InputAction aids;
        private float enteredAt;
        private VehicleNet lastCar;
        private VehicleNet lastBack;

        public static void Ensure(InputActionAsset controls)
        {
            if (instance != null || controls == null || HeadlessMode.Active)
            {
                return;
            }
            GameObject go = new GameObject("VehicleLocalControls");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<VehicleLocalControls>();
            go.AddComponent<VehicleHud>();
            go.AddComponent<Screens.CarScreenController>().Init(controls);
            go.AddComponent<CarKeysPanel>().Init(controls);
            go.AddComponent<CabinSound>();
            go.AddComponent<VehicleForceFeedback>();
            go.AddComponent<WheelDebugView>().Init(controls);
            go.AddComponent<WheelFirstRun>();
            go.AddComponent<VehicleTelemetryView>().Init(controls);
            VehicleControlsWindow.Init(controls);
            _ = VehicleWheelInput.Instance;
            instance.FindActions(controls);
        }

        private void FindActions(InputActionAsset controls)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i] = Enabled(controls, "Vehicle/" + ButtonActions[i]);
            }
            enterExit = Enabled(controls, "Player/EnterExit");
            lockAction = Enabled(controls, "Vehicle/Lock");
            shiftUp = controls.FindAction("Vehicle/ShiftUp", true);
            punch = controls.FindAction("Player/Punch", true);
            repairKitAction = Enabled(controls, "Vehicle/RepairKit");
            windowAction = Enabled(controls, "Vehicle/Window");
            hazardsAction = Enabled(controls, "Vehicle/Hazards");
            accessoryAction = Enabled(controls, "Vehicle/Accessory");
            seatForward = Enabled(controls, "Vehicle/SeatForward");
            seatBack = Enabled(controls, "Vehicle/SeatBack");
            seatUp = Enabled(controls, "Vehicle/SeatUp");
            seatDown = Enabled(controls, "Vehicle/SeatDown");
            coupling = Enabled(controls, "Vehicle/Coupling");
            aids = Enabled(controls, "Vehicle/Aids");
        }

        private static InputAction Enabled(InputActionAsset controls, string name)
        {
            InputAction action = controls.FindAction(name, true);
            action.Enable();
            return action;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void Update()
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            VehicleNet back = VehicleNet.LocalCargo;
            if (back != lastBack)
            {
                lastBack = back;
                enteredAt = Time.unscaledTime;
            }
            if (car != lastCar)
            {
                lastCar = car;
                enteredAt = Time.unscaledTime;
            }
            if (Cursor.lockState != CursorLockMode.Locked || UiFocus.IsOpen || PhoneFocus.Active)
            {
                return;
            }
            // The press that got you in must not get you out again at once.
            if (car != null && enterExit.WasPressedThisFrame() && Time.unscaledTime - enteredAt > StaySeconds)
            {
                car.RequestExit();
            }
            if (back != null && enterExit.WasPressedThisFrame() && Time.unscaledTime - enteredAt > StaySeconds)
            {
                back.RequestLeaveCargo();
            }
            if (repairKitAction.WasPressedThisFrame())
            {
                // Next to (or in) a car: the server finds the car and checks that you have a kit.
                VehicleWorldNet.Instance?.RequestGarage(2);
            }
            if (Locks(lockAction, car == null ? punch : car.IsLocalDriver ? shiftUp : null) && Rides.RideNet.Local == null && Bikes.BikeInteractable.Aimed == null)
            {
                VehicleNet target = car != null ? car : Nearest(LockRange);
                if (target != null)
                {
                    target.RequestToggleLock();
                }
            }
            if (car != null)
            {
                InCar(car);
            }
        }

        /// <summary>
        /// The lock was asked for. One button of a controller is the lock for a passenger, shifts for the driver and hits on foot:
        /// <paramref name="first"/> is what goes before the lock now.
        /// </summary>
        public static bool Locks(InputAction lockAction, InputAction first)
        {
            return lockAction.WasPressedThisFrame() && !(first != null && first.WasPressedThisFrame() && first.activeControl == lockAction.activeControl);
        }

        /// <summary>On foot, the keys button of a controller: locks or unlocks the car next to you. False when there is none.</summary>
        public static bool LockBeside()
        {
            VehicleNet car = Rides.RideNet.Local == null && Bikes.BikeInteractable.Aimed == null ? Nearest(KeysRange) : null;
            if (car == null)
            {
                return false;
            }
            car.RequestToggleLock();
            return true;
        }

        private void InCar(VehicleNet car)
        {
            int seat = car.Seats.SeatOf(car.NetworkManager.LocalClientId);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (!buttons[i].WasPressedThisFrame())
                {
                    continue;
                }
                CabinControl control = ButtonControls[i];
                if (control == CabinControl.Belt)
                {
                    // Everybody has a belt, also where there is nothing to click.
                    car.RequestCabin(CabinAction.Belt);
                }
                else if (control >= CabinControl.VolumeUp && control <= CabinControl.PreviousTrack || control == CabinControl.Answer || control == CabinControl.HangUp)
                {
                    // The own radio and phone: from every seat.
                    CabinButtons.Media(control);
                }
                else
                {
                    CabinButtons.Press(car, control);
                }
            }
            if (windowAction.WasPressedThisFrame() && CabinLayout.WindowOf(seat) >= 0)
            {
                car.RequestCabin(CabinAction.Window, seat);
            }
            if (seat == 1 && hazardsAction.WasPressedThisFrame())
            {
                // The driver's press goes with the other lamps.
                car.RequestCabin(CabinAction.Hazards);
            }
            if (accessoryAction.WasPressedThisFrame() && Screens.CarScreenController.CanUseScreen(seat))
            {
                car.RequestCabin(CabinAction.Accessory, 2);
            }
            if (coupling.WasPressedThisFrame())
            {
                car.RequestCoupling();
            }
            if (aids.WasPressedThisFrame())
            {
                car.SwitchAids();
            }
            AdjustSeat(car);
        }

        private void AdjustSeat(VehicleNet car)
        {
            float forward = (seatForward.IsPressed() ? 1f : 0f) - (seatBack.IsPressed() ? 1f : 0f);
            float up = (seatUp.IsPressed() ? 1f : 0f) - (seatDown.IsPressed() ? 1f : 0f);
            if (forward != 0f || up != 0f)
            {
                string model = car.Model.id;
                VehicleClientSettings.SetSeat(model, VehicleClientSettings.SeatOf(model) + new Vector2(forward, up) * (SeatSpeed * Time.deltaTime));
            }
        }

        private static VehicleNet Nearest(float range)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return null;
            }
            Vector3 from = cam.transform.position;
            VehicleNet best = null;
            float bestDistance = range * range;
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                float d = (VehicleNet.All[i].transform.position - from).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = VehicleNet.All[i];
                }
            }
            return best;
        }
    }
}
