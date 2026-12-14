using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CityGame.Player;
using CityGame.Server;
using CityGame.Shop;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// City/Run Movement Play Test: first the host's own player, then the online server in Play mode with two real
    /// client programs (City/Build/Test Client and Server). One walks with 0, 50 and 150 ms simulated ping and 2% loss and
    /// then cheats with its clock and its speed; the other one watches how smoothly the first one moves.
    /// </summary>
    [InitializeOnLoad]
    public static class MovementPlayTest
    {
        private const string RunningKey = "CityGame.MovementPlayTest.Running";
        private const float WalkSpeed = 4f;
        private const string Nets = "0 0|50 2|150 2";

        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> Notes = new List<string>();
        private static int checks;
        private static Vector3 open;

        static MovementPlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("City/Run Movement Play Test", priority = 103)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the movement play test.");
                return;
            }
            if (!File.Exists(OnlinePlayTest.ClientExe))
            {
                Debug.LogError("MOVEMENT PLAYTEST: first run City/Build/Test Client and Server.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        private static async void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunningKey, false))
            {
                return;
            }
            SessionState.SetBool(RunningKey, false);
            Failures.Clear();
            Notes.Clear();
            checks = 0;
            Application.runInBackground = true;
            try
            {
                await HostPlayer();
                await TwoClients();
            }
            catch (Exception e)
            {
                Failures.Add("threw " + e.GetType().Name + ": " + e.Message);
            }
            PlayerController.TestMove = Vector2.zero;
            string text = (Failures.Count == 0 ? "MOVEMENT PLAYTEST PASS (" : "MOVEMENT PLAYTEST FAIL (") + checks + " checks, " + Failures.Count + " failed)";
            text += Failures.Count == 0 ? string.Empty : "\n - " + string.Join("\n - ", Failures);
            text += "\nMeasured:\n   " + string.Join("\n   ", Notes);
            if (Failures.Count == 0)
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text);
            }
            EditorApplication.isPlaying = false;
        }

        private static void Check(bool condition, string description)
        {
            checks++;
            if (!condition)
            {
                Failures.Add(description);
            }
        }

        private static async Task HostPlayer()
        {
            await OnlinePlayTest.Until(() => NetworkManager.Singleton != null, "scene");
            NetworkManager.Singleton.StartHost();
            await OnlinePlayTest.Until(() => NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.PlayerObject != null, "host player");
            await Task.Delay(1500);
            Transform player = NetworkManager.Singleton.LocalClient.PlayerObject.transform;
            Vector3 from = player.position;
            float begin = Time.time;
            PlayerController.TestMove = Vector2.up;
            await Task.Delay(1500);
            float expected = (Time.time - begin) * WalkSpeed;
            float walked = Vector3.Distance(from, player.position);
            PlayerController.TestMove = Vector2.zero;
            Check(MoveDelayMeter.Local.Count == 1 && MoveDelayMeter.Local.Frames == 0, "host: walking starts in the same frame");
            Check(Mathf.Abs(walked - expected) < 0.5f, "host: walks " + walked.ToString("F2") + " m, expected " + expected.ToString("F2") + " m");
            await OnlinePlayTest.ResetScene();
        }

        private static async Task TwoClients()
        {
            string walkLog = Path.GetFullPath("Temp/movement-walker.log");
            string watchLog = Path.GetFullPath("Temp/movement-watcher.log");
            File.Delete(walkLog);
            File.Delete(watchLog);
            ServerHost host = await OnlinePlayTest.StartServer(new ServerConfig(), new MemoryStore(() => DateTime.UtcNow));
            Process watcher = OnlinePlayTest.StartClient("register watcher password1;login watcher password1;fps 60;net 100 2;watch 30;wait 120;logout;quit", watchLog);
            Process walker = null;
            try
            {
                await OnlinePlayTest.Until(() => OnlinePlayTest.Player(host, "watcher") != null, "watcher login");
                Transform shop = UnityEngine.Object.FindFirstObjectByType<ShopController>().transform;
                Vector3 inside = shop.TransformPoint(new Vector3(0f, 0.2f, 1.5f));
                string script = "register walker password1;login walker password1;fps 60;net 100 2;wait 3;starts 5;wait 14";
                foreach (string net in Nets.Split('|'))
                {
                    script += ";net " + net + ";wait 2;starts 4;zigzag 5;where;wait 2";
                }
                script += ";net 50 0;wait 1;cheat 3 1;walk 3;cheat 1 1;wait 1;where;wait 2;cheat 1 2;walk 2;cheat 1 1;wait 1;where;wait 2;net 150 2"
                    + string.Format(CultureInfo.InvariantCulture, ";goto {0:F2} {1:F2} 4;where;wait 2", inside.x, inside.z)
                    + ";goto player 3;where;wait 2;net 150 30;wait 1;zigzag 5;wait 2;where;wait 1;logout;quit";
                walker = OnlinePlayTest.StartClient(script, walkLog);
                await OnlinePlayTest.Until(() => OnlinePlayTest.Player(host, "walker") != null, "walker login");

                List<Vector3> places = new List<Vector3>();
                List<float> times = new List<float>();
                NetworkObject player = OnlinePlayTest.Player(host, "walker");
                open = player.transform.position + Vector3.up * 0.1f;
                Transform body = player.transform.GetChild(0);
                UnityEngine.Events.UnityAction record = () =>
                {
                    if (body != null && (times.Count == 0 || times[times.Count - 1] < Time.unscaledTime))
                    {
                        places.Add(body.position);
                        times.Add(Time.unscaledTime);
                    }
                };
                Application.onBeforeRender += record;
                await OnlinePlayTest.Until(() => Said(walkLog, "starts").Count > 0, "first walk", 60f);
                Application.onBeforeRender -= record;
                JudgeSmooth(AutoClient.Judge(places, times), "on the server's own screen", 8f);

                string[] nets = Nets.Split('|');
                for (int i = 0; i < nets.Length; i++)
                {
                    await CompareStop(walkLog, player, i, "simulated " + nets[i].Replace(" ", " ms, ") + "% loss");
                }
                await Cheat(walkLog, player, nets.Length, "cheat clock x3", "clock 3 times too fast");
                await Cheat(walkLog, player, nets.Length + 1, "cheat clock x1 speed x2", "walking 2 times too fast");
                PlayerController controller = player.GetComponent<PlayerController>();
                int parts = nets.Length + 2;
                controller.ServerTeleport(shop.TransformPoint(new Vector3(0f, 0.2f, -7f)), 0f);
                await OnlinePlayTest.Until(() => Said(walkLog, "at ").Count > parts, "walk into the shop", 60f);
                Check(Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(inside.x, inside.z)) < 0.5f,
                    "150 ms: the player walks through the sliding door");
                await CompareStop(walkLog, player, parts, "through the sliding door at 150 ms");
                await CompareStop(walkLog, player, parts + 1, "pushing against another player at 150 ms");
                await CompareStop(walkLog, player, parts + 2, "150 ms and 30% loss");
                Check(controller.Authority.Refused > 0, "cheat: the server refused movement beyond the real time");
                await OnlinePlayTest.Until(() => Said(watchLog, "watched").Count > 0, "watcher", 60f);
            }
            finally
            {
                Finish(walker, 30000);
                Finish(watcher, 0);
            }
            List<string> starts = Said(walkLog, "starts");
            Check(starts.Count == 4, "all walks were measured");
            for (int i = 0; i < starts.Count; i++)
            {
                Notes.Add(starts[i]);
                Check(Number(starts[i], @"worst (\d+)") <= 2f, "own player starts within 2 frames: " + starts[i]);
                Check(Mathf.Abs(Number(starts[i], @"lag (-?\d+)")) <= 60f, "own player is at full speed at once: " + starts[i]);
            }
            List<string> turns = Said(walkLog, "zigzag");
            for (int i = 0; i < turns.Count; i++)
            {
                bool heavyLoss = i == turns.Count - 1;
                Notes.Add((heavyLoss ? "30% loss: " : string.Empty) + turns[i]);
                Check(heavyLoss ? Number(turns[i], @"done, (\d+)") > 0f : Number(turns[i], @"done, (\d+)") <= 3f,
                    (heavyLoss ? "the simulated loss is real and gets corrected: " : "hardly any corrections for an honest player: ") + turns[i]);
            }
            List<string> walks = Said(walkLog, "went");
            Notes.AddRange(walks);
            Check(walks.Count == 2 && Number(walks[0], @", (\d+) corr") <= 5f, "hardly any corrections at the sliding door");
            List<string> watched = Said(watchLog, "watched");
            JudgeSmooth(watched.Count > 0 ? watched[0] : string.Empty, "on another player's screen", 5f);
            Check(starts.TrueForAll(line => Number(line, @"(\d+) corrections") <= 2f), "no corrections while walking straight");
            Check(Said(walkLog, "quit").Count == 1, "the server never disconnected the honest or the cheating player by mistake");
            await OnlinePlayTest.StopServer(host);
        }

        private static void JudgeSmooth(string line, string where, float averageError)
        {
            Notes.Add(where + ": " + line);
            Check(Number(line, @"watched (\d+)") > 100f && Mathf.Abs(Number(line, @"speed ([\d.]+)") - WalkSpeed) < 0.25f
                && Number(line, @"average ([\d.]+)") < averageError, "another player moves smoothly " + where + ": " + line);
        }

        /// <summary>After the client says where it stands, the server must have it at the same place.</summary>
        private static async Task CompareStop(string log, NetworkObject player, int index, string name)
        {
            await OnlinePlayTest.Until(() => Said(log, "at ").Count > index, name + ": stop", 60f);
            float distance = Vector3.Distance(Place(Said(log, "at ")[index]), player.transform.position);
            Notes.Add(name + ": client and server " + (distance * 100f).ToString("F1", CultureInfo.InvariantCulture) + " cm apart after stopping");
            Check(distance < 0.03f, name + ": client and server agree after stopping (" + distance.ToString("F3") + " m apart)");
            // Back to the open street, so the next part does not begin against a wall.
            player.GetComponent<PlayerController>().ServerTeleport(open, player.transform.eulerAngles.y);
        }

        private static async Task Cheat(string log, NetworkObject player, int index, string begin, string name)
        {
            await OnlinePlayTest.Until(() => Said(log, begin).Count > 0, name, 60f);
            List<Vector3> places = new List<Vector3>();
            List<float> times = new List<float>();
            float fastest = 0f;
            int first = 0;
            while (Said(log, "at ").Count <= index && places.Count < 2000)
            {
                places.Add(player.transform.position);
                times.Add(Time.unscaledTime);
                while (times[times.Count - 1] - times[first] > 1f)
                {
                    fastest = Mathf.Max(fastest, Vector3.Distance(places[places.Count - 1], places[first]) / (times[times.Count - 1] - times[first]));
                    first++;
                }
                await Task.Delay(30);
            }
            Notes.Add(name + ": fastest second on the server " + fastest.ToString("F2", CultureInfo.InvariantCulture) + " m/s");
            // One saved-up burst of 0.35 s is allowed, for players whose connection hiccups.
            Check(fastest > 2f && fastest < WalkSpeed * 1.45f, "cheat, " + name + ": the server does not move faster than walking (" + fastest.ToString("F2") + " m/s)");
            await CompareStop(log, player, index, "cheat, " + name);
        }

        private static void Finish(Process client, int milliseconds)
        {
            if (client != null && !client.WaitForExit(milliseconds))
            {
                client.Kill();
            }
        }

        private static Vector3 Place(string line)
        {
            string[] words = line.Split(' ');
            return new Vector3(float.Parse(words[1], CultureInfo.InvariantCulture), float.Parse(words[2], CultureInfo.InvariantCulture), float.Parse(words[3], CultureInfo.InvariantCulture));
        }

        private static float Number(string line, string pattern)
        {
            Match match = Regex.Match(line, pattern);
            return match.Success ? float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : float.NaN;
        }

        /// <summary>The client's own lines that begin with a word.</summary>
        private static List<string> Said(string log, string word)
        {
            List<string> found = new List<string>();
            if (!File.Exists(log))
            {
                return found;
            }
            using (FileStream stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith("[auto] " + word, StringComparison.Ordinal))
                    {
                        found.Add(line.Substring(7));
                    }
                }
            }
            return found;
        }
    }
}
