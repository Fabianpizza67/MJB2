using System.Collections.Generic;
using CityGame.Core;
using UnityEditor;
using UnityEngine.InputSystem;

namespace CityGame.Life.EditorTools
{
    /// <summary>The Help app: every page opens, every key of the game is on it as the player set it, and tasks are never on the screen.</summary>
    public static partial class SelfTestsLife
    {
        /// <summary>Actions that are no key to learn: menus of admins, looking at numbers of the steering wheel, moving through menus.</summary>
        private static readonly HashSet<string> NotTold = new HashSet<string>
        {
            "System/ToggleSettings", "System/ToggleAdmin", "Vehicle/WheelDebug", "Vehicle/Telemetry", "Vehicle/CopyWheelReport", "Vehicle/CabinScroll", "Phone/Navigate", "Phone/Confirm", "Phone/Back", "Phone/Scroll"
        };

        private static void Help()
        {
            LifeRig.Money(1000, 1000);
            LifeRig rig = new LifeRig();
            rig.Join(Ann, Bob, Cor);
            string home = rig.Read(Ann, "welcome");
            Check(home.Contains("How it works") && home.Contains("Food and water"), "the first page has the other pages");
            string[] pages = { "foot", "drive", "menus", "build", "work", "company", "clothesshop", "grocery", "farm", "freight", "crates", "food", "clothes", "health", "cars", "gears", "grip", "tyres", "devices", "fuel", "police" };
            string all = string.Empty;
            foreach (string id in pages)
            {
                string text = rig.Read(Ann, "help:" + id);
                Check(text.Length > 200, "the page '" + id + "' has something to say");
                all += text + "\n";
            }
            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Settings/Controls.inputactions");
            List<string> missing = new List<string>();
            foreach (string map in new[] { "Player", "System", "Vehicle", "Phone", "Placing" })
            {
                foreach (InputAction action in controls.FindActionMap(map, true).actions)
                {
                    string name = map + "/" + action.name;
                    if (!action.name.StartsWith("Debug") && !NotTold.Contains(name) && !all.Contains("{all:" + name + "}"))
                    {
                        missing.Add(name);
                    }
                }
            }
            Check(missing.Count == 0, "every key is on a page: " + string.Join(", ", missing));
            InputActionAsset mine = UnityEngine.Object.Instantiate(controls);
            InputLabels.Use(mine);
            string filled = InputLabels.Fill(all);
            Check(!filled.Contains("{") && !filled.Contains("}"), "every name of a key on the pages exists");
            Check(InputLabels.Fill("{all:Phone/OpenPhone}").Contains("controller") && InputLabels.Fill("{pad:Player/Punch}").Length > 1 && InputLabels.Fill("{pad:Player/Block}") != InputLabels.Fill("{pad:Phone/OpenPhone}"), "the phone and the controller buttons are on the pages by name: " + InputLabels.Fill("{all:Phone/OpenPhone}"));
            mine.FindAction("Player/PersonMenu").ApplyBindingOverride(0, "<Keyboard>/m");
            InputLabels.Changed();
            Check(InputLabels.Fill("press {Player/PersonMenu} now") == "press M now" && InputLabels.Fill("a {b} c {") == "a {b} c {", "the key that the player chose is in the text, and other brackets stay");
            InputLabels.Use(controls);
            UnityEngine.Object.DestroyImmediate(mine);
            string tyres = rig.Read(Ann, "help:tyres");
            Check(tyres.Contains("700 km") && tyres.Contains("30%") && tyres.Contains("280"), "also those of the tyres: " + tyres.Replace("\n", " / "));
            rig.life.config.shops.food_bank_meals_per_day = 7;
            Check(rig.Read(Ann, "help:food").Contains("7 free meals"), "the numbers are those of this server");
            rig.desk = World.Interiors.DeskKind.HarbourDesk;
            rig.life.TakeJob(1, Jobs.Port);
            rig.life.BeginDuty(rig.life.Player(Ann), Jobs.Port, 0);
            TaskView view = rig.life.TaskOf(1);
            Check(view.todo.Exists(t => t.Contains("Take a crate")) && view.text.Length == 0 && view.marker, "work is in the Help app, with a marker where E does something, and not on the screen");
            rig.life.Player(Ann).noColumns = true;
            Check(rig.life.TaskOf(1).marker, "that marker stays, or the work cannot be done");
            rig.life.config.shops.food_bank_meals_per_day = 3;
        }
    }
}
