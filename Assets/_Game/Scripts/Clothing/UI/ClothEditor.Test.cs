#if UNITY_EDITOR || DEVELOPMENT_BUILD
using CityGame.Core;
using CityGame.Pictures;
using UnityEngine;

namespace CityGame.Clothing.UI
{
    /// <summary>Development builds only: the test client draws here with a mouse of its own, through the same code as a real one.</summary>
    public sealed partial class ClothEditor
    {
        /// <summary>Lines on the body and on the pattern, a filled side and a picture as sticker. Says what came of it.</summary>
        internal static string TestDraw(long picture)
        {
            ClothEditor e = instance;
            if (e == null || e.page != Page.Draw)
            {
                return "the designer is not open";
            }
            Rect flat = e.PatternView;
            e.tool = Tool.Fill;
            e.Colour = new Color32(36, 92, 160, 255);
            e.Press(flat.center);
            e.Let();
            e.tool = Tool.Paint;
            e.Colour = new Color32(240, 196, 40, 255);
            e.Line(new Vector2(flat.x + flat.width * 0.06f, flat.center.y), new Vector2(flat.x + flat.width * 0.2f, flat.y + flat.height * 0.3f));
            e.Colour = new Color32(214, 60, 48, 255);
            e.Line(BodyView.center + new Vector2(-45f, -130f), BodyView.center + new Vector2(45f, -60f));
            int painted = e.canvas.layers.Count;
            e.canvas.Undo();
            bool redo = e.canvas.CanRedo;
            e.canvas.Redo();
            if (picture != 0)
            {
                e.AddPicture(picture, "Test");
                e.canvas.Active.wide = 0.16f;
                e.Press(BodyView.center + new Vector2(0f, -40f));
                e.Let();
            }
            return painted + " painted layers, " + e.canvas.layers.Count + " with the sticker, redo " + redo + ", empty " + e.canvas.Empty + ", '" + e.answer + "'";
        }

        internal static void TestFinish()
        {
            instance.Finish();
        }

        internal static string TestState()
        {
            return instance == null ? "never opened" : instance.page + ", sending " + instance.sending + ", '" + instance.answer + "'";
        }

        private void Press(Vector2 at)
        {
            Down(new Event { type = EventType.MouseDown, button = 0, mousePosition = at });
        }

        private void Line(Vector2 from, Vector2 to)
        {
            Press(from);
            for (int i = 1; i <= 8; i++)
            {
                Dragged(new Event { type = EventType.MouseDrag, button = 0, mousePosition = Vector2.Lerp(from, to, i / 8f) });
            }
            Let();
        }

        private void Let()
        {
            if (drag == Drag.Line)
            {
                canvas.EndStroke();
            }
            drag = Drag.None;
        }
    }
}
#endif
