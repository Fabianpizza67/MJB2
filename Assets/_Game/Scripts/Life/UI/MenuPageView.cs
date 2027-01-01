using CityGame.Core;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>Draws a page of the server inside the phone or the screen of a police car. Works from <see cref="Begin"/> to <see cref="End"/>.</summary>
    public sealed class MenuPageView
    {
        private const float Pad = 12f;
        private const float Gap = 6f;

        private readonly string key;
        private readonly string name;
        private readonly string field;
        private readonly float buttonRow;
        private bool listening;
        private MenuPage page;
        private float scroll;
        private string typed = string.Empty;
        private int sureOf = -1;
        private bool asked;

        public MenuPageView(string key, string name, string field, float buttonRow)
        {
            this.key = key;
            this.name = name;
            this.field = field;
            this.buttonRow = buttonRow;
        }

        public string Title => page != null ? page.title : name;

        public void Begin()
        {
            if (!listening)
            {
                listening = true;
                LifeClient.PageCame += OnPage;
                LifeClient.PhoneChanged += OnChanged;
                LifeClient.Answered += OnAnswer;
            }
            page = null;
            asked = false;
            sureOf = -1;
        }

        public void End()
        {
            listening = false;
            LifeClient.PageCame -= OnPage;
            LifeClient.PhoneChanged -= OnChanged;
            LifeClient.Answered -= OnAnswer;
        }

        private void OnChanged()
        {
            asked = false;
        }

        /// <summary>The server does not show this page now, and says why.</summary>
        private void OnAnswer(string text)
        {
            if (page == null && !string.IsNullOrEmpty(text))
            {
                page = new MenuPage { key = key, title = name, text = text };
            }
        }

        private void OnPage(bool phone, MenuPage next)
        {
            if (!phone)
            {
                return;
            }
            // A page that cannot be shown now still says why.
            page = next.close ? new MenuPage { key = key, title = name, text = next.answer } : next;
            asked = true;
            sureOf = -1;
        }

        /// <summary>From a page inside the app back to its first page.</summary>
        public bool Back()
        {
            if (page == null || page.key == key || page.key.Length == 0)
            {
                return false;
            }
            page = null;
            asked = false;
            return true;
        }

        public void Draw(PhoneUi ui, Rect area)
        {
            if (!asked && LifeNet.Instance != null && !LifeClient.Waiting)
            {
                asked = true;
                LifeNet.Instance.OpenPage(page != null ? page.key : key, true);
            }
            if (page == null)
            {
                ui.Label(new Rect(area.x + Pad, area.y + 20f, area.width - 2f * Pad, 30f), "One moment...", ui.Theme.wrap);
                return;
            }
            float width = area.width - 2f * Pad;
            float answerTall = Tall(ui, page.answer, width);
            float textTall = Tall(ui, page.text, width);
            float pictureTall = page.picture > 0 ? width + 8f : 0f;
            float total = 20f + pictureTall + textTall + answerTall + (page.input.Length > 0 ? 50f : 0f);
            for (int i = 0; i < page.rows.Count; i++)
            {
                total += page.rows[i].act.Length > 0 ? RowTall(page.rows[i]) : Tall(ui, page.rows[i].text, width);
            }
            scroll = ui.BeginList(area, scroll, total);
            float y = 8f;
            Text(ui, ref y, width, page.answer, answerTall, ui.Theme.accent);
            Text(ui, ref y, width, page.text, textTall, ui.Theme.text);
            if (pictureTall > 0f)
            {
                GUI.DrawTexture(new Rect(Pad, y, width, width), CityGame.Pictures.PictureClient.Get(page.picture), ScaleMode.ScaleToFit, true);
                y += pictureTall;
            }
            if (page.input.Length > 0)
            {
                typed = ui.Field(field, new Rect(Pad, y, width, 40f), typed, Mathf.Max(1, page.inputMost), page.input);
                y += 50f;
            }
            int chosen = -1;
            for (int i = 0; i < page.rows.Count; i++)
            {
                MenuRow row = page.rows[i];
                if (row.act.Length == 0)
                {
                    Text(ui, ref y, width, row.text, Tall(ui, row.text, width), ui.Theme.text);
                    continue;
                }
                float tall = RowTall(row);
                float side = row.picture > 0 ? tall : 0f;
                if (ui.Near(y, tall))
                {
                    if (side > 0f)
                    {
                        GUI.DrawTexture(new Rect(Pad, y, side - Gap, side - Gap), CityGame.Pictures.PictureClient.Get(row.picture), ScaleMode.ScaleToFit, true);
                    }
                    if (ui.Button(new Rect(Pad + side, y, width - side, tall - Gap), sureOf == i ? "Sure?  " + row.text : row.text, sureOf == i))
                    {
                        chosen = i;
                    }
                }
                y += tall;
            }
            ui.EndList();
            if (chosen < 0)
            {
                return;
            }
            if (page.rows[chosen].sure && sureOf != chosen)
            {
                sureOf = chosen;
                return;
            }
            sureOf = -1;
            if (CityGame.Pictures.UI.ClientActs.Run(page.rows[chosen].act, page.key, true))
            {
                return;
            }
            LifeNet.Instance?.Choose(true, page, page.rows[chosen].act, typed);
        }

        /// <summary>A row with a picture is higher, so that there is something to see.</summary>
        private float RowTall(MenuRow row)
        {
            return row.picture > 0 ? buttonRow * 1.5f : buttonRow;
        }

        private static float Tall(PhoneUi ui, string text, float width)
        {
            return string.IsNullOrEmpty(text) ? 0f : ui.Theme.wrap.CalcHeight(GuiText.Of(text), width) + 8f;
        }

        private static void Text(PhoneUi ui, ref float y, float width, string text, float tall, Color colour)
        {
            if (tall > 0f)
            {
                if (ui.Near(y, tall))
                {
                    ui.Label(new Rect(Pad, y, width, tall), text, ui.Theme.wrap, colour);
                }
                y += tall;
            }
        }
    }
}
