using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Health;
using CityGame.Net;
using CityGame.Phones;
using CityGame.Player;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// The phone and health part of the online play test, with two real test clients: A texts B while B is offline, B reads it at the next
    /// login, B answers, A calls, B picks up, A hangs up. Then the health commands: B sees its bar, A collapses and drops its cash, B takes
    /// it, and health comes back from the store. Leaving while collapsed is saved as already up again.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task PhonePlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Pa_" + tag;
            string b = "Pb_" + tag;
            string logA = Path.GetFullPath("Temp/online-phone-a.log");
            string logB = Path.GetFullPath("Temp/online-phone-b.log");
            string logB2 = Path.GetFullPath("Temp/online-phone-b2.log");
            File.Delete(logA);
            File.Delete(logB);
            File.Delete(logB2);
            ServerHost host = await StartServer(settings, store);
            Check(Refusal(ConnectPayload.Write(11, "x")) == AuthTexts.UpdateGame && Refusal(ConnectPayload.Write(12, "x")) == AuthTexts.UpdateGame && GameVersion.Protocol == 14,
                "connect: clients of protocol 11 and 12 are refused by this server (13)");
            Process clientA = null;
            Process clientB = StartClient("register " + b + " password1;login " + b + " password1;wait 1;health;quit", logB);
            try
            {
                await Until(() => PhoneReady(host, b), "B in the world");
                string numberB = PhoneService.Current.FindOwner(b).number;
                Check(PhoneNumbers.Parse(numberB) == numberB, "phone: B got a number at the first login");
                await Exited(clientB);
                await Until(() => host.Sessions.FindName(b) == null, "B offline");

                clientA = StartClient("register " + a + " password1;login " + a + " password1;textto " + numberB + " Hello from A;callto " + numberB
                    + ";untiltext;callto " + numberB + ";untilcall Connected;wait 2;hangup;untilcall Ended;untilhealth 0;untilhealth 50;quit", logA);
                await Until(() => PhoneReady(host, a), "A in the world");
                string numberA = PhoneService.Current.FindOwner(a).number;
                Check(numberA != numberB, "phone: everybody has their own number");
                await Until(() => AutoLines(logA).Contains("callto refused"), "A texts, and calls B who is offline");

                clientB = StartClient("login " + b + " password1;untiltext;textto " + numberA + " Hi back;untilcall Incoming;answer;untilcall Connected;untilcall Ended;"
                    + "untilhealth 40;takecash;money;wait 60;quit", logB2);
                await Until(() => AutoLines(logB2).Contains("untilcall Ended"), "the call is made, answered and ended", 90f);
                await PhoneHealth(host, a, b);
                await Exited(clientA);
                clientA = null;
                await Until(() => AutoLines(logB2).Contains("money "), "B takes the cash");
                await LeaveCollapsed(host, b, clientB);
                clientB = null;
            }
            finally
            {
                Stop(clientA);
                Stop(clientB);
            }
            CheckPhoneLogs(logA, logB, logB2);
            await StopServer(host);
        }

        private static bool PhoneReady(ServerHost host, string name)
        {
            return Player(host, name) != null && Entry(host, name) != null && Entry(host, name).inWorld && PlayerHealth.TryGet(host.Sessions.FindName(name).clientId, out _);
        }

        private static void Stop(Process client)
        {
            if (client != null && !client.HasExited)
            {
                client.Kill();
            }
        }

        private static async Task PhoneHealth(ServerHost host, string a, string b)
        {
            Check((await host.Admin.Execute("sethealth " + b + " 40")).Contains("40"), "console: sethealth");
            Check((await host.Admin.Execute("sethealth " + b + " 4000")).StartsWith("Use:") && (await host.Admin.Execute("heal Nobody_x")).Contains("not online"),
                "console: an impossible number and an offline player are refused");
            ulong idA = host.Sessions.FindName(a).clientId;
            ulong idB = host.Sessions.FindName(b).clientId;
            Wallets.Service.AddCash(Wallets.PlayerAccount(idA), 4321, "test");
            long cashA = Wallets.Service.GetCash(Wallets.PlayerAccount(idA));
            long bankA = Wallets.Service.GetBank(Wallets.PlayerAccount(idA));
            long cashB = Wallets.Service.GetCash(Wallets.PlayerAccount(idB));
            Vector3 place = Player(host, a).transform.position;
            Check((await host.Admin.Execute("kill " + a)).EndsWith(" collapsed."), "console: kill");
            Check(Wallets.Service.GetCash(Wallets.PlayerAccount(idA)) == 0 && Wallets.Service.GetBank(Wallets.PlayerAccount(idA)) == bankA, "collapse: A's cash is gone, the bank is not");
            Player(host, b).GetComponent<PlayerController>().ServerTeleport(place + new Vector3(0.6f, 0.1f, 0f), 0f);
            await Until(() => Wallets.Service.GetCash(Wallets.PlayerAccount(idB)) == cashB + cashA, "B has A's cash");
            Check((await host.Admin.Execute("heal " + b)).Contains("100"), "console: heal");
        }

        /// <summary>B is hurt to nothing and its program is ended before getting up.</summary>
        private static async Task LeaveCollapsed(ServerHost host, string b, Process client)
        {
            OnlineSession session = host.Sessions.FindName(b);
            CharacterService.Current.ArrivalSpot(session.clientId, out Vector3 arrival, out _);
            await host.Admin.Execute("kill " + b);
            host.Disconnect(session, "test");
            await Until(() => host.Sessions.FindName(b) == null, "B gone while collapsed");
            Stop(client);
            StoredPlayer saved = null;
            await Until(() => (saved = host.Store.LoadPlayer(session.accountId)).health < 99f, "B's health is stored");
            Check(Mathf.Abs(saved.health - 50f) < 0.1f && Mathf.Abs(saved.position.x - arrival.x) < 0.1f && Mathf.Abs(saved.position.z - arrival.z) < 0.1f,
                "leaving while collapsed: saved at the arrival area with the health to get up with (" + saved.health + ")");
        }

        private static void CheckPhoneLogs(string logA, string logB, string logB2)
        {
            string a = AutoLines(logA);
            string b = AutoLines(logB);
            string b2 = AutoLines(logB2);
            Check(b.Contains("health 100 of 100 collapsed False"), "client: a new player sees a full bar");
            Check(a.Contains("textto ok"), "client: A's text to the offline B is accepted");
            Check(b2.Contains("untiltext unread 1") && b2.Contains("'Hello from A'") && b2.Contains("read, unread 0"), "client: B finds it at login and reads it");
            Check(a.Contains("'Hi back'"), "client: A gets B's answer");
            Check(b2.Contains("untilcall Incoming is Incoming") && b2.Contains("untilcall Connected is Connected") && a.Contains("untilcall Connected is Connected"),
                "client: A calls, B's phone rings and both are connected");
            Check(a.Contains("untilcall Ended is Ended") && b2.Contains("untilcall Ended is Ended"), "client: both see the end of the call");
            Check(b2.Contains("untilhealth 40 is 40"), "client: B sees its health change");
            Check(a.Contains("untilhealth 0 is 0") && a.Contains("untilhealth 50 is 50"), "client: A collapses and gets up with 50");
            Check(b2.Contains("takecash sees Pick up") && b2.Contains("takecash gone"), "client: B sees the cash and takes it");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Phone client A:\n" + a + "\nPhone client B:\n" + b + b2);
            }
        }
    }
}
