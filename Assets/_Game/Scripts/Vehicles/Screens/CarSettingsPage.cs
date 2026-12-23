using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>Screen brightness, the order of the tiles, and the car itself: lights, hazard lights and the lock.</summary>
    public sealed class CarSettingsPage : CarPage
    {
        private const float BrightnessStep = 0.1f;
        private static readonly string[] LightNames = { "Off", "Dipped", "High beam", "Automatic" };

        private readonly NumberText brightness = new NumberText("Brightness ", " %");
        private float scroll;

        public override string Title => "Settings";

        public override void Draw(PhoneUi ui, Rect area)
        {
            VehicleNet car = Screen.Car;
            if (car == null)
            {
                return;
            }
            float width = area.width - 2f * Pad - 6f;
            bool owner = car.Cabin.OwnerIn(car.Seats.SeatOf(car.NetworkManager.LocalClientId));
            int rows = 6 + (owner ? 1 : 0) + CarScreenPrefs.Order.Count;
            scroll = ui.BeginList(new Rect(area.x, area.y, area.width, area.height - 4f), scroll, rows * (Row + Gap) + 44f);
            float y = 0f;

            ui.Label(new Rect(Pad, y, width, 20f), car.IsLocalDriver ? "This car" : "This car (only the driver changes the headlights)", ui.Theme.small);
            y += 22f;
            ushort lamps = car.Lamps;
            int lights = VehicleLamps.LightsOf(lamps);
            if (ListRow(ui, new Rect(Pad, y, width, Row), "Lights", LightNames[lights]))
            {
                car.RequestNextLights();
            }
            y += Row + Gap;
            if (ui.Toggle(new Rect(Pad, y, width, Row), "Hazard lights", (lamps & VehicleLamps.Hazards) != 0))
            {
                car.RequestCabin(CabinAction.Hazards);
            }
            y += Row + Gap;
            if (ui.Toggle(new Rect(Pad, y, width, Row), "Screens and radio without the engine", car.Cabin.Accessory))
            {
                car.RequestCabin(CabinAction.Accessory, 2);
            }
            y += Row + Gap;
            if (ListRow(ui, new Rect(Pad, y, width, Row), "Doors", car.Locked ? "Locked" : "Unlocked"))
            {
                // The server checks the key and answers with a message.
                car.RequestToggleLock();
            }
            y += Row + Gap;

            bool toInterior = false;
            if (owner)
            {
                toInterior = ListRow(ui, new Rect(Pad, y, width, Row), "Interior materials and light", "Change");
                y += Row + Gap;
            }

            ui.Label(new Rect(Pad, y, width, 20f), "This screen", ui.Theme.small);
            y += 22f;
            ui.Card(new Rect(Pad, y, width, Row), ui.Theme.card, 7f);
            ui.Label(new Rect(Pad + 10f, y, width - 110f, Row), brightness.Of(Mathf.RoundToInt(CarScreenPrefs.Brightness * 100f)), ui.Theme.label);
            if (ui.Button(new Rect(Pad + width - 92f, y + 3f, 42f, Row - 6f), "-", ui.Theme.page, ui.Theme.text))
            {
                CarScreenPrefs.Brightness -= BrightnessStep;
            }
            if (ui.Button(new Rect(Pad + width - 46f, y + 3f, 42f, Row - 6f), "+", ui.Theme.page, ui.Theme.text))
            {
                CarScreenPrefs.Brightness += BrightnessStep;
            }
            y += Row + Gap;
            if (ui.Toggle(new Rect(Pad, y, width, Row), "Warm style, as on the phone", CarScreenPrefs.Warm))
            {
                CarScreenPrefs.Warm = !CarScreenPrefs.Warm;
            }
            y += Row + Gap;
            int up = -1;
            for (int i = 0; i < CarScreenPrefs.Order.Count; i++, y += Row + Gap)
            {
                CarTile tile = CarScreenPrefs.Order[i];
                ui.Card(new Rect(Pad, y, width, Row), ui.Theme.card, 7f);
                ui.Label(new Rect(Pad + 10f, y, width - 170f, Row), CarScreenPrefs.Names[(int)tile], ui.Theme.label);
                if (i > 0 && ui.Button(new Rect(Pad + width - 152f, y + 3f, 72f, Row - 6f), "Move up", ui.Theme.page, ui.Theme.text))
                {
                    up = i;
                }
                bool hidden = CarScreenPrefs.IsHidden(tile);
                if (tile != CarTile.Settings
                    && ui.Button(new Rect(Pad + width - 76f, y + 3f, 72f, Row - 6f), hidden ? "Show" : "Hide", hidden ? ui.Theme.accent : ui.Theme.page, hidden ? ui.Theme.onAccent : ui.Theme.text))
                {
                    CarScreenPrefs.SetHidden(tile, !hidden);
                }
            }
            ui.EndList();
            CarScreenPrefs.MoveUp(up);
            if (toInterior)
            {
                Screen.ShowInterior();
            }
        }
    }
}
