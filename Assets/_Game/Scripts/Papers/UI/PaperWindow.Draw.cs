using CityGame.Core;
using CityGame.Life;
using CityGame.Life.UI;
using UnityEngine;

namespace CityGame.Papers.UI
{
    /// <summary>How the contract looks: a sheet of paper with the text and the signatures, and the buttons or the pad under it.</summary>
    public sealed partial class PaperWindow
    {
        /// <summary>The colours of the sheet itself. They stay the same in high contrast: dark ink on light paper.</summary>
        public static readonly Color Paper = new Color(0.99f, 0.97f, 0.92f);
        public static readonly Color Rule = new Color(0.62f, 0.56f, 0.47f);
        private static readonly Color Ink = new Color(0.12f, 0.11f, 0.14f);

        private const string MouseHint = "Hold the left mouse button and draw.";
        private const string StickHint = "Mouse: hold the left button and draw. Controller: the stick moves the pen, hold A to draw, B when it is done.";
        private const float Side = 22f;
        private const float ButtonTall = 38f;
        private const float PadWide = 592f;
        private const float PadTall = PadWide / Strokes.Shape;
        private const float SignerTall = 118f;
        private const float Margin = 26f;

        private GUIStyle headStyle;
        private GUIStyle bodyStyle;
        private GUIStyle nameStyle;
        private GUIStyle dateStyle;
        private int styleVersion = -1;
        private float textTall = -1f;

        private void MakeStyles()
        {
            if (styleVersion == UiTheme.Version)
            {
                return;
            }
            styleVersion = UiTheme.Version;
            headStyle = Style(24, FontStyle.Bold);
            bodyStyle = Style(17, FontStyle.Normal);
            nameStyle = Style(15, FontStyle.Bold);
            dateStyle = Style(13, FontStyle.Normal);
            textTall = -1f;
        }

        /// <summary>No rich text: what players write is only ever shown as it is.</summary>
        private static GUIStyle Style(int size, FontStyle face)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = face, wordWrap = true, richText = false };
            style.normal.textColor = Ink;
            return style;
        }

        private void OnGUI()
        {
            if (view == null)
            {
                return;
            }
            LifeUi.Prepare();
            MakeStyles();
            float scale = UiTheme.Scale(Width, LeastHeight);
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float tall = Mathf.Min(OnlyDrawing ? 330f : MostTall, Screen.height / scale - 24f);
            Rect place = new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - tall) * 0.5f, Width, tall);
            UiTheme.Panel(place, 14f);
            if (OnlyDrawing)
            {
                GUI.Label(new Rect(place.x + Side, place.y + 10f, Width - 2f * Side, 30f), view.title, LifeUi.Title);
            }
            GUI.Label(new Rect(place.x + Side, place.y + (OnlyDrawing ? 42f : 12f), Width - 2f * Side, 44f), LifeClient.Waiting ? "One moment..." : view.status, LifeUi.ButtonFocusText);

            int first = signing ? 1 : 0;
            int count = presses.Count - first;
            int perRow = count <= 4 ? count : 3;
            int rows = (count + perRow - 1) / perRow;
            float bottom = place.yMax - 16f - rows * (ButtonTall + 8f) + 8f;
            int pressed = -1;
            for (int i = 0; i < count; i++)
            {
                int at = i + first;
                float wide = (Width - 2f * Side - (perRow - 1) * 8f) / perRow;
                Rect r = new Rect(place.x + Side + i % perRow * (wide + 8f), bottom + i / perRow * (ButtonTall + 8f), wide, ButtonTall);
                if (GUI.Button(r, GuiText.Of(sureOf == at ? "Are you sure?" : names[at]), focus == at ? UiTheme.Focus : GUI.skin.button))
                {
                    pressed = at;
                }
            }
            bottom -= 10f;
            if (signing)
            {
                bottom -= PadTall + 26f;
                Rect paper = new Rect(place.x + (Width - PadWide) * 0.5f, bottom, PadWide, PadTall);
                pad.Draw(paper, focus == 0 && byStick);
                GUI.Label(new Rect(paper.x, paper.yMax + 3f, PadWide, 22f), UnityEngine.InputSystem.Gamepad.current != null ? StickHint : MouseHint, LifeUi.Small);
                bottom -= 10f;
            }
            if (!OnlyDrawing)
            {
                Sheet(new Rect(place.x + Side, place.y + 58f, Width - 2f * Side, bottom - place.y - 58f));
            }
            GUI.matrix = before;
            if (pressed >= 0)
            {
                GUI.FocusControl(null);
                Do(pressed);
            }
        }

        private void Sheet(Rect sheet)
        {
            UiTheme.Fill(sheet, Paper, 4f);
            UiTheme.Line(sheet, Rule, 1.5f, 4f);
            typing = false;
            if (Editing)
            {
                Write(sheet);
                return;
            }
            float wide = sheet.width - 2f * Margin - 16f;
            if (textTall < 0f)
            {
                textTall = bodyStyle.CalcHeight(new GUIContent(view.text), wide);
            }
            int signers = view.names.Length;
            float signersTall = (signers + 1) / 2 * SignerTall;
            Rect all = new Rect(0f, 0f, sheet.width - 18f, 74f + textTall + 24f + signersTall + 10f);
            scroll.y = Mathf.Clamp(scroll.y, 0f, Mathf.Max(0f, all.height - sheet.height));
            scroll = GUI.BeginScrollView(sheet, scroll, all);
            GUI.Label(new Rect(Margin, 20f, wide, 36f), GuiText.Of(view.title), headStyle);
            UiTheme.Fill(new Rect(Margin, 58f, wide, 1.5f), Rule);
            GUI.Label(new Rect(Margin, 74f, wide, textTall + 4f), GuiText.Of(view.text), bodyStyle);
            for (int i = 0; i < signers; i++)
            {
                float half = (wide - 24f) * 0.5f;
                Rect r = new Rect(Margin + (i & 1) * (half + 24f), 74f + textTall + 24f + i / 2 * SignerTall, half, SignerTall - 10f);
                if (signatures[i] != null)
                {
                    GUI.DrawTexture(new Rect(r.x, r.y - 6f, 272f, 68f), signatures[i], ScaleMode.ScaleToFit);
                }
                UiTheme.Fill(new Rect(r.x, r.y + 62f, r.width, 1.5f), Rule);
                GUI.Label(new Rect(r.x, r.y + 64f, r.width, 22f), GuiText.Of(view.names[i]), nameStyle);
                GUI.Label(new Rect(r.x, r.y + 85f, r.width, 20f), GuiText.Of(view.dates[i]), dateStyle);
            }
            GUI.EndScrollView();
        }

        private void Write(Rect sheet)
        {
            float wide = sheet.width - 32f;
            title = GUI.TextField(new Rect(sheet.x + 16f, sheet.y + 14f, wide, 36f), TextPaste.Field(TitleField, title, 60), 60);
            text = GUI.TextArea(new Rect(sheet.x + 16f, sheet.y + 58f, wide, sheet.height - 58f - 34f), TextPaste.Field(BodyField, text, view.letters, true), view.letters);
            string at = GUI.GetNameOfFocusedControl();
            typing = at == TitleField || at == BodyField;
            if (lettersOf != text.Length)
            {
                lettersOf = text.Length;
                letters = lettersOf + " of " + view.letters + " characters";
            }
            GUI.Label(new Rect(sheet.x + 18f, sheet.yMax - 28f, wide, 22f), letters, dateStyle);
        }
    }
}
