using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace CityGame.Core
{
    /// <summary>
    /// The key or button that belongs to an action right now, as short text for hints and lists ("F", "Left Alt"). Follows every change the
    /// player makes; the texts are kept, so asking each frame costs nothing.
    /// </summary>
    public static class InputLabels
    {
        private static readonly Dictionary<string, string> Keys = new Dictionary<string, string>();
        private static InputActionAsset asset;

        /// <summary>Counts up when a binding changed, so lists know they must build their texts again.</summary>
        public static int Version { get; private set; }

        public static void Use(InputActionAsset controls)
        {
            asset = controls;
            Changed();
        }

        public static void Changed()
        {
            Keys.Clear();
            Version++;
        }

        /// <summary>The keyboard or mouse binding of an action like "Vehicle/Horn"; a dash when it has none.</summary>
        public static string Key(string action)
        {
            return Of(action, "Keyboard&Mouse");
        }

        /// <summary>The binding in a group: Keyboard&amp;Mouse, Gamepad or Wheel.</summary>
        public static string Of(string action, string group)
        {
            string id = group + "|" + action;
            if (group == "Keyboard&Mouse")
            {
                id = action;
            }
            if (Keys.TryGetValue(id, out string text))
            {
                return text;
            }
            text = Read(asset != null ? asset.FindAction(action) : null, group);
            if (asset != null)
            {
                Keys[id] = text;
            }
            return text;
        }

        private static string Read(InputAction action, string group)
        {
            string text = string.Empty;
            for (int i = 0; action != null && i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (b.isComposite || string.IsNullOrEmpty(b.effectivePath) || b.groups == null || !b.groups.Contains(group))
                {
                    continue;
                }
                string one = action.GetBindingDisplayString(i);
                if (one.Length > 0 && !text.Contains(one))
                {
                    text += (text.Length > 0 ? " / " : string.Empty) + one;
                }
            }
            return text.Length > 0 ? text : "-";
        }
    }
}
