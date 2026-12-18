using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Offers the wheel setup by itself, once per wheel: when the player sits behind the wheel of a standing car with a steering wheel
    /// connected that was never set up. Later it can always be opened from Settings.
    /// </summary>
    public sealed class WheelFirstRun : MonoBehaviour
    {
        private const string Prefix = "vehicles.wheel2.offered.";
        private const float Interval = 1f;
        private const float StandingSpeed = 0.5f;

        private float next;

        private void Update()
        {
            if (Time.unscaledTime < next)
            {
                return;
            }
            next = Time.unscaledTime + Interval;
            VehicleWheelInput wheel = VehicleWheelInput.Instance;
            if (!wheel.NeedsSetup || UiFocus.IsOpen || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }
            VehicleNet car = VehicleNet.LocalVehicle;
            if (car == null || !car.IsLocalDriver || Mathf.Abs(car.Shown.speed) > StandingSpeed)
            {
                return;
            }
            string key = Prefix + WheelDevices.KeyOf(wheel.Device);
            if (PlayerPrefs.GetInt(key, 0) == 1)
            {
                return;
            }
            PlayerPrefs.SetInt(key, 1);
            VehicleControlsWindow.OpenWheelSetup();
        }
    }
}
