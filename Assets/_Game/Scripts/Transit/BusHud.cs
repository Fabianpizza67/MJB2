using System.Text;
using CityGame.Core;
using CityGame.Player;
using CityGame.Rides;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>
    /// The screen in the bus. For passengers the next stop; for the driver the timetable too: early or late, the times of the next stops, the doors, the sign
    /// and the keys. The text is only made again when something in it changed.
    /// </summary>
    public sealed class BusHud : MonoBehaviour, IVisualOnly
    {
        private const float Reference = 1080f;
        private const float Wide = 380f;
        private readonly StringBuilder text = new StringBuilder(256);
        private GUIStyle big;
        private GUIStyle small;
        private int version = -1;
        private int made = -1;
        private string title = string.Empty;
        private string body = string.Empty;
        private float next;

        /// <summary>What is on the screen (for tests).</summary>
        public static string Seen { get; private set; } = string.Empty;

        private void Awake()
        {
            useGUILayout = false;
        }

        private void Update()
        {
            if (Time.unscaledTime < next)
            {
                return;
            }
            next = Time.unscaledTime + 0.5f;
            BusNet bus = RideNet.Local as BusNet;
            if (bus == null || !bus.IsSpawned)
            {
                made = -1;
                Seen = string.Empty;
                return;
            }
            BusLine line = BusLine.City;
            bool drives = bus.IsLocalDriver;
            float far = line.Ahead(line.Near(new Vector2(bus.Shown.x, bus.Shown.z), 0f, 0f, out float off), line.stops[bus.Next].at);
            int metres = Mathf.RoundToInt(far / 10f) * 10;
            int hash = bus.Next + bus.Stopped * 31 + (bus.Doors ? 1009 : 0) + (bus.Off ? 2003 : 0) + Mathf.RoundToInt(bus.Late) * 4001 + (drives ? metres * 97 + (off > 8f ? 7 : 0) + bus.Aboard * 13 : 0) + InputLabels.Version * 7919;
            if (hash == made)
            {
                return;
            }
            made = hash;
            title = bus.Stopped >= 0 ? line.stops[bus.Stopped].name : "Next stop: " + line.stops[bus.Next].name;
            text.Clear();
            text.Append(BusTimes.LateText(bus.Late));
            if (drives)
            {
                text.Append(bus.Stopped >= 0 ? "   next: " + line.stops[bus.Next].name : string.Empty).Append("   ").Append(metres).Append(" m   ").Append(bus.Aboard - 1).Append(" on board\n");
                for (int i = 0; i < 3; i++)
                {
                    int k = (bus.Next + i) % line.stops.Length;
                    double due = bus.LapStart + line.stops[k].due + (k < bus.Next || bus.Next == 0 ? line.lap : 0f) - bus.Now2;
                    int s = Mathf.RoundToInt((float)due / 5f) * 5;
                    text.Append(line.stops[k].name).Append(s < 0 ? "  -" : "  ").Append(Mathf.Abs(s) / 60).Append(':').Append((Mathf.Abs(s) % 60).ToString("00")).Append(i < 2 ? "   " : "\n");
                }
                text.Append(off > 8f ? "You left the route of the line.\n" : string.Empty);
                text.Append(RideControls.Label(RideKey.Lock)).Append(bus.Doors ? ": close doors   " : ": open doors   ").Append(RideControls.Label(RideKey.Announce)).Append(": announce   ").Append(RideControls.Label(RideKey.Sign))
                    .Append(bus.Off ? ": sign \"Line 1\"   " : ": sign \"Not in service\"   ").Append(RideControls.Label(RideKey.Bell)).Append(": horn   ").Append(RideControls.Label(RideKey.Exit)).Append(": leave");
            }
            else
            {
                text.Append("   ").Append(RideControls.Label(RideKey.Exit)).Append(": get off   ").Append(RideControls.Label(RideKey.Swap)).Append(": sit or stand");
            }
            body = text.ToString();
            Seen = title + " | " + body;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || made == -1 || UiFocus.IsOpen)
            {
                return;
            }
            UiTheme.Begin();
            if (version != UiTheme.Version || big == null)
            {
                version = UiTheme.Version;
                big = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
                small = new GUIStyle(big) { fontSize = 14, fontStyle = FontStyle.Normal, alignment = TextAnchor.UpperLeft, wordWrap = true };
            }
            Matrix4x4 previous = GUI.matrix;
            float scale = Screen.height / Reference * UiPrefs.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float room = Wide * 1.35f;
            float high = small.CalcHeight(GuiText.Of(body), room - 24f);
            Rect box = new Rect(Screen.width / scale * 0.5f - room * 0.5f, Reference / UiPrefs.Scale - high - 118f, room, high + 40f);
            UiTheme.Panel(box, 12f);
            GUI.Label(new Rect(box.x + 12f, box.y + 4f, room - 24f, 28f), GuiText.Of(title), big);
            GUI.Label(new Rect(box.x + 12f, box.y + 32f, room - 24f, high), GuiText.Of(body), small);
            GUI.matrix = previous;
        }
    }
}
