using System.Collections.Generic;
using CityGame.Core;
using CityGame.World;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// Draws the phone at the right edge of the screen: always the same shape, its size follows the screen height and the UI size setting,
    /// so it looks the same on 16:9 and ultrawide. The component is switched off while the phone is closed. Opening, keys and focus are
    /// in PhoneController; the apps are PhonePages, listed in <see cref="MakePages"/>.
    /// </summary>
    public sealed class PhoneWindow : MonoBehaviour
    {
        public const float Width = 360f;
        public const float Height = 740f;
        public const float Bezel = 11f;
        private const float StatusHeight = 28f;
        private const float TitleHeight = 46f;
        private const float NavHeight = 40f;
        private const float HintHeight = 46f;
        private const float Margin = 14f;
        private const float BaseHeight = 0.72f;
        private const float MostWidth = 0.6f;
        private const float ToastSeconds = 4f;

        private readonly Dictionary<string, PhonePage> pages = new Dictionary<string, PhonePage>();
        private readonly PhonePinPage pinPage = new PhonePinPage();
        private readonly PhoneCallScreen callScreen = new PhoneCallScreen();
        private readonly PhoneKeyboard keyboard = new PhoneKeyboard();

        private PhonePage page;
        private string pageId;
        private float homeScroll;
        private string clock = string.Empty;
        private int clockMinute = -1;
        private string badge = string.Empty;
        private int badgeCount = -1;
        private string toast;
        private float toastUntil;

        public PhoneUi Ui { get; } = new PhoneUi();

        /// <summary>The player may use the phone with the mouse or the controller.</summary>
        public bool Focused { get; set; }

        /// <summary>The line above the phone, set by the controller.</summary>
        public string Hint { get; set; }

        public string OpenApp => pageId;

        private Vector2 corner;
        private float pixels = 1f;

        /// <summary>Where a point of the phone's screen is in the game window, as it was last drawn. For the tests.</summary>
        public Vector2 ToPixels(Vector2 at)
        {
            return corner + (at + new Vector2(Bezel, Bezel)) * pixels;
        }

        private void Awake()
        {
            useGUILayout = false;
            MakePages();
        }

        private void MakePages()
        {
            Add(PhoneApps.Phone, new CallsPage());
            Add(PhoneApps.Messages, new MessagesPage());
            Add(PhoneApps.Contacts, new ContactsPage());
            Add(PhoneApps.Bank, new BankPage());
            Add(PhoneApps.Maps, new MapsPage());
            Add(PhoneApps.Radio, new RadioPage());
            Add(PhoneApps.Notes, new NotesPage());
            Add(PhoneApps.Work, new Life.UI.LifePhonePage("myjobs", "My work"));
            Add(PhoneApps.Fines, new Life.UI.LifePhonePage("fines", "Fines"));
            Add(PhoneApps.Police, new Life.UI.LifePhonePage("tablet", "Police"));
            Add(PhoneApps.Company, new Life.UI.LifePhonePage("company", "Company"));
            Add(PhoneApps.Papers, new Life.UI.LifePhonePage("papers", "Contracts"));
            Add(PhoneApps.Homes, new Life.UI.LifePhonePage("homes", "Homes"));
            Add(PhoneApps.Farm, new Life.UI.LifePhonePage("farm", "Fields"));
            Add(PhoneApps.Freight, new Life.UI.LifePhonePage("freight", "Freight"));
            Add(PhoneApps.CarMarket, new Life.UI.LifePhonePage("carmarket", "Used cars"));
            Add(PhoneApps.Tow, new Life.UI.LifePhonePage("tow", "Tow service"));
            Add(PhoneApps.Rides, new Life.UI.LifePhonePage("rides", "Rides"));
            Add(PhoneApps.Emergency, new Life.UI.LifePhonePage("emergency", "112"));
            Add(PhoneApps.Pictures, new Life.UI.LifePhonePage("pictures", "Pictures"));
            Add(PhoneApps.Television, new Life.UI.LifePhonePage("tvapp", "My channels"));
            Add(PhoneApps.Designs, new Life.UI.LifePhonePage("designs", "Clothes designer"));
            Add(PhoneApps.Races, new Life.UI.LifePhonePage("races", "Races"));
            Add(PhoneApps.Welcome, new Life.UI.LifePhonePage("welcome", "Help"));
            Add(PhoneApps.Store, new StorePage());
            Add(PhoneApps.Settings, new SettingsPage());
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                if (PhoneApps.All[i].needsCar)
                {
                    Add(PhoneApps.All[i].id, new BrandPage(PhoneApps.All[i]));
                }
            }
            pinPage.Attach(this);
        }

        private void Add(string app, PhonePage made)
        {
            made.Attach(this);
            pages.Add(app, made);
        }

        private void OnDisable()
        {
            page?.Closed();
        }

        private void OnEnable()
        {
            page?.Opened();
        }

        // ---------------------------------------------------------------- moving between apps

        /// <summary>Opens an app and returns its page, or null when it is not installed.</summary>
        public PhonePage Open(string app)
        {
            if (!pages.ContainsKey(app) || !PhoneClient.Installed.Contains(app))
            {
                Toast(PhoneApps.Find(app)?.name + " is not installed. Get it in the App store.");
                return null;
            }
            return OpenAnyway(app);
        }

        /// <summary>Opens a page that also works without its app: help is never something to install first.</summary>
        internal PhonePage OpenAnyway(string app)
        {
            PhonePage next = pages[app];
            if (page != next)
            {
                page?.Closed();
                page = next;
                pageId = app;
            }
            page.Opened();
            return page;
        }

        public void Home()
        {
            page?.Closed();
            page = null;
            pageId = null;
        }

        /// <summary>One step back. False when there was nothing to go back from.</summary>
        public bool Back()
        {
            if (Ui.Editing)
            {
                Ui.EditDone();
                return true;
            }
            if (PhoneClient.Phase == CallPhase.Ended)
            {
                PhoneClient.DismissCall();
                return true;
            }
            if (page == null)
            {
                return false;
            }
            if (!page.Back())
            {
                Home();
            }
            return true;
        }

        public void Toast(string text)
        {
            toast = text;
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        /// <summary>The server answered: the open app may show it itself.</summary>
        public void Answered(PhoneResultView result)
        {
            bool shown = PhoneClient.Me != null && PhoneClient.Me.needPin ? pinPage.Answered(result) : page != null && page.Answered(result);
            if (!shown && !string.IsNullOrEmpty(result.text))
            {
                Toast(result.text);
            }
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>Where the phone is on a screen, in pixels, and how big one phone unit is.</summary>
        public static Rect Place(float screenWidth, float screenHeight, float uiScale, out float unit)
        {
            unit = screenHeight * BaseHeight / Height * uiScale;
            unit = Mathf.Min(unit, screenHeight / (Height + HintHeight + 2f * Margin), screenWidth * MostWidth / Width);
            return new Rect(screenWidth - (Width + Margin) * unit, screenHeight - (Height + Margin) * unit, Width * unit, Height * unit);
        }

        private void OnGUI()
        {
            Rect place = Place(Screen.width, Screen.height, UiPrefs.Scale, out float unit);
            corner = place.position;
            pixels = unit;
            Matrix4x4 previous = GUI.matrix;
            GUI.depth = -10;
            GUI.matrix = Matrix4x4.TRS(new Vector3(place.x, place.y, 0f), Quaternion.identity, new Vector3(unit, unit, 1f));

            Rect screen = new Rect(0f, 0f, Width - 2f * Bezel, Height - 2f * Bezel);
            PhoneTheme theme = PhoneTheme.Current;
            UiTheme.Begin();
            GUI.skin.settings.cursorColor = theme.text;
            // The case and the line above it only need to be drawn. Begin reads the mouse and may run only once per event: a second one would
            // find the button already let go, and no click would ever count.
            Ui.Fill(new Rect(0f, 0f, Width, Height), theme.body, 38f);
            DrawHint(theme);
            GUI.BeginGroup(new Rect(Bezel, Bezel, screen.width, screen.height));
            Ui.Begin(screen, Focused);
            Ui.Fill(screen, theme.page, 28f);
            DrawStatus(screen, theme);
            Rect body = new Rect(0f, StatusHeight, screen.width, screen.height - StatusHeight - NavHeight);
            DrawBody(body, theme);
            DrawNav(new Rect(0f, screen.height - NavHeight, screen.width, NavHeight), theme);
            if (PhoneClient.Phase != CallPhase.None)
            {
                Ui.BeginModal();
                callScreen.Draw(this, new Rect(0f, StatusHeight, screen.width, screen.height - StatusHeight));
            }
            else if (Ui.Editing)
            {
                Ui.BeginModal();
                keyboard.Draw(Ui, body);
            }
            DrawToast(body, theme);
            Ui.End();
            GUI.EndGroup();
            GUI.matrix = previous;
        }

        private void DrawHint(PhoneTheme theme)
        {
            Rect pill = new Rect(0f, -HintHeight + 4f, Width, HintHeight - 10f);
            Ui.Fill(pill, Focused ? theme.accent : theme.note, 12f);
            Ui.Label(pill, Hint, theme.smallCentre, Focused ? theme.onAccent : theme.onNote);
        }

        private void DrawStatus(Rect screen, PhoneTheme theme)
        {
            DayNightCycle day = DayNightCycle.Instance;
            int minute = day != null ? Mathf.FloorToInt(day.ClockHours * 60f) : -1;
            if (minute != clockMinute)
            {
                clockMinute = minute;
                clock = minute < 0 ? "--:--" : WorldControlRules.FormatTime(minute / 60f);
            }
            Ui.Label(new Rect(22f, 4f, 80f, 22f), clock, theme.small, theme.text);
            if (PhoneClient.Me != null && PhoneClient.Me.silent)
            {
                Ui.Picture(new Rect(screen.width - 40f, 7f, 17f, 17f), PhoneIcons.Get("silent"), theme.text);
            }
        }

        private void DrawBody(Rect body, PhoneTheme theme)
        {
            PhoneMeView me = PhoneClient.Me;
            if (me == null)
            {
                Ui.Label(body, "No connection yet...", theme.centre);
                return;
            }
            if (me.locked)
            {
                Ui.Picture(new Rect(body.center.x - 32f, body.center.y - 90f, 64f, 64f), PhoneIcons.Get("lock"), theme.text);
                Ui.Label(new Rect(24f, body.center.y - 10f, body.width - 48f, 60f), "This phone is locked.", theme.centre);
                return;
            }
            if (me.needPin)
            {
                pinPage.Draw(body);
                return;
            }
            if (page == null)
            {
                DrawHome(body, theme);
                return;
            }
            PhonePage shown = page;
            Ui.Label(new Rect(16f, body.y, body.width - 32f, TitleHeight), shown.Title, theme.title);
            shown.Draw(new Rect(0f, body.y + TitleHeight, body.width, body.height - TitleHeight));
        }

        private void DrawHome(Rect body, PhoneTheme theme)
        {
            const int columns = 4;
            const float icon = 58f;
            const float cellHeight = 92f;
            float cell = (body.width - 20f) / columns;
            int index = 0;
            homeScroll = Ui.BeginList(new Rect(10f, body.y + 14f, body.width - 20f, body.height - 14f), homeScroll,
                Mathf.CeilToInt(PhoneClient.Installed.Count / (float)columns) * cellHeight);
            string open = null;
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                PhoneAppInfo app = PhoneApps.All[i];
                if (!PhoneClient.Installed.Contains(app.id))
                {
                    continue;
                }
                Rect tile = new Rect((index % columns + 0.5f) * cell - icon * 0.5f, index / columns * cellHeight + 4f, icon, icon);
                index++;
                if (Ui.IconButton(tile, app.icon, theme.contrast ? Color.black : PhoneTheme.Rgb(app.colour), Color.white, 15f))
                {
                    open = app.id;
                }
                Ui.Label(new Rect(tile.center.x - cell * 0.5f, tile.yMax + 2f, cell, 18f), app.name, theme.smallCentre, theme.text);
                if (app.id == PhoneApps.Messages && PhoneClient.Unread > 0)
                {
                    DrawBadge(new Rect(tile.xMax - 14f, tile.y - 5f, 22f, 22f), theme);
                }
            }
            Ui.EndList();
            if (open != null)
            {
                Open(open);
            }
        }

        private void DrawBadge(Rect at, PhoneTheme theme)
        {
            if (badgeCount != PhoneClient.Unread)
            {
                badgeCount = PhoneClient.Unread;
                badge = badgeCount > 99 ? "99" : badgeCount.ToString();
            }
            Ui.Fill(at, theme.bad, 11f);
            Ui.Label(at, badge, theme.smallCentre, theme.contrast ? Color.black : Color.white);
        }

        private void DrawNav(Rect nav, PhoneTheme theme)
        {
            if (page != null && Ui.IconButton(new Rect(14f, nav.y + 2f, 44f, 34f), "back", theme.page, theme.text, 8f))
            {
                Back();
            }
            Rect home = new Rect(nav.center.x - 60f, nav.y + 4f, 120f, 30f);
            Ui.Fill(new Rect(home.center.x - 50f, home.center.y - 3f, 100f, 6f), theme.text, 3f);
            if (page != null && Ui.Hit(home, 12f))
            {
                Home();
            }
        }

        private void DrawToast(Rect body, PhoneTheme theme)
        {
            if (toast == null)
            {
                return;
            }
            if (Time.unscaledTime > toastUntil)
            {
                toast = null;
                return;
            }
            Rect box = new Rect(14f, body.yMax - 66f, body.width - 28f, 58f);
            Ui.Fill(box, theme.note, 12f);
            Ui.Label(new Rect(box.x + 10f, box.y, box.width - 20f, box.height), toast, theme.centre, theme.onNote);
        }
    }
}
