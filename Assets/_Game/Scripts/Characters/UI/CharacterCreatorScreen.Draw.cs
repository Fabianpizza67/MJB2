using CityGame.Core;
using CityGame.Economy;
using UnityEngine;

namespace CityGame.Characters.UI
{
    /// <summary>
    /// Drawing of the creator. Sizes are in reference pixels of a 1080 high screen; the panel keeps a fixed width on the
    /// right, so wider screens (21:9 and up) simply get a wider preview and nothing is cut off.
    /// </summary>
    public sealed partial class CharacterCreatorScreen
    {
        private const float ReferenceHeight = 1080f;
        private const float PanelWidth = 640f;
        private const float Margin = 24f;
        private const float Pad = 22f;
        private const float RowHeight = 66f;
        private const string FirstField = "creator_first";
        private const string LastField = "creator_last";

        private GUIStyle titleStyle;
        private GUIStyle textStyle;
        private GUIStyle smallStyle;
        private GUIStyle previewHintStyle;
        private GUIStyle warnStyle;
        private GUIStyle labelStyle;
        private GUIStyle valueStyle;
        private GUIStyle buttonStyle;
        private GUIStyle bigButtonStyle;
        private GUIStyle tabStyle;
        private GUIStyle tabActiveStyle;
        private GUIStyle fieldStyle;
        private GUIStyle keyStyle;
        private GUIStyle keyFocusStyle;
        private Texture2D panelTexture;
        private Texture2D focusTexture;
        private Texture2D backdropTexture;
        private Rect lastViewport;

        private static float PanelWidthFor(float screenWidth)
        {
            return Mathf.Min(PanelWidth, screenWidth * 0.6f);
        }

        private static Rect PreviewViewport()
        {
            float scale = Screen.height / ReferenceHeight;
            float screenWidth = Screen.width / scale;
            float preview = Mathf.Max(0.2f * screenWidth, screenWidth - PanelWidthFor(screenWidth) - Margin * 2f);
            return new Rect(0f, 0f, preview / screenWidth, 1f);
        }

        private void OnGUI()
        {
            if (!open)
            {
                return;
            }
            MakeStyles();
            float scale = Screen.height / ReferenceHeight;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale;
            float panelWidth = PanelWidthFor(screenWidth);
            Rect viewport = PreviewViewport();
            if (Event.current.type == EventType.Repaint && viewport != lastViewport)
            {
                lastViewport = viewport;
                CharacterStudio.Get().SetLive(true, viewport);
            }
            float previewWidth = viewport.width * screenWidth;

            // Everything right of the preview is covered, so the world (not drawn now) never shows through.
            GUI.DrawTexture(new Rect(previewWidth, 0f, screenWidth - previewWidth, ReferenceHeight), backdropTexture);
            Rect panel = new Rect(screenWidth - panelWidth - Margin, Margin, panelWidth, ReferenceHeight - Margin * 2f);
            GUI.DrawTexture(panel, panelTexture);

            HandleTextEvents();
            HandleDrag(previewWidth);
            DrawPreviewHint(previewWidth);

            Rect inner = new Rect(panel.x + Pad, panel.y + Pad, panel.width - Pad * 2f, panel.height - Pad * 2f);
            float y = inner.y;
            GUI.Label(new Rect(inner.x, y, inner.width, 40f), Title(), titleStyle);
            y += 44f;
            GUI.Label(new Rect(inner.x, y, inner.width, 52f), Subtitle(), smallStyle);
            y += 56f;
            y = DrawTabs(inner, y);
            y += 14f;

            Tab current = tabs[tab];
            if (current == Tab.Finish)
            {
                y = DrawSummary(inner, y);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                DrawRow(new Rect(inner.x, y, inner.width, RowHeight), i);
                y += RowHeight + 6f;
            }
            if ((current == Tab.Name || current == Tab.Finish) && nameProblem != null && mode != CreatorMode.Barber)
            {
                GUI.Label(new Rect(inner.x, y, inner.width, 52f), nameProblem, warnStyle);
                y += 54f;
            }
            if (current == Tab.Name)
            {
                GUI.Label(new Rect(inner.x, y, inner.width, 72f),
                    "2 to 20 letters, spaces, hyphens and apostrophes. Letters with accents and other alphabets are fine. Your gender is printed on your ID card.",
                    smallStyle);
            }

            if (typing != 0)
            {
                DrawKeyboard(inner);
            }
            float bottom = inner.yMax;
            GUI.Label(new Rect(inner.x, bottom - 50f, inner.width, 50f), Hint(), smallStyle);
            if (!string.IsNullOrEmpty(message))
            {
                GUI.Label(new Rect(inner.x, bottom - 116f, inner.width, 62f), message, pending ? textStyle : warnStyle);
            }
            GUI.matrix = previous;
        }

        private string Title()
        {
            switch (mode)
            {
                case CreatorMode.Create: return "Create your character";
                case CreatorMode.Redo: return "Change your character (free)";
                case CreatorMode.Rename: return "Choose a new name";
                default: return "Barber";
            }
        }

        private string Subtitle()
        {
            switch (mode)
            {
                case CreatorMode.Create: return "This is who you are in the city. You can still change everything for free in the arrival area.";
                case CreatorMode.Redo: return "Free until you leave the arrival area. After that the town hall and the barber charge for changes.";
                case CreatorMode.Rename: return "Your current name is not allowed. Pick a new one; it costs nothing.";
                default: return "A new hairstyle, face or body costs " + Money.Format(CharacterSettings.Current.fee_look_change_cents) + ", paid when you confirm.";
            }
        }

        private float DrawTabs(Rect inner, float y)
        {
            float gap = 6f;
            float width = (inner.width - gap * (tabs.Count - 1)) / tabs.Count;
            for (int i = 0; i < tabs.Count; i++)
            {
                Rect rect = new Rect(inner.x + i * (width + gap), y, width, 44f);
                if (GUI.Button(rect, tabs[i].ToString(), i == tab ? tabActiveStyle : tabStyle) && i != tab)
                {
                    SelectTab(i);
                }
            }
            return y + 44f;
        }

        private float DrawSummary(Rect inner, float y)
        {
            string name = NameRules.Tidy(firstName) + " " + NameRules.Tidy(lastName);
            string lines = (mode == CreatorMode.Barber ? string.Empty : "Name:  " + name + "\nGender on ID:  " + CharacterCatalog.Pick(CharacterCatalog.Genders, looks.gender) + "\n")
                + "Body:  " + CharacterCatalog.Pick(CharacterCatalog.BodyTypes, looks.bodyType) + ", " + CharacterCatalog.HeightLabel(looks.height)
                + ", " + CharacterCatalog.WidthLabel(looks.width) + " wide, " + CharacterCatalog.Pick(CharacterCatalog.SkinToneNames, looks.skinTone) + " skin"
                + "\nFace:  " + CharacterCatalog.Pick(CharacterCatalog.FaceShapes, looks.faceShape) + ", " + CharacterCatalog.Pick(CharacterCatalog.EyeColorNames, looks.eyeColor)
                + " eyes, " + CharacterCatalog.Pick(CharacterCatalog.FacialHairStyles, looks.facialHair).ToLowerInvariant()
                + "\nHair:  " + CharacterCatalog.Pick(CharacterCatalog.HairStyles, looks.hairStyle) + ", " + CharacterCatalog.Pick(CharacterCatalog.HairColorNames, looks.hairColor).ToLowerInvariant();
            if (mode == CreatorMode.Barber)
            {
                lines += "\n\nPrice:  " + Money.Format(CharacterSettings.Current.fee_look_change_cents) + "  (from your bank, or cash if the bank is short)";
            }
            float height = mode == CreatorMode.Barber ? 190f : 170f;
            GUI.Label(new Rect(inner.x, y, inner.width, height), lines, textStyle);
            return y + height + 8f;
        }

        private void DrawRow(Rect rect, int index)
        {
            Row target = rows[index];
            if (index == row && typing == 0)
            {
                GUI.DrawTexture(rect, focusTexture);
            }
            if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
            {
                row = index;
            }
            Rect label = new Rect(rect.x + 10f, rect.y, 190f, rect.height);
            switch (target)
            {
                case Row.FirstName:
                case Row.LastName:
                    DrawNameRow(rect, label, target);
                    return;
                case Row.Confirm:
                    GUI.enabled = !pending && (nameProblem == null || mode == CreatorMode.Barber);
                    if (GUI.Button(new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f), ConfirmLabel(), bigButtonStyle))
                    {
                        Confirm();
                    }
                    GUI.enabled = true;
                    return;
                case Row.Cancel:
                    if (GUI.Button(new Rect(rect.x + 4f, rect.y + 8f, rect.width - 8f, rect.height - 16f), "Cancel, keep everything as it was", buttonStyle))
                    {
                        Close();
                    }
                    return;
            }
            GUI.Label(label, RowName(target), labelStyle);
            float arrows = 56f;
            Rect left = new Rect(rect.x + 210f, rect.y + 9f, arrows, rect.height - 18f);
            Rect right = new Rect(rect.xMax - arrows - 8f, rect.y + 9f, arrows, rect.height - 18f);
            Rect value = new Rect(left.xMax + 6f, rect.y, right.x - left.xMax - 12f, rect.height);
            if (GUI.Button(left, "<", buttonStyle))
            {
                row = index;
                Change(target, -1);
            }
            if (GUI.Button(right, ">", buttonStyle))
            {
                row = index;
                Change(target, 1);
            }
            if (target == Row.Height)
            {
                GUI.Label(new Rect(value.x, value.y + 2f, value.width, 30f), CharacterCatalog.HeightLabel(looks.height), valueStyle);
                float slid = GUI.HorizontalSlider(new Rect(value.x + 10f, value.y + 40f, value.width - 20f, 18f), looks.height, 0f, CharacterCatalog.HeightSteps - 1);
                byte step = (byte)Mathf.RoundToInt(slid);
                if (step != looks.height)
                {
                    looks.height = step;
                    CharacterStudio.Get().SetLooks(looks);
                }
                return;
            }
            if (target == Row.Width)
            {
                GUI.Label(new Rect(value.x, value.y + 2f, value.width, 30f), CharacterCatalog.WidthLabel(looks.width), valueStyle);
                float slid = GUI.HorizontalSlider(new Rect(value.x + 10f, value.y + 40f, value.width - 20f, 18f), looks.width, CharacterCatalog.NarrowestPercent, CharacterCatalog.WidestPercent);
                byte percent = (byte)Mathf.RoundToInt(slid);
                if (percent != looks.width)
                {
                    looks.width = percent;
                    CharacterStudio.Get().SetLooks(looks);
                }
                return;
            }
            GUI.Label(value, RowValue(target), valueStyle);
        }

        private void DrawNameRow(Rect rect, Rect label, Row target)
        {
            GUI.Label(label, target == Row.FirstName ? "First name" : "Last name", labelStyle);
            Rect field = new Rect(rect.x + 210f, rect.y + 11f, rect.width - 210f - 118f, rect.height - 22f);
            string before = target == Row.FirstName ? firstName : lastName;
            string after = GUI.TextField(field, TextPaste.Field(target == Row.FirstName ? FirstField : LastField, before, 20), 20, fieldStyle);
            if (after != before)
            {
                if (target == Row.FirstName)
                {
                    firstName = after;
                }
                else
                {
                    lastName = after;
                }
                CheckName();
            }
            if (GUI.Button(new Rect(field.xMax + 8f, rect.y + 11f, 104f, rect.height - 22f), "Keys", buttonStyle))
            {
                row = rows.IndexOf(target);
                Activate(target);
            }
        }

        private void DrawKeyboard(Rect inner)
        {
            Rect area = new Rect(inner.x, inner.yMax - 470f, inner.width, 340f);
            GUI.DrawTexture(new Rect(area.x - 8f, area.y - 58f, area.width + 16f, area.height + 66f), panelTexture);
            string label = (typing == 1 ? "First name: " : "Last name: ") + keyboard.Text + "_";
            GUI.Label(new Rect(area.x, area.y - 52f, area.width, 44f), label, titleStyle);
            if (keyboard.Draw(area, keyStyle, keyFocusStyle))
            {
                FinishTyping();
            }
            SetTyped(keyboard.Text);
        }

        private string ConfirmLabel()
        {
            if (pending)
            {
                return "Saving...";
            }
            switch (mode)
            {
                case CreatorMode.Create: return "Create character and enter the city";
                case CreatorMode.Redo: return "Save changes (free)";
                case CreatorMode.Rename: return "Save new name";
                default: return "Pay " + Money.Format(CharacterSettings.Current.fee_look_change_cents) + " and confirm";
            }
        }

        private static string RowName(Row target)
        {
            switch (target)
            {
                case Row.BodyType: return "Body type";
                case Row.SkinTone: return "Skin tone";
                case Row.Height: return "Height";
                case Row.Width: return "Body width";
                case Row.FaceShape: return "Face shape";
                case Row.EyeColor: return "Eye colour";
                case Row.FacialHair: return "Facial hair";
                case Row.HairStyle: return "Hairstyle";
                case Row.HairColor: return "Hair colour";
                case Row.Gender: return "Gender (ID card)";
                default: return string.Empty;
            }
        }

        private string RowValue(Row target)
        {
            switch (target)
            {
                case Row.BodyType: return CharacterCatalog.Pick(CharacterCatalog.BodyTypes, looks.bodyType);
                case Row.SkinTone: return CharacterCatalog.Pick(CharacterCatalog.SkinToneNames, looks.skinTone);
                case Row.FaceShape: return CharacterCatalog.Pick(CharacterCatalog.FaceShapes, looks.faceShape);
                case Row.EyeColor: return CharacterCatalog.Pick(CharacterCatalog.EyeColorNames, looks.eyeColor);
                case Row.FacialHair: return CharacterCatalog.Pick(CharacterCatalog.FacialHairStyles, looks.facialHair);
                case Row.HairStyle: return CharacterCatalog.Pick(CharacterCatalog.HairStyles, looks.hairStyle);
                case Row.HairColor: return CharacterCatalog.Pick(CharacterCatalog.HairColorNames, looks.hairColor);
                case Row.Gender: return CharacterCatalog.Pick(CharacterCatalog.Genders, looks.gender);
                default: return string.Empty;
            }
        }

        private string Hint()
        {
            if (typing != 0)
            {
                return "D-pad: pick a letter    A: type    B: delete    Done: back to the list";
            }
            string close = CanClose ? "    Esc / B: close" : string.Empty;
            return "Up/down: row    Left/right: change    PgUp/PgDn, LB/RB: tab    Enter / A: select" + close;
        }

        private void DrawPreviewHint(float previewWidth)
        {
            GUI.Label(new Rect(Margin, ReferenceHeight - 60f, previewWidth - Margin * 2f, 40f), "Drag, A/D or right stick to turn", previewHintStyle);
        }

        private void HandleDrag(float previewWidth)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDrag && e.mousePosition.x < previewWidth)
            {
                CharacterStudio.Get().Turn(-e.delta.x * 0.6f);
                e.Use();
            }
        }

        /// <summary>Enter leaves a name field; while a field has focus the list and the preview ignore the keys.</summary>
        private void HandleTextEvents()
        {
            string focused = GUI.GetNameOfFocusedControl();
            textFocused = focused == FirstField || focused == LastField;
            Event e = Event.current;
            if (textFocused && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Escape))
            {
                GUI.FocusControl(null);
                textFocused = false;
                e.Use();
            }
        }

        private void MakeStyles()
        {
            if (titleStyle != null)
            {
                return;
            }
            panelTexture = Solid(new Color(0.1f, 0.11f, 0.13f, 0.96f));
            focusTexture = Solid(new Color(0.32f, 0.5f, 0.7f, 0.45f));
            backdropTexture = Solid(new Color(0.78f, 0.8f, 0.83f, 1f));
            Color text = new Color(0.93f, 0.94f, 0.95f);
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            titleStyle.normal.textColor = text;
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true };
            textStyle.normal.textColor = text;
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            smallStyle.normal.textColor = new Color(0.72f, 0.75f, 0.79f);
            previewHintStyle = new GUIStyle(smallStyle) { fontSize = 18 };
            previewHintStyle.normal.textColor = new Color(0.25f, 0.28f, 0.32f);
            warnStyle = new GUIStyle(textStyle);
            warnStyle.normal.textColor = new Color(1f, 0.72f, 0.45f);
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            labelStyle.normal.textColor = text;
            valueStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip, wordWrap = false };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
            bigButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 21, fontStyle = FontStyle.Bold, wordWrap = true };
            tabStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, clipping = TextClipping.Clip };
            tabActiveStyle = new GUIStyle(tabStyle) { fontStyle = FontStyle.Bold };
            tabActiveStyle.normal.background = Solid(new Color(0.32f, 0.5f, 0.7f, 1f));
            tabActiveStyle.normal.textColor = Color.white;
            tabActiveStyle.hover = tabActiveStyle.normal;
            fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 21, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            keyStyle = new GUIStyle(GUI.skin.button) { fontSize = 19 };
            keyFocusStyle = new GUIStyle(keyStyle) { fontStyle = FontStyle.Bold };
            keyFocusStyle.normal.background = tabActiveStyle.normal.background;
            keyFocusStyle.normal.textColor = Color.white;
        }

        private static Texture2D Solid(Color color)
        {
            Texture2D texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
