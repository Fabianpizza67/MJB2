using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Life.UI;
using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Player;
using CityGame.World.Interiors;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>
    /// City/Run Daily Life Play Test: enters Play mode as host, visits the counters, buys, eats, works and is a police officer, with a picture of each in
    /// Temp/life-*.png. Prints "LIFE PLAYTEST PASS/FAIL", then leaves Play mode.
    /// </summary>
    [InitializeOnLoad]
    public static partial class LifePlayTest
    {
        private const string RunningKey = "CityGame.LifePlayTest.Running";

        private static readonly List<string> Failures = new List<string>();
        private static int checks;

        static LifePlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("City/Run Daily Life Play Test", priority = 107)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the daily life play test.");
                return;
            }
            if (Application.isBatchMode)
            {
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/Neighbourhood.unity");
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;
        private static PlayerController Player => PlayerRegistry.Get(Me).GetComponent<PlayerController>();
        private static LifeWorld Life => LifeWorld.Current;
        private static LifePlayer Mine => Life.Player(Me);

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
                await Until(() => Net != null, "network");
                await Task.Delay(1000);
                Net.StartHost();
                await Until(() => PlayerRegistry.Get(Me) != null && LifeNet.Instance != null && LifeWorld.Exists && PhoneController.Local != null && PhoneClient.Me != null, "host with daily life");
                await Until(() => CharacterService.Current.Find(Me) != null && CharacterService.Current.Find(Me).inWorld && Mine != null, "own character in the world");
                // LIFE_PARTS=harbour,law runs only those parts.
                string parts = Environment.GetEnvironmentVariable("LIFE_PARTS");
                foreach ((string name, Func<Task> part) in new (string, Func<Task>)[] { ("pockets", Pockets), ("shops", Shops), ("work", Work), ("law", Law), ("rides", Rides), ("ambulance", ByAmbulance), ("harbour", Harbours), ("company", Company), ("kitchen", Kitchen), ("market", Market), ("crates", Crates), ("papers", Contracts), ("farm", Farm), ("cars", Cars), ("haul", Haul), ("phone", Phone) })
                {
                    if (string.IsNullOrEmpty(parts) || parts.Contains(name))
                    {
                        await Step(name, part);
                    }
                }
            }
            catch (Exception e)
            {
                Failures.Add("threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            }
            string text = (Failures.Count == 0 ? "LIFE PLAYTEST PASS (" : "LIFE PLAYTEST FAIL (") + checks + " checks)";
            if (Failures.Count == 0)
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text + "\n - " + string.Join("\n - ", Failures));
            }
            EditorApplication.isPlaying = false;
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
            }
        }

        /// <summary>One part; the others still run when it fails.</summary>
        private static async Task Step(string name, Func<Task> part)
        {
            try
            {
                await part();
            }
            catch (Exception e)
            {
                Failures.Add(name + " threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            }
            LifeWindow.Close();
        }

        private static void Check(bool good, string what)
        {
            checks++;
            if (!good)
            {
                Failures.Add(what);
            }
        }

        private static async Task Until(Func<bool> condition, string what, float seconds = 12f)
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
            string path = "Logs/life-" + name + ".png";
            File.Delete(path);
            await Frames(4);
            if (Application.isBatchMode)
            {
                WorldPicture(path);
                return;
            }
            ScreenCapture.CaptureScreenshot(path);
            await Frames(3);
        }

        /// <summary>Without a window there is no screen to take a picture of: only the world, without the texts over it.</summary>
        private static void WorldPicture(string path)
        {
            Camera eye = Camera.main;
            RenderTexture target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            eye.targetTexture = target;
            eye.Render();
            eye.targetTexture = null;
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes(path, picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
            target.Release();
            UnityEngine.Object.Destroy(target);
        }

        /// <summary>Puts the own player in a building, in the building's own space, and waits for the room.</summary>
        private static async Task GoTo(string kind, Vector3 local, float yaw)
        {
            IslandBuilding b = IslandData.Current.Find(kind);
            await GoTo(b.World(local) + Vector3.up * 0.1f, b.yaw + yaw);
        }

        private static async Task GoTo(Vector3 place, float yaw)
        {
            LifeWindow.Close();
            Life.Place(Me, place, yaw);
            typeof(PlayerView).GetField("yaw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(Player.GetComponent<PlayerView>(), yaw);
            await Task.Delay(900);
            await Until(() => Player.Authority.State.grounded, "standing at " + place);
            await Frames(8);
        }

        /// <summary>Opens a page at a counter and waits until it is there.</summary>
        private static async Task Open(string key)
        {
            await Until(() => !LifeClient.Waiting, "no request under way");
            LifeNet.Instance.OpenPage(key);
            await Until(() => LifeWindow.Page != null && LifeWindow.Page.key.StartsWith(key, StringComparison.Ordinal), "page " + key);
        }

        private static async Task Choose(string text)
        {
            int serial = LifeWindow.Page.serial;
            Check(LifeWindow.ChooseText(text), "a row with \"" + text + "\"");
            await Until(() => LifeWindow.Page == null || LifeWindow.Page.serial != serial, "the answer to " + text);
        }

        private static int Count(string item) => Life.Items.PackOf(Mine.owner).Count(item);

        private static void Give(string item, int number)
        {
            LifeChange change = new LifeChange();
            Life.Items.Give(Mine.owner, item, number, change);
            Life.Items.Done(Mine.owner, change);
        }

        // ---------------------------------------------------------------- parts 4 and 5

        private static async Task Pockets()
        {
            Give("apple", 3);
            Give("coffee", 1);
            Give("backpack", 1);
            Life.Of(Mine.owner).hunger = 18f;
            Life.Of(Mine.owner).thirst = 45f;
            await Task.Delay(1500);
            Check(LifeClient.CountAt(0) == 3 && LifeClient.ItemAt(1)?.id == "coffee" && LifeClient.Size == Pack.Most, "items: the player's screen knows what is in the pockets");
            InventoryWindow.Open();
            await Frames(5);
            Check(InventoryWindow.IsOpen, "items: the inventory opens");
            await Picture("inventory");
            InventoryWindow.Close();
            LifeNet.Instance.Ask(LifeAsk.Hold, 0);
            await Until(() => Mine.heldSlot == 0, "the apple in the hand");
            await Picture("held");
            float hunger = Life.Of(Mine.owner).hunger;
            LifeNet.Instance.Ask(LifeAsk.UseHeld);
            await Task.Delay(400);
            await Picture("eating");
            await Until(() => Count("apple") == 2, "the apple is eaten");
            Check(Life.Of(Mine.owner).hunger > hunger + 5f, "needs: an apple helps against hunger");
            LifeNet.Instance.Ask(LifeAsk.Drop, 0, 1);
            await Until(() => Count("apple") == 1, "an apple on the ground");
            await Picture("dropped");
        }

        private static async Task Shops()
        {
            await GoTo("cafe", new Vector3(3.8f, 0f, -3.4f), 180f);
            await Picture("cafe");
            await Open("cafe");
            await Picture("cafe-window");
            int before = Count("sandwich") + Count("bread_roll");
            await Choose("Sandwich");
            Check(Count("sandwich") + Count("bread_roll") == before + 1, "cafe: a sandwich is bought: " + LifeWindow.Page?.answer);
            await GoTo("market", new Vector3(WorkRooms.Tills[0].x + 1.1f, 0f, WorkRooms.Tills[0].z + 1.0f), 215f);
            await Picture("market");
            await Open("market");
            await Picture("market-window");
            await GoTo("foodbank", new Vector3(-1f, 0f, -5.2f), 180f);
            await Picture("foodbank");
            await Open("foodbank");
            await GoTo("hall", new Vector3(-9f, 0f, -3.6f), 180f);
            await Picture("hall");
            await GoTo("bank", new Vector3(0f, 0f, -4f), 180f);
            await Picture("bank");
            await GoTo("post", new Vector3(0f, 0f, -4f), 180f);
            await Picture("post");
        }

        // ---------------------------------------------------------------- part 6

        private static async Task Work()
        {
            Vector3 board = PublicRooms.JobBoard;
            await GoTo("hall", new Vector3(board.x - 1.5f, 0f, board.z), 90f);
            await Open("jobs");
            await Picture("jobs");
            await Choose("Become harbour");
            await Open("jobs");
            await Choose("Become cafe");
            await GoTo("harbour", new Vector3(0f, 0f, -3.8f), 180f);
            await Open("port");
            await Choose("Start work");
            Check(Life.OnDuty(Me, Jobs.Port), "work: on duty in the harbour");
            await GoTo(LifeWorld.CratePile + new Vector3(-8f, 0.1f, -3f), 80f);
            await Until(() => LifeClient.Task.marker, "a marker for the crates");
            await Picture("crates");
            await GoTo(LifeWorld.CratePile + new Vector3(-2f, 0.1f, 0f), 90f);
            LifeNet.Instance.Ask(LifeAsk.Spot, LifeWorld.TakeCrate);
            await Until(() => Mine.crate, "a crate in the arms");
            await Task.Delay(400);
            await Picture("carrying");
            await GoTo(LifeWorld.BayAt(Mine.bay) + new Vector3(1.8f, 0.1f, 0f), 270f);
            await Picture("warehouse");
            LifeNet.Instance.Ask(LifeAsk.Spot, LifeWorld.PutCrate);
            await Until(() => !Mine.crate, "the crate in its bay");
            Life.ClockOut(Mine);
            await GoTo("cafe", new Vector3(3.8f, 0f, -6.3f), 0f);
            await Open("cafe");
            await Choose("Start work");
            LifeWindow.Close();
            await Until(() => Life.Customers.Count > 0, "a customer", 20f);
            await Task.Delay(8000);
            await Picture("customers");
            await Open("cafe");
            await Picture("serving");
            Life.ClockOut(Mine);
        }

        private static async Task Phone()
        {
            LifeWindow.Close();
            PhoneController phone = PhoneController.Local;
            phone.SetOpen(true);
            phone.SetFocus(true);
            await Frames(20);
            await Picture("phone-home");
            foreach (string app in new[] { PhoneApps.Work, PhoneApps.Fines, PhoneApps.Police, PhoneApps.Welcome, PhoneApps.Company, PhoneApps.CarMarket })
            {
                phone.Window.Open(app);
                await Task.Delay(700);
                await Picture("phone-" + app);
            }
            phone.SetOpen(false);
        }
    }
}
