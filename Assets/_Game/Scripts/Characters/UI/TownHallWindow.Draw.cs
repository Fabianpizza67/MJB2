using CityGame.Core;
using CityGame.Economy;
using UnityEngine;

namespace CityGame.Characters.UI
{
    /// <summary>Drawing of the town hall desk (reference pixels of a 1080 high screen, centred).</summary>
    public sealed partial class TownHallWindow
    {
        // ---------------------------------------------------------------- drawing

        /// <summary>Unity's automatic layout costs memory every frame, also while nothing is drawn: only on while this is open.</summary>
        private void LateUpdate()
        {
            useGUILayout = open;
        }

        private void OnGUI()
        {
            if (!open || !useGUILayout || PlayerCharacter.Local == null)
            {
                return;
            }
            MakeStyles();
            float scale = Screen.height / ReferenceHeight;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale;
            float width = Mathf.Min(Width, screenWidth - 40f);
            Rect area = new Rect((screenWidth - width) * 0.5f, 150f, width, 780f);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 24f, area.y + 20f, area.width - 48f, area.height - 40f));
            switch (page)
            {
                case Page.Menu: DrawMenu(); break;
                case Page.Pose: DrawPose(); break;
                case Page.Name: DrawName(); break;
                default: DrawGender(); break;
            }
            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(message))
            {
                GUILayout.Label(message, pending ? textStyle : warnStyle);
            }
            GUILayout.Label("Up/down and Enter / A to choose, Esc / B to go back.", textStyle);
            GUILayout.EndArea();
            if (typing != 0)
            {
                Rect keys = new Rect(area.x + 24f, area.yMax - 330f, area.width - 48f, 250f);
                GUI.Box(new Rect(keys.x - 10f, keys.y - 60f, keys.width + 20f, keys.height + 70f), GUIContent.none);
                GUI.Label(new Rect(keys.x, keys.y - 54f, keys.width, 44f), keyboard.Text + "_", titleStyle);
                if (keyboard.Draw(keys, buttonStyle, focusStyle))
                {
                    typing = 0;
                }
                ApplyTyped();
            }
            GUI.matrix = previous;
        }

        private bool Item(int index, string label, bool enabled = true)
        {
            GUI.enabled = enabled && !pending;
            bool pressed = GUILayout.Button(label, index == focus ? focusStyle : buttonStyle, GUILayout.Height(52f));
            GUI.enabled = true;
            if (pressed)
            {
                focus = index;
                Activate(index);
            }
            return pressed;
        }

        private void DrawMenu()
        {
            OwnCharacterState state = PlayerCharacter.Local.Own;
            CharacterSettings settings = CharacterSettings.Current;
            GUILayout.Label("Town hall - service desk", titleStyle);
            GUILayout.Label(state.firstName + " " + state.lastName + "    Citizen number " + CitizenNumbers.Format(state.citizenNumber.ToString()), textStyle);
            GUILayout.Label(CardLine(state), textStyle);
            GUILayout.Space(14f);
            Item(0, "Collect your ID card (free)", CanCollect(state));
            Item(1, "Replace a lost ID card (" + Money.Format(settings.fee_lost_id_cents) + ")", state.cardStatus == (byte)IdCardStatus.Lost);
            Item(2, "Change your name (" + Money.Format(settings.fee_name_change_cents) + ", new ID card included)");
            Item(3, "Change the gender on your ID card (" + Money.Format(settings.fee_gender_change_cents) + ")");
            Item(4, "Change your look (" + Money.Format(settings.fee_look_change_cents) + ")");
            Item(5, "Lost key: new lock and key for your apartment (" + Money.Format(settings.fee_lost_key_cents) + ")", Homes.HomeClient.OwnFlat != 0);
            int fines = Life.LifeClient.Task.fines;
            Item(6, fines == 0 ? "Pay a fine (you have none)" : fines == 1 ? "Pay your fine" : "Pay your " + fines + " fines", fines > 0);
            Item(7, "Close");
        }

        private static string CardLine(OwnCharacterState state)
        {
            if (state.cardStatus == OwnCharacterState.NoCard)
            {
                return "You have no ID card yet. The first one is free.";
            }
            switch ((IdCardStatus)state.cardStatus)
            {
                case IdCardStatus.Valid: return "Your ID card (number C" + state.cardVersion.ToString("D3") + ") is valid.";
                case IdCardStatus.Lost: return "Your ID card is lost.";
                default: return "Your old ID card is no longer valid; collect the new one for free.";
            }
        }

        private void DrawPose()
        {
            GUILayout.Label(poseFor == TownHallService.CollectId ? "Your ID card photo" : "Photo for the replacement card", titleStyle);
            GUILayout.Label("Pick a pose for the photo.", textStyle);
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
            {
                GUILayout.BeginVertical(GUILayout.Width(220f));
                Rect rect = GUILayoutUtility.GetRect(200f, 250f, GUILayout.Width(200f), GUILayout.Height(250f));
                if (portraits[i] != null)
                {
                    GUI.DrawTexture(rect, portraits[i], ScaleMode.ScaleAndCrop);
                }
                Item(i, (pose == i ? "> " : string.Empty) + IdCardRules.Poses[i]);
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(12f);
            string price = poseFor == TownHallService.CollectId ? "free" : Money.Format(CharacterSettings.Current.fee_lost_id_cents);
            Item(3, "Take the photo and get the card (" + price + ")");
            Item(4, "Back");
        }

        private void DrawName()
        {
            GUILayout.Label("Change your name (" + Money.Format(CharacterSettings.Current.fee_name_change_cents) + ")", titleStyle);
            GUILayout.Label("Your old name stays in the town records. You get a new ID card with the new name.", textStyle);
            GUILayout.Space(8f);
            NameField(0, "First name", FirstField, ref firstName);
            NameField(1, "Last name", LastField, ref lastName);
            if (nameProblem != null)
            {
                GUILayout.Label(nameProblem, warnStyle);
            }
            Item(2, "Pay and change the name", nameProblem == null);
            Item(3, "Back");
        }

        private void NameField(int index, string label, string control, ref string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, textStyle, GUILayout.Width(150f));
            string typed = GUILayout.TextField(TextPaste.Field(control, value, 20), 20, GUILayout.Height(40f));
            if (typed != value)
            {
                value = typed;
                CheckName();
            }
            if (GUILayout.Button("Keys", index == focus ? focusStyle : buttonStyle, GUILayout.Width(100f), GUILayout.Height(40f)))
            {
                focus = index;
                Activate(index);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawGender()
        {
            GUILayout.Label("Change the gender on your ID card (" + Money.Format(CharacterSettings.Current.fee_gender_change_cents) + ")", titleStyle);
            GUILayout.Label("Now: " + CharacterCatalog.Pick(CharacterCatalog.Genders, PlayerCharacter.Local.Looks.gender) + ". You get a new card; the old one stops being valid.", textStyle);
            GUILayout.Space(8f);
            Item(0, "New gender:  " + CharacterCatalog.Pick(CharacterCatalog.Genders, gender) + "   (left/right or click to change)");
            Item(1, "Pay and change");
            Item(2, "Back");
        }

        private void MakeStyles()
        {
            if (titleStyle != null)
            {
                return;
            }
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true };
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
            warnStyle = new GUIStyle(textStyle);
            warnStyle.normal.textColor = new Color(1f, 0.72f, 0.45f);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, wordWrap = true };
            focusStyle = new GUIStyle(buttonStyle) { fontStyle = FontStyle.Bold };
            Texture2D focusTexture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            focusTexture.SetPixel(0, 0, new Color(0.32f, 0.5f, 0.7f, 1f));
            focusTexture.Apply();
            focusStyle.normal.background = focusTexture;
            focusStyle.normal.textColor = Color.white;
            focusStyle.hover = focusStyle.normal;
        }
    }
}
