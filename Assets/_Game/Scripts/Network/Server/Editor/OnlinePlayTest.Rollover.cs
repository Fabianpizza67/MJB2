using System;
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
    /// Gears, a rollover and the recovery with two real clients: A moves the lever through D, N, R and P and drives both ways while B watches;
    /// the server throws the car over, both must see it lying down with the same engine; A gets out and both push, which must go twice as
    /// fast as alone; then a hard roll breaks the engine, both see that, and after a server restart it is still broken.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task RolloverPlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ra_" + tag;
            string b = "Rb_" + tag;
            string logA = Path.GetFullPath("Temp/online-roll-a.log");
            string logB = Path.GetFullPath("Temp/online-roll-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            await Until(() => VehicleService.Exists && VehicleWorldNet.Instance != null, "car service");
            Process clientA = StartClient("register " + a + " password1;login " + a + " password1;fps 60;untilcar;car;wait 3;gear D;drive 0.5 3;brake 6;gear N;gear R;drive 0.4 3;brake 6;gear P;"
                + "untiloff 60;exitcar;wait 4;pushcar 20;untilon 10;untiloff 60 broken;wait 2;quit", logA);
            Process clientB = StartClient("register " + b + " password1;login " + b + " password1;fps 60;untilcar;gearwatch 30;untiloff 60;wait 6;pushcar 20;untilon 10;untiloff 60 broken;wait 2;quit", logB);
            VehicleEntry car = null;
            long carId = 0;
            try
            {
                await Until(() => InWorld(host, a) && InWorld(host, b), "both in the world");
                CharacterEntryOwner(host, a, out long account, out string citizen, out ulong idA);
                Vector3 spot = L.World(new Vector3(-130f, 0.1f, -L.TrackRadius));
                ClearLane(spot);
                car = VehicleService.Current.Create(account, citizen, VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 2, spot, 90f, false);
                carId = car.saved.id;
                await Until(() => car.net != null && car.net.IsSpawned, "car spawned");
                Physics.SyncTransforms();
                PlayerController controllerA = Player(host, a).GetComponent<PlayerController>();
                PlayerController controllerB = Player(host, b).GetComponent<PlayerController>();
                controllerB.ServerTeleport(car.net.transform.TransformPoint(new Vector3(6f, 0f, 0f)), 270f);
                controllerA.ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 270f);
                await Until(() => car.net.Driver == idA, "A gets in as the driver");
                await Until(() => AutoLines(logA).Contains("gear P shows"), "A moved the lever through every position", 90f);
                await Until(() => AutoLines(logB).Contains("gearwatch "), "B watched the gears");

                await Throw(car, 1.12f);
                await Until(() => car.net.Driver == VehicleSeats.Empty, "A gets out of the car that lies down");
                Beside(car, controllerA, 1);
                Beside(car, controllerB, -1);
                await Until(() => AutoLines(logA).Contains("untilon ") && AutoLines(logB).Contains("untilon "), "both push the car back");
                Check(!car.net.Authority.State.tumbling && !car.saved.engineBroken, "rollover: the server has the car on its wheels with a working engine");

                // Through the same door as a real roll, with the speed of a hard one.
                await Throw(car, 1.12f);
                VehicleService.Current.ApplyRoll(car, VehicleConfigStore.Current.rollover.engine_breaks_kmh + 10f);
                await Exited(clientA);
                clientA = null;
                await Exited(clientB);
                clientB = null;
                Check(car.saved.engineBroken, "rollover: a hard roll broke the engine on the server");
            }
            finally
            {
                await Exited(clientA);
                await Exited(clientB);
            }
            CheckRolloverLogs(AutoLines(logA), AutoLines(logB));
            await Task.Delay(1500);
            await StopServer(host);

            host = await StartServer(settings, store);
            await Until(() => VehicleService.Exists && VehicleWorldNet.Instance != null, "car service after the restart");
            VehicleEntry again = null;
            foreach (VehicleEntry entry in VehicleService.Current.Entries)
            {
                again = entry.saved.id == carId ? entry : again;
            }
            Check(again != null && again.saved.engineBroken, "rollover: after a server restart the engine is still broken");
            if (again != null)
            {
                await Until(() => again.net != null && again.net.IsSpawned, "car spawned after the restart");
                await Task.Delay(500);
                Check(!again.net.Authority.State.tumbling && again.net.Status.EngineBroken, "rollover: the car stands on its wheels again and shows the broken engine");
                string said = await host.Admin.Execute("repaircar " + again.saved.plate);
                Check(!again.saved.engineBroken, "rollover: repaircar from the console fixes the engine (" + said + ")");
                VehicleService.Current.Remove(again);
            }
            await StopServer(host);
        }

        /// <summary>A shove from the side, again when the car lands on its wheels, until it lies still.</summary>
        private static async Task Throw(VehicleEntry car, float strength)
        {
            for (int tries = 0; tries < 6 && !car.net.Authority.State.Overturned; tries++)
            {
                VehicleState s = car.net.Authority.State;
                float yaw = s.yaw * Mathf.Deg2Rad;
                Vector2 side = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
                // Towards the middle of the test area, away from the wall around it.
                side *= Vector2.Dot(side, new Vector2(L.Centre.x - s.position.x, L.Centre.z - s.position.z)) < 0f ? -1f : 1f;
                car.net.Authority.Push(side * (car.net.Simulator.Tuning.flipSide * (strength + tries * 0.07f)));
                await Task.Delay(300);
                await Until(() => !car.net.Authority.State.tumbling || car.net.Authority.State.Overturned, "the car stops rolling", 20f);
            }
            Check(car.net.Authority.State.Overturned, "rollover: a shove from the side leaves the car off its wheels (" + car.net.Authority.State.roll.ToString("0") + " degrees)");
        }

        private static void Beside(VehicleEntry car, PlayerController player, int side)
        {
            VehicleState s = car.net.Authority.State;
            Vector3 right = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.right;
            player.ServerTeleport(s.position + right * (side * 2f) + Vector3.up * 0.1f, s.yaw - side * 90f);
        }

        private static void CheckRolloverLogs(string a, string b)
        {
            Check(a.Contains("gear D shows D") && a.Contains("gear N shows N") && a.Contains("gear R shows R") && a.Contains("gear P shows P"), "gears: A sees its own lever in every position");
            Match watched = Regex.Match(b, @"gearwatch (\w*) forward (\d+) back (\d+)");
            Check(watched.Success && Regex.IsMatch(watched.Groups[1].Value, "D.*N.*R.*P"), "gears: B sees the same order (" + watched.Groups[1].Value + ")");
            Check(watched.Success && int.Parse(watched.Groups[2].Value) > 12 && int.Parse(watched.Groups[3].Value) > 6,
                "gears: B sees the car drive forward in D and back in R (" + watched.Groups[2].Value + " and " + watched.Groups[3].Value + " km/h)");
            MatchCollection downA = Regex.Matches(a, @"untiloff yes roll (\d+) engine (\w+)");
            MatchCollection downB = Regex.Matches(b, @"untiloff yes roll (\d+) engine (\w+)");
            Check(downA.Count == 2 && downB.Count == 2, "rollover: both clients see the car go over, twice (" + downA.Count + ", " + downB.Count + ")");
            if (downA.Count == 2 && downB.Count == 2)
            {
                Check(Mathf.Abs(int.Parse(downA[0].Groups[1].Value) - int.Parse(downB[0].Groups[1].Value)) <= 3 && int.Parse(downB[0].Groups[1].Value) > 60,
                    "rollover: it lies the same way for both (" + downA[0].Groups[1].Value + " and " + downB[0].Groups[1].Value + " degrees)");
                Check(downA[0].Groups[2].Value == "fine" && downB[0].Groups[2].Value == "fine" && downA[1].Groups[2].Value == "broken" && downB[1].Groups[2].Value == "broken",
                    "rollover: both see the engine work after the light roll and broken after the hard one");
            }
            Match pushA = Regex.Match(a, @"pushcar stands people (\d) progress (\d+) seconds ([\d.]+)");
            Match pushB = Regex.Match(b, @"pushcar stands people (\d) progress (\d+) seconds ([\d.]+)");
            Check(pushA.Success && pushB.Success && pushA.Groups[1].Value == "2" && pushB.Groups[1].Value == "2", "recovery: both clients see two people pushing and the car go back on its wheels");
            if (pushA.Success && pushB.Success)
            {
                float shortest = Mathf.Min(Seconds(pushA), Seconds(pushB));
                Check(shortest > 2f && shortest < 4.5f, "recovery: with two it goes faster than the 5 seconds of one (" + shortest.ToString("0.0") + " s)");
                Check(int.Parse(pushA.Groups[2].Value) > 60 && int.Parse(pushB.Groups[2].Value) > 60, "recovery: both see the progress bar fill");
            }
            Check(Regex.IsMatch(a, @"untilon yes roll [0-5] ") && Regex.IsMatch(b, @"untilon yes roll [0-5] "), "recovery: the car stands upright for both");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Rollover client A:\n" + a + "\nRollover client B:\n" + b);
            }
        }

        private static float Seconds(Match push)
        {
            return float.Parse(push.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
