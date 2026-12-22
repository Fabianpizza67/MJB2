using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Settings;
using CityGame.World.Interiors;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Run Island Play Test: enters Play mode as host, goes to the island and back, opens and closes doors, looks whether far parts really
    /// go and come back, and measures the neighbourhood and the rooms on Low and High. Prints "ISLAND PLAYTEST PASS/FAIL"; the numbers are in
    /// Logs/island-perf.txt and pictures in Logs/island-*.png.
    /// </summary>
    [InitializeOnLoad]
    public static partial class IslandPlayTest
    {
        private const string RunningKey = "CityGame.IslandPlayTest.Running";

        private static readonly List<string> Failures = new List<string>();
        private static readonly StringBuilder Numbers = new StringBuilder();
        private static int checks;
        private const string PerfKey = "CityGame.IslandPlayTest.Perf";

        static IslandPlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("City/Run Island Play Test", priority = 107)]
        public static void Run()
        {
            Begin(false);
        }

        /// <summary>Only the measurements: run this one alone, nothing else may use the computer.</summary>
        [MenuItem("City/Run Island Performance Test", priority = 108)]
        public static void RunPerf()
        {
            Begin(true);
        }

        private static void Begin(bool perf)
        {
            SessionState.SetBool(PerfKey, perf);
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the island play test.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;
        private static PlayerController Player => PlayerRegistry.Get(Me).GetComponent<PlayerController>();

        private static async void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunningKey, false))
            {
                return;
            }
            SessionState.SetBool(RunningKey, false);
            Failures.Clear();
            Numbers.Clear();
            checks = 0;
            Application.runInBackground = true;
            int quality = QualitySettings.GetQualityLevel();
            int vsync = QualitySettings.vSyncCount;
            bool setup = Voice.VoiceSettings.SetupDone;
            Voice.VoiceSettings.SetupDone = true;
            try
            {
                await Until(() => Net != null, "network");
                await Task.Delay(1000);
                Net.StartHost();
                await Until(() => PlayerRegistry.Get(Me) != null && CityDoorsNet.Instance != null, "host with doors");
                await Until(() => CharacterService.Current.Find(Me) != null && CharacterService.Current.Find(Me).inWorld, "own character in the world");
                if (SessionState.GetBool(PerfKey, false))
                {
                    await Measure();
                    await Travel();
                }
                else
                {
                    await Loading();
                    await Doors();
                    await Homes();
                    await Sounds();
                }
            }
            catch (Exception e)
            {
                Failures.Add("threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            }
            GraphicsSettings.Instance?.SetPreset((GraphicsPreset)Mathf.Clamp(quality, 0, 2));
            QualitySettings.vSyncCount = vsync;
            Voice.VoiceSettings.SetupDone = setup;
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/island-perf.txt", Numbers.ToString());
            Debug.Log("ISLAND PERF\n" + Numbers);
            string text = (Failures.Count == 0 ? "ISLAND PLAYTEST PASS (" : "ISLAND PLAYTEST FAIL (") + checks + " checks)";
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

        private static async Task Until(Func<bool> condition, string what, float seconds = 20f)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            while (!condition())
            {
                if (EditorApplication.timeSinceStartup > end)
                {
                    throw new TimeoutException("waited too long for: " + what);
                }
                await Task.Delay(20);
            }
        }

        private static async Task Go(Vector3 place, float yaw)
        {
            InteriorStreamer.Instance.EnsureSolid(place);
            Player.ServerTeleport(place, yaw);
            typeof(PlayerView).GetField("yaw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(Player.GetComponent<PlayerView>(), yaw);
            await Task.Delay(600);
        }

        private static async Task Loading()
        {
            GraphicsSettings.Instance.SetPreset(GraphicsPreset.Low);
            await Go(new Vector3(-100f, 0.3f, 7f), 90f);
            Check(IslandCellsShown() == 0 || !HouseNear(new Vector3(300f, 0f, 58f)), "loading: the island is not there when you are far in the west");
            int far = IslandWorld.Instance.ShownCells;
            await Go(new Vector3(260f, 0.3f, 7f), 0f);
            await Until(() => IslandWorld.Instance.ShownCells > 20, "the island's cells load", 8f);
            await Task.Delay(1500);
            Check(HouseNear(new Vector3(300f, 0f, 58f)), "loading: the houses are there on the island");
            Check(IslandWorld.Instance.HiddenOldParts > IslandWorld.Instance.OldPartCount / 3, "loading: the far old city is switched off (" + IslandWorld.Instance.HiddenOldParts + " of " + IslandWorld.Instance.OldPartCount + ")");
            Numbers.AppendLine("cells far west (Low): " + far + " of " + IslandWorld.Instance.CellCount + ", on the island: " + IslandWorld.Instance.ShownCells + ", old city parts off there: "
                + IslandWorld.Instance.HiddenOldParts + " of " + IslandWorld.Instance.OldPartCount);
            await Go(new Vector3(-100f, 0.3f, 7f), 90f);
            Check(!HouseNear(new Vector3(300f, 0f, 58f)), "loading: the houses are gone again after leaving");
            Check(InteriorStreamer.Instance.SolidParts == 0, "loading: no rooms are kept with nobody near (" + InteriorStreamer.Instance.SolidParts + ")");
        }

        private static int IslandCellsShown()
        {
            return IslandWorld.Instance.ShownCells;
        }

        private static bool HouseNear(Vector3 place)
        {
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.name == "Houses" && r.bounds.SqrDistance(place) < 4f)
                {
                    return true;
                }
            }
            return false;
        }

        private static async Task Doors()
        {
            IslandBuilding cafe = IslandData.Current.Find("cafe");
            DoorSpec front = null;
            foreach (DoorSpec d in DoorPlan.All)
            {
                front = d.building == cafe && d.kind == DoorKind.Entrance ? d : front;
            }
            await Go(new Vector3(100f, 0.3f, 7f), 0f);
            Check(CityDoorsNet.Instance.ServerToggle(Me, front.index) == null && !CityDoors.IsOpen(front), "doors: too far away does nothing");
            await Go(cafe.World(new Vector3(0f, 0.1f, 1.6f)), 0f);
            Check(InteriorStreamer.Instance.SolidParts > 0 && InteriorStreamer.Instance.SeenParts > 0, "rooms: the cafe is made when somebody stands before it");
            Check(Physics.Raycast(front.Middle + new Vector3(0.3f, 0f, -1f), Vector3.forward, 1.5f, ~0, QueryTriggerInteraction.Ignore), "doors: a closed door is solid");
            CityDoorsNet.Instance.Request(front);
            await Task.Delay(500);
            Check(CityDoors.IsOpen(front) && !Physics.Raycast(front.Middle + new Vector3(0.3f, 0f, -1f), Vector3.forward, 1.5f, ~0, QueryTriggerInteraction.Ignore), "doors: it opens and lets people through");
            await Picture("cafe-door");
            await Go(front.World + Vector3.up * 0.1f, 0f);
            CityDoorsNet.Instance.ServerToggle(Me, front.index);
            Check(CityDoors.IsOpen(front), "doors: it does not close on somebody");
            await Go(cafe.World(new Vector3(0f, 0.1f, -2.6f)), 0f);
            CityDoorsNet.Instance.ServerToggle(Me, front.index);
            Check(!CityDoors.IsOpen(front), "doors: it closes behind you");
            CityDoorsNet.Instance.ServerToggle(Me, front.index);
            await Go(new Vector3(100f, 0.3f, 7f), 0f);
            await Until(() => !CityDoors.IsOpen(front), "doors: a door that was left open closes when nobody is near", 5f);
            Check(true, "doors: left open, closed by itself");
        }

        private static readonly Vector3[] Spots =
        {
            new Vector3(-7f, 0.3f, 7f), new Vector3(185f, 0.3f, 9f), new Vector3(200f, 0.3f, 58f), new Vector3(236f, 0.3f, 23.2f), new Vector3(281f, 0.3f, -26f), new Vector3(-40f, 0.9f, 85.2f),
            new Vector3(405f, 0.3f, 7f), new Vector3(410f, 0.3f, -118f), new Vector3(640f, 0.3f, 7f), new Vector3(780f, 0.3f, 90f), new Vector3(690f, 0.3f, -75f), new Vector3(120f, 0.3f, -166f)
        };

        private static readonly float[] Yaws = { 90f, 80f, 90f, 330f, 335f, 60f, 80f, 90f, 260f, 120f, 80f, 200f };
        private static readonly string[] SpotNames = { "old city spawn", "canal street", "back street", "in the cafe", "in an apartment", "in the town hall", "new town canal", "shopping street", "new town junction", "ferry quay", "police and offices", "farmland" };

        private static async Task Measure()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.Low, GraphicsPreset.High })
            {
                GraphicsSettings.Instance.SetPreset(preset);
                QualitySettings.vSyncCount = 0;
                for (int i = 0; i < Spots.Length; i++)
                {
                    await Go(Spots[i], Yaws[i]);
                    await Task.Delay(1000);
                    int frames = 0;
                    long batches = 0;
                    long draws = 0;
                    long triangles = 0;
                    int last = Time.frameCount;
                    double start = EditorApplication.timeSinceStartup;
                    int first = Time.frameCount;
                    while (EditorApplication.timeSinceStartup - start < 1.2d)
                    {
                        await Task.Delay(10);
                        if (Time.frameCount != last)
                        {
                            last = Time.frameCount;
                            frames++;
                            batches += UnityStats.batches;
                            draws += UnityStats.drawCalls;
                            triangles += UnityStats.triangles;
                        }
                    }
                    double ms = (EditorApplication.timeSinceStartup - start) * 1000d / Math.Max(1, Time.frameCount - first);
                    Numbers.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-5} {1,-18} batches {2,5} draw calls {3,5} triangles {4,8} frame {5:0.00} ms", preset, SpotNames[i],
                        batches / Math.Max(1, frames), draws / Math.Max(1, frames), triangles / Math.Max(1, frames), ms));
                    await Picture(preset + "-" + i);
                }
            }
        }

        /// <summary>From the old city over the bridge into the neighbourhood at 80 km/h: the longest frame says whether loading hitches.</summary>
        private static async Task Travel()
        {
            GraphicsSettings.Instance.SetPreset(GraphicsPreset.Low);
            QualitySettings.vSyncCount = 0;
            await Go(new Vector3(-100f, 0.3f, 13f), 90f);
            await Task.Delay(1500);
            List<float> times = new List<float>();
            double start = EditorApplication.timeSinceStartup;
            int last = Time.frameCount;
            while (true)
            {
                float x = -100f + 28f * (float)(EditorApplication.timeSinceStartup - start);
                if (x > 980f)
                {
                    break;
                }
                Player.ServerTeleport(new Vector3(x, 0.1f, 13f), 90f);
                await Task.Yield();
                if (Time.frameCount != last)
                {
                    last = Time.frameCount;
                    times.Add(Time.unscaledDeltaTime * 1000f);
                }
            }
            times.Sort();
            Check(times.Count > 100, "travel: frames were measured");
            Numbers.AppendLine(string.Format(CultureInfo.InvariantCulture, "drive at 100 km/h over the whole map (Low): middle {0:0.0} ms, 99 % under {1:0.0} ms, longest {2:0.0} ms over {3} frames", times[times.Count / 2],
                times[times.Count * 99 / 100], times[times.Count - 1], times.Count));
            Check(IslandWorld.Instance.ShownCells > 20, "travel: the island came in while driving");
        }

        private static async Task Picture(string name)
        {
            string path = "Logs/island-" + name + ".png";
            File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            await Task.Delay(120);
        }
    }
}
