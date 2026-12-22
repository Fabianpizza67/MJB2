using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Player;
using CityGame.Server;
using UnityEngine;
using CharacterInfo = CityGame.Characters.CharacterInfo;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// The character part of the online play test, with two real test clients: quitting the creator halfway, finishing
    /// it, the starting money, the town hall (ID, name, gender), showing the card to the other client, the barber,
    /// dropping the card, what the other client sees (also as a late joiner) and the admin console commands.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private const long Start = 50000;

        private static async Task CharacterPlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ca_" + tag;
            string b = "Cb_" + tag;
            string logA = Path.GetFullPath("Temp/online-character-a.log");
            string logB = Path.GetFullPath("Temp/online-character-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            CharacterSettings fees = CharacterSettings.Current;
            // The ID desk is inside the town hall; its room is only there when somebody is near.
            World.Island.IslandBuilding hall = World.Island.IslandData.Current.Find("hall");
            Vector3 counter = hall.World(new Vector3(-8.9f, 0.05f, -4.4f));
            World.Interiors.InteriorStreamer.Instance.EnsureSolid(counter);
            Vector3 chair = Floor(CivicStations.Get(CivicStation.BarberChair).bounds.center + new Vector3(0.9f, 0f, 0f));
            Vector3 square = Floor(new Vector3(-44f, 0f, 76f));

            Process clientA = StartClient("register " + a + " password1;nocreate;login " + a + " password1;character;logout;login " + a + " password1;money;"
                + "untilat " + Spot(counter) + ";townhall CollectId 1;townhall ChangeName 0 Jan Smit;townhall ChangeGender 2;hold;untilclose;wait 1;show;"
                + "untilat " + Spot(chair) + ";barber 3 122;money;hold;drop;character;wait 12;quit", logA);
            Process clientB = null;
            try
            {
                // Quitting halfway: the first session ends inside the creator.
                await Until(() => Entry(host, a) != null, "first login of A");
                CharacterEntry entryA = Entry(host, a);
                Check(!entryA.record.finished && !entryA.inWorld, "creator: a new account starts without a character, outside the world");
                Check(Money(entryA.clientId) == 0, "money: a new account starts with nothing before the creator");
                await Until(() => Entry(host, a) == null, "A leaves the creator halfway");
                await Until(() => Entry(host, a) != null && Entry(host, a).record.finished, "A finishes the creator on the second login");
                entryA = Entry(host, a);
                await Until(() => entryA.inWorld, "A in the world");
                await Task.Delay(500);
                Check(Wallets.Service.GetBank(Wallets.PlayerAccount(entryA.clientId)) == Start && Wallets.Service.GetCash(Wallets.PlayerAccount(entryA.clientId)) == 0,
                    "money: the starting money is in the bank once the character is made");
                Check(entryA.record.firstName == "Auto" && entryA.record.citizenNumber.Length > 0 && !entryA.record.arrivalDone,
                    "creator: name, citizen number and the free redo in the arrival area");
                Check(fees.InArrivalArea(Player(host, a).transform.position), "creator: the new character stands in the arrival area");

                // The other client joins later and must see A's look.
                clientB = StartClient("register " + b + " password1;login " + b + " password1;wait 1;others;untilmessage Admin;wait 1;money;untilcard;wait 8;others;quit", logB);

                // Town hall.
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(counter, 0f);
                await Until(() => entryA.record.card != null && entryA.record.lastName == "Smit" && entryA.record.looks.gender == 2 && Holding(host, a),
                    "A collects the ID, changes name and gender and takes the card out");
                Check(entryA.record.arrivalDone, "arrival: walking to the town hall ended the free redo");
                Check(entryA.record.card.firstName == "Jan" && entryA.record.card.gender == 2 && entryA.record.card.status == IdCardStatus.Valid,
                    "town hall: the card shows the new name and gender");
                Check(Money(entryA.clientId) == Start - fees.fee_name_change_cents - fees.fee_gender_change_cents,
                    "town hall: the first ID was free, name and gender changes were paid");

                // Showing the card to the player in front.
                await Until(() => Entry(host, b) != null && Entry(host, b).inWorld, "B in the world");
                await Task.Delay(1500);
                CharacterEntry entryB = Entry(host, b);
                long hadB = Wallets.Service.GetBank(entryB.wallet);
                string gave = await host.Admin.Execute("givemoney " + b + " 12.50");
                Check(gave.Contains("12,50") && Wallets.Service.GetBank(entryB.wallet) == hadB + 1250, "console: givemoney to somebody who is online (" + gave + ")");
                Check((await host.Admin.Execute("givemoney " + entryB.record.FullName + " 3 cash")).Length > 0 && (await host.Admin.Execute("takemoney " + b + " 1 cash")).Contains("2,00")
                    && Wallets.Service.GetCash(entryB.wallet) == 200, "console: givemoney and takemoney with cash");
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(square, 0f);
                await Task.Delay(1500);
                Transform shower = Player(host, a).transform;
                Vector3 front = Floor(shower.position + shower.forward * 1.4f);
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(front, shower.eulerAngles.y + 180f);
                await Task.Delay(3000);

                // Barber, then the card is dropped.
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(chair, 0f);
                await Until(() => entryA.record.looks.hairStyle == 3 && entryA.record.card.status == IdCardStatus.Lost, "A at the barber and dropping the card");
                Check(Money(entryA.clientId) == Start - fees.fee_name_change_cents - fees.fee_gender_change_cents - fees.fee_look_change_cents,
                    "barber: the look change was paid");
                Check(!Holding(host, a), "drop: the card is no longer in the hand");
                Check(Player(host, b).GetComponent<PlayerCharacter>() != null && Player(host, a).GetComponent<PlayerCharacter>().Looks.hairStyle == 3,
                    "sync: the new hair is in the synced look");
            }
            finally
            {
                // Not WaitForExit: blocking the game thread would freeze the server the clients still talk to.
                await Exited(clientA);
                await Exited(clientB);
            }
            await Until(() => Entry(host, a) == null && Entry(host, b) == null, "both clients gone");
            CheckCharacterLogs(logA, logB);
            await Admin(host, a);
            await StopServer(host);
        }

        private static async Task Admin(ServerHost host, string a)
        {
            string info = await host.Admin.Execute("character info " + a);
            Check(info.Contains("Jan Smit") && info.Contains("Name history") && info.Contains("Auto "), "console: character info shows the name and its history");
            Check((await host.Admin.Execute("forcerename " + a)).Contains("must pick a new name"), "console: forcerename");
            Check((await Stored(host, a)).character.mustRename,
                "console: forcerename is stored");
            Check((await host.Admin.Execute("setname " + a + " Piet de Vries")).Contains("Piet de Vries"), "console: setname with a two-word last name");
            long had = (await Stored(host, a)).bankCents;
            Check((await host.Admin.Execute("givemoney Piet de Vries 100")).Contains("got") && (await Stored(host, a)).bankCents == had + 10000, "console: givemoney by character name while offline");
            Check((await host.Admin.Execute("takemoney " + a + " 900000")).Contains("below zero") && (await host.Admin.Execute("takemoney " + a + " 100")).Contains("lost")
                && (await Stored(host, a)).bankCents == had, "console: takemoney refuses to go below zero, and takes what is there");
            Check((await host.Admin.Execute("help")).Contains("givemoney") && (await host.Admin.Execute("givemoney " + a + " 1000000.01")).Contains("At most"), "console: help lists givemoney, and there is a maximum");
            Check(host.Store.RecentLog(LogKind.Admin, 200).Exists(line => line.Contains("takemoney Piet de Vries (" + a + ") 100.00 bank")), "admin log: takemoney was written down");
            Check((await host.Admin.Execute("setname " + a + " x y")).Length > 0 && (await Stored(host, a)).character.firstName == "Piet", "console: a bad name is refused");
            Check((await host.Admin.Execute("deletechar " + a)).Contains("confirm") && (await Stored(host, a)).character.finished, "console: deletechar asks first");
            Check((await host.Admin.Execute("deletechar " + a + " confirm")).Contains("was deleted"), "console: deletechar with confirm");
            CharacterInfo deleted = await Stored(host, a);
            Check(!deleted.character.finished && deleted.bankCents + deleted.cashCents > 0, "console: the character is gone, the money stays");
            Check(host.Store.RecentLog(LogKind.Admin, 200).Exists(line => line.Contains("deletechar " + a)), "admin log: deletechar was written down");
        }

        private static async Task<CharacterInfo> Stored(ServerHost host, string name)
        {
            host.Queue.Publish();
            await Task.Run(() => host.Queue.WaitUntilStored(10000));
            return await Task.Run(() => host.Store.LoadCharacterInfo(name));
        }

        private static void CheckCharacterLogs(string logA, string logB)
        {
            string a = AutoLines(logA);
            string b = AutoLines(logB);
            Check(a.Contains("character mode Create"), "client: the creator is shown after the first login");
            Check(a.Contains("character Create ok"), "client: the creator comes back after quitting halfway, and finishing works");
            Check(a.Contains("money 0 " + Start), "client: sees the starting money in the bank");
            Check(a.Contains("townhall ok") && !a.Contains("townhall refused"), "client: every town hall service worked");
            Check(a.Contains("barber ok") && a.Contains("drop ok"), "client: barber and drop worked");
            Check(b.Contains("others 1 [made True"), "late joiner: sees the other player's finished look");
            Check(b.Contains("card shown to me: 'Jan Smit'"), "show: the player in front sees the card");
            Check(b.Contains("message 'Admin adjusted your balance'") && b.Contains("money 200 " + (Start + 1250)), "client: gets the message and sees the new balance");
            Check(b.Contains("hair 3 ") && b.Contains("width 122"), "sync: sees the new hair and body width after the barber");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Character client A:\n" + a + "\nCharacter client B:\n" + b);
            }
        }

        private static string AutoLines(string log)
        {
            StringBuilder said = new StringBuilder();
            if (!File.Exists(log))
            {
                return string.Empty;
            }
            using (FileStream stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith("[auto]", StringComparison.Ordinal))
                    {
                        said.AppendLine(line);
                    }
                }
            }
            return said.ToString();
        }

        private static CharacterEntry Entry(ServerHost host, string name)
        {
            OnlineSession session = host.Sessions.FindName(name);
            return session == null || !CharacterService.Exists ? null : CharacterService.Current.Find(session.clientId);
        }

        private static bool Holding(ServerHost host, string name)
        {
            Unity.Netcode.NetworkObject player = Player(host, name);
            return player != null && player.GetComponent<PlayerCharacter>().Holding;
        }

        private static long Money(ulong clientId)
        {
            string account = Wallets.PlayerAccount(clientId);
            return Wallets.Service.GetCash(account) + Wallets.Service.GetBank(account);
        }

        /// <summary>The walkable floor under a point (from 2 m above it).</summary>
        private static Vector3 Floor(Vector3 point)
        {
            Vector3 top = new Vector3(point.x, point.y + 2f, point.z);
            return Physics.Raycast(top, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore) ? hit.point + Vector3.up * 0.05f
                : new Vector3(point.x, 0.2f, point.z);
        }

        private static string Spot(Vector3 point)
        {
            return point.x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " " + point.z.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static async Task Exited(Process client)
        {
            if (client == null)
            {
                return;
            }
            double end = UnityEditor.EditorApplication.timeSinceStartup + 40.0;
            while (!client.HasExited && UnityEditor.EditorApplication.timeSinceStartup < end)
            {
                await Task.Delay(100);
            }
            if (!client.HasExited)
            {
                client.Kill();
            }
        }
    }
}
