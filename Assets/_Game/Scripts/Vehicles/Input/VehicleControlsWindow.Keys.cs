using System.Collections.Generic;
using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>The list of keys: one row per action with its keyboard, controller and wheel button. Click one and press the new one.</summary>
    public sealed partial class VehicleControlsWindow
    {
        private sealed class KeyRow
        {
            public InputAction action;
            public string label;
            public readonly List<int> keyboard = new List<int>();
            public readonly List<int> controller = new List<int>();
            public readonly List<int> wheel = new List<int>();
        }

        private sealed class KeySection
        {
            public string title;
            public readonly List<KeyRow> rows = new List<KeyRow>();
        }

        private static readonly string[] MapNames = { "Vehicle", "Player", "Placing", "Phone", "System", "Character" };
        private static readonly string[] SectionNames = { "Car", "On foot", "Building", "Phone", "Menus", "Character creator" };
        private const float LabelWidth = 215f;
        private const float CellWidth = 200f;

        private readonly List<KeySection> sections = new List<KeySection>();
        private List<string> clashes = new List<string>();
        private int sectionsFor = -1;
        private int shownSection;
        private InputAction rebindingAction;
        private int rebindingIndex;

        private void BuildSections()
        {
            sectionsFor = InputLabels.Version;
            clashes = InputClashes.Find(controls);
            sections.Clear();
            for (int m = 0; m < MapNames.Length; m++)
            {
                KeySection section = new KeySection { title = SectionNames[m] };
                foreach (InputAction action in controls.FindActionMap(MapNames[m], true).actions)
                {
                    if (!action.name.StartsWith("Debug"))
                    {
                        AddRows(section, action);
                    }
                }
                sections.Add(section);
            }
        }

        /// <summary>A movement key has one row per direction; every other action has one.</summary>
        private static void AddRows(KeySection section, InputAction action)
        {
            Dictionary<string, KeyRow> rows = new Dictionary<string, KeyRow>();
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (b.isComposite)
                {
                    continue;
                }
                string part = b.isPartOfComposite ? b.name : string.Empty;
                if (!rows.TryGetValue(part, out KeyRow row))
                {
                    row = new KeyRow { action = action, label = InputClashes.Pretty(action.name) + (part.Length > 0 ? " (" + part + ")" : string.Empty) };
                    rows[part] = row;
                    section.rows.Add(row);
                }
                string groups = b.groups ?? string.Empty;
                (groups.Contains("Gamepad") ? row.controller : groups.Contains("Wheel") ? row.wheel : row.keyboard).Add(i);
            }
        }

        private void DrawBindings()
        {
            if (controls == null)
            {
                GUILayout.Label("The controls are not loaded yet.");
                return;
            }
            if (sectionsFor != InputLabels.Version)
            {
                BuildSections();
            }
            bool drives = VehicleClientSettings.ControllerOnlyDrives;
            if (GUILayout.Toggle(drives, " The controller only drives, and does nothing on foot (for an analog keyboard that acts as a controller)") != drives)
            {
                VehicleClientSettings.ControllerOnlyDrives = !drives;
            }
            shownSection = GUILayout.Toolbar(shownSection, SectionNames, UiTheme.Choice);
            GUILayout.Space(4f);
            if (rebinding != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Box("Press the new key or button for " + rebindingLabel + "  (Esc cancels)");
                if (GUILayout.Button("Use no button", GUILayout.Width(120f)))
                {
                    ClearBinding();
                }
                GUILayout.EndHorizontal();
            }
            for (int i = 0; i < clashes.Count; i++)
            {
                GUILayout.Label((UiPrefs.HighContrast ? "<color=#ffe000>Used twice: " : "<color=#93450f>Used twice: ") + clashes[i] + "</color>", Rich());
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label(string.Empty, GUILayout.Width(LabelWidth));
            GUILayout.Label("Keyboard and mouse", GUILayout.Width(CellWidth));
            GUILayout.Label("Controller", GUILayout.Width(CellWidth));
            GUILayout.Label("Steering wheel", GUILayout.Width(CellWidth * 0.8f));
            GUILayout.EndHorizontal();
            KeySection section = sections[shownSection];
            for (int i = 0; i < section.rows.Count; i++)
            {
                KeyRow row = section.rows[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(row.label, GUILayout.Width(LabelWidth));
                DrawCell(row, row.keyboard, CellWidth);
                DrawCell(row, row.controller, CellWidth);
                if (row.wheel.Count == 0 && shownSection == 0 && (row.action.name == "Steer" || row.action.name == "Throttle" || row.action.name == "Brake"))
                {
                    GUILayout.Label("(see Steering wheel)", GUILayout.Width(CellWidth * 0.8f));
                }
                else
                {
                    DrawCell(row, row.wheel, CellWidth * 0.8f);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8f);
            GUI.enabled = rebinding == null;
            if (GUILayout.Button("Reset all keys and buttons"))
            {
                controls.RemoveAllBindingOverrides();
                SaveBindings();
            }
            GUI.enabled = true;
        }

        private static int richVersion;
        private static GUIStyle richLabel;

        private static GUIStyle Rich()
        {
            if (richLabel == null || richVersion != UiTheme.Version)
            {
                richVersion = UiTheme.Version;
                richLabel = new GUIStyle(GUI.skin.label) { richText = true };
            }
            return richLabel;
        }

        private void DrawCell(KeyRow row, List<int> indices, float width)
        {
            if (indices.Count == 0)
            {
                GUILayout.Label(string.Empty, GUILayout.Width(width));
                return;
            }
            float each = width / indices.Count - (indices.Count - 1) * 2f;
            GUI.enabled = rebinding == null;
            for (int i = 0; i < indices.Count; i++)
            {
                string shown = string.IsNullOrEmpty(row.action.bindings[indices[i]].effectivePath) ? "-" : row.action.GetBindingDisplayString(indices[i]);
                if (GUILayout.Button(shown.Length > 0 ? shown : "?", GUILayout.Width(each)))
                {
                    StartRebind(row.action, indices[i], row.label);
                }
            }
            GUI.enabled = true;
        }

        private void StartRebind(InputAction action, int index, string label)
        {
            bool wasEnabled = action.enabled;
            action.Disable();
            string groups = action.bindings[index].groups ?? string.Empty;
            rebindingLabel = label;
            rebindingAction = action;
            rebindingIndex = index;
            rebinding = action.PerformInteractiveRebinding(index)
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(op => FinishRebind(action, wasEnabled, true))
                .OnCancel(op => FinishRebind(action, wasEnabled, false));
            if (groups.Contains("Gamepad"))
            {
                rebinding.WithControlsHavingToMatchPath("<Gamepad>");
            }
            else if (groups.Contains("Wheel"))
            {
                // Wheels come in many kinds: anything with buttons that is no keyboard, mouse or controller.
                rebinding.WithControlsExcluding("<Keyboard>").WithControlsExcluding("<Pointer>").WithControlsExcluding("<Gamepad>").WithExpectedControlType("Button");
            }
            else
            {
                // Left click is how this page is used, so it cannot be picked here.
                rebinding.WithControlsExcluding("<Gamepad>").WithControlsExcluding("<Joystick>").WithControlsExcluding("<Pointer>/position").WithControlsExcluding("<Pointer>/delta")
                    .WithControlsExcluding("<Mouse>/leftButton").WithControlsExcluding("<Pointer>/press").WithControlsExcluding("<Mouse>/scroll").WithControlsExcluding("<Keyboard>/anyKey");
            }
            rebinding.Start();
        }

        private void ClearBinding()
        {
            InputAction action = rebindingAction;
            int index = rebindingIndex;
            CancelRebind();
            action.ApplyBindingOverride(index, string.Empty);
            SaveBindings();
        }

        private void FinishRebind(InputAction action, bool wasEnabled, bool changed)
        {
            rebinding?.Dispose();
            rebinding = null;
            if (wasEnabled)
            {
                action.Enable();
            }
            if (changed)
            {
                SaveBindings();
            }
        }

        private void CancelRebind()
        {
            if (rebinding != null)
            {
                rebinding.Cancel();
            }
        }

        private static void SaveBindings()
        {
            PlayerPrefs.SetString(KeyBindings, controls.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
            InputLabels.Changed();
        }
    }
}
