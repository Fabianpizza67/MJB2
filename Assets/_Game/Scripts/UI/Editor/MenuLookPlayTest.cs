using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Characters.UI;
using CityGame.Core;
using CityGame.Homes.UI;
using CityGame.Life;
using CityGame.Life.UI;
using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Player;
using CityGame.Vehicles;
using CityGame.Voice;
using CityGame.World;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.UI.EditorTools
{
    /// <summary>
    /// City/Run Menu Look Play Test: opens the menus one by one on a small laptop screen (1366 x 768) and an ultrawide one (2560 x 1080), checks that drawing
    /// them gives no errors and that the shared warm skin is used, and takes a picture of each (Logs/menu-*.png). The last console line is
    /// "MENU LOOK PLAYTEST PASS/FAIL".
    /// </summary>
    [InitializeOnLoad]
    public static class MenuLookPlayTest
    {
        private const string RunningKey = "CityGame.MenuLookPlayTest.Running";
        private const float Noon = 13f;
        private const float Evening = 23f;

        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> Errors = new List<string>();
        private static int checks;
        private static string size;

        static MenuLookPlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("City/Run Menu Look Play Test", priority = 111)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the menu look play test.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;

        private static async void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunningKey, false))
            {
                return;
            }
            SessionState.SetBool(RunningKey, false);
            Failures.Clear();
            Errors.Clear();
            checks = 0;
            Application.runInBackground = true;
            float scale = UiPrefs.Scale;
            bool contrast = UiPrefs.HighContrast;
            bool warmCar = Vehicles.Screens.CarScreenPrefs.Warm;
            bool keys = VehicleClientSettings.KeysPanel;
            bool setup = VoiceSettings.SetupDone;
            VoiceSettings.SetupDone = true;
            Application.logMessageReceived += OnLog;
            try
            {
                UiPrefs.Scale = 1f;
                UiPrefs.HighContrast = false;
                await Until(() => Net != null, "network");
                await Task.Delay(1000);
                await BeforeTheGame();
                Net.StartHost();
                await Until(() => PlayerRegistry.Get(Me) != null && PhoneClient.Me != null && PhoneController.Local != null && VehicleService.Exists, "host with a phone");
                await Until(() => CharacterService.Current.Find(Me) != null && CharacterService.Current.Find(Me).inWorld, "own character in the world");
                VehicleNet.TestThrottle = 0f;
                DayNightCycle.Instance.ServerFreeze(true);
                WeatherState.Instance.SetRaining(false);
                foreach (Vector2Int screen in new[] { new Vector2Int(1366, 768), new Vector2Int(2560, 1080) })
                {
                    await Resize(screen);
                    DayNightCycle.Instance.ServerSetHours(Noon);
                    await Until(() => !PhoneTheme.Night, "daylight");
                    await Menus();
                    await PhoneLooks();
                }
                await InTheCar();
                Check(Errors.Count == 0, "no errors while drawing: " + string.Join(" / ", Errors));
            }
            catch (Exception e)
            {
                Failures.Add("threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            }
            Application.logMessageReceived -= OnLog;
            VehicleNet.TestThrottle = float.NaN;
            UiPrefs.Scale = scale;
            UiPrefs.HighContrast = contrast;
            Vehicles.Screens.CarScreenPrefs.Warm = warmCar;
            VehicleClientSettings.KeysPanel = keys;
            VoiceSettings.SetupDone = setup;
            string text = (Failures.Count == 0 ? "MENU LOOK PLAYTEST PASS (" : "MENU LOOK PLAYTEST FAIL (") + checks + " checks, " + Failures.Count + " failed)";
            if (Failures.Count == 0)
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text + "\n - " + string.Join("\n - ", Failures));
            }
            EditorApplication.isPlaying = false;
        }

        private static void OnLog(string text, string stack, LogType type)
        {
            if ((type == LogType.Exception || type == LogType.Error) && Errors.Count < 8 && !text.Contains("PLAYTEST"))
            {
                Errors.Add(text.Split('\n')[0]);
            }
        }

        private static void Check(bool good, string what)
        {
            checks++;
            if (!good)
            {
                Failures.Add(what);
            }
        }

        private static async Task Until(Func<bool> condition, string what, float seconds = 30f)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            while (!condition())
            {
                if (EditorApplication.timeSinceStartup > end)
                {
                    throw new TimeoutException("waited too long for: " + what);
                }
                await Task.Delay(15);
            }
        }

        private static async Task Resize(Vector2Int screen)
        {
            size = screen.x + "x" + screen.y;
            PlayModeWindow.SetCustomRenderingResolution((uint)screen.x, (uint)screen.y, "City test " + size);
            await Until(() => Screen.width == screen.x && Screen.height == screen.y, "a screen of " + size, 10f);
        }

        private static async Task Shot(string name)
        {
            await Task.Delay(200);
            string path = "Logs/menu-" + name + "-" + size + ".png";
            File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            await Task.Delay(150);
            Check(File.Exists(path), "a picture of " + name);
        }

        private static T Find<T>() where T : MonoBehaviour
        {
            return UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
        }

        /// <summary>Calls a private method: some menus only open by key press or on a real server.</summary>
        private static void Call(object on, string method, params object[] with)
        {
            foreach (MethodInfo m in on.GetType().GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (m.Name == method && m.GetParameters().Length == with.Length)
                {
                    m.Invoke(on, with);
                    return;
                }
            }
            throw new MissingMethodException(on.GetType().Name + "." + method);
        }

        private static void Set(object on, string field, object value)
        {
            on.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(on, value);
        }

        private static async Task BeforeTheGame()
        {
            await Resize(new Vector2Int(1366, 768));
            LoginScreen login = Find<LoginScreen>();
            if (login == null || Network.OnlineClient.Instance == null)
            {
                return;
            }
            await Shot("login");
            Type pages = typeof(LoginScreen).GetNestedType("Page", BindingFlags.NonPublic);
            Set(login, "page", Enum.Parse(pages, "Register"));
            await Shot("register");
            Set(login, "page", Enum.Parse(pages, "Login"));
        }

        private static async Task Menus()
        {
            await Shot("hud");
            SettingsWindow.Show();
            await Shot("settings");
            Set(Find<SettingsWindow>(), "tab", 2);
            await Shot("settings-cars");
            Set(Find<SettingsWindow>(), "tab", 0);
            Call(Find<SettingsWindow>(), "SetOpen", false);
            VehicleControlsWindow.Open();
            await Shot("controls");
            Call(Find<VehicleControlsWindow>(), "Close");
            VoiceUi.ShowSettings();
            await Shot("voice");
            Call(Find<VoiceUi>(), "CloseAll");
            VehicleDeskWindow.Open(VehicleDesk.Kind.CarLot);
            await Shot("carlot");
            Call(Find<VehicleDeskWindow>(), "Close");
            CityWindow.Open(CityPage.CashMachine, 0);
            await Shot("cashmachine");
            CityWindow.Close();
            TownHallWindow.Local.Open();
            await Shot("townhall");
            TownHallWindow.Local.Close();
            InventoryWindow.Open();
            await Shot("inventory");
            InventoryWindow.Close();
            LifeWindow.Ensure();
            MenuPage page = new MenuPage { key = "look", title = "Bakery", text = "Fresh bread every morning. What would you like?", answer = "You bought 1 bread." };
            page.Line("Today");
            page.rows.Add(new MenuRow { text = "Bread, 2,40 euro", act = "a", icon = "food", colour = "#C98A3C" });
            page.rows.Add(new MenuRow { text = "Water, 1,10 euro", act = "b", icon = "drop", colour = "#5AA7D8" });
            page.rows.Add(new MenuRow { text = "Talk about the weather", act = "c" });
            Call(Find<LifeWindow>(), "OnPage", false, page);
            await Shot("shop");
            LifeWindow.Close();
            CharacterCreatorScreen creator = Find<CharacterCreatorScreen>();
            creator.Open(CreatorMode.Barber);
            await Shot("creator");
            Call(creator, "Close");
            Check(!UiFocus.IsOpen, "every menu closed again (" + size + ")");
        }

        private static async Task PhoneLooks()
        {
            PhoneController phone = PhoneController.Local;
            phone.SetOpen(true);
            await Shot("phone-day");
            Check(PhoneTheme.Current.look == PhoneLook.Warm, "the phone is light at noon");
            phone.Window.Open(PhoneApps.Maps);
            await Task.Delay(400);
            await Shot("phone-map-day");
            DayNightCycle.Instance.ServerSetHours(Evening);
            // The sky needs a moment to follow the clock.
            double end = EditorApplication.timeSinceStartup + 12d;
            while (!PhoneTheme.Night && EditorApplication.timeSinceStartup < end)
            {
                await Task.Delay(50);
            }
            Check(PhoneTheme.Night, "the phone is dark after sunset");
            await Shot("phone-map-night");
            phone.Window.Open(PhoneApps.Settings);
            await Shot("phone-settings-night");
            UiPrefs.HighContrast = true;
            await Task.Delay(100);
            Check(PhoneTheme.Current.look == PhoneLook.Contrast, "high contrast goes before day and night");
            await Shot("phone-contrast");
            UiPrefs.HighContrast = false;
            DayNightCycle.Instance.ServerSetHours(Noon);
            phone.Window.Home();
            phone.SetOpen(false);
        }

        private static async Task InTheCar()
        {
            VehicleClientSettings.KeysPanel = true;
            Vector3 spot = VehicleTestAreaLayout.World(VehicleTestAreaLayout.ArrivalLocal) + new Vector3(0f, 0.1f, 14f);
            PlayerRegistry.Get(Me).GetComponent<PlayerController>().ServerTeleport(spot + new Vector3(0f, 0f, -8f), 0f);
            int model = VehicleConfigStore.Current.ModelIndex("corvane_halden");
            VehicleEntry car = VehicleService.Current.Create(VehicleService.OwnerIdOf(Me), CharacterService.Current.Find(Me).record.citizenNumber, model, 3, spot, 0f, false);
            await Until(() => car.net != null && car.net.IsSpawned, "a car");
            VehicleSeats seats = VehicleSeats.None;
            seats[0] = Me;
            car.net.ServerSetSeats(seats);
            await Until(() => VehicleNet.LocalVehicle == car.net, "in the car");
            await Until(() => !PhoneTheme.Night, "daylight");
            Vehicles.Screens.CarScreenPrefs.Warm = false;
            await Task.Delay(1500);
            await Shot("car-own-look");
            Vehicles.Screens.CarScreenPrefs.Warm = true;
            await Task.Delay(800);
            await Shot("car-warm-look");
            car.net.ServerSetSeats(VehicleSeats.None);
            await Task.Delay(300);
        }
    }
}
