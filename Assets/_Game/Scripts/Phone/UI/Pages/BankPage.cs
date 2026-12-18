using CityGame.Economy;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Your bank balance and the last 100 changes of it. Only to look at: there are no transfers yet.</summary>
    public sealed class BankPage : PhonePage
    {
        private const float RefreshSeconds = 10f;

        private PhoneBankView shown;
        private string balance = string.Empty;
        private string[] texts = new string[0];
        private string[] times = new string[0];
        private string[] amounts = new string[0];
        private float scroll;
        private float nextAsk;

        public override string Title => "Bank";

        public override void Opened()
        {
            base.Opened();
            nextAsk = 0f;
        }

        public override void Draw(Rect area)
        {
            if (Time.unscaledTime >= nextAsk)
            {
                nextAsk = Time.unscaledTime + RefreshSeconds;
                PhoneClient.Ask(PhoneOp.Bank);
            }
            PhoneBankView bank = PhoneClient.Bank;
            if (bank == null)
            {
                Ui.Label(new Rect(Pad, area.y + 40f, area.width - 2f * Pad, 40f), "One moment...", Theme.centre);
                return;
            }
            if (bank != shown)
            {
                Build(bank);
            }
            float width = area.width - 2f * Pad;
            Ui.Card(new Rect(Pad, area.y, width, 84f), Theme.card);
            Ui.Label(new Rect(Pad, area.y + 8f, width, 20f), "Balance", Theme.smallCentre);
            Ui.Label(new Rect(Pad, area.y + 28f, width, 48f), balance, Theme.big);
            Rect list = new Rect(area.x, area.y + 94f, area.width, area.height - 94f);
            if (texts.Length == 0)
            {
                Ui.Label(new Rect(Pad, list.y + 30f, width, 60f), "No transactions yet. They are kept from now on.", Theme.centre);
                return;
            }
            scroll = Ui.BeginList(list, scroll, texts.Length * (Row + Gap));
            for (int i = 0; i < texts.Length; i++)
            {
                float y = i * (Row + Gap);
                if (!Ui.Near(y, Row))
                {
                    continue;
                }
                Ui.Card(new Rect(Pad, y, width, Row), Theme.card);
                Ui.Label(new Rect(Pad + 12f, y + 7f, width - 130f, 22f), texts[i], Theme.label);
                Ui.Label(new Rect(Pad + 12f, y + 29f, width - 130f, 18f), times[i], Theme.small);
                Ui.Label(new Rect(Pad + width - 116f, y, 106f, Row), amounts[i], Theme.smallRight, bank.rows[i].cents < 0 ? Theme.text : Theme.good);
            }
            Ui.EndList();
        }

        private void Build(PhoneBankView bank)
        {
            shown = bank;
            balance = Money.Format(bank.balance);
            texts = new string[bank.rows.Length];
            times = new string[bank.rows.Length];
            amounts = new string[bank.rows.Length];
            for (int i = 0; i < bank.rows.Length; i++)
            {
                string text = bank.rows[i].text;
                texts[i] = text.Length > 0 ? char.ToUpperInvariant(text[0]) + PhoneFormat.Line(text, 24).Substring(1) : "Payment";
                times[i] = PhoneFormat.When(bank.rows[i].at);
                amounts[i] = (bank.rows[i].cents > 0 ? "+" : string.Empty) + Money.Format(bank.rows[i].cents);
            }
        }
    }
}
