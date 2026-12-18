using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Player;
using CityGame.Vehicles;
using Unity.Netcode;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Health.EditorTools
{
    /// <summary>
    /// City/Run Phone And Health Play Test: enters Play mode as host, opens the phone and every app (a picture of each goes to
    /// Temp/phone-*.png), keeps a note, draws both map versions, then a fall, a real car that hits the player, a crash, collapsing in a
    /// car, the dropped cash and getting up. Prints "PHONE PLAYTEST PASS/FAIL" and a "PHONE PERF" line, then leaves Play mode.
    /// </summary>
    [InitializeOnLoad]
    public static class PhoneHealthPlayTest
    {
        private const string RunningKey = "CityGame.PhoneHealthPlayTest.Running";

        private static readonly List<string> Failures = new List<string>();
        private static int checks;

        static PhoneHealthPlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("City/Run Phone And Health Play Test", priority = 106)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the phone and health play test.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;
        private static PlayerController Player => PlayerRegistry.Get(Me).GetComponent<PlayerController>();
        private static PlayerHealth Health => PlayerHealth.TryGet(Me, out PlayerHealth health) ? health : null;
        private static string Account => Wallets.PlayerAccount(Me);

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
            PlayerConfig before = PlayerConfigStore.Current;
            int quality = QualitySettings.GetQualityLevel();
            try
            {
                await Until(() => Net != null, "network");
                await Task.Delay(1000);
                Net.StartHost();
                await Until(() => PlayerRegistry.Get(Me) != null && Health != null && PhoneClient.Me != null && PhoneController.Local != null && VehicleService.Exists
                    && VehicleWorldNet.Instance != null, "host with phone and health");
                await Until(() => CharacterService.Current.Find(Me) != null && CharacterService.Current.Find(Me).inWorld, "own character in the world");
                PlayerConfigStore.Use(new PlayerConfig());
                await Phone();
                await Hurting();
                await Collapse();
            }
            catch (Exception e)
            {
                Failures.Add("threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            }
            QualitySettings.SetQualityLevel(quality, true);
            PlayerConfigStore.Use(before);
            string text = (Failures.Count == 0 ? "PHONE PLAYTEST PASS (" : "PHONE PLAYTEST FAIL (") + checks + " checks)";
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

        private static async Task Frames(int count)
        {
            int end = Time.frameCount + count;
            await Until(() => Time.frameCount >= end, "frames go on");
        }

        private static async Task Picture(string name)
        {
            string path = "Temp/phone-" + name + ".png";
            File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            await Frames(3);
        }

        // ---------------------------------------------------------------- the phone

        private static async Task Phone()
        {
            PhoneController phone = PhoneController.Local;
            Check(PhoneNumbers.Parse(PhoneClient.Me.number) == PhoneClient.Me.number, "phone: the host has a number (" + PhoneClient.Me.number + ")");
            float closed = await Allocations();
            phone.SetOpen(true);
            await Frames(5);
            Check(phone.IsOpen && !Core.PhoneFocus.Active && Cursor.lockState == CursorLockMode.Locked || !Application.isFocused, "phone: opens without taking the mouse");
            float open = await Allocations();
            Debug.Log("PHONE PERF (editor host): " + closed.ToString("0") + " bytes per frame with the phone closed, " + open.ToString("0") + " with it open");
            phone.SetFocus(true);
            await Frames(3);
            Check(Core.PhoneFocus.Active && Core.PhoneFocus.CanMove, "phone: with the mouse on it the player can still walk");
            await Picture("home");
            string[] apps =
            {
                PhoneApps.Phone, PhoneApps.Messages, PhoneApps.Contacts, PhoneApps.Bank, PhoneApps.Radio, PhoneApps.Notes, PhoneApps.Store, PhoneApps.Settings, PhoneApps.Maps
            };
            for (int i = 0; i < apps.Length; i++)
            {
                phone.Window.Open(apps[i]);
                await Frames(12);
                Check(phone.Window.OpenApp == apps[i], "phone: " + apps[i] + " opens");
                await Picture(apps[i]);
            }
            await Maps(phone);
            PhoneClient.AskText(PhoneOp.SaveNote, "Buy milk");
            await Until(() => PhoneClient.Notes.Length == 1, "the note comes back from the server");
            Check(PhoneClient.Notes[0].text == "Buy milk", "notes: kept by the server");
            PhoneClient.Ask(PhoneOp.DeleteNote, PhoneClient.Notes[0].id);
            await Until(() => PhoneClient.Notes.Length == 0, "the note is deleted");
            PhoneClient.AskText(PhoneOp.RemoveApp, PhoneApps.Notes);
            await Until(() => !PhoneClient.Installed.Contains(PhoneApps.Notes), "the app is removed");
            PhoneClient.AskText(PhoneOp.InstallApp, PhoneApps.Notes);
            await Until(() => PhoneClient.Installed.Contains(PhoneApps.Notes), "the app is installed again");
            PhoneRadio.Play("https://");
            Check(PhoneRadio.State == RadioState.Failed && !string.IsNullOrEmpty(PhoneRadio.Error), "radio: a broken link gives a message");
            PhoneRadio.Stop();
            phone.Window.Home();
            phone.SetOpen(false);
            await Frames(3);
            Check(!phone.IsOpen && !Core.PhoneFocus.Active, "phone: closes and gives the mouse back");
        }

        private static async Task Maps(PhoneController phone)
        {
            QualitySettings.SetQualityLevel(0, true);
            await Frames(3);
            Check(!PhoneMap.UsesPhoto && PhoneMap.Get(PhoneMap.City) is Texture2D, "maps: Low uses the drawn plan");
            phone.Window.Open(PhoneApps.Maps);
            await Frames(12);
            await Picture("maps-low");
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
            await Frames(3);
            Check(PhoneMap.UsesPhoto && PhoneMap.Get(PhoneMap.City) is RenderTexture && PhoneMap.Get(PhoneMap.TestArea) is RenderTexture, "maps: High uses photos");
            phone.Window.Open(PhoneApps.Maps);
            await Frames(12);
            await Picture("maps-high");
        }

        private static async Task<float> Allocations()
        {
            using (ProfilerRecorder recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 60))
            {
                await Frames(62);
                double sum = 0d;
                for (int i = 0; i < recorder.Count; i++)
                {
                    sum += recorder.GetSample(i).Value;
                }
                return (float)(sum / Math.Max(1, recorder.Count));
            }
        }

        // ---------------------------------------------------------------- health

        private static Vector3 OnTrack(float x)
        {
            return L.World(new Vector3(x, 0.1f, -L.TrackRadius));
        }

        private static async Task Hurting()
        {
            Check(Health.Current == 100 && Health.Max == 100 && !PlayerHealth.LocalCollapsed, "health: starts full");
            Player.ServerTeleport(OnTrack(-100f), 270f);
            await Until(() => Player.Authority.State.grounded, "standing on the track");
            Check(Health.Current == 100, "health: being moved does not hurt");
            Player.ServerTeleport(OnTrack(-100f) + Vector3.up * 6f, 270f);
            await Until(() => Health.Current < 100, "the fall hurts");
            Check(Health.Current > 70 && Health.Current < 82, "health: a fall of about 6 m takes about 24 (" + Health.Current + " left)");
            await Picture("healthbar");

            Health.ServerSet(100f, "test");
            VehicleEntry car = VehicleService.Current.Create(0, string.Empty, VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 2, OnTrack(-125f), 90f, false);
            await Until(() => car.net != null && car.net.IsSpawned && car.net.Authority != null, "a car");
            await Until(() => car.net.Authority.State.SpeedKmh < 0.5f, "the car rests");
            byte[] parts = (byte[])car.saved.damage.Clone();
            Vector3 stood = Player.transform.position;
            for (int i = 0; i < 200 && Health.Current == 100; i++)
            {
                car.net.Authority.Push(new Vector2(12f, 0f) - car.net.Authority.State.velocity);
                await Task.Delay(20);
            }
            Check(Health.Current < 85 && Health.Current > 20, "health: a car at about 43 km/h hurts (" + Health.Current + " left)");
            Check(Mathf.Abs(Player.transform.position.z - stood.z) > 0.5f, "health: and pushes the player aside");
            Check(parts.Length == car.saved.damage.Length, "the car keeps its own damage rules");

            await Until(() => car.net.Authority.State.SpeedKmh < 0.5f, "the car rolls out", 60f);
            Health.ServerSet(100f, "test");
            Player.ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 90f);
            await Until(() => Player.Authority.State.grounded, "beside the car");
            Physics.SyncTransforms();
            string entered = VehicleService.Current.TryEnter(car.net, Me, 1);
            Check(entered == null, "in the car (" + entered + ")");
            await Until(() => Player.Mount != null, "seated");
            VehicleService.Current.ServerFrame(car.net, 30f / 3.6f, Vector2.up, 0, 0f, 0f, 0f, 0.02f);
            Check(Health.Current == 100, "health: a bump at 30 km/h does not hurt the people inside");
            await Task.Delay(500);
            VehicleService.Current.ServerFrame(car.net, 80f / 3.6f, Vector2.up, 0, 0f, 0f, 0f, 0.02f);
            await Frames(2);
            Check(Health.Current >= 57 && Health.Current <= 59, "health: a crash at 80 km/h takes 42 (" + Health.Current + " left)");
            crashed = car;
        }

        private static VehicleEntry crashed;

        private static async Task Collapse()
        {
            long cash = Wallets.Service.GetCash(Account);
            long bank = Wallets.Service.GetBank(Account);
            if (cash == 0)
            {
                Wallets.Service.AddCash(Account, 12345, "test");
                cash = 12345;
            }
            PhoneController.Local.SetOpen(true);
            PlayerConfigStore.Current.health.cash_pickup_seconds = 300f;
            Check(Health.ServerSet(0f, "test"), "collapse: an admin can do it");
            await Until(() => PlayerHealth.LocalCollapsed && Player.Mount == null, "collapsed and out of the car");
            Check(crashed.net.Seats.Count == 0, "collapse: the seat is free");
            Check(Wallets.Service.GetCash(Account) == 0 && Wallets.Service.GetBank(Account) == bank, "collapse: all cash is gone, the bank is untouched");
            CashPickup pickup = UnityEngine.Object.FindFirstObjectByType<CashPickup>();
            Check(pickup != null && pickup.Cents == cash && Vector3.Distance(pickup.transform.position, Player.transform.position) < 3f, "collapse: the cash lies on the ground there");
            await Frames(3);
            Check(!PhoneController.Local.IsOpen, "collapse: the phone goes away");
            Physics.SyncTransforms();
            Check(!pickup.ServerTake(Me), "collapse: nobody on the ground can pick up cash");
            Check(VehicleService.Current.TryEnter(crashed.net, Me, 1) != null, "collapse: or get in a car");
            Vector3 lies = Player.transform.position;
            PlayerController.TestMove = Vector2.up;
            await Task.Delay(1500);
            await Picture("collapsed");
            Check(Vector3.Distance(Player.transform.position, lies) < 0.3f, "collapse: walking does nothing");
            PlayerController.TestMove = Vector2.zero;
            await Until(() => !PlayerHealth.LocalCollapsed, "getting up", 10f);
            CharacterService.Current.ArrivalSpot(Me, out Vector3 arrival, out _);
            Check(Vector3.Distance(Player.transform.position, arrival) < 1.5f, "getting up: at the arrival area");
            Check(Health.Current == 50, "getting up: with the health from the config (" + Health.Current + ")");
            Check(!pickup.ServerTake(Me), "cash: too far away to take");
            Player.ServerTeleport(pickup.transform.position + Vector3.up * 0.1f, 0f);
            Physics.SyncTransforms();
            await Frames(2);
            Check(pickup.ServerTake(Me) && Wallets.Service.GetCash(Account) == cash, "cash: whoever is there gets all of it");
            await Frames(3);
            Check(UnityEngine.Object.FindFirstObjectByType<CashPickup>() == null, "cash: and it is gone from the ground");
            PlayerConfigStore.Current.health.cash_pickup_seconds = 2f;
            Check(CashPickup.Drop(Account, cash, Player.transform.position), "cash: dropped again");
            await Frames(2);
            Check(UnityEngine.Object.FindFirstObjectByType<CashPickup>() != null, "cash: lies there");
            await Until(() => UnityEngine.Object.FindFirstObjectByType<CashPickup>() == null, "the cash disappears after its time", 8f);
            VehicleService.Current.Remove(crashed);
        }
    }
}
