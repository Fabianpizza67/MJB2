using CityGame.Clothing.Drawing;
using CityGame.Core;
using CityGame.Life.UI;
using UnityEngine;

namespace CityGame.Clothing.UI
{
    /// <summary>The two views, and painting, moving and turning with the mouse in them.</summary>
    public sealed partial class ClothEditor
    {
        private enum Drag
        {
            None,
            Line,
            Sticker,
            Turn
        }

        private const int MostDabs = 48;
        private static readonly Rect BodyView = new Rect(290f, 74f, ClothStage.Wide, ClothStage.High);

        private Drag drag;
        private bool onBody;
        private Vector2 last;
        private Vector2 grab;
        private static Texture2D ring;

        /// <summary>The pattern has its real shape: as wide and high as the cloth is, and as large as fits.</summary>
        private Rect PatternView
        {
            get
            {
                float shape = canvas.Size.x * ClothCanvas.Width / (canvas.Size.y * ClothCanvas.Height);
                float wide = Mathf.Min(810f, 370f * shape);
                float high = Mathf.Min(370f, wide / shape);
                return new Rect(870f + (810f - wide) * 0.5f, 74f + (370f - high) * 0.5f, wide, high);
            }
        }

        private void DrawViews()
        {
            GUI.DrawTexture(BodyView, stage.Picture, ScaleMode.StretchToFill, false);
            UiTheme.Line(BodyView, UiTheme.Colours.line, 1.5f, 4f);
            string[] sides = Sides;
            for (int i = 0; i < sides.Length; i++)
            {
                if (GUI.Button(new Rect(BodyView.x + i * 141f, BodyView.yMax + 6f, 137f, 30f), sides[i], LifeUi.Button))
                {
                    stage.Face(i * 90f);
                }
            }
            GUI.Label(new Rect(BodyView.x, BodyView.yMax + 40f, 560f, 24f), "Drag beside the body or with the right mouse button to turn it. Scroll to come closer.", LifeUi.Small);
            Rect flat = PatternView;
            GUI.DrawTexture(flat, pattern, ScaleMode.StretchToFill, false);
            GUI.DrawTexture(flat, cloth, ScaleMode.StretchToFill, true);
            for (int i = 0; i < canvas.Charts.Length; i++)
            {
                ClothUvLabel(flat, i);
            }
            UiTheme.Line(flat, UiTheme.Colours.line, 1.5f, 2f);
            Brush();
        }

        private static readonly string[] Sides = { "Front", "Left side", "Back", "Right side" };

        private void ClothUvLabel(Rect flat, int i)
        {
            Characters.Body.ClothChart c = canvas.Charts[i];
            float x = flat.x + c.from * flat.width;
            if (i > 0)
            {
                UiTheme.Fill(new Rect(x - 0.75f, flat.y, 1.5f, flat.height), UiTheme.Colours.focusLine);
            }
            GUI.Label(new Rect(x + 4f, flat.yMax + 2f, c.to * flat.width - c.from * flat.width, 20f), c.name, LifeUi.Small);
        }

        /// <summary>How large the brush is, as a ring at the mouse.</summary>
        private void Brush()
        {
            if (Event.current.type != EventType.Repaint || tool != Tool.Paint && tool != Tool.Erase)
            {
                return;
            }
            Vector2 at = Event.current.mousePosition;
            Rect flat = PatternView;
            Vector2 size;
            if (flat.Contains(at))
            {
                size = new Vector2(brush / canvas.Size.x / ClothCanvas.Width * flat.width, brush / canvas.Size.y / ClothCanvas.Height * flat.height);
            }
            else if (BodyView.Contains(at))
            {
                size = Vector2.one * (brush * stage.DotsPerMetre * BodyView.height / ClothStage.High);
            }
            else
            {
                return;
            }
            GUI.DrawTexture(new Rect(at.x - size.x, at.y - size.y, size.x * 2f, size.y * 2f), Ring(), ScaleMode.StretchToFill, true);
        }

        private static Texture2D Ring()
        {
            if (ring != null)
            {
                return ring;
            }
            const int side = 96;
            ring = new Texture2D(side, side, TextureFormat.RGBA32, false) { name = "BrushRing", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            Color32[] dots = new Color32[side * side];
            for (int i = 0; i < dots.Length; i++)
            {
                float away = new Vector2(i % side + 0.5f - side * 0.5f, i / side + 0.5f - side * 0.5f).magnitude;
                float line = Mathf.Clamp01(2.2f - Mathf.Abs(away - side * 0.5f + 3f));
                byte light = (byte)(away > side * 0.5f - 3f ? 255 : 20);
                dots[i] = new Color32(light, light, light, (byte)(line * 230f));
            }
            ring.SetPixels32(dots);
            ring.Apply(false, true);
            return ring;
        }

        // ---------------------------------------------------------------- the mouse

        private bool Flat(Vector2 mouse, out Vector2 dot)
        {
            Rect r = PatternView;
            dot = new Vector2((mouse.x - r.x) / r.width * ClothCanvas.Width, (r.yMax - mouse.y) / r.height * ClothCanvas.Height);
            return r.Contains(mouse);
        }

        private bool Body(Vector2 mouse, out ClothSurface.Hit hit)
        {
            hit = default;
            return BodyView.Contains(mouse) && stage.Under(new Vector2((mouse.x - BodyView.x) / BodyView.width, (BodyView.yMax - mouse.y) / BodyView.height), out hit);
        }

        private void Mouse()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.control && GUI.GetNameOfFocusedControl() != NameField && (e.keyCode == KeyCode.Z || e.keyCode == KeyCode.Y))
            {
                if (e.keyCode == KeyCode.Z && !e.shift)
                {
                    canvas.Undo();
                }
                else
                {
                    canvas.Redo();
                }
                e.Use();
            }
            else if (e.type == EventType.MouseDown && drag == Drag.None && (BodyView.Contains(e.mousePosition) || PatternView.Contains(e.mousePosition)))
            {
                GUI.FocusControl(null);
                Down(e);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && drag != Drag.None)
            {
                Dragged(e);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && drag != Drag.None)
            {
                if (drag == Drag.Line)
                {
                    canvas.EndStroke();
                }
                drag = Drag.None;
            }
            else if (e.type == EventType.ScrollWheel && (BodyView.Contains(e.mousePosition) || PatternView.Contains(e.mousePosition)))
            {
                Scrolled(e);
                e.Use();
            }
        }

        /// <summary>For the window where somebody only looks.</summary>
        private void Turning(Rect view)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDrag && view.Contains(e.mousePosition))
            {
                stage.Turn(-e.delta.x * 0.5f, e.delta.y * 0.3f);
                e.Use();
            }
            else if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition))
            {
                stage.Zoom(Mathf.Sign(e.delta.y));
                e.Use();
            }
        }

        private void Down(Event e)
        {
            last = e.mousePosition;
            onBody = BodyView.Contains(last);
            ClothSurface.Hit hit = default;
            Vector2 dot = default;
            bool on = onBody ? Body(last, out hit) : Flat(last, out dot);
            dot = onBody ? hit.flat : dot;
            if (e.button != 0 || onBody && !on)
            {
                drag = onBody ? Drag.Turn : Drag.None;
                return;
            }
            switch (tool)
            {
                case Tool.Pick:
                    if (canvas.ColourAt(dot, out Color32 seen))
                    {
                        Colour = seen;
                        answer = string.Empty;
                    }
                    else
                    {
                        answer = "Nothing is drawn there.";
                    }
                    return;
                case Tool.Fill:
                    if (canvas.Active == null || canvas.Active.Sticker)
                    {
                        ToPaint();
                    }
                    canvas.Fill(canvas.ChartAt(dot.x), Colour);
                    changed = true;
                    return;
                case Tool.Move:
                    if (canvas.Active == null || !canvas.Active.Sticker)
                    {
                        answer = "Choose the layer of a picture first, on the right.";
                        return;
                    }
                    canvas.Remember();
                    drag = Drag.Sticker;
                    // On the pattern it is held where it was grabbed; on the body it comes to the mouse, because the pattern is not in one piece there.
                    grab = onBody ? Vector2.zero : canvas.Active.at - dot;
                    MoveTo(dot);
                    return;
                default:
                    if (canvas.Active == null || canvas.Active.Sticker)
                    {
                        ToPaint();
                    }
                    if (!canvas.Active.visible)
                    {
                        answer = "This layer is hidden. Show it first.";
                        return;
                    }
                    canvas.Remember(true);
                    drag = Drag.Line;
                    changed = true;
                    answer = string.Empty;
                    DabAt(last);
                    return;
            }
        }

        private void MoveTo(Vector2 dot)
        {
            canvas.TouchActive();
            canvas.Active.at = new Vector2(Mathf.Clamp(dot.x + grab.x, 0f, ClothCanvas.Width), Mathf.Clamp(dot.y + grab.y, 0f, ClothCanvas.Height));
            canvas.TouchActive();
            changed = true;
        }

        private void DabAt(Vector2 mouse)
        {
            if (onBody && Body(mouse, out ClothSurface.Hit hit))
            {
                canvas.DabOn(stage.Surface, hit.place, hit.normal, brush, Colour, much, soft, tool == Tool.Erase);
            }
            else if (!onBody && Flat(mouse, out Vector2 dot))
            {
                canvas.Dab(dot, brush, Colour, much, soft, tool == Tool.Erase);
            }
        }

        private void Dragged(Event e)
        {
            Vector2 now = e.mousePosition;
            if (drag == Drag.Turn)
            {
                stage.Turn(-e.delta.x * 0.5f, e.delta.y * 0.3f);
            }
            else if (drag == Drag.Sticker)
            {
                ClothSurface.Hit hit = default;
                Vector2 dot = default;
                if (onBody ? Body(now, out hit) : Flat(now, out dot))
                {
                    MoveTo(onBody ? hit.flat : dot);
                }
            }
            else
            {
                // A fast line is still a line: dabs close to each other.
                float side = onBody ? brush * stage.DotsPerMetre * BodyView.height / ClothStage.High : brush / canvas.Size.x / ClothCanvas.Width * PatternView.width;
                int dabs = Mathf.Clamp(Mathf.CeilToInt((now - last).magnitude / Mathf.Max(1f, side * 0.3f)), 1, MostDabs);
                for (int i = 1; i <= dabs; i++)
                {
                    DabAt(Vector2.Lerp(last, now, i / (float)dabs));
                }
            }
            last = now;
        }

        private void Scrolled(Event e)
        {
            float way = Mathf.Sign(e.delta.y);
            ClothLayer l = canvas.Active;
            if (BodyView.Contains(e.mousePosition))
            {
                stage.Zoom(way);
            }
            else if (tool == Tool.Move && l != null && l.Sticker)
            {
                canvas.Remember();
                canvas.TouchActive();
                l.wide = Mathf.Clamp(l.wide * Mathf.Pow(1.08f, -way), ClothCanvas.LeastWide, ClothCanvas.MostWide);
                canvas.TouchActive();
                changed = true;
            }
            else
            {
                brush = Mathf.Clamp(brush * Mathf.Pow(1.12f, -way), LeastBrush, MostBrush);
            }
        }
    }
}
