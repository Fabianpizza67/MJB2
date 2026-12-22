using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>The plain small screen of a cheap car: the clock, the speed and the radio. Nothing else.</summary>
    public sealed class CarSmallPage : CarPage
    {
        private readonly NumberText speed = new NumberText("", " km/h");
        private readonly NumberText volume = new NumberText("Volume ", " %");

        public override string Title => "Radio";

        public override void Draw(PhoneUi ui, Rect area)
        {
            VehicleNet car = Screen.Car;
            int kmh = car != null ? Mathf.RoundToInt(Mathf.Abs(car.Shown.speed) * 3.6f) : 0;
            ui.Label(new Rect(10f, 4f, 80f, 28f), Screen.Clock, ui.Theme.title);
            ui.Label(new Rect(area.width - 130f, 4f, 120f, 28f), speed.Of(kmh), ui.Theme.smallRight, ui.Theme.text);
            ui.Label(new Rect(8f, 34f, area.width - 76f, 26f), CarRadioPage.Status(), ui.Theme.centre);
            bool stays = car != null && car.Cabin.Accessory;
            if (ui.Button(new Rect(area.width - 64f, 34f, 56f, 26f), "Stay on", stays ? ui.Theme.accent : ui.Theme.card, stays ? ui.Theme.onAccent : ui.Theme.text) && car != null)
            {
                car.RequestCabin(CabinAction.Accessory, 2);
            }
            float third = (area.width - 16f - 10f) / 3f;
            if (ui.IconButton(new Rect(8f, 64f, third, 36f), "previous", ui.Theme.card, ui.Theme.text, 8f))
            {
                CarRadioPage.Step(-1);
            }
            if (ui.IconButton(new Rect(8f + third + 5f, 64f, third, 36f), "stop", ui.Theme.card, ui.Theme.text, 8f))
            {
                Phones.UI.PhoneRadio.Stop();
            }
            if (ui.IconButton(new Rect(8f + 2f * (third + 5f), 64f, third, 36f), "next", ui.Theme.card, ui.Theme.text, 8f))
            {
                CarRadioPage.Step(1);
            }
            CarRadioPage.DrawVolume(ui, new Rect(8f, 108f, area.width - 16f, 34f), volume);
        }
    }
}
