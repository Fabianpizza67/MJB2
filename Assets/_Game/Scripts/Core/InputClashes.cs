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
        public static readonly string[] Contexts = { "On foot", "In a car", "Phone", "Character creator", "Build mode" };

        private static readonly string[] WalkingCarActions = { "Lock", "RepairKit", "WheelDebug", "Telemetry", "CopyWheelReport" };
        private static readonly string[] SeatedPlayerActions = { "Look", "EnterExit", "PushToTalk", "PlayerMenu", "VoiceDiagnostics", "Radio" };
        private static readonly string[] PhoneInHand = { "OpenPhone", "UseMouse" };
        private static readonly string[] PlacingOnFoot = { "Build", "Change" };
        private static readonly string[] PlayerWhoBuilds = { "Move", "Look", "Jump", "Sprint", "Interact", "DropItem", "Pocket1", "Pocket2", "Pocket3", "Pocket4" };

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
                case 0: return map == "Player" || map == "Vehicle" && Has(WalkingCarActions, name) || map == "Phone" && Has(PhoneInHand, name) || map == "Placing" && Has(PlacingOnFoot, name);
                case 1: return map == "Vehicle" || map == "Player" && Has(SeatedPlayerActions, name) || map == "Phone" && Has(PhoneInHand, name);
                case 2: return map == "Phone";
                case 4: return map == "Placing" && name != "Change" || map == "Player" && Has(PlayerWhoBuilds, name);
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
            // One controller button shifts up for the driver, locks for a passenger and hits on foot (there the keys button locks). Another shifts
            // down for the driver and blocks on foot, and with the phone out it is for the phone.
            if (Pair(a, b, "Lock", "ShiftUp") || Pair(a, b, "Lock", "Punch") || Pair(a, b, "UseMouse", "ShiftDown") || Pair(a, b, "UseMouse", "Block"))
            {
                return true;
            }
            // In a home or business of your own the key starts build mode, anywhere else it throws. On a controller one button goes back, and out when there
            // is nothing to go back from; and moving a thing a little goes before putting the crate down.
            if (Pair(a, b, "Build", "Throw") || Pair(a, b, "Build", "Cancel") || Pair(a, b, "NudgeBack", "DropItem"))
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
