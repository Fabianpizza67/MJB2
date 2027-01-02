using CityGame.Companies;
using CityGame.Core;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.Life.UI;
using UnityEngine;

namespace CityGame.Housing.UI
{
    /// <summary>The toolbar of build mode: the four tools with their keys, undo, snapping and leaving, and one line that says what a press does now.</summary>
    public sealed class BuildBar : MonoBehaviour, IVisualOnly
    {
        private const float BoxWidth = 148f;
        private const float BoxHeight = 58f;
        private const float Gap = 8f;
        private const string Keyboard = "Keyboard&Mouse";

        private static readonly string[] Names = { "Place and move", "Back in a crate", "Colours", "Copy colours" };
        private readonly string[] keys = new string[7];

        private GUIStyle label;
        private GUIStyle key;
        private GUIStyle line;
        private GUIStyle small;
        private int themeVersion = -1;
        private string now;
        private string hints;
        private int labels = -1;
        private bool pad;

        /// <summary>What the lines were made for: made again when one of these changes.</summary>
        private (BuildTool tool, string shown, string why, object marked, long copy, bool snap, bool moving) made;

        private void Awake()
        {
            useGUILayout = false;
        }

        private void OnGUI()
        {
            BuildMode b = BuildMode.Now;
            if (b == null || Event.current.type != EventType.Repaint || UiFocus.IsOpen)
            {
                return;
            }
            LifeUi.Prepare();
            Styles();
            Words(b);
            Matrix4x4 before = GUI.matrix;
            float scale = Screen.height / LifeUi.ReferenceHeight * UiPrefs.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            float wide = Names.Length * (BoxWidth + Gap) + 3f * (118f + Gap) + 16f;
            float x = (width - wide) * 0.5f;
            float y = height - BoxHeight - 48f;
            UiTheme.Panel(new Rect(x - 12f, y - 42f, wide + 16f, BoxHeight + 82f));
            GUI.Label(new Rect(x, y - 36f, wide - 8f, 28f), now, line);
            GUI.Label(new Rect(x, y + BoxHeight + 6f, wide - 8f, 24f), hints, small);
            for (int i = 0; i < Names.Length; i++)
            {
                Box(new Rect(x, y, BoxWidth, BoxHeight), Names[i], keys[i], (int)b.Tool == i);
                x += BoxWidth + Gap;
            }
            x += 16f;
            Box(new Rect(x, y, 118f, BoxHeight), "Undo", keys[4], false);
            Box(new Rect(x + 118f + Gap, y, 118f, BoxHeight), BuildMode.Snap ? "Snap: on" : "Snap: off", keys[5], BuildMode.Snap);
            Box(new Rect(x + 2f * (118f + Gap), y, 118f, BoxHeight), "Stop building", keys[6], false);
            GUI.matrix = before;
        }

        private void Box(Rect rect, string text, string hint, bool chosen)
        {
            UiPalette c = UiTheme.Colours;
            UiTheme.Fill(rect, c.card, 8f);
            UiTheme.Line(rect, chosen ? c.accent : c.line, chosen ? 3f : 1.5f, 8f);
            GUI.Label(new Rect(rect.x + 4f, rect.y + 5f, rect.width - 8f, 22f), hint, key);
            GUI.Label(new Rect(rect.x + 4f, rect.y + 27f, rect.width - 8f, 26f), text, label);
        }

        private void Styles()
        {
            if (themeVersion == UiTheme.Version && label != null)
            {
                return;
            }
            themeVersion = UiTheme.Version;
            label = new GUIStyle(LifeUi.Text) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            key = new GUIStyle(LifeUi.Small) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            line = new GUIStyle(LifeUi.Text) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            small = new GUIStyle(LifeUi.Text) { fontSize = 14, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        }

        private string Key(string action)
        {
            string text = InputLabels.Of(action, pad ? "Gamepad" : Keyboard);
            return text == "-" ? InputLabels.Key(action) : text;
        }

        private void Words(BuildMode b)
        {
            object marked = (object)b.MarkedPiece ?? b.MarkedFitting;
            (BuildTool, string, string, object, long, bool, bool) wanted = (b.Tool, b.Showing ? b.ShownName : null, b.Showing ? b.Why : null, b.Showing ? null : marked, b.CopyFrom, BuildMode.Snap, b.Moving);
            if (labels != InputLabels.Version || pad != b.Pad || keys[0] == null)
            {
                labels = InputLabels.Version;
                pad = b.Pad;
                for (int i = 0; i < 4; i++)
                {
                    keys[i] = pad ? Key("Placing/NextTool") + ": next" : InputLabels.Key("Player/Pocket" + (i + 1));
                }
                keys[4] = Key("Placing/Undo");
                keys[5] = Key("Placing/Snap");
                keys[6] = Key("Placing/Build");
            }
            else if (wanted.Equals(made))
            {
                return;
            }
            made = wanted;
            string use = Key("Player/Interact");
            string thing = b.MarkedPiece != null ? FurnitureBook.Of(b.MarkedPiece.item).name.ToLowerInvariant() : b.MarkedFitting != null ? ShopFloor.NameOf(b.MarkedFitting.kind).ToLowerInvariant() : null;
            if (b.Showing)
            {
                string shown = b.ShownName.ToLowerInvariant();
                now = b.Why ?? use + ": put the " + shown + " down here";
                hints = (b.OnWall ? string.Empty : Key("Placing/Rotate") + (pad ? string.Empty : " or the mouse wheel") + ": turn     ") + Key("Placing/NudgeLeft") + " " + Key("Placing/NudgeRight") + " " + Key("Placing/NudgeAhead") + " " + Key("Placing/NudgeBack")
                    + ": one centimetre     " + (b.Moving ? Key("Placing/Cancel") + ": leave it where it was" : InputLabels.Key("Player/DropItem") + ": put the crate on the floor");
                return;
            }
            hints = b.Tool == BuildTool.Move ? "Furniture in a crate? Take the crate in your arms and it shows here." : b.Tool == BuildTool.Pack ? "It goes in a crate in your arms, with what is in it. Undo puts it back."
                : b.Tool == BuildTool.Look ? "Another colour or material. Undo takes it back." : b.CopyFrom != 0 ? Key("Placing/Cancel") + ": copy from something else" : "The colour and the material of one thing on another one.";
            string verb = b.Tool == BuildTool.Move ? "move the " : b.Tool == BuildTool.Pack ? "put in a crate: the " : b.Tool == BuildTool.Look ? "change the looks of the " : b.CopyFrom == 0 ? "copy the looks of the " : null;
            now = thing == null ? b.Tool == BuildTool.Copy && b.CopyFrom != 0 ? "Look at what should look like the " + b.CopyName : "Look at something that stands here"
                : use + ": " + (verb != null ? verb + thing : "make the " + thing + " look like the " + b.CopyName);
        }
    }
}
