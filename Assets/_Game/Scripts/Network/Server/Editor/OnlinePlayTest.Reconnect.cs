using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.Economy;
using CityGame.Homes;
using CityGame.Life;
using CityGame.Player;
using CityGame.Server;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// A game that is killed and started again: the account comes back at once, with everything once. And an account that is really in the game twice.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task ReconnectPlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ra_" + tag;
            string b = "Rb_" + tag;
            string logTwice = Path.GetFullPath("Temp/online-reconnect-twice.log");
            string logB = Path.GetFullPath("Temp/online-reconnect-b.log");
            ServerHost host = await StartServer(settings, store);
            Process clientA = StartClient("register " + a + " password1;login " + a + " password1;wait 120;quit", Path.GetFullPath("Temp/online-reconnect-a.log"));
            Process clientB = StartClient("register " + b + " password1;login " + b + " password1;wait 120;quit", logB);
            Process twice = null;
            try
            {
                LifeWorld life = LifeWorld.Current;
                bool Here(string name) => Entry(host, name) != null && Entry(host, name).inWorld && life.Player(host.Sessions.FindName(name).clientId) != null;
                await Until(() => Here(a) && Here(b), "both in the world");
                await Task.Delay(1000);

                // Really twice: the second one is told why, and the first notices nothing.
                Stopwatch watch = Stopwatch.StartNew();
                twice = StartClient("login " + b + " password1;wait 1;quit", logTwice);
                await Until(() => File.Exists(logTwice) && AutoLines(logTwice).Contains("login "), "an answer for the second login", 30f);
                Check(AutoLines(logTwice).Contains("login refused") && AutoLines(logTwice).Contains("on another computer"), "twice: refused with a clear text");
                Check(Here(b), "twice: the first one stays in the game");

                // At work as police, in a car, with things in the pockets.
                ulong idA = host.Sessions.FindName(a).clientId;
                LifePlayer officer = life.Player(idA);
                long owner = officer.owner;
                LifeChange change = new LifeChange();
                life.Items.Give(owner, "apple", 3, change);
                life.Items.Done(owner, change);
                LifeChange licence = new LifeChange();
                life.Cars.GiveLicence(owner, licence);
                life.Store(licence);
                life.TakeJob(owner, Jobs.Police);
                string started = life.ClockIn(officer, Jobs.Police);
                Pack pack = life.Items.PackOf(owner);
                Check(officer.duty == Jobs.Police && pack.Count("pistol") == 1, "crash: at work with the gear: " + started);
                // On the car park at the ferry.
                Vector3 spot = new Vector3(781f, 0.3f, 75f);
                VehicleEntry car = VehicleService.Current.Create(owner, Entry(host, a).record.citizenNumber, VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 2, spot, 90f, false);
                await Until(() => car.net != null && car.net.IsSpawned, "car spawned");
                Physics.SyncTransforms();
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 0f);
                await Task.Delay(500);
                string entered = VehicleService.Current.TryEnter(car.net, idA, 1);
                await Task.Delay(500);
                Check(VehicleService.Current.SeatOf(idA, out _) == 0, "crash: behind the wheel " + entered);
                string wallet = Entry(host, a).wallet;
                long money = Wallets.Service.GetCash(wallet) + Wallets.Service.GetBank(wallet);
                int leftBefore = Lines(host, "logout", a);

                Stop(clientA);
                watch.Restart();
                clientA = StartClient("login " + a + " password1;wait 120;quit", Path.GetFullPath("Temp/online-reconnect-a2.log"));
                await Until(() => host.Sessions.FindName(a) != null && host.Sessions.FindName(a).clientId != idA && Here(a), "A back after a killed game", 25f);
                double back = watch.Elapsed.TotalSeconds;
                idA = host.Sessions.FindName(a).clientId;
                await Task.Delay(1500);
                UnityEngine.Debug.Log("RECONNECT back in the world " + back.ToString("F1") + " s after the kill (starting the game included)");
                Check(back < 15d, "crash: back at once (" + back.ToString("F1") + " s)");
                Check(Here(b) && !AutoLines(logB).Contains("lost"), "crash: the other player notices nothing");
                pack = life.Items.PackOf(owner);
                Check(pack.Count("apple") == 3 && pack.Count("pistol") == 0 && life.Player(idA).duty.Length == 0, "crash: own things once, the gear back in the locker, not at work any more");
                Check(Wallets.Service.GetCash(wallet) + Wallets.Service.GetBank(wallet) == money, "crash: the same money");
                Check(VehicleService.Current.SeatOf(idA, out _) < 0 && car.net.Seats[0] == VehicleSeats.Empty, "crash: the car is empty");
                float far = (Player(host, a).transform.position - car.net.transform.position).magnitude;
                Check(LeftBehindNet.Instance.Count == 0 && far < 12f, "crash: at the same place, without a second body (" + far.ToString("F1") + " m, " + LeftBehindNet.Instance.Count + " bodies)");
                await Stored(host, a);
                Check(Lines(host, "logout", a) == leftBefore + 1, "crash: went out exactly once");

                // In prison: the time runs on, and nobody logs in this time.
                await host.Admin.Execute("sentence " + a + " 20 test");
                await Task.Delay(500);
                float hunger = life.Of(owner).hunger;
                Stop(clientA);
                watch.Restart();
                await Until(() => host.Sessions.FindName(a) == null, "a silent connection ends by itself", 20f);
                Check(watch.Elapsed.TotalSeconds < 12.5d, "silence: out after about 10 seconds (" + watch.Elapsed.TotalSeconds.ToString("F1") + " s)");
                float left = life.Of(owner).hunger;
                clientA = StartClient("login " + a + " password1;wait 60;quit", Path.GetFullPath("Temp/online-reconnect-a3.log"));
                await Until(() => Here(a), "A back in prison", 25f);
                await Task.Delay(1200);
                Check(life.IsDetained(owner) && LawRooms.InPrisonBlock(Player(host, a).transform.position), "silence: still in the cell");
                Check(left <= hunger && Mathf.Abs(life.Of(owner).hunger - left) < 0.2f, "silence: not hungrier while away");
            }
            finally
            {
                Stop(clientA);
                Stop(clientB);
                Stop(twice);
            }
            await Until(() => Entry(host, a) == null && Entry(host, b) == null, "both clients gone", 30f);
            await StopServer(host);
        }

        private static int Lines(ServerHost host, string word, string name)
        {
            int count = 0;
            foreach (string line in host.Store.RecentLog(LogKind.Login, 200))
            {
                count += line.Contains(word) && line.Contains(name) ? 1 : 0;
            }
            return count;
        }
    }
}
