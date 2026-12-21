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
    /// The inside of a car with two real clients: A drives, B sits next to A. Engine, windows, wipers and belts look the same on both and on
    /// the server, B cannot use what belongs to the driver, only the owner changes the materials, and
    /// the interior is still there after a restart of the server.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task CabinPlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ia_" + tag;
            string b = "Ib_" + tag;
            string logA = Path.GetFullPath("Temp/online-cabin-a.log");
            string logB = Path.GetFullPath("Temp/online-cabin-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            await Until(() => VehicleService.Exists, "car service");
            int engine = (int)CabinAction.Engine;
            int window = (int)CabinAction.Window;
            int wipers = (int)CabinAction.Wipers;
            int belt = (int)CabinAction.Belt;
            Process clientA = null;
            Process clientB = null;
            VehicleEntry car = null;
            try
            {
                // "engine windows wipers belts": A starts the engine, opens the own window, wipes fast and puts the belt on; B opens the right window.
                clientA = StartClient("register " + a + " password1;login " + a + " password1;untilcar;car;cabin " + engine + " 1;cabin " + window + " 0;cabin " + wipers + " 2;cabin " + belt
                    + " 0;interior 0 1;interior 1 4;untilcabin 1 3 2 3;cabinstate;wait 6;exitcar;untilcabin 1 3 2 2;wait 120;quit", logA);
                await Until(() => InWorld(host, a), "A in the world");
                CharacterEntry entryA = Entry(host, a);
                Vector3 spot = L.World(new Vector3(-110f, 0.1f, 0f));
                car = VehicleService.Current.Create(entryA.accountId, entryA.record.citizenNumber, VehicleConfigStore.Current.ModelIndex("corvane_eq"), 2, spot, 90f, false);
                string plate = car.saved.plate;
                await Until(() => car.net != null && car.net.IsSpawned, "car spawned");
                Physics.SyncTransforms();
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 0f);
                await Until(() => car.net.Cabin.EngineOn && car.net.Cabin.Belted(0), "A starts the car and wears the belt");
                clientB = StartClient("register " + b + " password1;login " + b + " password1;untilcar;car;cabin " + engine + " 0;cabin " + wipers + " 0;cabin " + window + " 1;cabin " + window
                    + " 0;interior 0 0;cabin " + belt + " 0;untilcabin 1 3 2 3;cabinstate;untilcabin 1 3 2 2;wait 120;quit", logB);
                await Until(() => InWorld(host, b), "B in the world");
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[1]), 0f);
                await Until(() => car.net.Cabin.Belted(1), "B wears the belt");
                VehicleCabin now = car.net.Cabin;
                Check(now.EngineOn && now.windows == 3 && now.wipers == 2 && now.belts == 3, "cabin: the server has the engine on, two windows open, the wipers fast and two belts on");
                Check(car.net.Interior.seat == CarInterior.Leather && car.net.Interior.seatColour == 4, "cabin: the owner changed the seats");
                await Until(() => AutoLines(logA).Contains("untilcabin 1 3 2 2") && AutoLines(logB).Contains("untilcabin 1 3 2 2"), "A gets out and B sees it", 40f);
                Check(car.net.Cabin.EngineOn && car.net.Cabin.wipers == 2 && car.net.Cabin.windows == 3 && car.net.Cabin.belts == 2, "cabin: the engine keeps running when the driver gets out");
                string interior = car.net.Interior.ToText();
                Stop(clientA);
                Stop(clientB);
                await StopServer(host);
                host = await StartServer(settings, store);
                await Until(() => VehicleService.Exists, "car service after the restart");
                car = null;
                await Until(() => (car = FindPlate(plate)) != null && car.net != null && car.net.IsSpawned, "the car is back");
                Check(car.net.Interior.ToText() == interior && car.saved.interior == interior, "restart: the interior is still " + interior);
                Check(!car.net.Cabin.EngineOn && car.net.Cabin.belts == 0, "restart: the engine is off");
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
            Check(saidA.Contains("cabin " + belt + " 1 1 2 1") && saidA.Contains("interior 1,4,"), "client: A sees its own buttons work");
            Check(saidB.Contains("car in seat 1") && saidB.Contains("cabin " + engine + " 1 1 2 1") && saidB.Contains("cabin " + wipers + " 1 1 2 1"),
                "client: B next to A sees the same, and cannot stop the engine or the wipers");
            string own = "[auto] cabin " + window + " 1 3 2 1";
            Check(saidB.IndexOf(own, StringComparison.Ordinal) >= 0 && saidB.IndexOf(own, StringComparison.Ordinal) != saidB.LastIndexOf(own, StringComparison.Ordinal), "client: B opens its own window, not the driver's");
            Check(saidB.Contains("interior 1,4,"), "client: B sees the new seats and cannot change them");
            Check(saidA.Contains("untilcabin 1 3 2 3 is 1 3 2 3") && saidB.Contains("untilcabin 1 3 2 3 is 1 3 2 3"), "client: both see all of it at the same time");
            Check(saidA.Contains("untilcabin 1 3 2 2 is 1 3 2 2") && saidB.Contains("untilcabin 1 3 2 2 is 1 3 2 2"), "client: both see the engine and wipers stay on");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Cabin client A:\n" + saidA + "\nCabin client B:\n" + saidB);
            }
            await StopServer(host);
        }
    }
}
