using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Homes;
using CityGame.Player;
using CityGame.Server;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;
using CharacterInfo = CityGame.Characters.CharacterInfo;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Apartments and the bank with two real client programs: a new account gets an apartment, a locked door stays shut for the other player, two
    /// players at one cash machine, leaving in the middle of a move, the body that stays behind, coming back at once and coming back later.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static void Put(ServerHost host, string name, Vector3 place, float yaw)
        {
            InteriorStreamer.Instance.EnsureSolid(place);
            Player(host, name).GetComponent<PlayerController>().ServerTeleport(place, yaw);
        }

        private static async Task HomePlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ha_" + tag;
            string b = "Hb_" + tag;
            string logA = Path.GetFullPath("Temp/online-home-a.log");
            string logB = Path.GetFullPath("Temp/online-home-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            IslandBuilding bank = IslandData.Current.Find("bank");
            Vector3 machine = bank.World(new Vector3(2.4f, 0.1f, 1.6f));
            string at = Spot(machine);
            Process clientA = StartClient("register " + a + " password1;login " + a + " password1;untilhome;untilat " + at + ";atm out 1000;atm in 400;wait 1;atmrush out 700 5;logout;wait 3;login " + a
                + " password1;untilhome;wait 60;quit", logA);
            Process clientB = null;
            try
            {
                clientB = StartClient("register " + b + " password1;login " + b + " password1;untilhome;untilat " + at + ";atm out 2000;atm out 999999999;home;wait 60;quit", logB);
                await Until(() => Entry(host, a) != null && Entry(host, a).inWorld && Entry(host, b) != null && Entry(host, b).inWorld, "both in the world");
                long idA = host.Sessions.FindName(a).accountId;
                long idB = host.Sessions.FindName(b).accountId;
                HomeService homes = HomeService.Current;
                await Until(() => homes.OfOwner(idA) != null && homes.OfOwner(idB) != null, "both have an apartment", 10f);
                int flatA = homes.OfOwner(idA).number;
                Check(flatA != homes.OfOwner(idB).number && homes.HasKey(idA, flatA) && !homes.HasKey(idB, flatA), "home: two new accounts, two apartments, each their own key");

                DoorSpec door = DoorPlan.Flat(flatA);
                Put(host, b, door.World + Quaternion.Euler(0f, door.Yaw, 0f) * new Vector3(0f, 0.1f, 0.75f), door.Yaw + 180f);
                await Task.Delay(700);
                ulong clientOfB = host.Sessions.FindName(b).clientId;
                Check(CityDoorsNet.Instance.ServerToggle(clientOfB, door.index) != null && !CityDoors.IsOpen(door), "home: somebody else cannot open the locked door");
                string wallet = Entry(host, a).wallet;
                string walletB = Entry(host, b).wallet;
                long hadA = Wallets.Service.GetCash(wallet) + Wallets.Service.GetBank(wallet);
                long hadB = Wallets.Service.GetCash(walletB) + Wallets.Service.GetBank(walletB);
                long cash = Wallets.Service.GetCash(wallet);
                Put(host, a, machine, bank.yaw + 180f);
                Put(host, b, machine + new Vector3(0.9f, 0f, 0f), bank.yaw + 180f);
                await Until(() => Entry(host, a) == null, "A leaves in the middle of using the machine");
                Check(LeftBehindNet.Instance.Count == 1, "left: the body of A stays behind (" + LeftBehindNet.Instance.Count + ")");
                CharacterInfo stored = await Stored(host, a);
                long moved = stored.cashCents - cash - 600;
                Check(stored.cashCents + stored.bankCents == hadA && (moved == 0 || moved == 700), "machine: leaving in the middle of five requests at once loses and makes nothing (moved " + moved + ")");
                await Until(() => Wallets.Service.GetCash(walletB) >= 2000, "B gets cash from the same machine", 20f);
                Check(Wallets.Service.GetCash(walletB) + Wallets.Service.GetBank(walletB) == hadB, "machine: the other player at the same machine has the same money in all");

                await Until(() => Entry(host, a) != null && Entry(host, a).inWorld, "A back");
                await Task.Delay(1500);
                Vector3 back = Player(host, a).transform.position;
                Check((back - machine).magnitude < 1.5f && homes.OfOwner(idA).number == flatA && homes.KeysOf(idA).Length == 1, "left: back at once is the same place, with the same apartment and key");
                Check(LeftBehindNet.Instance.Count == 0, "left: the body is gone when the player is back");
                string rows = await host.Admin.Execute("apartments");
                Check(rows.Contains(a) && rows.Contains(flatA.ToString()), "console: apartments lists the owner");
                Check((await host.Admin.Execute("apartment open " + flatA)).Contains("is open") && CityDoors.IsOpen(door), "console: an admin opens any door");
                string reset = await host.Admin.Execute("apartment reset " + a);
                await Stored(host, a);
                Check(homes.HasKey(idA, flatA) && host.Store.RecentLog(LogKind.Admin, 50).Exists(line => line.Contains("apartment reset")), "console: a new lock, in the admin log (" + reset + ")");
            }
            finally
            {
                Stop(clientA);
                Stop(clientB);
            }
            await Until(() => Entry(host, a) == null && Entry(host, b) == null, "both clients gone");
            string linesB = AutoLines(logB);
            Check(AutoLines(logA).Contains("atm ok") && linesB.Contains("atm ok") && linesB.Contains("atm refused"), "client: gets the answers of the machine");
            Check(linesB.Contains("left 1") || linesB.Contains("left 0"), "client: knows who was left behind");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Home client A:\n" + AutoLines(logA) + "\nHome client B:\n" + linesB);
            }
            await StopServer(host);
        }
    }
}
