using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using CityGame.Core;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Reads a pedal or the steering from every device apart. An action by itself gives the value of the strongest control, so a key that is
    /// down would always beat a trigger that is halfway. Here the gradual device counts as soon as it is touched, and the key only when it is not.
    /// That way a controller and a keyboard work at the same time, also when one keyboard is both (an analog keyboard that acts as a controller).
    /// </summary>
    public static class AxisReader
    {
        /// <summary>From here a trigger or a stick counts as touched.</summary>
        public const float Touched = 0.02f;

        private sealed class Parts
        {
            public int version = -1;
            public readonly List<InputControl<float>> controls = new List<InputControl<float>>();
            public readonly List<float> signs = new List<float>();
            public readonly List<bool> keys = new List<bool>();
        }

        private static readonly Dictionary<InputAction, Parts> Known = new Dictionary<InputAction, Parts>();

        /// <summary>The value now. <paramref name="ignored"/>: a device that is read somewhere else (the steering wheel); <paramref name="noPads"/>: only keys count.</summary>
        public static float Read(InputAction action, InputDevice ignored, bool noPads, out bool isKey)
        {
            isKey = false;
            if (!action.enabled)
            {
                return 0f;
            }
            Parts parts = PartsOf(action);
            float gradual = 0f;
            float least = 0f;
            float most = 0f;
            for (int i = 0; i < parts.controls.Count; i++)
            {
                InputControl<float> control = parts.controls[i];
                if (!control.device.added)
                {
                    continue;
                }
                if (parts.keys[i])
                {
                    float key = control.ReadValue() * parts.signs[i];
                    least = Mathf.Min(least, key);
                    most = Mathf.Max(most, key);
                }
                else if (!noPads && control.device != ignored)
                {
                    float value = control.ReadValue() * parts.signs[i];
                    gradual = Mathf.Abs(value) > Mathf.Abs(gradual) ? value : gradual;
                }
            }
            if (Mathf.Abs(gradual) > Touched)
            {
                return gradual;
            }
            float keyed = least + most;
            isKey = keyed != 0f;
            return keyed;
        }

        /// <summary>The controls of an action, kept until a device or a key changes, so reading makes no garbage.</summary>
        private static Parts PartsOf(InputAction action)
        {
            if (!Known.TryGetValue(action, out Parts parts))
            {
                parts = new Parts();
                Known[action] = parts;
            }
            var now = action.controls;
            if (parts.version == InputLabels.Version && Same(parts, now))
            {
                return parts;
            }
            parts.version = InputLabels.Version;
            parts.controls.Clear();
            parts.signs.Clear();
            parts.keys.Clear();
            for (int i = 0; i < now.Count; i++)
            {
                if (now[i] is InputControl<float> control)
                {
                    int binding = action.GetBindingIndexForControl(control);
                    parts.controls.Add(control);
                    parts.signs.Add(binding >= 0 && action.bindings[binding].isPartOfComposite && action.bindings[binding].name.ToLowerInvariant() == "negative" ? -1f : 1f);
                    parts.keys.Add(control.device is Keyboard || control.device is Mouse && control is ButtonControl);
                }
            }
            return parts;
        }

        private static bool Same(Parts parts, UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputControl> now)
        {
            if (parts.controls.Count != now.Count)
            {
                return false;
            }
            for (int i = 0; i < now.Count; i++)
            {
                if (!ReferenceEquals(parts.controls[i], now[i]))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
