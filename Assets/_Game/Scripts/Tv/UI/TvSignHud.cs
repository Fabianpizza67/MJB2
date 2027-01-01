using CityGame.Core;
using CityGame.Life.UI;
using CityGame.Tv.Scene;
using UnityEngine;

namespace CityGame.Tv.UI
{
    /// <summary>ON AIR or RECORDING at the top of the screen, as long as a camera or microphone near this player is on. It can not be switched off.</summary>
    public sealed class TvSignHud : MonoBehaviour, IVisualOnly
    {
        private const float Wide = 430f;
        private const float High = 64f;

        private TvSign shown;
        private string shownChannel;
        private string title = string.Empty;
        private string line = string.Empty;
        private GUIStyle big;
        private GUIStyle small;

        private void Awake()
        {
            useGUILayout = false;
        }

        /// <summary>The two lines of the sign.</summary>
        public static void Texts(TvSign sign, string channel, out string title, out string line)
        {
            bool live = (sign & TvSign.Live) != 0;
            title = live ? "ON AIR" : "RECORDING";
            string voice = (sign & TvSign.Microphone) != 0 ? "your voice is heard" : "no microphone near you";
            line = (live && (sign & TvSign.Recorded) != 0 ? "and recorded, " : string.Empty) + channel + ": " + voice;
        }

        private void OnGUI()
        {
            TvSign sign = TvClient.Sign;
            if (sign == TvSign.None || Event.current.type != EventType.Repaint)
            {
                return;
            }
            LifeUi.Prepare();
            if (big == null)
            {
                big = new GUIStyle { fontSize = 25, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                big.normal.textColor = Color.white;
                small = new GUIStyle { fontSize = 17, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
                small.normal.textColor = new Color(1f, 1f, 1f, 0.86f);
            }
            if (sign != shown || shownChannel != TvClient.SignChannel)
            {
                shown = sign;
                shownChannel = TvClient.SignChannel;
                Texts(sign, shownChannel, out title, out line);
            }
            Matrix4x4 before = GUI.matrix;
            float scale = Screen.height / LifeUi.ReferenceHeight * UiPrefs.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float x = (Screen.width / scale - Wide) * 0.5f;
            float since = Time.unscaledTime - TvClient.SignSince;
            bool flash = since < 2.4f && Mathf.Repeat(since, 0.8f) > 0.5f;
            bool live = (sign & TvSign.Live) != 0;
            Color red = flash ? new Color(1f, 0.32f, 0.26f, 0.96f) : live ? new Color(0.72f, 0.08f, 0.08f, 0.94f) : new Color(0.46f, 0.12f, 0.12f, 0.94f);
            UiTheme.Fill(new Rect(x, 12f, Wide, High), red, 12f);
            UiTheme.Fill(new Rect(x + 17f, 32f, 24f, 24f), Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.85f ? Color.white : new Color(1f, 1f, 1f, 0.3f), 12f);
            GUI.Label(new Rect(x + 56f, 16f, Wide - 66f, 31f), title, big);
            GUI.Label(new Rect(x + 56f, 45f, Wide - 62f, 24f), line, small);
            GUI.matrix = before;
        }
    }
}
