using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>A page of the server on the phone: work, fines, the first hour, and the police tablet.</summary>
    public sealed class LifePhonePage : PhonePage
    {
        private readonly MenuPageView view;

        public LifePhonePage(string key, string name)
        {
            view = new MenuPageView(key, name, "life_phone", 46f);
        }

        public override string Title => view.Title;

        public override void Opened()
        {
            view.Begin();
        }

        public override void Closed()
        {
            view.End();
        }

        public override bool Back()
        {
            return view.Back();
        }

        public override void Draw(Rect area)
        {
            view.Draw(Ui, area);
        }
    }
}
