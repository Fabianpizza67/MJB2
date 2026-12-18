using CityGame.Phones;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// One app on the centre screen. It is drawn on the dashboard and, while the player uses the screen, a second time large in front of
    /// them, so it must not keep anything that depends on where it is drawn. Texts are cached; drawing makes no garbage.
    /// </summary>
    public abstract class CarPage
    {
        protected const float Pad = 8f;
        protected const float Row = 34f;
        protected const float Gap = 5f;

        private int seen = -1;

        protected CarScreen Screen { get; private set; }

        public abstract string Title { get; }

        public void Attach(CarScreen screen)
        {
            Screen = screen;
        }

        public virtual void Opened()
        {
            seen = -1;
        }

        /// <summary>One step back inside the app; false when it is at its first view.</summary>
        public virtual bool Back()
        {
            return false;
        }

        public abstract void Draw(PhoneUi ui, Rect area);

        /// <summary>True once after the phone's data changed.</summary>
        protected bool PhoneChanged()
        {
            if (seen == PhoneClient.Version)
            {
                return false;
            }
            seen = PhoneClient.Version;
            return true;
        }

        /// <summary>A list row with a title and a small text at the right.</summary>
        protected static bool ListRow(PhoneUi ui, Rect row, string title, string right, float rightWidth = 110f)
        {
            ui.Card(row, ui.Theme.card, 7f);
            ui.Label(new Rect(row.x + 10f, row.y, row.width - rightWidth - 20f, row.height), title, ui.Theme.label);
            ui.Label(new Rect(row.xMax - rightWidth - 8f, row.y, rightWidth, row.height), right, ui.Theme.smallRight);
            return ui.Hit(row, 7f);
        }
    }
}
