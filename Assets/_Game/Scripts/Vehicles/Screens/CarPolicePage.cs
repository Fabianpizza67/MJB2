using CityGame.Life.UI;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>The tablet of the police on the screen of a police car: plates, people, wanted and the last reports. The server only shows it to officers at work.</summary>
    public sealed class CarPolicePage : CarPage
    {
        private readonly MenuPageView view = new MenuPageView("tablet", "Police", "car_police", 34f);

        public override string Title => view.Title;

        public override void Opened()
        {
            base.Opened();
            view.Begin();
        }

        public override bool Back()
        {
            return view.Back();
        }

        public override void Draw(PhoneUi ui, Rect area)
        {
            view.Draw(ui, area);
        }
    }
}
