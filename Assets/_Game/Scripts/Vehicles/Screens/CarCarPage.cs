using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// The car itself: everything the brand's phone app can do, the ambient light and the materials (for the owner), windows, the own seat
    /// and the keys. The server checks every request again; the page only offers what the car has.
    /// </summary>
    public sealed class CarCarPage : CarPage
    {
        private enum View
        {
            Main,
            Interior,
            Seat,
            Windows,
            Keys
        }

        private const float SeatStep = 0.01f;
        private static readonly string[] WindowNames = { "Front left window", "Front right window", "Rear left window", "Rear right window" };
        private static readonly InteriorPart[] Materials = { InteriorPart.Seat, InteriorPart.SeatColour, InteriorPart.Trim, InteriorPart.DashColour };

        private readonly NumberText forward = new NumberText("Forward  ", " cm");
        private readonly NumberText up = new NumberText("Height  ", " cm");
        private readonly NumberText boot = new NumberText("", " litres");
        private readonly NumberText tyres = new NumberText("", " % left");
        private View view;
        private float scroll;

        public override string Title => view == View.Interior ? "Interior" : view == View.Seat ? "My seat" : view == View.Windows ? "Windows" : view == View.Keys ? "Car keys and buttons" : "Car";

        public override void Opened()
        {
            base.Opened();
            Open(View.Main);
        }

        /// <summary>The Settings app leads here too.</summary>
        public void OpenInterior()
        {
            Open(View.Interior);
        }

        private void Open(View wanted)
        {
            view = wanted;
            scroll = 0f;
        }

        public override bool Back()
        {
            if (view == View.Main)
            {
                return false;
            }
            Open(View.Main);
            return true;
        }

        public override void Draw(PhoneUi ui, Rect area)
        {
            VehicleNet car = Screen.Car;
            if (car == null || !car.IsSpawned)
            {
                return;
            }
            float width = area.width - 2f * Pad - 6f;
            int rows = Rows(car);
            scroll = ui.BeginList(new Rect(area.x, area.y, area.width, area.height - 4f), scroll, rows * (Row + Gap) + 24f);
            switch (view)
            {
                case View.Interior: DrawInterior(ui, car, width); break;
                case View.Seat: DrawSeat(ui, car, width); break;
                case View.Windows: DrawWindows(ui, car, width); break;
                case View.Keys: DrawKeys(ui, width); break;
                default: DrawMain(ui, car, width); break;
            }
            ui.EndList();
        }

        private int Rows(VehicleNet car)
        {
            switch (view)
            {
                case View.Interior: return CarInteriorRules.Parts;
                case View.Seat: return 3;
                case View.Windows: return WindowNames.Length;
                case View.Keys: return CarKeyList.Count + 1;
                default: return 14;
            }
        }

        private static Rect Line(int row, float width)
        {
            return new Rect(Pad, row * (Row + Gap), width, Row);
        }

        private static bool IsOwner(VehicleNet car)
        {
            return car.Cabin.OwnerIn(car.Seats.SeatOf(car.NetworkManager.LocalClientId));
        }

        private void DrawMain(PhoneUi ui, VehicleNet car, float width)
        {
            VehicleCabin cabin = car.Cabin;
            bool owner = IsOwner(car);
            bool app = VehicleEquipment.HasApp(car.Model);
            int row = 0;
            if (ListRow(ui, Line(row++, width), "Doors", car.Locked ? "Locked" : "Unlocked"))
            {
                // The server checks the key and answers with a message.
                car.RequestToggleLock();
            }
            if (app && owner)
            {
                if (ui.Toggle(Line(row++, width), "Auto-unlock", cabin.AutoUnlock))
                {
                    car.RequestCabin(CabinAction.AutoUnlock, cabin.AutoUnlock ? 0 : 1);
                }
                if (ui.Toggle(Line(row++, width), "Pre-heat", cabin.Heating))
                {
                    car.RequestCabin(CabinAction.Heating, cabin.Heating ? 0 : 1);
                }
                if (ListRow(ui, Line(row++, width), "Find my car", "Flash and honk"))
                {
                    car.RequestCabin(CabinAction.Find);
                }
            }
            if (car.Model.aids_switch && car.IsLocalDriver)
            {
                if (ui.Toggle(Line(row++, width), "ABS and traction control", !car.AidsOff))
                {
                    car.SwitchAids();
                }
            }
            else
            {
                ListRow(ui, Line(row++, width), "Driving aids", car.Model.abs && car.Model.traction_control ? "ABS, traction control" : car.Model.abs ? "ABS" : "None");
            }
            ListRow(ui, Line(row++, width), car.Status.TyresWorn ? "Tyres: a garage fits new ones" : "Tyres", tyres.Of(car.Status.TyresLeft));
            CabinLevel level = car.InteriorLevel;
            ListRow(ui, Line(row++, width), "Tracker", level == CabinLevel.Cheap ? "None" : "Working");
            ListRow(ui, Line(row++, width), "Boot", boot.Of(VehicleBoot.Litres(car.Model)));
            if (owner && level != CabinLevel.Cheap)
            {
                DrawAmbient(ui, car, Line(row++, width));
            }
            if (owner && ListRow(ui, Line(row++, width), "Interior materials", "Change"))
            {
                Open(View.Interior);
            }
            if (ListRow(ui, Line(row++, width), "Windows", cabin.windows == 0 ? "Closed" : "Open"))
            {
                Open(View.Windows);
            }
            if (ListRow(ui, Line(row++, width), "My seat", "Adjust"))
            {
                Open(View.Seat);
            }
            if (ListRow(ui, Line(row, width), "Keys and buttons", "Show"))
            {
                Open(View.Keys);
            }
        }

        private static void DrawAmbient(PhoneUi ui, VehicleNet car, Rect row)
        {
            bool on = car.Interior.ambientOn != 0;
            if (ui.Toggle(row, "Ambient light", on))
            {
                car.RequestInterior(InteriorPart.AmbientOn, on ? 0 : 1);
            }
        }

        private void DrawInterior(PhoneUi ui, VehicleNet car, float width)
        {
            CabinLevel level = car.InteriorLevel;
            if (!IsOwner(car))
            {
                ui.Label(Line(0, width), "Only the owner can change the interior.", ui.Theme.label);
                return;
            }
            int row = 0;
            for (int i = 0; i < Materials.Length; i++)
            {
                row += DrawChoice(ui, car, level, Materials[i], Line(row, width)) ? 1 : 0;
            }
            if (level == CabinLevel.Cheap)
            {
                ui.Label(Line(row, width), "This car only comes in fabric and plain plastic.", ui.Theme.small);
                return;
            }
            DrawAmbient(ui, car, Line(row++, width));
            row += DrawChoice(ui, car, level, InteriorPart.AmbientColour, Line(row, width)) ? 1 : 0;
            DrawChoice(ui, car, level, InteriorPart.AmbientBrightness, Line(row, width));
        }

        /// <summary>One thing with a button to either side of its value. False when this car has no choice for it.</summary>
        private static bool DrawChoice(PhoneUi ui, VehicleNet car, CabinLevel level, InteriorPart part, Rect row)
        {
            int choices = CarInteriorRules.Choices(level, part);
            if (choices < 2)
            {
                return false;
            }
            int now = CarInteriorRules.Get(car.Interior, part);
            ui.Card(row, ui.Theme.card, 7f);
            ui.Label(new Rect(row.x + 10f, row.y, 150f, row.height), CarInteriorRules.PartNames[(int)part], ui.Theme.label);
            float right = Mathf.Min(220f, row.width - 160f);
            Rect box = new Rect(row.xMax - right, row.y + 3f, right - 4f, row.height - 6f);
            int step = 0;
            if (ui.IconButton(new Rect(box.x, box.y, 34f, box.height), "back", ui.Theme.page, ui.Theme.text, 6f))
            {
                step = -1;
            }
            string value = part == InteriorPart.AmbientBrightness ? Percent[Mathf.Clamp(now, 0, Percent.Length - 1)] : CarInteriorRules.ValueName(part, now);
            ui.Label(new Rect(box.x + 36f, box.y, box.width - 72f, box.height), value, ui.Theme.centre, ui.Theme.text);
            if (ui.Button(new Rect(box.xMax - 34f, box.y, 34f, box.height), ">", ui.Theme.page, ui.Theme.text))
            {
                step = 1;
            }
            if (step != 0)
            {
                car.RequestInterior(part, (now + step + choices) % choices);
            }
            return true;
        }

        private static readonly string[] Percent = { "0 %", "10 %", "20 %", "30 %", "40 %", "50 %", "60 %", "70 %", "80 %", "90 %", "100 %" };

        private void DrawSeat(PhoneUi ui, VehicleNet car, float width)
        {
            string model = car.Model.id;
            Vector2 seat = VehicleClientSettings.SeatOf(model);
            float z = Step(ui, Line(0, width), forward.Of(Mathf.RoundToInt(seat.x * 100f)));
            float y = Step(ui, Line(1, width), up.Of(Mathf.RoundToInt(seat.y * 100f)));
            if (ui.Button(Line(2, width), "Back to the middle", ui.Theme.card, ui.Theme.text))
            {
                VehicleClientSettings.SetSeat(model, Vector2.zero);
            }
            else if (z != 0f || y != 0f)
            {
                VehicleClientSettings.SetSeat(model, seat + new Vector2(z, y));
            }
        }

        private static float Step(PhoneUi ui, Rect row, string text)
        {
            ui.Card(row, ui.Theme.card, 7f);
            ui.Label(new Rect(row.x + 10f, row.y, row.width - 110f, row.height), text, ui.Theme.label);
            float by = 0f;
            if (ui.Button(new Rect(row.xMax - 92f, row.y + 3f, 42f, row.height - 6f), "-", ui.Theme.page, ui.Theme.text))
            {
                by = -SeatStep;
            }
            if (ui.Button(new Rect(row.xMax - 46f, row.y + 3f, 42f, row.height - 6f), "+", ui.Theme.page, ui.Theme.text))
            {
                by = SeatStep;
            }
            return by;
        }

        private static void DrawWindows(PhoneUi ui, VehicleNet car, float width)
        {
            int seat = car.Seats.SeatOf(car.NetworkManager.LocalClientId);
            int windows = car.Visual != null && car.Visual.Cabin != null ? car.Visual.Cabin.Windows : 0;
            int row = 0;
            for (int i = 0; i < windows; i++)
            {
                if (CabinRules.CanUseWindow(i, seat, windows) && ui.Toggle(Line(row++, width), WindowNames[i], car.Cabin.WindowOpen(i)))
                {
                    car.RequestCabin(CabinAction.Window, i);
                }
            }
        }

        private static void DrawKeys(PhoneUi ui, float width)
        {
            for (int i = 0; i < CarKeyList.Count; i++)
            {
                if (ui.Near(i * (Row + Gap), Row))
                {
                    ListRow(ui, Line(i, width), CarKeyList.Names[i], CarKeyList.Key(i), 150f);
                }
            }
            if (ui.Button(Line(CarKeyList.Count, width), "Change keys...", true))
            {
                VehicleControlsWindow.Open();
            }
        }
    }
}
