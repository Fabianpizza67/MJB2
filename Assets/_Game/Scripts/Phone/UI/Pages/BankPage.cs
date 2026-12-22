using CityGame.Economy;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Your bank balance and the last 100 changes of it, and the accounts of your companies.</summary>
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

        private readonly Life.UI.MenuPageView companies = new Life.UI.MenuPageView("cobank", "Company accounts", "bank_company", 46f);
        private bool atCompanies;

        public override string Title => atCompanies ? companies.Title : "Bank";

        public override void Closed()
        {
            if (atCompanies)
            {
                companies.End();
                atCompanies = false;
            }
        }

        public override bool Back()
        {
            if (!atCompanies)
            {
                return false;
            }
            if (!companies.Back())
            {
                Closed();
                nextAsk = 0f;
            }
            return true;
        }

        public override void Opened()
        {
            base.Opened();
            nextAsk = 0f;
        }

        public override void Draw(Rect area)
        {
            if (atCompanies)
            {
                companies.Draw(Ui, area);
                return;
            }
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
            if (Ui.Button(new Rect(Pad, area.y + 92f, width, 40f), "Company accounts"))
            {
                atCompanies = true;
                companies.Begin();
                return;
            }
            Rect list = new Rect(area.x, area.y + 140f, area.width, area.height - 140f);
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
