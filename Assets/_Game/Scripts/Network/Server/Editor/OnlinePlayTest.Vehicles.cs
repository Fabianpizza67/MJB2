using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Server;
using CityGame.Vehicles;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// The car part of the online play test, with real test clients: A gets in its car on the test pad, drives and brakes; then cheats
    /// (four times the power on its own computer) and the server must not believe it; A gets out, locks the car with the key; B (no key)
    /// is refused; A gets back in and disconnects while driving: the server takes A out, keeps the car and saves where it stands.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task VehiclePlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ca_" + tag;
            string b = "Cb_" + tag;
            string logA = Path.GetFullPath("Temp/online-car-a.log");
            string logB = Path.GetFullPath("Temp/online-car-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            await Until(() => VehicleService.Exists && VehicleWorldNet.Instance != null, "car service");
            Process clientA = StartClient("register " + a + " password1;login " + a + " password1;untilcar;car;drive 1 5;brake 4;carcheat 4;drive 1 5;brake 4;"
                + "carcheat 1;exitcar;lockcar;wait 20;car;drive 0.6 2;quit", logA);
            Process clientB = null;
            VehicleEntry car = null;
            try
            {
                await Until(() => Player(host, a) != null && Entry(host, a) != null && Entry(host, a).inWorld, "A in the world");
                CharacterEntry entryA = Entry(host, a);
                ulong idA = entryA.clientId;
                // On the south straight of the test track, heading east: about 320 m of asphalt ahead (grass brakes far worse).
                Vector3 spot = L.World(new Vector3(-130f, 0.1f, -L.TrackRadius));
                ClearLane(spot);
                car = VehicleService.Current.Create(entryA.accountId, entryA.record.citizenNumber, VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 2,
                    spot, 90f, false);
                await Until(() => car.net != null && car.net.IsSpawned, "car spawned");
                Physics.SyncTransforms();
                PlayerController controllerA = Player(host, a).GetComponent<PlayerController>();
                controllerA.ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 270f);
                await Until(() => car.net.Driver == idA, "A gets in as the driver");
                Check(controllerA.Mount != null, "car: the server rides A along");
                Vector3 start = car.net.Authority.State.position;
                double t0 = UnityEditor.EditorApplication.timeSinceStartup;
                float legitTop = await TopSpeed(car, t0 + 0.5, t0 + 8.5);
                float travelled = Vector3.Distance(start, car.net.Authority.State.position);
                Check(legitTop > 40f && travelled > 30f, "car: A drives (" + legitTop.ToString("0") + " km/h, " + travelled.ToString("0") + " m)");
                float cheatTop = await TopSpeed(car, t0 + 10.8, t0 + 16.5);
                Check(cheatTop < legitTop * 1.15f + 5f, "car: the server ignores the power cheat (" + legitTop.ToString("0") + " then " + cheatTop.ToString("0") + " km/h)");
                await Until(() => car.net.Driver == VehicleSeats.Empty && controllerA.Mount == null, "A gets out");
                await Until(() => car.net.Locked, "A locks the car with the key");

                clientB = StartClient("register " + b + " password1;login " + b + " password1;untilcar;car;wait 1;quit", logB);
                await Until(() => Player(host, b) != null && Entry(host, b) != null && Entry(host, b).inWorld, "B in the world");
                Physics.SyncTransforms();
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[1]), 90f);
                await Exited(clientB);
                clientB = null;
                Check(car.net.Seats.Count == 0 && car.net.Locked, "lock: B, without the key, cannot get in");

                await Until(() => car.net.Driver == idA, "A gets back in (the key unlocks)", 40f);
                Check(!car.net.Locked, "lock: getting in with the key unlocks the car");
                await Until(() => Entry(host, a) == null, "A disconnects in the car");
                await Task.Delay(500);
                Check(car.net.IsSpawned && car.net.Seats.Count == 0, "disconnect: the car stays and its seat is freed");
                if (store is MemoryStore memory)
                {
                    await Until(() => car.net.Authority.State.SpeedKmh < 8f, "the empty car slows down to a creep (engine on, in gear, nobody holds it)");
                    // It never comes to rest, so the save of every minute has to pick it up.
                    SavedVehicle saved = null;
                    double end = UnityEditor.EditorApplication.timeSinceStartup + 70d;
                    do
                    {
                        await Task.Delay(500);
                        saved = memory.LoadVehicles().vehicles.Find(v => v.id == car.saved.id);
                    }
                    while (UnityEditor.EditorApplication.timeSinceStartup < end
                        && (saved == null || Vector3.Distance(new Vector3(saved.x, saved.y, saved.z), car.net.Authority.State.position) >= 12f));
                    Check(saved != null && Vector3.Distance(new Vector3(saved.x, saved.y, saved.z), car.net.Authority.State.position) < 12f,
                        "disconnect: the car is saved where it is, within a creeping car's distance (saved " + (saved != null ? saved.x + " " + saved.y + " " + saved.z : "nothing")
                        + ", now " + car.net.Authority.State.position + ", " + car.net.Authority.State.SpeedKmh.ToString("0.0") + " km/h)");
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
            CheckCarLogs(logA, logB);
            await StopServer(host);
        }

        /// <summary>
        /// Removes cars an earlier test run left on the straight because it was stopped halfway: they stay in the test database and block the
        /// drive. This test only ever runs on the memory store and on a database whose name ends with _test.
        /// </summary>
        private static void ClearLane(Vector3 spot)
        {
            foreach (VehicleEntry entry in new System.Collections.Generic.List<VehicleEntry>(VehicleService.Current.Entries))
            {
                if (Mathf.Abs(entry.saved.z - spot.z) < 8f && entry.saved.x > spot.x - 10f && entry.saved.x < spot.x + 350f)
                {
                    VehicleService.Current.Remove(entry);
                }
            }
        }

        /// <summary>The highest speed the server's own simulation reaches between two editor times.</summary>
        private static async Task<float> TopSpeed(VehicleEntry car, double from, double until)
        {
            float top = 0f;
            while (UnityEditor.EditorApplication.timeSinceStartup < until)
            {
                if (UnityEditor.EditorApplication.timeSinceStartup >= from && car.net != null && car.net.Authority != null)
                {
                    top = Mathf.Max(top, car.net.Authority.State.SpeedKmh);
                }
                await Task.Delay(20);
            }
            return top;
        }

        private static void CheckCarLogs(string logA, string logB)
        {
            string a = AutoLines(logA);
            string b = AutoLines(logB);
            Check(a.Contains("car in seat 0 driver True"), "client: A drives its car");
            Check(a.Contains("exitcar out"), "client: A got out");
            Check(a.Contains("lockcar True"), "client: A sees the car locked");
            Check(b.Contains("car refused"), "client: B is refused the locked car");
            int first = a.IndexOf("drive top ", StringComparison.Ordinal);
            int second = first >= 0 ? a.IndexOf("drive top ", first + 1, StringComparison.Ordinal) : -1;
            Check(second > 0 && Corrections(a, second) > Corrections(a, first), "client: the cheating car was corrected by the server");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Car client A:\n" + a + "\nCar client B:\n" + b);
            }
        }

        private static int Corrections(string lines, int at)
        {
            if (at < 0)
            {
                return -1;
            }
            int start = lines.IndexOf("corrections ", at, StringComparison.Ordinal);
            if (start < 0)
            {
                return -1;
            }
            start += 12;
            int end = start;
            while (end < lines.Length && char.IsDigit(lines[end]))
            {
                end++;
            }
            return int.TryParse(lines.Substring(start, end - start), out int value) ? value : -1;
        }
    }
}
