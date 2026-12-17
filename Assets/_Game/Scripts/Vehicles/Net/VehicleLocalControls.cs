using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The local player's car buttons that work in any seat or outside: Interact (E) gets out, Lock (K) locks or unlocks the car you sit
    /// in or, outside, the nearest car within key range (the server checks the key). One per client, made by the first car that appears.
    /// </summary>
    public sealed class VehicleLocalControls : MonoBehaviour
    {
        private const float LockRange = 25f;

        private static VehicleLocalControls instance;

        private InputAction interact;
        private InputAction lockAction;
        private float enteredAt;
        private VehicleNet lastCar;

        public static void Ensure(InputActionAsset controls)
        {
            if (instance != null || controls == null || HeadlessMode.Active)
            {
                return;
            }
            GameObject go = new GameObject("VehicleLocalControls");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<VehicleLocalControls>();
            instance.interact = controls.FindAction("Player/Interact", true);
            instance.lockAction = controls.FindAction("Vehicle/Lock", true);
            instance.lockAction.Enable();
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
            if (Cursor.lockState != CursorLockMode.Locked || UiFocus.IsOpen)
            {
                return;
            }
            VehicleNet car = VehicleNet.LocalVehicle;
            if (car != lastCar)
            {
                lastCar = car;
                enteredAt = Time.unscaledTime;
            }
            // The press that got you in must not get you out again at once.
            if (car != null && interact.WasPressedThisFrame() && Time.unscaledTime - enteredAt > 0.4f)
            {
                car.RequestExit();
            }
            if (lockAction.WasPressedThisFrame())
            {
                VehicleNet target = car != null ? car : Nearest();
                if (target != null)
                {
                    target.RequestToggleLock();
                }
            }
        }

        private static VehicleNet Nearest()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return null;
            }
            Vector3 from = cam.transform.position;
            VehicleNet best = null;
            float bestDistance = LockRange * LockRange;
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
