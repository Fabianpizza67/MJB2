using CityGame.Core;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>A page of the server on the phone: work, fines, the first hour, and the police tablet.</summary>
    public sealed class LifePhonePage : PhonePage
    {
        private const float ButtonRow = 46f;

        private readonly string key;
        private readonly string name;
        private MenuPage page;
        private float scroll;
        private string typed = string.Empty;
        private int sureOf = -1;
        private bool asked;

        public LifePhonePage(string key, string name)
        {
            this.key = key;
            this.name = name;
        }

        public override string Title => page != null ? page.title : name;

        public override void Opened()
        {
            LifeClient.PageCame += OnPage;
            LifeClient.PhoneChanged += OnChanged;
            LifeClient.Answered += OnAnswer;
            page = null;
            asked = false;
            sureOf = -1;
        }

        public override void Closed()
        {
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
        public override bool Back()
        {
            if (page == null || page.key == key || page.key.Length == 0)
            {
                return false;
            }
            page = null;
            asked = false;
            return true;
        }

        public override void Draw(Rect area)
        {
            if (!asked && LifeNet.Instance != null && !LifeClient.Waiting)
            {
                asked = true;
                LifeNet.Instance.OpenPage(page != null ? page.key : key, true);
            }
            if (page == null)
            {
                Ui.Label(new Rect(area.x + Pad, area.y + 20f, area.width - 2f * Pad, 30f), "One moment...", Theme.wrap);
                return;
            }
            float width = area.width - 2f * Pad;
            float answerTall = Tall(page.answer, width);
            float textTall = Tall(page.text, width);
            float total = 20f + textTall + answerTall + (page.input.Length > 0 ? 50f : 0f);
            for (int i = 0; i < page.rows.Count; i++)
            {
                total += page.rows[i].act.Length > 0 ? ButtonRow : Tall(page.rows[i].text, width);
            }
            scroll = Ui.BeginList(area, scroll, total);
            float y = 8f;
            Text(ref y, width, page.answer, answerTall, Theme.accent);
            Text(ref y, width, page.text, textTall, Theme.text);
            if (page.input.Length > 0)
            {
                typed = Ui.Field("life_phone", new Rect(Pad, y, width, 40f), typed, 60, page.input);
                y += 50f;
            }
            int chosen = -1;
            for (int i = 0; i < page.rows.Count; i++)
            {
                MenuRow row = page.rows[i];
                if (row.act.Length == 0)
                {
                    Text(ref y, width, row.text, Tall(row.text, width), Theme.text);
                    continue;
                }
                if (Ui.Near(y, ButtonRow) && Ui.Button(new Rect(Pad, y, width, ButtonRow - Gap), sureOf == i ? "Sure?  " + row.text : row.text, sureOf == i))
                {
                    chosen = i;
                }
                y += ButtonRow;
            }
            Ui.EndList();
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
            LifeNet.Instance?.Choose(true, page, page.rows[chosen].act, typed);
        }

        private float Tall(string text, float width)
        {
            return string.IsNullOrEmpty(text) ? 0f : Theme.wrap.CalcHeight(GuiText.Of(text), width) + 8f;
        }

        private void Text(ref float y, float width, string text, float tall, Color colour)
        {
            if (tall > 0f)
            {
                if (Ui.Near(y, tall))
                {
                    Ui.Label(new Rect(Pad, y, width, tall), text, Theme.wrap, colour);
                }
                y += tall;
            }
        }
    }
}
