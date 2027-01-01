using System.Collections.Generic;
using CityGame.Clothing.Drawing;
using CityGame.Core;
using CityGame.Life.UI;
using CityGame.Pictures;
using CityGame.Pictures.UI;
using UnityEngine;

namespace CityGame.Clothing.UI
{
    /// <summary>The tools and colours on the left, and the layers and stickers on the right.</summary>
    public sealed partial class ClothEditor
    {
        private enum Tool
        {
            Paint,
            Erase,
            Fill,
            Pick,
            Move
        }

        private const float LeastBrush = 0.002f;
        private const float MostBrush = 0.12f;
        private static readonly string[] ToolNames = { "Paint", "Rub out", "Fill one side", "Take a colour", "Move a picture" };
        private static readonly string[] ToolHints =
        {
            "Paint on the body or on the flat pattern.", "Takes paint away from this layer.", "Gives one side of the pattern one colour.", "Click on the drawing to use that colour.",
            "Drag the picture of this layer to its place. Scroll to change its size."
        };

        private static readonly Color32[] Ready =
        {
            new Color32(255, 255, 255, 255), new Color32(190, 190, 186, 255), new Color32(110, 110, 112, 255), new Color32(28, 28, 30, 255), new Color32(150, 30, 34, 255), new Color32(214, 48, 42, 255),
            new Color32(232, 120, 32, 255), new Color32(246, 196, 48, 255), new Color32(150, 190, 60, 255), new Color32(46, 130, 66, 255), new Color32(26, 74, 54, 255), new Color32(64, 176, 172, 255),
            new Color32(96, 170, 226, 255), new Color32(38, 88, 180, 255), new Color32(26, 38, 90, 255), new Color32(104, 62, 158, 255), new Color32(196, 92, 176, 255), new Color32(244, 168, 190, 255),
            new Color32(238, 214, 176, 255), new Color32(182, 132, 84, 255), new Color32(112, 72, 44, 255), new Color32(64, 42, 30, 255), new Color32(224, 214, 198, 255), new Color32(120, 128, 84, 255)
        };

        private Tool tool;
        private float brush = 0.01f;
        private float soft = 0.25f;
        private float much = 1f;
        private float hue;
        private float strong;
        private float bright = 0.1f;

        /// <summary>A slider is being moved: that is one step to go back, not hundreds.</summary>
        private bool adjusting;

        private Color32 Colour
        {
            get => Color.HSVToRGB(hue, strong, bright);
            set => Color.RGBToHSV(value, out hue, out strong, out bright);
        }

        private static float Slider(ref float y, float x, float width, string name, float value, float least, float most)
        {
            GUI.Label(new Rect(x, y, width, 20f), name, LifeUi.Small);
            float next = GUI.HorizontalSlider(new Rect(x, y + 20f, width, 20f), value, least, most);
            y += 42f;
            return next;
        }

        private void DrawTools(Rect r)
        {
            float y = r.y;
            for (int i = 0; i < ToolNames.Length; i++)
            {
                if (GUI.Button(new Rect(r.x, y, r.width, 32f), ToolNames[i], (int)tool == i ? LifeUi.ButtonFocus : LifeUi.Button))
                {
                    Use((Tool)i);
                }
                y += 36f;
            }
            if (GUI.Button(new Rect(r.x, y, r.width, 32f), "Fill everything", LifeUi.Button))
            {
                FillAll();
            }
            y += 38f;
            GUI.Label(new Rect(r.x, y, r.width, 40f), ToolHints[(int)tool], LifeUi.Small);
            y += 42f;
            brush = Mathf.Pow(Slider(ref y, r.x, r.width, "Size of the brush: " + (brush * 200f).ToString("0.0") + " cm", Mathf.Sqrt(brush), Mathf.Sqrt(LeastBrush), Mathf.Sqrt(MostBrush)), 2f);
            soft = Slider(ref y, r.x, r.width, "Soft edge", soft, 0f, 1f);
            much = Slider(ref y, r.x, r.width, "How strong: " + Mathf.RoundToInt(much * 100f) + "%", much, 0.05f, 1f);
            y += 6f;
            const int across = 8;
            float side = r.width / across;
            for (int i = 0; i < Ready.Length; i++)
            {
                Rect dab = new Rect(r.x + i % across * side + 2f, y + i / across * side + 2f, side - 4f, side - 4f);
                UiTheme.Fill(dab, Ready[i], 5f);
                UiTheme.Line(dab, UiTheme.Colours.line, 1.5f, 5f);
                if (GUI.Button(dab, GUIContent.none, GUIStyle.none))
                {
                    Colour = Ready[i];
                }
            }
            y += Ready.Length / across * side + 8f;
            hue = Slider(ref y, r.x, r.width, "Colour", hue, 0f, 1f);
            strong = Slider(ref y, r.x, r.width, "Grey to bright", strong, 0f, 1f);
            bright = Slider(ref y, r.x, r.width, "Dark to light", bright, 0f, 1f);
            Rect now = new Rect(r.x, y, r.width, 34f);
            UiTheme.Fill(now, Colour, 8f);
            UiTheme.Line(now, UiTheme.Colours.line, 1.5f, 8f);
        }

        private void Use(Tool next)
        {
            tool = next;
            bool sticker = canvas.Active != null && canvas.Active.Sticker;
            if (next == Tool.Move && !sticker)
            {
                int at = canvas.layers.FindIndex(l => l.Sticker);
                canvas.active = at >= 0 ? at : canvas.active;
                answer = at >= 0 ? string.Empty : "Put a picture on it first, on the right.";
            }
            else if (next != Tool.Move && next != Tool.Pick && sticker)
            {
                ToPaint();
            }
        }

        /// <summary>Painting needs a layer of paint: the nearest one above, or a new one.</summary>
        private void ToPaint()
        {
            int at = canvas.layers.FindIndex(canvas.active, l => !l.Sticker);
            if (at >= 0)
            {
                canvas.active = at;
                return;
            }
            answer = canvas.AddPaint() ?? string.Empty;
            changed = true;
        }

        private void FillAll()
        {
            if (canvas.Active == null || canvas.Active.Sticker)
            {
                ToPaint();
            }
            canvas.Fill(-1, Colour);
            changed = true;
        }

        // ---------------------------------------------------------------- layers

        private void DrawLayers(Rect r)
        {
            GUI.Label(new Rect(r.x, r.y, 400f, 24f), "Layers, the top one first", LifeUi.Text);
            float y = r.y + 28f;
            for (int i = canvas.layers.Count - 1; i >= 0; i--)
            {
                ClothLayer l = canvas.layers[i];
                if (GUI.Button(new Rect(r.x, y, 64f, 28f), l.visible ? "Seen" : "Hidden", LifeUi.Button))
                {
                    canvas.Remember();
                    l.visible = !l.visible;
                    canvas.Touch();
                    changed = true;
                }
                if (GUI.Button(new Rect(r.x + 68f, y, 312f, 28f), (l.Sticker ? "Picture: " : string.Empty) + l.name, i == canvas.active ? LifeUi.ButtonFocus : LifeUi.Button))
                {
                    canvas.active = i;
                    tool = l.Sticker ? Tool.Move : tool == Tool.Move ? Tool.Paint : tool;
                }
                y += 31f;
            }
            float x = r.x + 400f;
            float w = r.width - 400f;
            if (choosing)
            {
                DrawPictures(new Rect(x, r.y, w, r.height));
                return;
            }
            y = r.y;
            float half = (w - 6f) * 0.5f;
            if (GUI.Button(new Rect(x, y, half, 32f), "New layer of paint", LifeUi.Button))
            {
                answer = canvas.AddPaint() ?? string.Empty;
                tool = tool == Tool.Move ? Tool.Paint : tool;
                changed = true;
            }
            if (GUI.Button(new Rect(x + half + 6f, y, half, 32f), "Put a picture on it", LifeUi.Button))
            {
                choosing = true;
                scroll = Vector2.zero;
                OwnPictures.Ask();
            }
            y += 36f;
            ClothLayer now = canvas.Active;
            if (now == null)
            {
                return;
            }
            float third = (w - 12f) / 3f;
            if (GUI.Button(new Rect(x, y, third, 32f), "Layer up", LifeUi.Button))
            {
                canvas.Move(1);
                changed = true;
            }
            if (GUI.Button(new Rect(x + third + 6f, y, third, 32f), "Layer down", LifeUi.Button))
            {
                canvas.Move(-1);
                changed = true;
            }
            if (GUI.Button(new Rect(x + 2f * (third + 6f), y, third, 32f), "Take it away", LifeUi.Button))
            {
                canvas.Remove();
                changed = true;
                return;
            }
            y += 38f;
            Set(ref now.solid, Slider(ref y, x, w, "How strong this layer is: " + Mathf.RoundToInt(now.solid * 100f) + "%", now.solid, 0.05f, 1f));
            if (now.Sticker)
            {
                DrawSticker(now, x, y, w);
            }
            if (Event.current.rawType == EventType.MouseUp)
            {
                adjusting = false;
            }
        }

        private void Set(ref float value, float next)
        {
            if (Mathf.Abs(next - value) < 1e-5f)
            {
                return;
            }
            if (!adjusting)
            {
                canvas.Remember();
                adjusting = true;
            }
            canvas.TouchActive();
            value = next;
            canvas.TouchActive();
            changed = true;
        }

        private void DrawSticker(ClothLayer l, float x, float y, float w)
        {
            if (l.sizes == null)
            {
                GUI.Label(new Rect(x, y, w, 24f), PictureClient.IsHidden(l.picture) ? "This picture is hidden or gone." : "The picture is on its way.", LifeUi.ButtonFocusText);
                y += 26f;
            }
            Set(ref l.wide, Mathf.Pow(Slider(ref y, x, w, "Size: " + (l.wide * 100f).ToString("0") + " cm wide", Mathf.Sqrt(l.wide), Mathf.Sqrt(ClothCanvas.LeastWide), Mathf.Sqrt(ClothCanvas.MostWide)), 2f));
            Set(ref l.turn, Slider(ref y, x, w, "Turned: " + Mathf.RoundToInt(l.turn) + " degrees", l.turn, -180f, 180f));
            bool repeat = GUI.Toggle(new Rect(x, y, w * 0.5f, 26f), l.repeat, " Repeat it everywhere");
            bool mirrored = GUI.Toggle(new Rect(x + w * 0.5f, y, w * 0.5f, 26f), l.mirrored, " Mirrored");
            y += 30f;
            if (repeat != l.repeat || mirrored != l.mirrored)
            {
                canvas.Remember();
                l.repeat = repeat;
                l.mirrored = mirrored;
                canvas.Touch();
                changed = true;
            }
            if (l.repeat)
            {
                Set(ref l.gap, Slider(ref y, x, w, "Room between them", l.gap, 0f, ClothCanvas.MostGap));
            }
            GUI.Label(new Rect(x, y, w, 20f), "In the middle of:", LifeUi.Small);
            y += 22f;
            int n = canvas.Charts.Length;
            float side = (w - 6f * (Mathf.Min(n, 2) - 1)) / Mathf.Min(n, 2);
            for (int i = 0; i < n; i++)
            {
                if (GUI.Button(new Rect(x + i % 2 * (side + 6f), y + i / 2 * 32f, side, 28f), canvas.Charts[i].name, LifeUi.Button))
                {
                    canvas.Remember();
                    canvas.TouchActive();
                    l.at = new Vector2((canvas.Charts[i].from + canvas.Charts[i].to) * 0.5f * ClothCanvas.Width, ClothCanvas.Height * 0.5f);
                    canvas.TouchActive();
                    changed = true;
                }
            }
        }

        private void DrawPictures(Rect r)
        {
            List<KeyValuePair<long, string>> own = OwnPictures.All;
            GUI.Label(new Rect(r.x, r.y, r.width, 24f), !OwnPictures.Here ? "One moment..." : own.Count == 0 ? "You have no pictures on the server yet." : "Choose one of your pictures", LifeUi.Text);
            if (GUI.Button(new Rect(r.x, r.y + 28f, r.width * 0.64f, 32f), "A new one from this computer", LifeUi.Button))
            {
                PicturePicker.Show(null, AddPicture);
            }
            if (GUI.Button(new Rect(r.x + r.width * 0.66f, r.y + 28f, r.width * 0.34f, 32f), "Back", LifeUi.Button))
            {
                choosing = false;
            }
            Rect all = new Rect(r.x, r.y + 68f, r.width, r.height - 68f);
            const float side = 92f;
            int across = Mathf.Max(1, (int)((all.width - 20f) / side));
            scroll = GUI.BeginScrollView(all, scroll, new Rect(0f, 0f, all.width - 20f, (own.Count + across - 1) / across * side));
            long chosen = 0;
            string name = null;
            for (int i = 0; i < own.Count && OwnPictures.Here; i++)
            {
                Rect at = new Rect(i % across * side, i / across * side, side - 6f, side - 6f);
                if (GUI.Button(at, GUIContent.none, LifeUi.Button))
                {
                    chosen = own[i].Key;
                    name = own[i].Value;
                }
                GUI.DrawTexture(new Rect(at.x + 5f, at.y + 5f, at.width - 10f, at.height - 10f), PictureClient.Get(own[i].Key), ScaleMode.ScaleToFit, true);
            }
            GUI.EndScrollView();
            if (chosen != 0)
            {
                AddPicture(chosen, name);
            }
        }
    }
}
