using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>One app on the screen. Pages cache their texts and only make them again when the phone's data changed.</summary>
    public abstract class PhonePage
    {
        protected const float Pad = 12f;
        protected const float Row = 54f;
        protected const float Gap = 8f;

        private int seen = -1;

        protected PhoneWindow Phone { get; private set; }

        protected PhoneUi Ui => Phone.Ui;

        protected PhoneTheme Theme => Phone.Ui.Theme;

        public abstract string Title { get; }

        public void Attach(PhoneWindow window)
        {
            Phone = window;
        }

        /// <summary>The app was opened from the home screen (or by another app).</summary>
        public virtual void Opened()
        {
            Refresh();
        }

        public virtual void Closed()
        {
        }

        /// <summary>Back inside the app. False = the app was at its first screen, so go home.</summary>
        public virtual bool Back()
        {
            return false;
        }

        /// <summary>The server answered a request. True = the page shows it itself, so no message at the bottom.</summary>
        public virtual bool Answered(PhoneResultView result)
        {
            return false;
        }

        public abstract void Draw(Rect area);

        /// <summary>True once after the phone's data changed (or after <see cref="Refresh"/>): make the cached texts again.</summary>
        protected bool Changed()
        {
            if (seen == PhoneClient.Version)
            {
                return false;
            }
            seen = PhoneClient.Version;
            return true;
        }

        protected void Refresh()
        {
            seen = -1;
        }

        /// <summary>A list row: a title, a small line under it and a small text at the right.</summary>
        protected bool ListRow(Rect row, string title, string under, string right, Color titleColour)
        {
            Ui.Card(row, Theme.card);
            float side = string.IsNullOrEmpty(right) ? 0f : 96f;
            if (string.IsNullOrEmpty(under))
            {
                Ui.Label(new Rect(row.x + 12f, row.y, row.width - 24f - side, row.height), title, Theme.label, titleColour);
            }
            else
            {
                Ui.Label(new Rect(row.x + 12f, row.y + 7f, row.width - 24f - side, 22f), title, Theme.label, titleColour);
                Ui.Label(new Rect(row.x + 12f, row.y + 29f, row.width - 24f, 18f), under, Theme.small);
            }
            Ui.Label(new Rect(row.xMax - side - 10f, row.y + 7f, side, 22f), right, Theme.smallRight);
            return Ui.Hit(row);
        }
    }
}
