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
            string id = group == "Keyboard&Mouse" ? action : group + "|" + action;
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

        /// <summary>
        /// Puts the player's own keys in a text: {Player/Interact} becomes the key, {all:Player/Interact} also the buttons of a controller and a steering
        /// wheel when they have one for it, {pad:Player/Interact} only the button of the controller.
        /// </summary>
        public static string Fill(string text)
        {
            int open = string.IsNullOrEmpty(text) ? -1 : text.IndexOf('{');
            while (open >= 0)
            {
                int end = text.IndexOf('}', open);
                if (end < 0)
                {
                    break;
                }
                string name = text.Substring(open + 1, end - open - 1);
                bool all = name.StartsWith("all:", System.StringComparison.Ordinal);
                bool pad = name.StartsWith("pad:", System.StringComparison.Ordinal);
                name = all || pad ? name.Substring(4) : name;
                string keys = name.IndexOf('/') > 0 && name.IndexOf(' ') < 0 ? all ? All(name) : pad ? Of(name, "Gamepad") : Key(name) : null;
                if (keys != null)
                {
                    text = text.Substring(0, open) + keys + text.Substring(end + 1);
                    end = open + keys.Length - 1;
                }
                open = end + 1 < text.Length ? text.IndexOf('{', end + 1) : -1;
            }
            return text;
        }

        private static string All(string action)
        {
            string text = Key(action);
            string pad = Of(action, "Gamepad");
            string wheel = Of(action, "Wheel");
            text = pad == "-" ? text : (text == "-" ? string.Empty : text + ", ") + "controller " + pad;
            return wheel == "-" ? text : (text == "-" ? string.Empty : text + ", ") + "wheel " + wheel;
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
