using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.World;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// What the centre screen shows: a status bar with the clock, the home screen with tiles, the apps and a call over everything.
    /// Cheap cars only have <see cref="CarSmallPage"/>. Works in its own units; <see cref="SizeOf"/> says how many there are.
    /// </summary>
    public sealed class CarScreen
    {
        public const float BarHeight = 24f;
        private const float HeadHeight = 30f;
        private const float EndedSeconds = 4f;
        private static readonly string[] TileIcons = { "maps", "radio", "phone", "settings", "car", "badge" };
        private static readonly int[] TileColours = { 0x3B8F6B, 0xB5472F, 0x2E9E4F, 0x5A626B, 0x2F6FB0, 0x1D3F8F };

        private readonly CarPage[] pages;
        private readonly CarSmallPage small = new CarSmallPage();
        private readonly CarCallView call = new CarCallView();
        private readonly PhoneKeyboard keyboard = new PhoneKeyboard();
        private readonly NumberText speedText = new NumberText("", " km/h");
        private readonly NumberText limitText = new NumberText();
        private int open = -1;
        private int clockMinute = -2;
        private string clock = "--:--";

        public CarScreen()
        {
            Navigator = new RouteNavigator(RoadGraph.City);
            pages = new CarPage[] { new CarNavigationPage(), new CarRadioPage(), new CarPhonePage(), new CarSettingsPage(), new CarCarPage(), new CarPolicePage() };
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Attach(this);
            }
            small.Attach(this);
        }

        public RouteNavigator Navigator { get; }

        /// <summary>The map of the driver display.</summary>
        public CityMapView DialMap { get; } = new CityMapView(1.3f);

        /// <summary>Keeps the screen the same as the car's; every choice of a route goes through it.</summary>
        public CarScreenSync Sync { get; } = new CarScreenSync();

        /// <summary>Cheap cars have no map to follow.</summary>
        public bool HasNavigation => Kind >= VehicleScreen.Centre;

        /// <summary>The player here starts a route (from the car's screen, or sent by the phone).</summary>
        public void Go(Vector2 to, string name)
        {
            // The network keeps at most this many letters.
            Sync.Choose(new CarGoal(to, name.Length > CarScreenShare.MaxNameLength ? name.Substring(0, CarScreenShare.MaxNameLength) : name));
        }

        public void StopRoute()
        {
            Sync.Choose(default);
        }
        public VehicleNet Car { get; private set; }
        public VehicleScreen Kind { get; private set; }

        /// <summary>The app that is open, or null on the home screen.</summary>
        public CarTile? Open => open < 0 ? (CarTile?)null : (CarTile)open;

        public CarNavigationPage Navigation => (CarNavigationPage)pages[(int)CarTile.Navigation];

        public string Clock => clock;

        /// <summary>The phone of the player in this seat is connected to the car.</summary>
        /// <summary>The phone is linked to the driver's seat: the driver's own phone, and nobody else's, ever shows on the screen.</summary>
        public static bool PhoneLinked => PhoneClient.Me != null && !PhoneClient.Me.locked && CarScreenController.Instance != null && CarScreenController.Instance.Seat == 0;

        public static Vector2 SizeOf(VehicleScreen kind)
        {
            return kind == VehicleScreen.Wide ? new Vector2(768f, 288f) : kind == VehicleScreen.Big ? new Vector2(560f, 280f) : kind == VehicleScreen.Small ? new Vector2(250f, 150f) : new Vector2(420f, 260f);
        }

        public void Use(VehicleNet car)
        {
            Car = car;
            Kind = car != null ? car.Model.Screen : VehicleScreen.None;
            open = -1;
        }

        public void Show(CarTile tile)
        {
            open = (int)tile;
            pages[open].Opened();
        }

        public void ShowInterior()
        {
            Show(CarTile.Car);
            ((CarCarPage)pages[(int)CarTile.Car]).OpenInterior();
        }

        public void Home()
        {
            open = -1;
        }

        /// <summary>One step back; false on the home screen.</summary>
        public bool Back(PhoneUi ui)
        {
            if (ui.Editing)
            {
                ui.EditDone();
                return true;
            }
            if (PhoneClient.Phase == CallPhase.Ended)
            {
                PhoneClient.DismissCall();
                return true;
            }
            if (open < 0)
            {
                return false;
            }
            if (!pages[open].Back())
            {
                Home();
            }
            return true;
        }

        /// <summary>Outside of OnGUI, a few times per second.</summary>
        public void Tick()
        {
            DayNightCycle day = DayNightCycle.Instance;
            int minute = day != null ? Mathf.FloorToInt(day.ClockHours * 60f) : -1;
            if (minute != clockMinute)
            {
                clockMinute = minute;
                clock = minute < 0 ? "--:--" : WorldControlRules.FormatTime(minute / 60f);
            }
            if (PhoneClient.Phase == CallPhase.Ended && Time.unscaledTime - PhoneClient.CallSince > EndedSeconds)
            {
                PhoneClient.DismissCall();
            }
        }

        public void Draw(PhoneUi ui)
        {
            Vector2 size = SizeOf(Kind);
            Rect whole = new Rect(0f, 0f, size.x, size.y);
            PhoneTheme theme = ui.Theme;
            ui.Fill(whole, theme.page, 0f);
            if (Kind == VehicleScreen.Small)
            {
                small.Draw(ui, whole);
                return;
            }
            DrawBar(ui, size.x);
            Rect body = new Rect(0f, BarHeight, size.x, size.y - BarHeight);
            if (open < 0)
            {
                DrawHome(ui, body);
            }
            else
            {
                CarPage page = pages[open];
                if (ui.IconButton(new Rect(6f, body.y + 2f, 46f, 26f), "back", theme.card, theme.text, 7f))
                {
                    Back(ui);
                }
                if (ui.IconButton(new Rect(56f, body.y + 2f, 40f, 26f), "home", theme.card, theme.text, 7f))
                {
                    Home();
                }
                ui.Label(new Rect(106f, body.y, size.x - 110f, HeadHeight), page.Title, theme.title);
                page.Draw(ui, new Rect(0f, body.y + HeadHeight + 2f, size.x, body.height - HeadHeight - 2f));
            }
            if (PhoneLinked && PhoneClient.Phase != CallPhase.None)
            {
                ui.BeginModal();
                call.Draw(ui, body);
            }
            else if (ui.Editing)
            {
                ui.BeginModal();
                keyboard.Draw(ui, body);
            }
        }

        private void DrawBar(PhoneUi ui, float width)
        {
            PhoneTheme theme = ui.Theme;
            ui.Fill(new Rect(0f, 0f, width, BarHeight), theme.body, 0f);
            ui.Label(new Rect(10f, 0f, 60f, BarHeight), clock, theme.label, theme.onBody);
            int kmh = Car != null ? Mathf.RoundToInt(Car.Shown.speed * 3.6f) : 0;
            ui.Label(new Rect(width * 0.5f - 60f, 0f, 120f, BarHeight), speedText.Of(Mathf.Abs(kmh)), theme.centre, theme.onBody);
            Vector3 at = Car != null ? Car.Shown.position : Vector3.zero;
            int limit = SpeedZones.City.LimitAt(at.x, at.z);
            CarStyles.Limit(ui, new Vector2(width * 0.5f + 62f, BarHeight * 0.5f), 11.5f, limit, limitText, Mathf.Abs(kmh) > limit + 3);
            if (PhoneLinked)
            {
                ui.Picture(new Rect(width - 28f, 3f, 18f, 18f), PhoneIcons.Get("phone"), theme.good);
            }
        }

        private void DrawHome(PhoneUi ui, Rect body)
        {
            bool big = Kind >= VehicleScreen.Big;
            bool police = Car != null && Car.Model.id == Life.LifeWorld.PoliceModel;
            int shown = police ? 1 : 0;
            for (int i = 0; i < CarScreenPrefs.Order.Count; i++)
            {
                shown += CarScreenPrefs.IsHidden(CarScreenPrefs.Order[i]) ? 0 : 1;
            }
            Rect tiles = new Rect(body.x + 8f, body.y + 8f, (big ? body.width * 0.52f : body.width) - 16f, body.height - 16f);
            // Two columns next to the map; a screen of its own has room for three.
            int columns = shown <= 1 ? 1 : shown > 4 && !big ? 3 : 2;
            int rows = (shown + columns - 1) / columns;
            float w = (tiles.width - (columns - 1) * 8f) / columns;
            float h = (tiles.height - (rows - 1) * 8f) / rows;
            int at = 0;
            int wanted = -1;
            for (int i = police ? -1 : 0; i < CarScreenPrefs.Order.Count; i++)
            {
                CarTile tile = i < 0 ? CarTile.Police : CarScreenPrefs.Order[i];
                if (i >= 0 && CarScreenPrefs.IsHidden(tile))
                {
                    continue;
                }
                Rect r = new Rect(tiles.x + at % columns * (w + 8f), tiles.y + at / columns * (h + 8f), w, h);
                at++;
                ui.Card(r, ui.Theme.contrast ? Color.black : PhoneTheme.Rgb(TileColours[(int)tile]), 12f);
                ui.Picture(new Rect(r.center.x - 23f, r.center.y - 32f, 46f, 46f), PhoneIcons.Get(TileIcons[(int)tile]), Color.white);
                ui.Label(new Rect(r.x, r.center.y + 16f, r.width, 22f), tile == CarTile.Police ? "Police" : CarScreenPrefs.Names[(int)tile], ui.Theme.centre, Color.white);
                if (tile == CarTile.Phone && PhoneLinked && PhoneClient.Unread > 0)
                {
                    ui.Fill(new Rect(r.center.x + 18f, r.center.y - 38f, 16f, 16f), ui.Theme.bad, 8f);
                }
                if (ui.Hit(r, 12f))
                {
                    wanted = (int)tile;
                }
            }
            if (big)
            {
                // The larger screen has room for the map next to the tiles.
                Navigation.DrawPreview(ui, new Rect(body.width * 0.52f, body.y + 8f, body.width * 0.48f - 8f, body.height - 16f));
            }
            if (wanted >= 0)
            {
                Show((CarTile)wanted);
            }
        }
    }
}
