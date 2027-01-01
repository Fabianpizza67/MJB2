using System.Collections.Generic;
using CityGame.Core;
using CityGame.Medical.UI;
using CityGame.UI;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Life.UI
{
    /// <summary>
    /// Shows any page that the server made: shops, the job board, the police. Mouse, keyboard (arrows, Enter, Esc) and controller (d-pad, A, B). What
    /// is chosen goes back to the server, which answers with the next page.
    /// </summary>
    public sealed class LifeWindow : MonoBehaviour, IVisualOnly
    {
        private const float Width = 620f;
        private const float LeastHeight = 600f;
        private const float MaxDistance = 5f;
        private const string Field = "life_typed";

        private static LifeWindow instance;

        private InputAction navigate;
        private InputAction submit;
        private InputAction back;
        private InputAction close;
        private MenuPage page;
        private int focus;
        private int sureOf = -1;
        private float navReadyAt;
        private string typed = string.Empty;
        private bool typing;
        private Vector2 scroll;
        private Vector3 openedAt;
        private bool open;

        /// <summary>When the page is asked for again by itself, and that this is what the window waits for now.</summary>
        private float refreshAt;
        private bool quiet;
        private string pressed;

        public static bool IsOpen => instance != null && instance.open;

        /// <summary>For the tests: the page on the screen, or null.</summary>
        public static MenuPage Page => IsOpen ? instance.page : null;

        public static void Ensure()
        {
            if (instance != null)
            {
                return;
            }
            GameObject go = new GameObject("LifeWindow");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LifeWindow>();
            InputActionAsset controls = VehicleControlsWindow.Controls;
            instance.navigate = controls.FindAction("Character/Navigate", true);
            instance.submit = controls.FindAction("Character/Submit", true);
            instance.back = controls.FindAction("Character/Back", true);
            instance.close = controls.FindAction("System/ReleaseCursor", true);
            LifeClient.PageCame += instance.OnPage;
        }

        private void OnDestroy()
        {
            LifeClient.PageCame -= OnPage;
            Close();
        }

        private void OnPage(bool phone, MenuPage next)
        {
            if (phone)
            {
                return;
            }
            if (next.close)
            {
                Close();
                GameMessages.Show(next.answer);
                return;
            }
            if (!open)
            {
                if (UiFocus.IsOpen)
                {
                    return;
                }
                open = true;
                UiFocus.Open();
                Camera cam = Camera.main;
                openedAt = cam != null ? cam.transform.position : Vector3.zero;
                navigate.Enable();
                submit.Enable();
                back.Enable();
                close.Enable();
            }
            bool other = page == null || page.key != next.key;
            bool same = quiet && !other;
            quiet = false;
            refreshAt = Time.unscaledTime + next.refresh;
            string press = same ? pressed : null;
            pressed = null;
            if (same)
            {
                // Only newer numbers: what the last choice led to stays readable, and so does a question that was asked.
                next.answer = string.IsNullOrEmpty(next.answer) ? page.answer : next.answer;
            }
            string sure = same && sureOf >= 0 && sureOf < page.rows.Count ? page.rows[sureOf].act : null;
            string was = !other && focus < page.rows.Count ? page.rows[focus].act : string.Empty;
            int before = other ? 0 : page.rows.Count;
            page = next;
            TimingBar.Came(next);
            WireBoard.Came(next);
            sureOf = sure != null ? next.rows.FindIndex(r => r.act == sure) : -1;
            if (other)
            {
                focus = 0;
                scroll = Vector2.zero;
                typed = string.Empty;
            }
            else if (page.bar > 0f)
            {
                focus = 0;
            }
            else
            {
                Follow(was, before);
            }
            focus = Mathf.Clamp(focus, 0, page.rows.Count);
            if (!CanChoose(focus))
            {
                Step(1);
            }
            if (press != null && page.rows.Exists(r => r.act == press))
            {
                LifeNet.Instance.Choose(false, page, press, typed);
            }
        }

        public static void Close()
        {
            if (IsOpen)
            {
                instance.open = false;
                instance.page = null;
                MirrorPane.Hide();
                UiFocus.Close();
            }
        }

        /// <summary>
        /// The same page with other rows: the choice that had the focus keeps it. When that one is gone and the list is another one, the first row has it, so that
        /// pressing the same button twice never does something that nobody looked at.
        /// </summary>
        private void Follow(string was, int before)
        {
            if (was.Length > 0 && focus < page.rows.Count && page.rows[focus].act == was)
            {
                return;
            }
            int same = was.Length > 0 ? page.rows.FindIndex(r => r.act == was) : -1;
            if (same >= 0)
            {
                focus = same;
            }
            else if (page.rows.Count != before && focus < before)
            {
                focus = 0;
            }
        }

        /// <summary>The row after the last one is the Close button.</summary>
        private bool CanChoose(int row)
        {
            return row == page.rows.Count || !string.IsNullOrEmpty(page.rows[row].act);
        }

        private void Step(int step)
        {
            int n = page.rows.Count + 1;
            for (int i = 0; i < n; i++)
            {
                focus = (focus + step + n) % n;
                if (CanChoose(focus))
                {
                    return;
                }
            }
        }

        private void Update()
        {
            if (!open)
            {
                return;
            }
            Camera cam = Camera.main;
            bool away = cam != null && (cam.transform.position - openedAt).sqrMagnitude > MaxDistance * MaxDistance;
            if (away || LifeNet.Instance == null || close.WasPressedThisFrame() || back.WasPressedThisFrame())
            {
                Close();
                return;
            }
            MirrorPane.Tick(page);
            if (typing)
            {
                return;
            }
            if (page.refresh > 0f && Time.unscaledTime >= refreshAt && !LifeClient.Waiting)
            {
                refreshAt = Time.unscaledTime + page.refresh;
                quiet = true;
                LifeNet.Instance.OpenPage(page.key);
            }
            float y = navigate.ReadValue<Vector2>().y;
            if (Mathf.Abs(y) < 0.5f)
            {
                navReadyAt = 0f;
            }
            else if (Time.unscaledTime >= navReadyAt)
            {
                navReadyAt = Time.unscaledTime + 0.2f;
                Step(y > 0f ? -1 : 1);
                scroll.y = Mathf.Max(0f, focus * 38f - 200f);
            }
            if (submit.WasPressedThisFrame())
            {
                Choose(focus);
            }
        }

        private void Choose(int row)
        {
            if (row >= page.rows.Count)
            {
                Close();
                return;
            }
            focus = row;
            MenuRow chosen = page.rows[row];
            if (chosen.sure && sureOf != row)
            {
                sureOf = row;
                return;
            }
            sureOf = -1;
            if (CityGame.Pictures.UI.ClientActs.Run(chosen.act, page.key, false))
            {
                return;
            }
            if (LifeClient.Waiting && quiet)
            {
                // The page is being asked for again just now: this goes out as soon as it is here.
                pressed = chosen.act;
                return;
            }
            LifeNet.Instance.Choose(false, page, chosen.act, typed);
        }

        /// <summary>For the tests: chooses the first row whose text has this in it.</summary>
        public static bool ChooseText(string text)
        {
            for (int i = 0; IsOpen && i < instance.page.rows.Count; i++)
            {
                MenuRow row = instance.page.rows[i];
                if (row.act.Length > 0 && row.text.Contains(text))
                {
                    instance.sureOf = i;
                    instance.Choose(i);
                    return true;
                }
            }
            return false;
        }

        private void OnGUI()
        {
            if (!open || page == null)
            {
                return;
            }
            LifeUi.Prepare();
            float mirror = MirrorPane.Extra(page);
            float scale = UiTheme.Scale(Width + mirror, LeastHeight);
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float most = Screen.height / scale - 60f;
            float inner = 20f;
            float textTall = string.IsNullOrEmpty(page.text) ? 0f : LifeUi.Text.CalcHeight(GuiText.Of(page.text), Width - 44f) + 8f;
            for (int i = 0; i < page.rows.Count; i++)
            {
                inner += RowHeight(page.rows[i]);
            }
            float tall = Mathf.Min(most, 156f + textTall + inner + (page.input.Length > 0 ? 40f : 0f) + (page.bar > 0f ? TimingBar.Height : 0f) + WireBoard.HeightOf(page) + BodyScan.HeightOf(page) + MonitorScreen.HeightOf(page) + PictureRow.HeightOf(page));
            Rect place = new Rect((Screen.width / scale - Width + mirror) * 0.5f, (Screen.height / scale - tall) * 0.5f, Width, tall);
            UiTheme.Panel(place, 14f);
            MirrorPane.Draw(place);
            GUILayout.BeginArea(new Rect(place.x + 20f, place.y + 14f, place.width - 40f, place.height - 28f));
            GUILayout.Label(page.title, LifeUi.Title);
            GUILayout.Label(LifeClient.Waiting && !quiet ? "One moment..." : TimingBar.Over(page) ? "Too late! Press it to go on: nothing is lost, it only gets less good." : string.IsNullOrEmpty(page.answer) ? " " : page.answer,
                LifeUi.ButtonFocusText, GUILayout.Height(24f));
            if (textTall > 0f)
            {
                GUILayout.Label(page.text, LifeUi.Text);
            }
            PictureRow.Draw(page, Width - 40f);
            MonitorScreen.Draw(page);
            TimingBar.Draw(page);
            WireBoard.Draw(page);
            BodyScan.Draw(page);
            int chosen = -1;
            scroll = GUILayout.BeginScrollView(scroll);
            for (int i = 0; i < page.rows.Count; i++)
            {
                MenuRow row = page.rows[i];
                if (string.IsNullOrEmpty(row.act))
                {
                    GUILayout.Label(row.text, LifeUi.Text);
                    continue;
                }
                string text = sureOf == i ? "Are you sure?   " + row.text : row.text;
                bool icon = !string.IsNullOrEmpty(row.icon) || row.picture > 0;
                if (GUILayout.Button(icon ? "        " + text : text, i == focus ? LifeUi.ButtonFocus : LifeUi.Button, GUILayout.Height(34f)))
                {
                    chosen = i;
                }
                if (icon && Event.current.type == EventType.Repaint)
                {
                    Rect r = GUILayoutUtility.GetLastRect();
                    PictureRow.Icon(new Rect(r.x + 8f, r.y + 4f, 26f, 26f), row);
                }
            }
            GUILayout.EndScrollView();
            typing = false;
            if (page.input.Length > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(page.input, LifeUi.Text, GUILayout.Width(190f));
                GUI.SetNextControlName(Field);
                typed = GUILayout.TextField(TextPaste.Field(Field, typed, 80), 80, GUILayout.Height(28f));
                typing = GUI.GetNameOfFocusedControl() == Field;
                GUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Close", focus == page.rows.Count ? UiTheme.Focus : GUI.skin.button, GUILayout.Height(32f)))
            {
                chosen = page.rows.Count;
            }
            GUILayout.EndArea();
            GUI.matrix = before;
            if (chosen >= 0)
            {
                GUI.FocusControl(null);
                Choose(chosen);
            }
        }

        private static float RowHeight(MenuRow row)
        {
            return string.IsNullOrEmpty(row.act) ? LifeUi.Text.CalcHeight(GuiText.Of(row.text), Width - 60f) + 4f : 38f;
        }
    }
}
