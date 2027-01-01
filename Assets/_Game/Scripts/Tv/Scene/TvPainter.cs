using System.Collections.Generic;
using CityGame.Core;
using CityGame.Pictures;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>
    /// Draws the words over a show (logo, LIVE, title, text) and the card of a channel that shows nothing. Only when something in it changed, one in a frame; the rest of
    /// the time it is switched off.
    /// </summary>
    internal sealed class TvPainter : MonoBehaviour, IVisualOnly
    {
        public const int Wide = 640;
        public const int High = 360;

        private static readonly List<TvScreen> Waiting = new List<TvScreen>();
        private static TvPainter instance;
        private static GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Waiting.Clear();
            instance = null;
            style = null;
        }

        public static void Ask(TvScreen screen)
        {
            if (!Application.isPlaying || HeadlessMode.Active)
            {
                return;
            }
            if (!Waiting.Contains(screen))
            {
                Waiting.Add(screen);
            }
            if (instance == null)
            {
                GameObject go = new GameObject("TelevisionPainter");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<TvPainter>();
                instance.useGUILayout = false;
            }
            instance.enabled = true;
        }

        public static void Drop(TvScreen screen)
        {
            Waiting.Remove(screen);
        }

        public static RenderTexture NewTexture(string name)
        {
            RenderTexture t = new RenderTexture(Wide, High, 0, RenderTextureFormat.ARGB32) { name = name, useMipMap = false, hideFlags = HideFlags.DontSave };
            t.Create();
            return t;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (Waiting.Count == 0)
            {
                enabled = false;
                return;
            }
            TvScreen s = Waiting[0];
            Waiting.RemoveAt(0);
            Matrix4x4 matrix = GUI.matrix;
            Color colour = GUI.color;
            RenderTexture active = RenderTexture.active;
            GL.PushMatrix();
            RenderTexture.active = s.Words;
            GL.Clear(false, true, s.Card ? new Color(0.05f, 0.07f, 0.11f, 1f) : Color.clear);
            GL.LoadPixelMatrix(0f, Wide, High, 0f);
            GUI.matrix = Matrix4x4.identity;
            if (s.Card)
            {
                PaintCard(s);
            }
            else
            {
                PaintWords(s);
            }
            GL.PopMatrix();
            RenderTexture.active = active;
            GUI.matrix = matrix;
            GUI.color = colour;
            s.Painted();
        }

        private static void Box(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void Text(Rect r, string text, int size, Color colour, TextAnchor anchor, bool bold)
        {
            style = style ?? new GUIStyle { wordWrap = false, clipping = TextClipping.Clip };
            style.fontSize = size;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.alignment = anchor;
            style.normal.textColor = colour;
            // Long words get smaller letters instead of being cut off.
            float wide = style.CalcSize(new GUIContent(text)).x;
            if (wide > r.width)
            {
                style.fontSize = Mathf.Max(10, Mathf.FloorToInt(size * r.width / wide));
            }
            style.Draw(r, text, false, false, false, false);
        }

        private static void Logo(Rect r, long picture)
        {
            Texture2D logo = picture != 0 ? PictureClient.Loaded(picture) : null;
            if (logo != null)
            {
                GUI.DrawTexture(r, logo, ScaleMode.ScaleAndCrop, true);
            }
        }

        private static void PaintCard(TvScreen s)
        {
            Box(new Rect(0f, High - 96f, Wide, 96f), new Color(0.1f, 0.14f, 0.22f, 1f));
            bool logo = s.Head.picture != 0;
            Logo(new Rect(Wide * 0.5f - 66f, 62f, 132f, 132f), s.Head.picture);
            Text(new Rect(30f, logo ? 206f : 130f, Wide - 60f, 48f), s.Head.name, 38, Color.white, TextAnchor.MiddleCenter, true);
            Text(new Rect(30f, High - 72f, Wide - 60f, 40f), s.Note, 22, new Color(0.72f, 0.8f, 0.9f), TextAnchor.MiddleCenter, false);
        }

        private static void PaintWords(TvScreen s)
        {
            Logo(new Rect(Wide - 78f, 18f, 60f, 60f), s.Head.picture);
            bool live = s.Head.kind == TvKind.Live;
            Box(new Rect(20f, 20f, live ? 74f : 100f, 30f), live ? new Color(0.82f, 0.1f, 0.1f, 0.95f) : new Color(0.16f, 0.22f, 0.32f, 0.9f));
            Text(new Rect(20f, 20f, live ? 74f : 100f, 30f), live ? "LIVE" : "REPLAY", 20, Color.white, TextAnchor.MiddleCenter, true);
            bool title = s.Title.Length > 0;
            bool text = s.Text.Length > 0;
            float y = High - 24f - (title ? 44f : 0f) - (text ? 34f : 0f);
            if (title)
            {
                Box(new Rect(24f, y, 6f, 44f), new Color(0.82f, 0.1f, 0.1f, 1f));
                Box(new Rect(30f, y, Wide - 54f, 44f), new Color(0.06f, 0.08f, 0.13f, 0.86f));
                Text(new Rect(44f, y, Wide - 82f, 44f), s.Title, 30, Color.white, TextAnchor.MiddleLeft, true);
                y += 44f;
            }
            if (text)
            {
                Box(new Rect(24f, y, Wide - 48f, 34f), new Color(0.94f, 0.95f, 0.97f, 0.92f));
                Text(new Rect(44f, y, Wide - 82f, 34f), s.Text, 22, new Color(0.08f, 0.1f, 0.15f), TextAnchor.MiddleLeft, false);
            }
        }
    }
}
