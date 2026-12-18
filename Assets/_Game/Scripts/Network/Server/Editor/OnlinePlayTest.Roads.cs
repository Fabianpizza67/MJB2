using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Server;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Car step 1 with two real clients: both see the same traffic lights as the server; A installs its car's brand app and finds and opens
    /// the car with it, B cannot; the car opens by itself when A walks up and locks when A leaves; a part comes off for both; after a
    /// restart of the server the part is still gone and auto-unlock still on.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private const int LightSamples = 45;

        private static async Task RoadsPlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ra_" + tag;
            string b = "Rb_" + tag;
            string logA = Path.GetFullPath("Temp/online-roads-a.log");
            string logB = Path.GetFullPath("Temp/online-roads-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            await Until(() => VehicleService.Exists, "car service");
            Process clientA = null;
            Process clientB = null;
            VehicleEntry car = null;
            string plate = null;
            const string app = "car_corvane";
            try
            {
                clientA = StartClient("register " + a + " password1;login " + a + " password1;untilcar;installapp " + app + ";installapp car_astrel;carapp " + app + " find on;carapp " + app
                    + " lock off;carapp " + app + " lock on;carapp " + app + " auto on;untilparts 1;lights " + LightSamples + ";untilparts 0;wait 120;quit", logA);
                await Until(() => InWorld(host, a), "A in the world");
                CharacterEntry entryA = Entry(host, a);
                Vector3 spot = L.World(new Vector3(-110f, 0.1f, 0f));
                car = VehicleService.Current.Create(entryA.accountId, entryA.record.citizenNumber, VehicleConfigStore.Current.ModelIndex("corvane_eq"), 2, spot, 90f, true);
                plate = car.saved.plate;
                await Until(() => car.net != null && car.net.IsSpawned, "car spawned");
                // B knows the number of A's car and asks for it anyway.
                clientB = StartClient("register " + b + " password1;login " + b + " password1;untilcar;untilsignal;installapp " + app + ";carapp " + app + " lock off " + car.saved.id
                    + ";untilparts 1;lights " + LightSamples + ";untilparts 0;wait 120;quit", logB);
                await Until(() => InWorld(host, b), "B in the world");
                Physics.SyncTransforms();
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(new Vector3(-7f, 0f, 2f)), 0f);
                await Until(() => AutoLines(logB).Contains("untilcar " + plate), "B sees the car");
                PlayerController walker = Player(host, a).GetComponent<PlayerController>();
                walker.ServerTeleport(car.net.transform.TransformPoint(new Vector3(7f, 0f, 0f)), 0f);
                await Until(() => AutoLines(logA).Contains("carapp auto"), "A uses the app");
                await Until(() => AutoLines(logB).Contains("carapp lock"), "B tries it too");
                Check(car.saved.autoUnlock && car.net.Locked, "brand app: A locked the car and switched auto-unlock on; B could not open it");

                walker.ServerTeleport(car.net.transform.TransformPoint(new Vector3(2.5f, 0f, 0f)), 0f);
                await Until(() => !car.net.Locked, "the car opens when A comes close", 10f);
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(new Vector3(-2.5f, 0f, 0f)), 0f);
                walker.ServerTeleport(car.net.transform.TransformPoint(new Vector3(12f, 0f, 0f)), 0f);
                await Until(() => car.net.Locked, "the car locks when A leaves", 10f);
                await Task.Delay(1000);
                Check(car.net.Locked, "auto-unlock: B standing next to it does not open it");

                Check((await host.Admin.Execute("detachpart " + plate + " roof")).StartsWith("Unknown part") && (await host.Admin.Execute("detachpart XX-000-X hood")).Length > 0
                    && car.saved.missingParts == 0, "console: detachpart refuses an unknown part and plate");
                Check((await host.Admin.Execute("detachpart " + plate + " front_bumper")).Contains("came off") && car.saved.missingParts == 1, "console: detachpart takes the bumper off");
                await Until(() => Lights(logA).Count >= LightSamples && Lights(logB).Count >= LightSamples, "both write down the lights", 90f);
                CompareLights(Lights(logA), Lights(logB));
                Check((await host.Admin.Execute("restoreparts " + plate)).Contains("back on") && car.saved.missingParts == 0, "console: restoreparts");
                await Until(() => AutoLines(logA).Contains("untilparts 0 is 0") && AutoLines(logB).Contains("untilparts 0 is 0"), "both see the bumper back");
                await host.Admin.Execute("detachpart " + plate + " door_front_left");
                Stop(clientA);
                Stop(clientB);
                await StopServer(host);
                host = await StartServer(settings, store);
                await Until(() => VehicleService.Exists, "car service after the restart");
                car = null;
                await Until(() => (car = FindPlate(plate)) != null && car.net != null && car.net.IsSpawned, "the car is back");
                Check(car.saved.missingParts == (1 << VehicleLooseParts.DoorFrontLeft | 1 << VehicleLooseParts.MirrorLeft) && car.net.MissingParts == car.saved.missingParts,
                    "restart: the door is still gone, with its mirror (" + VehicleService.PartNames(car.saved.missingParts) + ")");
                Check(car.saved.autoUnlock, "restart: auto-unlock is still on");
            }
            finally
            {
                Stop(clientA);
                Stop(clientB);
                if (car != null && VehicleService.Exists)
                {
                    VehicleService.Current.Remove(car);
                }
            }
            string saidA = AutoLines(logA);
            string saidB = AutoLines(logB);
            Check(saidA.Contains("installapp " + app + " ok") && saidA.Contains("installapp car_astrel refused"), "client: A installs the app of its own car, not another brand's");
            Check(saidA.Contains("carapp find on ok") && saidB.Contains("untilsignal True"), "client: A finds its car and B sees the lights flash");
            Check(saidA.Contains("carapp lock off ok") && saidA.Contains("carapp lock on ok") && saidA.Contains("carapp auto on ok"), "client: lock, unlock and auto-unlock work from the phone");
            Check(saidB.Contains("installapp " + app + " refused") && saidB.Contains("carapp lock off refused"), "client: B has no such car: no app, and the server refuses the command");
            Check(saidA.Contains("untilparts 1 is 1") && saidB.Contains("untilparts 1 is 1"), "client: both see the bumper come off");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Roads client A:\n" + saidA + "\nRoads client B:\n" + saidB);
            }
            await StopServer(host);
        }

        private static VehicleEntry FindPlate(string plate)
        {
            foreach (VehicleEntry entry in VehicleService.Current.Entries)
            {
                if (entry.saved.plate == plate)
                {
                    return entry;
                }
            }
            return null;
        }

        private static Dictionary<long, string> Lights(string log)
        {
            Dictionary<long, string> seen = new Dictionary<long, string>();
            foreach (Match m in Regex.Matches(AutoLines(log), @"lights (\d+) ([A-Za-z]+)"))
            {
                seen[long.Parse(m.Groups[1].Value)] = m.Groups[2].Value;
            }
            return seen;
        }

        private static void CompareLights(Dictionary<long, string> a, Dictionary<long, string> b)
        {
            int together = 0;
            int different = 0;
            int wrong = 0;
            HashSet<string> states = new HashSet<string>();
            foreach (KeyValuePair<long, string> seen in a)
            {
                wrong += seen.Value == TrafficLights.Describe(seen.Key + 0.5d) ? 0 : 1;
                states.Add(seen.Value);
                if (b.TryGetValue(seen.Key, out string other))
                {
                    together++;
                    different += other == seen.Value ? 0 : 1;
                }
            }
            Check(together >= LightSamples / 2 && different == 0 && wrong == 0 && states.Count > 5,
                "traffic lights: two clients show the same at " + together + " moments, also the same as the server (" + states.Count + " different pictures, " + different + " differences, " + wrong + " wrong)");
        }
    }
}
