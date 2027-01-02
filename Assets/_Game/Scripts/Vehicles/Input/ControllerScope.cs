using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// For an analog keyboard that acts as a controller: its W and S are also the triggers of that controller, and on foot those open the pockets
    /// and the keys. With "the controller only drives" switched on, controllers are heard by the car and the menu button, and by nothing else.
    /// </summary>
    public static class ControllerScope
    {
        private static InputActionAsset asset;
        private static bool only;

        /// <summary>Uses this choice from now on, also for devices that are plugged in later.</summary>
        public static void Apply(InputActionAsset controls, bool onlyDriving)
        {
            InputSystem.onDeviceChange -= OnDevice;
            asset = controls;
            only = onlyDriving;
            if (controls == null)
            {
                return;
            }
            if (only)
            {
                InputSystem.onDeviceChange += OnDevice;
            }
            Set();
        }

        private static void OnDevice(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Removed)
            {
                Set();
            }
        }

        private static void Set()
        {
            List<InputDevice> others = null;
            if (only)
            {
                others = new List<InputDevice>();
                foreach (InputDevice device in InputSystem.devices)
                {
                    if (!(device is Gamepad))
                    {
                        others.Add(device);
                    }
                }
            }
            foreach (InputActionMap map in asset.actionMaps)
            {
                if (map.name == "Vehicle" || map.name == "System" || only == false && map.devices == null)
                {
                    continue;
                }
                map.devices = only ? new UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>(others.ToArray()) : (UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>?)null;
            }
        }
    }
}
