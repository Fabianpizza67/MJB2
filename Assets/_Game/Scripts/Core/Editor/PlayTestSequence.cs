using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>
    /// Runs the Play mode tests one after the other in an editor that is open with a Game tab (they need one: menus and clicks do not work in
    /// -batchmode): Unity -projectPath ... -executeMethod CityGame.Core.EditorTools.PlayTestSequence.Run (no -batchmode, no -quit). Every test prints
    /// a "... PLAYTEST PASS/FAIL" line; the summary is in Logs/playtests.txt and the editor exits at the end. The state survives the domain
    /// reload of entering Play mode (SessionState).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayTestSequence
    {
        private const string ActiveKey = "CityGame.PlayTestSequence.Active";
        private const string IndexKey = "CityGame.PlayTestSequence.Index";
        private const string StartedKey = "CityGame.PlayTestSequence.Started";
        private const string ResultsKey = "CityGame.PlayTestSequence.Results";
        private const string WaitingKey = "CityGame.PlayTestSequence.Waiting";
        private const double TimeoutSeconds = 1500d;
        private const double StartSeconds = 45d;

        private static readonly string[] Names =
        {
            "Animation", "PhoneHealth", "Movement", "PhoneClick", "Shop", "Cabin", "CarRadio", "CarLook", "Driving", "Roads", "Vehicle", "Island", "IslandPerf", "Life", "MenuLook"
        };

        private static readonly Action[] Starts =
        {
            CityGame.Characters.EditorTools.AnimationPlayTest.Run,
            CityGame.Health.EditorTools.PhoneHealthPlayTest.Run,
            CityGame.Network.Server.EditorTools.MovementPlayTest.Run,
            CityGame.Phones.EditorTools.PhoneClickPlayTest.Run,
            CityGame.Shop.EditorTools.ShopPlayTest.Run,
            CityGame.Vehicles.Editor.CabinPlayTest.Run,
            CityGame.Vehicles.Editor.CabinPlayTest.RunRadio,
            CityGame.Vehicles.EditorTools.CarLookPlayTest.Run,
            CityGame.Vehicles.EditorTools.DrivingPlayTest.Run,
            CityGame.Vehicles.EditorTools.RoadsPlayTest.Run,
            CityGame.Vehicles.EditorTools.VehiclePlayTest.Run,
            CityGame.World.EditorTools.IslandPlayTest.Run,
            CityGame.World.EditorTools.IslandPlayTest.RunPerf,
            CityGame.Life.EditorTools.LifePlayTest.Run,
            CityGame.UI.EditorTools.MenuLookPlayTest.Run
        };

        static PlayTestSequence()
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += UsePort;
        }

        /// <summary>-testport 7877: another port for the host, so that two editors can run tests at the same time.</summary>
        private static void UsePort(PlayModeStateChange change)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-testport");
            if (change != PlayModeStateChange.EnteredPlayMode || at < 0 || at + 1 >= args.Length || !ushort.TryParse(args[at + 1], out ushort port))
            {
                return;
            }
            Unity.Netcode.Transports.UTP.UnityTransport transport = UnityEngine.Object.FindFirstObjectByType<Unity.Netcode.Transports.UTP.UnityTransport>();
            if (transport != null)
            {
                transport.ConnectionData.Port = port;
            }
        }

        private const string OrderKey = "CityGame.PlayTestSequence.Order";

        [MenuItem("City/Run All Play Tests One By One", priority = 120)]
        public static void Run()
        {
            // Only some tests: -playtests Movement,Cabin (names as in the list above).
            string[] args = Environment.GetCommandLineArgs();
            List<int> order = new List<int>();
            for (int a = 0; a < args.Length - 1; a++)
            {
                if (args[a] != "-playtests")
                {
                    continue;
                }
                foreach (string name in args[a + 1].Split(','))
                {
                    int found = Array.IndexOf(Names, name);
                    if (found >= 0)
                    {
                        order.Add(found);
                    }
                }
            }
            if (order.Count == 0)
            {
                for (int i = 0; i < Names.Length; i++)
                {
                    order.Add(i);
                }
            }
            SessionState.SetString(OrderKey, string.Join(",", order));
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(IndexKey, -1);
            SessionState.SetString(ResultsKey, string.Empty);
            SessionState.SetBool(WaitingKey, false);
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Neighbourhood.unity", OpenSceneMode.Single);
        }

        private static void OnLog(string text, string stack, LogType type)
        {
            if (!SessionState.GetBool(ActiveKey, false) || !SessionState.GetBool(WaitingKey, false))
            {
                return;
            }
            bool pass = text.Contains("PLAYTEST PASS");
            bool fail = text.Contains("PLAYTEST FAIL");
            if (!pass && !fail)
            {
                return;
            }
            // A failing test prints its details after the first line; only the first line counts as the result.
            if (SessionState.GetBool(WaitingKey, false))
            {
                SessionState.SetBool(WaitingKey, false);
                string first = text.Split('\n')[0];
                Append(Names[Current()] + ": " + first);
            }
        }

        private static void Append(string line)
        {
            SessionState.SetString(ResultsKey, SessionState.GetString(ResultsKey, string.Empty) + line + "\n");
            Debug.Log("PLAYTESTSEQ " + line);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false) || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            bool waiting = SessionState.GetBool(WaitingKey, false);
            if (waiting)
            {
                double elapsed = EditorApplication.timeSinceStartup - Convert.ToDouble(SessionState.GetString(StartedKey, "0"), System.Globalization.CultureInfo.InvariantCulture);
                if (elapsed > StartSeconds && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    // For example Movement without Builds/Test-Client: it says so in the log and never enters Play mode.
                    SessionState.SetBool(WaitingKey, false);
                    Append(Names[Current()] + ": PLAYTEST FAIL, it did not start (see the log)");
                    return;
                }
                if (elapsed > TimeoutSeconds)
                {
                    SessionState.SetBool(WaitingKey, false);
                    Append(Names[Current()] + ": TIMEOUT after " + (int)elapsed + " s");
                    EditorApplication.isPlaying = false;
                }
                return;
            }
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            int position = SessionState.GetInt(IndexKey, -1) + 1;
            string[] order = SessionState.GetString(OrderKey, string.Empty).Split(',');
            if (position >= order.Length)
            {
                Finish();
                return;
            }
            SessionState.SetInt(IndexKey, position);
            int next = int.Parse(order[position]);
            ShowGameView();
            SessionState.SetBool(WaitingKey, true);
            SessionState.SetString(StartedKey, EditorApplication.timeSinceStartup.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log("PLAYTESTSEQ starting " + Names[next]);
            try
            {
                Starts[next]();
            }
            catch (Exception e)
            {
                SessionState.SetBool(WaitingKey, false);
                Append(Names[next] + ": threw " + e.Message);
            }
        }

        private static int Current()
        {
            string[] order = SessionState.GetString(OrderKey, string.Empty).Split(',');
            return int.Parse(order[SessionState.GetInt(IndexKey, 0)]);
        }

        /// <summary>The play tests need a Game tab that is visible (menus and clicks are drawn and passed on only then).</summary>
        private static void ShowGameView()
        {
            Type type = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            if (type == null)
            {
                return;
            }
            EditorWindow window = EditorWindow.GetWindow(type, false, "Game", true);
            window.Show();
            window.Focus();
        }

        private static void Finish()
        {
            SessionState.SetBool(ActiveKey, false);
            string results = SessionState.GetString(ResultsKey, string.Empty);
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "playtests.txt");
            File.WriteAllText(path, results);
            bool failed = results.Contains("FAIL") || results.Contains("TIMEOUT") || results.Contains("threw");
            Debug.Log("PLAYTESTSEQ DONE\n" + results);
            EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
