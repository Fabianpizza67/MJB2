using CityGame.Core;
using CityGame.Player;
using CityGame.Vehicles;
using CityGame.Vehicles.Screens;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// Keeps the phone's navigation going and shows a small hint with the next turn at the top of the screen while the map itself is not open. Not when the
    /// screen of the car already guides to the same place. Also gives the painters of the map their turn, every frame.
    /// </summary>
    public sealed class NavigationHud : MonoBehaviour, IVisualOnly
    {
        private const float UpdateSeconds = 0.25f;
        private const float Reference = 1080f;
        private const float Wide = 330f;
        private const float High = 50f;

        private readonly DistanceText metres = new DistanceText();
        private readonly DistanceText left = new DistanceText();
        private GUIStyle big;
        private GUIStyle small;
        private GUIStyle right;
        private int version = -1;
        private float next;

        /// <summary>The hint is on the screen (for tests).</summary>
        public bool Shown => PhoneNavigation.Active && !UiFocus.IsOpen && !Health.PlayerHealth.LocalCollapsed && !MapOpen && !CarScreenController.GuidesTo(PhoneNavigation.Goal);

        private static bool MapOpen
        {
            get
            {
                PhoneController phone = PhoneController.Local;
                return phone != null && phone.IsOpen && phone.Window.OpenApp == PhoneApps.Maps;
            }
        }

        private void Awake()
        {
            useGUILayout = false;
        }

        private void Update()
        {
            PhoneMap.Pump();
            if (Time.unscaledTime < next)
            {
                return;
            }
            next = Time.unscaledTime + UpdateSeconds;
            VehicleNet car = VehicleNet.LocalVehicle;
            Vector3 at = car != null ? car.Shown.position : transform.position;
            PhoneNavigation.Update(new Vector2(at.x, at.z), car != null, Time.unscaledTimeAsDouble);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Shown)
            {
                return;
            }
            UiTheme.Begin();
            UiPalette colours = UiTheme.Colours;
            if (version != UiTheme.Version || big == null)
            {
                version = UiTheme.Version;
                big = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
                small = new GUIStyle(big) { fontSize = 14, fontStyle = FontStyle.Normal };
                right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
                right.normal.textColor = colours.faint;
            }
            Matrix4x4 previous = GUI.matrix;
            float scale = Screen.height / Reference * UiPrefs.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Rect box = new Rect(Screen.width / scale * 0.5f - Wide * 0.5f, 10f, Wide, High);
            UiTheme.Panel(box, 12f);
            RouteNavigator n = PhoneNavigation.Now;
            if (PhoneNavigation.Bus == PhoneNavigation.BusPart.Ride)
            {
                GUI.DrawTexture(new Rect(box.x + 9f, box.y + 8f, 34f, 34f), PhoneIcons.Get("bus"), ScaleMode.StretchToFill, true, 0f, colours.accent, 0f, 0f);
                GUI.Label(new Rect(box.x + 52f, box.y + 3f, Wide - 60f, 24f), GuiText.Of(PhoneNavigation.BusFirst), big);
                GUI.Label(new Rect(box.x + 52f, box.y + 25f, Wide - 60f, 20f), GuiText.Of(PhoneNavigation.BusSecond), small);
                GUI.matrix = previous;
                return;
            }
            GUI.DrawTexture(new Rect(box.x + 9f, box.y + 8f, 34f, 34f), PhoneIcons.Get(n.OffRoad ? "around" : CarStyles.TurnIcon(n.Turn)), ScaleMode.StretchToFill, true, 0f, colours.accent, 0f, 0f);
            if (n.OffRoad)
            {
                GUI.Label(new Rect(box.x + 52f, box.y + 3f, Wide - 60f, 24f), GuiText.Of(PhoneNavigation.Driving ? "Drive back to a street" : "Walk to the street"), big);
            }
            else
            {
                GUI.Label(new Rect(box.x + 52f, box.y + 3f, 130f, 24f), GuiText.Of(metres.Of(n.TurnMetres)), big);
            }
            GUI.Label(new Rect(box.x + 52f, box.y + 25f, Wide - 130f, 20f), GuiText.Of(PhoneNavigation.Line(n)), small);
            GUI.Label(new Rect(box.xMax - 90f, box.y + 25f, 80f, 20f), GuiText.Of(left.Of(n.MetresLeft)), right);
            GUI.matrix = previous;
        }
    }
}
