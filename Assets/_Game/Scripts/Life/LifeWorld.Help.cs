using System;
using System.Collections.Generic;
using CityGame.Vehicles.Screens;

namespace CityGame.Life
{
    /// <summary>
    /// The Help app: what this player can do now, all the keys, and short pages about how the city works. The numbers on the pages are those of this server.
    /// A name like {Player/Interact} becomes the key of the player on their own computer (InputLabels.Fill).
    /// </summary>
    public sealed partial class LifeWorld
    {
        private sealed class HelpPage
        {
            public string id;
            public string title;
            public Action<LifeWorld, MenuPage> fill;
        }

        private static readonly HelpPage[] HelpPages =
        {
            new HelpPage { id = "foot", title = "Keys: on foot", fill = (life, page) => KeyRows(page, FootKeys) },
            new HelpPage { id = "drive", title = "Keys: cars, bikes and boats", fill = (life, page) => DriveKeys(page) },
            new HelpPage { id = "devices", title = "Keyboard, controller and steering wheel", fill = (life, page) => HelpDevices(page) },
            new HelpPage { id = "menus", title = "Keys: phone and menus", fill = (life, page) => KeyRows(page, MenuKeys) },
            new HelpPage { id = "build", title = "Keys: building at home and in your company", fill = (life, page) => life.HelpBuild(page) },
            new HelpPage { id = "work", title = "Earning money: jobs", fill = (life, page) => life.HelpWork(page) },
            new HelpPage { id = "company", title = "Earning money: your own company", fill = (life, page) => life.HelpCompany(page) },
            new HelpPage { id = "clothesshop", title = "Earning money: a clothing shop", fill = (life, page) => life.HelpClothesShop(page) },
            new HelpPage { id = "grocery", title = "Earning money: a grocery shop", fill = (life, page) => life.HelpGrocery(page) },
            new HelpPage { id = "farm", title = "Earning money: farming", fill = (life, page) => life.HelpFarm(page) },
            new HelpPage { id = "freight", title = "Earning money: freight and rides", fill = (life, page) => life.HelpFreight(page) },
            new HelpPage { id = "crates", title = "Crates and deliveries", fill = (life, page) => life.HelpCrates(page) },
            new HelpPage { id = "food", title = "Food and water", fill = (life, page) => life.HelpFood(page) },
            new HelpPage { id = "clothes", title = "Clothes", fill = (life, page) => life.HelpClothes(page) },
            new HelpPage { id = "pictures", title = "Your own pictures", fill = (life, page) => life.HelpPictures(page) },
            new HelpPage { id = "designs", title = "Designing clothes", fill = (life, page) => life.HelpDesigns(page) },
            new HelpPage { id = "furniture", title = "Furniture: buying and putting it down", fill = (life, page) => life.HelpFurniture(page) },
            new HelpPage { id = "tv", title = "Television: your own channel", fill = (life, page) => life.HelpTv(page) },
            new HelpPage { id = "health", title = "Health and the hospital", fill = (life, page) => life.HelpHealth(page) },
            new HelpPage { id = "cars", title = "Cars and licences", fill = (life, page) => life.HelpCars(page) },
            new HelpPage { id = "gears", title = "Driving: gears and the clutch", fill = (life, page) => life.HelpGears(page) },
            new HelpPage { id = "grip", title = "Driving: grip, sliding, ABS and traction control", fill = (life, page) => life.HelpGrip(page) },
            new HelpPage { id = "tyres", title = "Driving: tyres", fill = (life, page) => life.HelpTyres(page) },
            new HelpPage { id = "fuel", title = "Fuel, repairs and towing", fill = (life, page) => life.HelpFuel(page) },
            new HelpPage { id = "police", title = "Police, crime and fines", fill = (life, page) => life.HelpPolice(page) }
        };

        /// <summary>What it is, and the name of the action in the controls.</summary>
        private static readonly string[] FootKeys =
        {
            "Walk", "Player/Move", "Look around", "Player/Look", "Run", "Player/Sprint", "Jump", "Player/Jump", "Use what you look at, and what you hold", "Player/Interact",
            "Get in or out of a vehicle", "Player/EnterExit", "Pockets and backpack", "Player/Inventory", "Take or put away pocket 1", "Player/Pocket1", "Pocket 2", "Player/Pocket2",
            "Pocket 3", "Player/Pocket3", "Pocket 4", "Player/Pocket4", "Pocket 5", "Player/Pocket5", "Pocket 6", "Player/Pocket6", "Next thing in the hand", "Player/NextItem",
            "Give what you hold, or show your ID card", "Player/ShowItem", "Put down what you hold", "Player/DropItem", "Menu for the person or car in front of you", "Player/PersonMenu",
            "Your keys, or the lock and bell of a door (a controller also locks the car next to you)", "Player/HomeKeys", "Gestures", "Player/Emote", "Hands up", "Player/HandsUp", "Hit", "Player/Punch", "Block", "Player/Block",
            "Throw what you hold", "Player/Throw", "Reload", "Player/Reload", "Talk (push to talk)", "Player/PushToTalk", "Police radio (officers at work)", "Player/Radio",
            "Mute, block or report a player", "Player/PlayerMenu", "Check your microphone", "Player/VoiceDiagnostics"
        };

        private static readonly string[] MenuKeys =
        {
            "Phone", "Phone/OpenPhone", "Mouse for the phone", "Phone/UseMouse", "Menu and settings", "System/ReleaseCursor", "Connection", "System/ToggleStatus",
            "Frames per second", "System/ToggleFps", "Settings of the television, camera or picture you look at", "Placing/Change"
        };

        private static readonly string[] BuildKeys =
        {
            "Start or stop building", "Placing/Build", "Place, move, or use the tool", "Player/Interact", "Next tool", "Placing/NextTool", "Turn", "Placing/Rotate", "Turn both ways", "Placing/Turn",
            "One centimetre left", "Placing/NudgeLeft", "One centimetre right", "Placing/NudgeRight", "One centimetre away, or up on a wall", "Placing/NudgeAhead", "One centimetre back, or down on a wall", "Placing/NudgeBack",
            "Snap on or off", "Placing/Snap", "Undo", "Placing/Undo", "Leave it where it was", "Placing/Cancel"
        };

        /// <summary>The keys of a vehicle that are not in the list for the dashboard.</summary>
        private static readonly string[] MoreCarKeys =
        {
            "Accelerate, pedal", "Vehicle/Throttle", "Brake", "Vehicle/Brake", "Steer", "Vehicle/Steer", "Gear 1 (full manual)", "Vehicle/Gear1", "Gear 2", "Vehicle/Gear2", "Gear 3", "Vehicle/Gear3",
            "Gear 4", "Vehicle/Gear4", "Gear 5", "Vehicle/Gear5", "Gear 6", "Vehicle/Gear6", "Gear 7", "Vehicle/Gear7"
        };

        private void LoadHelp()
        {
            AddMenu("welcome", null, (p, a) => HelpHome(p), (p, a, act, t) => HelpAct(p, act));
            AddMenu("help", (p, a) => Array.Exists(HelpPages, h => h.id == a) ? null : "There is no such page.", HelpText, (p, a, act, t) =>
            {
                GoTo("welcome");
                return null;
            });
        }

        private MenuPage HelpHome(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Help" };
            TaskView view = new TaskView();
            FillTask(player, view);
            List<string> todo = view.todo.FindAll(t => !t.StartsWith("First hour:", StringComparison.Ordinal));
            page.text = todo.Count > 0 ? "What you can do now:" : string.Empty;
            for (int i = 0; i < todo.Count; i++)
            {
                page.Line(todo[i]);
            }
            Farms.HelpRow(player, page);
            if (view.marker || player.noColumns)
            {
                page.Button(player.noColumns ? "Show columns of light at places to go to" : "Hide columns of light at places to go to", "columns");
            }
            int before = page.rows.Count;
            FirstHourRows(player, page);
            if (page.rows.Count > before)
            {
                page.rows.Insert(before, new MenuRow { text = "Your first hour. These tick themselves." });
            }
            page.Line("How it works:");
            for (int i = 0; i < HelpPages.Length; i++)
            {
                page.Button(HelpPages[i].title, "open " + HelpPages[i].id);
            }
            return page;
        }

        private string HelpAct(LifePlayer player, string act)
        {
            if (act.StartsWith("open ", StringComparison.Ordinal))
            {
                GoTo("help:" + act.Substring(5));
                return null;
            }
            if (act == "columns")
            {
                player.noColumns = !player.noColumns;
                Notify(player.owner, LifeView.Task);
                return null;
            }
            return act == "wayfarm" ? Farms.SwitchWay(player) : act == "away" || act == "wayfirst" ? FirstHourAct(player, act) : null;
        }

        private MenuPage HelpText(LifePlayer player, string id)
        {
            HelpPage help = Array.Find(HelpPages, h => h.id == id);
            MenuPage page = new MenuPage { title = help.title };
            help.fill(this, page);
            return page.Button("Back", "back");
        }

        private static void KeyRows(MenuPage page, string[] keys)
        {
            for (int i = 0; i < keys.Length; i += 2)
            {
                page.Line(keys[i] + ": {all:" + keys[i + 1] + "}");
            }
        }

        private static void DriveKeys(MenuPage page)
        {
            page.text = "You change them in the menu, under the controls. Bikes and boats use the same keys for going, braking and steering.";
            KeyRows(page, MoreCarKeys);
            for (int i = 0; i < CarKeyList.Count; i++)
            {
                page.Line(CarKeyList.Names[i] + ": {all:" + CarKeyList.Actions[i] + "}");
            }
        }
    }
}
