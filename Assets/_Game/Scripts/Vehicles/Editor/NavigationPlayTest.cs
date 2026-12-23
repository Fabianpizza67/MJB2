using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Core;
using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Player;
using CityGame.Vehicles.Screens;
using Unity.Netcode;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// City/Run Navigation Play Test: as host, the phone's map at several sizes, a walking route with the phone away, then a car: the destination goes from the
    /// phone to its screen, and the route stays through a dark screen, a server that forgets, getting out and in again and another car. Pictures go to
    /// Logs/navigation-*.png. Prints "NAVIGATION PLAYTEST PASS/FAIL".
    /// </summary>
    [InitializeOnLoad]
    public static class NavigationPlayTest
    {
        private const string RunningKey = "CityGame.NavigationPlayTest.Running";
        private const string ExitKey = "CityGame.NavigationPlayTest.Exit";
        private static readonly List<string> Failures = new List<string>();
        private static int checks;

        /// <summary>Not Temp: that one is emptied when the editor closes.</summary>
        private const string Folder = "Logs/";

        static NavigationPlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("City/Run Navigation Play Test", priority = 109)]
        public static void Run()
        {
            if (!EditorApplication.isPlaying)
            {
                SessionState.SetBool(RunningKey, true);
                EditorApplication.isPlaying = true;
            }
        }

        /// <summary>From the command line (without -quit): closes the editor afterwards.</summary>
        public static void RunAndExit()
        {
            SessionState.SetBool(ExitKey, true);
            Run();
        }

        private static ulong Me => NetworkManager.Singleton.LocalClientId;
        private static PlayerController Player => PlayerRegistry.Get(Me).GetComponent<PlayerController>();
        private static CarScreen Dash => CarScreenController.Instance.Screen;

        private static async void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunningKey, false))
            {
                return;
            }
            SessionState.SetBool(RunningKey, false);
            Failures.Clear();
            checks = 0;
            Application.runInBackground = true;
            try
            {
                await Until(() => NetworkManager.Singleton != null, "network");
                await Task.Delay(1000);
                NetworkManager.Singleton.StartHost();
                await Until(() => PlayerRegistry.Get(Me) != null && PhoneClient.Me != null && PhoneController.Local != null && VehicleService.Exists && VehicleWorldNet.Instance != null, "host", 90f);
                await Until(() => CharacterService.Current.Find(Me) != null && CharacterService.Current.Find(Me).inWorld, "in the world", 60f);
                await Phone();
                await Car();
            }
            catch (Exception e)
            {
                Failures.Add("threw " + e);
            }
            string text = (Failures.Count == 0 ? "NAVIGATION PLAYTEST PASS (" : "NAVIGATION PLAYTEST FAIL (") + checks + " checks)";
            if (Failures.Count == 0)
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text + "\n - " + string.Join("\n - ", Failures));
            }
            if (SessionState.GetBool(ExitKey, false))
            {
                EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
                return;
            }
            EditorApplication.isPlaying = false;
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
                await Task.Delay(30);
            }
        }

        private static async Task Picture(string name)
        {
            // First the wish for the pieces, then the pieces, then the picture.
            await Task.Delay(900);
            await Until(() => !PhoneMap.Busy, "the map is painted");
            await Task.Delay(300);
            string path = Folder + "navigation-" + name + ".png";
            File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            await Until(() => File.Exists(path), "picture " + name);
        }

        private static async Task ScreenPicture(string name)
        {
            await Task.Delay(1200);
            await Until(() => !PhoneMap.Busy, "the map is painted");
            await Task.Delay(400);
            Save(CarScreenController.Instance.Displays.ScreenTexture, name);
            Save(CarScreenController.Instance.Displays.ClusterTexture, name + "-dials");
        }

        private static void Save(RenderTexture from, string name)
        {
            if (from == null)
            {
                return;
            }
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = from;
            Texture2D copy = new Texture2D(from.width, from.height, TextureFormat.RGB24, false);
            copy.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes(Folder + "navigation-" + name + ".png", copy.EncodeToPNG());
            UnityEngine.Object.Destroy(copy);
        }

        private static async Task<string> Cost()
        {
            using (ProfilerRecorder garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 60))
            using (ProfilerRecorder gui = ProfilerRecorder.StartNew(ProfilerCategory.Gui, "GUI.Repaint", 60))
            using (ProfilerRecorder main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 60))
            {
                int end = Time.frameCount + 62;
                await Until(() => Time.frameCount >= end, "frames go on");
                return (Mean(main) * 1e-6).ToString("0.00") + " ms main thread, " + (Mean(gui) * 1e-6).ToString("0.00") + " ms GUI, " + Mean(garbage).ToString("0") + " bytes per frame";
            }
        }

        private static double Mean(ProfilerRecorder recorder)
        {
            double sum = 0d;
            for (int i = 0; i < recorder.Count; i++)
            {
                sum += recorder.GetSample(i).Value;
            }
            return sum / Math.Max(1, recorder.Count);
        }

        private static async Task Phone()
        {
            PhoneController phone = PhoneController.Local;
            Player.ServerTeleport(new Vector3(-60f, 0.2f, 17f), 90f);
            await Task.Delay(800);
            phone.SetOpen(true);
            phone.SetFocus(true);
            MapsPage page = (MapsPage)phone.Window.Open(PhoneApps.Maps);
            await Picture("phone-near");
            for (int i = 0; i < 3; i++)
            {
                page.Map.ZoomIn();
            }
            await Picture("phone-close");
            for (int i = 0; i < 5; i++)
            {
                page.Map.ZoomOut();
            }
            await Picture("phone-middle");
            for (int i = 0; i < 4; i++)
            {
                page.Map.ZoomOut();
            }
            await Picture("phone-island");
            MapPlace goal = MapPlaces.Places.Find(p => p.name == "Post office");
            page.Choose(goal, true);
            await Picture("phone-chosen");
            Vector3 stands = Player.transform.position;
            Check(PhoneNavigation.Start(new Vector2(stands.x, stands.z), goal.at, goal.name, false), "phone: a walking route starts");
            page.Back();
            page.Map.Recentre();
            await Picture("phone-route");
            int quality = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(0, true);
            page.Map.ZoomOut();
            page.Map.ZoomOut();
            await Task.Delay(1500);
            string map = await Cost();
            phone.Window.Home();
            await Task.Delay(500);
            Debug.Log("NAVIGATION PERF (editor, lowest quality): map " + map + "; phone home " + await Cost());
            QualitySettings.SetQualityLevel(quality, true);
            phone.SetOpen(false);
            await Task.Delay(400);
            Check(PhoneNavigation.Active && UnityEngine.Object.FindFirstObjectByType<NavigationHud>().Shown, "phone: the hint shows while the phone is away");
            await Picture("hint");
        }

        private static async Task<VehicleEntry> NewCar(string model, float x)
        {
            VehicleEntry car = VehicleService.Current.Create(0, string.Empty, VehicleConfigStore.Current.ModelIndex(model), 2, new Vector3(x, 0.3f, 11f), 90f, false);
            await Until(() => car.net != null && car.net.IsSpawned && car.net.Authority != null, "a car");
            await Task.Delay(1200);
            return car;
        }

        private static async Task Enter(VehicleEntry car)
        {
            Player.ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 90f);
            await Task.Delay(500);
            Physics.SyncTransforms();
            string refused = VehicleService.Current.TryEnter(car.net, Me, 1);
            Check(refused == null, "gets in " + refused);
            await Until(() => VehicleNet.LocalVehicle == car.net, "seated");
            await Task.Delay(600);
        }

        private static async Task Leave(VehicleEntry car)
        {
            string refused = VehicleService.Current.TryExit(car.net, Me, true);
            Check(refused == null, "gets out " + refused);
            await Until(() => VehicleNet.LocalVehicle == null, "out of the car");
            await Task.Delay(500);
        }

        private static async Task Car()
        {
            string model = Array.Find(VehicleConfigStore.Current.models, m => m.Screen >= VehicleScreen.Big && m.driver_map).id;
            VehicleEntry first = await NewCar(model, -40f);
            await Enter(first);
            Check(PhoneNavigation.Active && PhoneNavigation.Driving, "phone: in a car the route becomes one for driving");
            first.net.RequestCabin(CabinAction.Accessory);
            await Until(() => CarScreenController.Instance.HasPower, "the screens have power", 5f);
            Vector2 goal = PhoneNavigation.Goal;
            Check(CarScreenController.SendRoute(goal, PhoneNavigation.GoalName), "phone: sends the destination to the car");
            await Until(() => first.net.ScreenShare.hasGoal, "the car knows the goal", 5f);
            await Task.Delay(300);
            Check(!UnityEngine.Object.FindFirstObjectByType<NavigationHud>().Shown, "phone: no second hint while the car guides");
            await ScreenPicture("car-home");
            Dash.Show(CarTile.Navigation);
            await ScreenPicture("car-navigation");
            CarTile[] tiles = { CarTile.Radio, CarTile.Car, CarTile.Settings, CarTile.Navigation };
            foreach (CarTile tile in tiles)
            {
                Dash.Show(tile);
                await Task.Delay(350);
            }
            Dash.Home();
            await Task.Delay(1800);
            Check(Dash.Navigator.Active && first.net.ScreenShare.hasGoal && Dash.Open == null, "car: other apps do not end the route");
            first.net.ServerResetScreen();
            await Task.Delay(1500);
            Check(Dash.Navigator.Active && first.net.ScreenShare.hasGoal, "car: a server that forgot the screen gets the route again");
            first.net.RequestScreen(-1, -1, 40, false, Vector2.zero, string.Empty);
            await Task.Delay(1500);
            Check(Dash.Navigator.Active && first.net.ScreenShare.hasGoal, "car: a message without a goal does not end the route");
            await Leave(first);
            Check(!Dash.Navigator.Active, "car: outside there is no route on the screen");
            first.net.ServerResetScreen();
            await Enter(first);
            await Task.Delay(800);
            Check(Dash.Navigator.Active && Dash.Navigator.Goal == goal && first.net.ScreenShare.hasGoal, "car: getting out and in again goes on with the route");
            await Leave(first);
            VehicleEntry second = await NewCar(model, -75f);
            await Enter(second);
            await Task.Delay(800);
            Check(Dash.Navigator.Active && Dash.Navigator.Goal == goal, "car: the route goes along to the next car");
            Dash.StopRoute();
            await Task.Delay(1500);
            Check(!Dash.Navigator.Active && !second.net.ScreenShare.hasGoal, "car: the driver stops it");
            await Leave(second);
            await Enter(second);
            await Task.Delay(800);
            Check(!Dash.Navigator.Active, "car: and it stays stopped");
            await Leave(second);
            PhoneNavigation.Stop();
            VehicleService.Current.Remove(first);
            VehicleService.Current.Remove(second);
        }
    }
}
