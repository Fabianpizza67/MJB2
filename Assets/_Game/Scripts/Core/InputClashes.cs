using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace CityGame.Core
{
    /// <summary>
    /// Finds keys and buttons that do two things at the same moment. The same key may be used twice when the two never listen together: space
    /// jumps on foot and is the handbrake in a car.
    /// </summary>
    public static class InputClashes
    {
        public static readonly string[] Contexts = { "On foot", "In a car", "Phone", "Character creator" };

        private static readonly string[] WalkingCarActions = { "Lock", "RepairKit", "WheelDebug", "Telemetry", "CopyWheelReport" };
        private static readonly string[] SeatedPlayerActions = { "Look", "EnterExit", "PushToTalk", "PlayerMenu", "VoiceDiagnostics", "Radio" };
        private static readonly string[] PhoneInHand = { "OpenPhone", "UseMouse" };

        /// <summary>Whether an action listens in a context.</summary>
        public static bool Listens(InputAction action, int context)
        {
            string map = action.actionMap.name;
            string name = action.name;
            if (map == "System")
            {
                return true;
            }
            switch (context)
            {
                case 0: return map == "Player" || map == "Vehicle" && Has(WalkingCarActions, name) || map == "Phone" && Has(PhoneInHand, name);
                case 1: return map == "Vehicle" || map == "Player" && Has(SeatedPlayerActions, name) || map == "Phone" && Has(PhoneInHand, name);
                case 2: return map == "Phone";
                default: return map == "Character";
            }
        }

        /// <summary>One line per clash, for the controls page and the tests.</summary>
        public static List<string> Find(InputActionAsset asset)
        {
            List<string> clashes = new List<string>();
            for (int context = 0; context < Contexts.Length; context++)
            {
                Dictionary<string, InputAction> used = new Dictionary<string, InputAction>();
                foreach (InputActionMap map in asset.actionMaps)
                {
                    foreach (InputAction action in map.actions)
                    {
                        if (!Listens(action, context))
                        {
                            continue;
                        }
                        foreach (InputBinding binding in action.bindings)
                        {
                            string path = binding.effectivePath;
                            if (binding.isComposite || string.IsNullOrEmpty(path))
                            {
                                continue;
                            }
                            if (used.TryGetValue(path, out InputAction other) && other != action && !Allowed(other, action))
                            {
                                string line = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice) + ": " + Pretty(other.name) + " and " + Pretty(action.name)
                                    + "  (" + Contexts[context].ToLowerInvariant() + ")";
                                clashes.Add(line);
                            }
                            else
                            {
                                used[path] = action;
                            }
                        }
                    }
                }
            }
            return clashes;
        }

        /// <summary>F10 is one button on purpose: for an admin it opens the admin panel, for everybody else the settings.</summary>
        private static bool Allowed(InputAction a, InputAction b)
        {
            // While driving these two controller buttons shift; the passenger and somebody on foot lock with the one, and with the phone out
            // the other is for the phone.
            if (Pair(a, b, "Lock", "ShiftUp") || Pair(a, b, "UseMouse", "ShiftDown"))
            {
                return true;
            }
            return a.name == "ToggleSettings" && b.name == "ToggleAdmin" || a.name == "ToggleAdmin" && b.name == "ToggleSettings";
        }

        private static bool Pair(InputAction a, InputAction b, string one, string other)
        {
            return a.name == one && b.name == other || a.name == other && b.name == one;
        }

        private static bool Has(string[] names, string name)
        {
            return System.Array.IndexOf(names, name) >= 0;
        }

        /// <summary>"IndicatorLeft" to "Indicator left".</summary>
        public static string Pretty(string name)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]))
                {
                    b.Append(' ').Append(char.ToLowerInvariant(name[i]));
                }
                else
                {
                    b.Append(name[i]);
                }
            }
            return b.ToString();
        }
    }
}
