using System.Collections.Generic;
using CityGame.Characters.UI;
using CityGame.Core;
using UnityEngine;

namespace CityGame.Papers.UI
{
    /// <summary>A strip of paper to sign on: with the mouse, or with a pen that the stick or the arrow keys move.</summary>
    public sealed class SignaturePad
    {
        private const int PixelsWide = 640;
        private const int PixelsTall = (int)(PixelsWide / Strokes.Shape);
        private const float InkWidth = 1.9f;
        private const float Step = 0.0035f;
        private const int MostPoints = 6000;
        private const float PenSpeed = 0.42f;

        private readonly List<List<Vector2>> lines = new List<List<Vector2>>();
        private readonly Color32[] pixels = new Color32[PixelsWide * PixelsTall];
        private Texture2D picture;
        private Vector2 pen = new Vector2(0.12f, 0.4f);
        private bool byMouse;
        private bool byStick;
        private int points;
        private bool dirty;

        /// <summary>The signature that was put on it as a whole. It stays exactly the same as long as nothing is drawn.</summary>
        private string given;

        public string Pack()
        {
            return given ?? Strokes.Pack(lines) ?? string.Empty;
        }

        public void Clear()
        {
            lines.Clear();
            points = 0;
            given = null;
            byMouse = byStick = false;
            pen = new Vector2(0.12f, 0.4f);
            System.Array.Clear(pixels, 0, pixels.Length);
            dirty = true;
        }

        /// <summary>Puts a signature on it that was drawn before.</summary>
        public void Set(string strokes)
        {
            Clear();
            if (!Strokes.TryRead(strokes, out List<Vector2[]> old))
            {
                return;
            }
            for (int i = 0; i < old.Count; i++)
            {
                lines.Add(new List<Vector2>(old[i]));
                points += old[i].Length;
                CardSignature.Smooth(pixels, PixelsWide, PixelsTall, old[i], InkWidth);
            }
            given = strokes;
        }

        public void Release()
        {
            if (picture != null)
            {
                Object.Destroy(picture);
                picture = null;
            }
        }

        private void Begin(Vector2 at)
        {
            given = null;
            lines.Add(new List<Vector2> { at });
            points++;
        }

        private void To(Vector2 at)
        {
            List<Vector2> line = lines[lines.Count - 1];
            Vector2 last = line[line.Count - 1];
            if ((at - last).sqrMagnitude < Step * Step || points >= MostPoints)
            {
                return;
            }
            line.Add(at);
            points++;
            CardSignature.Line(pixels, PixelsWide, PixelsTall, Pixel(last), Pixel(at), InkWidth);
            dirty = true;
        }

        private static Vector2 Pixel(Vector2 at)
        {
            return new Vector2(at.x * (PixelsWide - 1), at.y * (PixelsTall - 1));
        }

        /// <summary>Every frame while the pad has the controller: the stick moves the pen, and it draws as long as the button is down.</summary>
        public void Move(Vector2 stick, bool down, float seconds)
        {
            Vector2 next = pen + new Vector2(stick.x, stick.y * Strokes.Shape) * (PenSpeed * seconds);
            next = new Vector2(Mathf.Clamp01(next.x), Mathf.Clamp01(next.y));
            if (down && !byStick)
            {
                Begin(pen);
            }
            byStick = down;
            if (down)
            {
                To(next);
            }
            pen = next;
        }

        /// <summary>Draws the pad and takes the mouse. The pen of the controller is only shown when it is in use.</summary>
        public void Draw(Rect rect, bool showPen)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
            {
                byMouse = true;
                Begin(At(rect, e.mousePosition));
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && byMouse)
            {
                To(At(rect, e.mousePosition));
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp)
            {
                byMouse = false;
            }
            if (e.type != EventType.Repaint)
            {
                return;
            }
            if (picture == null)
            {
                picture = new Texture2D(PixelsWide, PixelsTall, TextureFormat.RGBA32, false) { name = "SignaturePad", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                dirty = true;
            }
            if (dirty)
            {
                dirty = false;
                picture.SetPixels32(pixels);
                picture.Apply(false, false);
            }
            UiTheme.Fill(rect, PaperWindow.Paper, 6f);
            UiTheme.Line(rect, showPen ? UiTheme.Colours.accent : UiTheme.Colours.line, showPen ? 3f : 1.5f, 6f);
            UiTheme.Fill(new Rect(rect.x + rect.width * 0.06f, rect.y + rect.height * 0.76f, rect.width * 0.88f, 1.5f), PaperWindow.Rule);
            GUI.DrawTexture(rect, picture);
            if (showPen)
            {
                Vector2 at = new Vector2(rect.x + pen.x * rect.width, rect.y + (1f - pen.y) * rect.height);
                UiTheme.Fill(new Rect(at.x - 5f, at.y - 5f, 10f, 10f), UiTheme.Colours.accent, 5f);
            }
        }

        private static Vector2 At(Rect rect, Vector2 mouse)
        {
            return new Vector2(Mathf.Clamp01((mouse.x - rect.x) / rect.width), Mathf.Clamp01(1f - (mouse.y - rect.y) / rect.height));
        }
    }
}
