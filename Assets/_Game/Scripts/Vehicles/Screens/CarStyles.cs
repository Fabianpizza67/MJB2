using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>The few extra text styles of the car displays, and the round speed limit sign.</summary>
    public sealed class CarStyles
    {
        public readonly GUIStyle speed;
        public readonly GUIStyle limit;
        public readonly GUIStyle tick;

        private static CarStyles current;

        /// <summary>Only ask for it inside OnGUI (it uses the GUI font).</summary>
        public static CarStyles Current => current ?? (current = new CarStyles());

        private CarStyles()
        {
            speed = Style(50, FontStyle.Normal);
            limit = Style(17, FontStyle.Bold);
            tick = Style(10, FontStyle.Normal);
        }

        private static GUIStyle Style(int size, FontStyle font)
        {
            GUIStyle style = new GUIStyle { font = GUI.skin.font, fontSize = size, fontStyle = font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow, richText = false };
            style.normal.textColor = Color.white;
            return style;
        }

        /// <summary>The limit as the sign shows it. <paramref name="kmh"/> 0 = no limit known: nothing is drawn.</summary>
        public static void Limit(PhoneUi ui, Vector2 centre, float radius, int kmh, NumberText text, bool tooFast)
        {
            if (kmh <= 0)
            {
                return;
            }
            float inner = radius * 0.76f;
            ui.Fill(new Rect(centre.x - radius, centre.y - radius, 2f * radius, 2f * radius), new Color(0.82f, 0.1f, 0.1f), radius);
            ui.Fill(new Rect(centre.x - inner, centre.y - inner, 2f * inner, 2f * inner), tooFast ? new Color(1f, 0.86f, 0.4f) : Color.white, inner);
            ui.Label(new Rect(centre.x - radius, centre.y - radius, 2f * radius, 2f * radius), text.Of(kmh), Current.limit, Color.black);
        }

        public static string TurnIcon(World.Roads.NavTurn turn)
        {
            switch (turn)
            {
                case World.Roads.NavTurn.Left: return "left";
                case World.Roads.NavTurn.Right: return "right";
                case World.Roads.NavTurn.TurnAround: return "around";
                case World.Roads.NavTurn.Arrive: return "flag";
                default: return "straight";
            }
        }
    }
}
