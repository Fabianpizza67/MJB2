using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CityGame.Player;
using CityGame.Server;
using CityGame.Vehicles;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Two real clients and one car: A weaves down the test track with a steering wheel's input while B watches, with 0, 50 and 150 ms of
    /// simulated latency on both. The server writes down where the car really went. A must hardly be corrected, and B must see the car on
    /// the same line, without jumps, and standing on the same spot.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static readonly string[] CarNets = { "0 0", "50 2", "150 2" };
        private const float MostOffLine = 0.35f;
        private const float MostJump = 0.5f;
        private const float MostEndApart = 0.1f;

        private static async Task CarSyncPlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Sa_" + tag;
            string b = "Sb_" + tag;
            string logA = Path.GetFullPath("Temp/online-sync-a.log");
            string logB = Path.GetFullPath("Temp/online-sync-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            await Until(() => VehicleService.Exists && VehicleWorldNet.Instance != null, "car service");
            string scriptA = "register " + a + " password1;login " + a + " password1;fps 60;untilcar;car;wait 6";
            string scriptB = "register " + b + " password1;login " + b + " password1;fps 60;untilcar";
            foreach (string net in CarNets)
            {
                scriptA += ";net " + net + ";wait 4;weave 0.55 7 0.12;brake 8;wait 4";
                scriptB += ";net " + net + ";carwatch 60";
            }
            Process clientA = StartClient(scriptA + ";quit", logA);
            Process clientB = StartClient(scriptB + ";quit", logB);
            VehicleEntry car = null;
            List<List<Vector3>> truth = new List<List<Vector3>>();
            try
            {
                await Until(() => InWorld(host, a) && InWorld(host, b), "both in the world");
                CharacterEntryOwner(host, a, out long account, out string citizen, out ulong idA);
                Vector3 spot = L.World(new Vector3(-130f, 0.1f, -L.TrackRadius));
                car = VehicleService.Current.Create(account, citizen, VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 2, spot, 90f, false);
                await Until(() => car.net != null && car.net.IsSpawned, "car spawned");
                Physics.SyncTransforms();
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(new Vector3(6f, 0f, 0f)), 270f);
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 270f);
                await Until(() => car.net.Driver == idA, "A gets in as the driver");
                for (int i = 0; i < CarNets.Length; i++)
                {
                    truth.Add(await Follow(car, "simulated " + CarNets[i]));
                    // Back to the start of the straight, once B has seen it stand for a second.
                    await Task.Delay(2500);
                    car.net.ServerPlace(spot, 90f);
                    Physics.SyncTransforms();
                }
            }
            finally
            {
                await Exited(clientA);
                await Exited(clientB);
                if (car != null && VehicleService.Exists)
                {
                    VehicleService.Current.Remove(car);
                }
            }
            Compare(AutoLines(logA), AutoLines(logB), truth);
            await StopServer(host);
        }

        private static bool InWorld(ServerHost host, string name)
        {
            return Player(host, name) != null && Entry(host, name) != null && Entry(host, name).inWorld;
        }

        private static void CharacterEntryOwner(ServerHost host, string name, out long account, out string citizen, out ulong client)
        {
            CityGame.Characters.CharacterEntry entry = Entry(host, name);
            account = entry.accountId;
            citizen = entry.record.citizenNumber;
            client = entry.clientId;
        }

        /// <summary>The server's own path of the car, from its first movement until it stands again.</summary>
        private static async Task<List<Vector3>> Follow(VehicleEntry car, string what)
        {
            List<Vector3> path = new List<Vector3> { car.net.Authority.State.position };
            await Until(() => car.net.Authority.State.SpeedKmh > 1f, "car moves, " + what);
            double stands = 0d;
            double limit = UnityEditor.EditorApplication.timeSinceStartup + 40d;
            while (UnityEditor.EditorApplication.timeSinceStartup < limit)
            {
                VehicleState s = car.net.Authority.State;
                path.Add(s.position);
                double now = UnityEditor.EditorApplication.timeSinceStartup;
                stands = s.SpeedKmh > 0.1f ? 0d : stands > 0d ? stands : now;
                if (stands > 0d && now - stands > 0.5d)
                {
                    return path;
                }
                await Task.Delay(10);
            }
            throw new TimeoutException("the car never stopped, " + what);
        }

        private static void Compare(string a, string b, List<List<Vector3>> truth)
        {
            MatchCollection drives = Regex.Matches(a, @"weave top (\d+) kmh corrections (\d+) largest (\d+) mm");
            MatchCollection views = Regex.Matches(b, @"carwatch jump (-?\d+) mm end (-?\d+),(-?\d+) path([ \-,\d]*)");
            Check(drives.Count == CarNets.Length && views.Count == CarNets.Length, "car sync: both clients finished every part (" + drives.Count + ", " + views.Count + ")");
            string summary = string.Empty;
            for (int i = 0; i < Mathf.Min(drives.Count, views.Count, truth.Count); i++)
            {
                string label = "car sync, " + CarNets[i].Replace(" ", " ms and ") + " % loss: ";
                int top = int.Parse(drives[i].Groups[1].Value);
                int corrections = int.Parse(drives[i].Groups[2].Value);
                float jump = int.Parse(views[i].Groups[1].Value) / 1000f;
                float worst = 0f;
                int samples = 0;
                foreach (string pair in views[i].Groups[4].Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] xz = pair.Split(',');
                    worst = Mathf.Max(worst, OffLine(truth[i], new Vector2(int.Parse(xz[0]) / 1000f, int.Parse(xz[1]) / 1000f)));
                    samples++;
                }
                Vector3 end = truth[i][truth[i].Count - 1];
                float apart = Vector2.Distance(new Vector2(end.x, end.z), new Vector2(int.Parse(views[i].Groups[2].Value) / 1000f, int.Parse(views[i].Groups[3].Value) / 1000f));
                float swing = 0f;
                foreach (Vector3 p in truth[i])
                {
                    swing = Mathf.Max(swing, Mathf.Abs(p.z - truth[i][0].z));
                }
                Check(top > 45 && swing > 0.5f && samples > 50, label + "A weaves at " + top + " km/h, " + swing.ToString("0.0") + " m sideways, B saw " + samples + " positions");
                Check(corrections <= 4, label + "the driver is hardly corrected (" + corrections + " times)");
                Check(worst < MostOffLine, label + "B sees the car on the server's line (at most " + (worst * 100f).ToString("0") + " cm off)");
                Check(jump < MostJump, label + "B sees no jumps (" + (jump * 100f).ToString("0") + " cm)");
                Check(apart < MostEndApart, label + "the car stands on the same spot for both (" + (apart * 100f).ToString("0.0") + " cm)");
                summary += "\n" + label + top + " km/h, " + corrections + " corrections (largest so far " + drives[i].Groups[3].Value + " mm), B at most "
                    + (worst * 100f).ToString("0.0") + " cm off the line, biggest jump " + (jump * 100f).ToString("0.0") + " cm, end " + (apart * 100f).ToString("0.0") + " cm apart";
            }
            UnityEngine.Debug.Log("CAR SYNC" + summary);
        }

        private static float OffLine(List<Vector3> path, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 from = new Vector2(path[i - 1].x, path[i - 1].z);
                Vector2 step = new Vector2(path[i].x, path[i].z) - from;
                float t = step.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - from, step) / step.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector2.Distance(p, from + step * t));
            }
            return best;
        }
    }
}
