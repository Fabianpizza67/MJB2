using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Player;
using CityGame.Server;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// The invites part of the online play test. A real client registers without a code (refused), with one, again with the same one (refused), with a
    /// name that is taken (the code is not used) and logs in. It becomes an inviter: every admin request is refused and only its own codes are there.
    /// As an admin the panel's money requests follow the same rules as the console, online and offline.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task InvitePlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ia_" + tag;
            string b = "Ib_" + tag;
            string log = Path.GetFullPath("Temp/online-invites.log");
            File.Delete(log);
            ServerHost host = await StartServer(settings, store);
            string made = await host.Admin.Execute("makeinvite 1 7 for the play test");
            string first = made.Substring(made.IndexOf(": ", StringComparison.Ordinal) + 2, 14);
            Check(InviteCodes.Normalize(first) != null && made.Contains("1 use, until"), "console: makeinvite gives a code (" + made.Replace(first, "...") + ")");
            string second = SelfTestsAuth.NewInvite(host.Store);
            string foreign = SelfTestsAuth.NewInvite(host.Store);

            // The waits are for the limit on admin requests (10 at once, then 5 per second).
            Process client = StartClient("register " + a + " password1 none;register " + a + " password1 " + first.ToLowerInvariant() + ";register " + b + " password1 " + first
                + ";register " + a + " password1 " + second + ";register " + b + " password1 " + second + ";login " + a + " password1;role;admin InviteMake 1 1;untilinviter;role;"
                + "admin Players;admin Kick " + b + ";admin MoneyMove " + a + " give_bank 500;admin World settime;admin InviterSet " + a + " true;wait 2;admin InviteMake 2 7 mine;"
                + "admin InviteMake 6 7;admin InviteMake 1 never;admin InviteCancel " + foreign + ";admin InviteList all;wait 2;untiladmin;role;admin InviteList all;admin MoneyCheck " + a
                + " give_bank 500;admin MoneyMove " + a + " give_bank 500;untiloffline;wait 1;login " + a + " password1;role;logout;quit", log);
            try
            {
                await Until(() => Entry(host, a) != null && Entry(host, a).inWorld, "the new player in the world");
                Check(host.Store.FindAccount(b) != null && Uses(host, InviteCodes.Normalize(first)) == 1 && Uses(host, second) == 1, "register: each code was used once, and not by the name that was taken");
                OnlineSession session = host.Sessions.FindName(a);
                await Until(() => Said(log).Contains("admin InviteMake"), "the player has tried to make a code");
                Check((await host.Admin.Execute("setinviter " + a)).Contains("is now an inviter"), "console: setinviter");
                await EveryAdminRequest(host, session, b);
                await Until(() => host.Store.LoadInvites(session.accountId, true, 10).Count == 1, "the inviter makes a code");
                await Until(() => Said(log).Contains("admin InviteList"), "the inviter has asked for the list");
                Check(host.Store.IsInviteUsable(foreign), "inviter: the code of somebody else still works");
                long before = Wallets.Service.GetBank(Wallets.PlayerAccount(session.clientId));

                await host.Admin.Execute("setadmin " + a + " true");
                await Until(() => Wallets.Service.GetBank(Wallets.PlayerAccount(session.clientId)) == before + 50000, "the admin gives money through the panel");
                await PanelMoney(host, session, a, b);
                await host.Admin.Execute("kick " + a + " done");
                await Exited(client);
                client = null;
                string said = Said(log);
                string[] wanted =
                {
                    "register refused: " + AuthTexts.BadInvite, "register ok", "register refused: This username is already taken. Your invite code was not used.", "login ok as " + a,
                    "role admin False inviter False panel False", "admin InviteMake: 1 lines, first: Admins only.", "role admin False inviter True panel True", "admin Players: 1 lines, first: Admins only.",
                    "admin Kick: 1 lines, first: Admins only.", "admin MoneyMove: 1 lines, first: Admins only.", "admin World: 1 lines, first: Admins only.", "admin InviterSet: 1 lines, first: Admins only.",
                    "admin InviteMake: 2 lines, first: New invite code: ", "admin InviteMake: 1 lines, first: The number of uses must be 1 to 5.", "admin InviteMake: 1 lines, first: Your codes must end",
                    "admin InviteCancel: 1 lines, first: There is no such code", "admin InviteList: 1 lines, first: ", "role admin True inviter True panel True", "admin MoneyCheck: 5 lines, first: ok",
                    "admin MoneyMove: 1 lines, first: Auto"
                };
                for (int i = 0; i < wanted.Length; i++)
                {
                    Check(said.Contains(wanted[i]), "client says: " + wanted[i]);
                }
                Check(Count(said, "register ok") == 2 && Count(said, "register refused: " + AuthTexts.BadInvite) == 2, "client: two accounts made, no code and a used code refused");
                Check(Count(said, "login ok as " + a) == 2, "client: logging in again needs no code");
            }
            finally
            {
                await Exited(client);
            }
            await StopServer(host);
        }

        /// <summary>Every request there is, as if the inviter's game sent it: only the three for invites may do anything.</summary>
        private static async Task EveryAdminRequest(ServerHost host, OnlineSession session, string other)
        {
            Check(session.isInviter && !session.isAdmin, "inviter: is not an admin");
            string wrong = string.Empty;
            foreach (AdminRequest request in (AdminRequest[])Enum.GetValues(typeof(AdminRequest)))
            {
                if (request == AdminRequest.InviteMake || request == AdminRequest.InviteList || request == AdminRequest.InviteCancel)
                {
                    continue;
                }
                List<string> answer = null;
                host.Admin.Handle(session.clientId, request, other, "true", "1", lines => answer = lines);
                await Until(() => answer != null, "an answer to " + request, 10f);
                wrong += answer.Count == 1 && answer[0] == "Admins only." ? string.Empty : " " + request;
            }
            Check(wrong.Length == 0 && !host.Store.FindAccount(other).isInviter && !host.Store.FindAccount(other).banned, "inviter: every admin request is refused (let through:" + wrong + ")");
        }

        private static async Task PanelMoney(ServerHost host, OnlineSession session, string a, string b)
        {
            async Task<List<string>> Ask(AdminRequest request, string target, string what, string amount)
            {
                List<string> answer = null;
                host.Admin.Handle(session.clientId, request, target, what, amount, lines => answer = lines);
                await Until(() => answer != null, "an answer to " + request, 10f);
                return answer;
            }

            string wallet = Wallets.PlayerAccount(session.clientId);
            long bank = Wallets.Service.GetBank(wallet);
            string full = Entry(host, a).record.FullName;
            List<string> check = await Ask(AdminRequest.MoneyCheck, full, "take bank", "12,50");
            Check(check.Count == 5 && check[1] == a && check[2].Contains("Take") && check[2].Contains("12,50") && check[2].Contains(full) && Wallets.Service.GetBank(wallet) == bank,
                "panel money: the first step names who and how much and moves nothing (" + string.Join(" | ", check) + ")");
            string same = (await Ask(AdminRequest.MoneyMove, a, "take bank", "999999999"))[0];
            Check(same == await host.Admin.Execute("takemoney " + a + " 999999999") && same.Contains("admin_money_max_euros"), "panel money: the same maximum as the console");
            same = (await Ask(AdminRequest.MoneyMove, a, "take bank", "900000"))[0];
            Check(same == await host.Admin.Execute("takemoney " + a + " 900000") && same.Contains("below zero") && Wallets.Service.GetBank(wallet) == bank, "panel money: never below zero, the same answer as the console");
            Check((await Ask(AdminRequest.MoneyMove, a, "give gold", "5"))[0].Contains("Choose") && (await Ask(AdminRequest.MoneyMove, " ", "give bank", "5"))[0].Contains("Fill in")
                && (await Ask(AdminRequest.MoneyMove, a, "give bank", "-5"))[0].Contains("more than zero"), "panel money: nonsense is refused");
            await Ask(AdminRequest.MoneyMove, a, "give cash", "7");
            await Ask(AdminRequest.MoneyMove, a, "take bank", "12,50");
            Check(Wallets.Service.GetBank(wallet) == bank - 1250 && Wallets.Service.GetCash(wallet) == 700, "panel money: give cash, take from the bank");

            // Somebody who is offline. An account without a character is refused first, as on the console.
            Check((await Ask(AdminRequest.MoneyCheck, b, "give bank", "5"))[0].Contains("no character yet"), "panel money: an account without a character is refused");
            long id = host.Store.FindAccount(b).id;
            host.Queue.Add(new CharacterJob
            {
                accountId = id,
                state = new CityGame.Characters.CharacterRecord
                {
                    firstName = "Offline", lastName = "Person", finished = true, arrivalDone = true, looks = CityGame.Characters.CharacterLooks.Default,
                    citizenNumber = CityGame.Characters.CitizenNumbers.Generate(new Random(Guid.NewGuid().GetHashCode()), host.Store.LoadCitizenNumbers().Contains)
                }
            });
            await Until(() => host.Store.LoadCharacterInfo(b).character.finished, "the character of the offline player is stored", 10f);
            string given = (await Ask(AdminRequest.MoneyMove, b, "give bank", "45"))[0];
            await Until(() => host.Store.LoadPlayer(id).bankCents == 4500, "the offline money is stored (" + given + ")", 10f);
            List<CityGame.Phones.BankTransaction> rows = host.Store.LoadPhone(id).bank;
            Check(rows.Count == 1 && rows[0].description == "Admin" && rows[0].amountCents == 4500, "panel money: the offline player has the row 'Admin' in the bank history");
            List<string> admin = host.Store.RecentLog(LogKind.Admin, 200);
            Check(admin.Exists(l => l.Contains(a) && l.Contains("givemoney Offline Person (" + b + ") 45.00 bank, before 0.00, after 45.00"))
                && admin.Exists(l => l.Contains("takemoney " + full + " (" + a + ") 12.50 bank")), "panel money: the admin log has the same lines as the console, with the admin's name");

            string info = string.Join("\n", await Ask(AdminRequest.CharacterInfo, a, "", ""));
            Check(info.Contains("Invited by: the server console") && (await host.Admin.Execute("whoinvited " + a)).Contains("the server console"), "admin: the player lookup shows who invited them");
            Check((await Ask(AdminRequest.InviterList, "", "", "")).Contains(a) && (await Ask(AdminRequest.InviterSet, b, "true", ""))[0].Contains("is now an inviter")
                && (await Ask(AdminRequest.InviterSet, "Offline Person", "false", ""))[0].Contains("no longer an inviter"), "admin: the inviters, by username and by character name");
            string list = await host.Admin.Execute("listinvites all");
            Check(list.Contains("used up") && list.Contains("for the play test"), "console: listinvites all");
            Check((await host.Admin.Execute("reloadconfig")).Contains("invite settings"), "console: reloadconfig reads the invite settings again");
        }

        private static int Uses(ServerHost host, string code)
        {
            return host.Store.LoadInvites(null, false, 100000).Find(i => i.code == code).uses;
        }

        private static int Count(string text, string part)
        {
            return text.Split(new[] { part }, StringSplitOptions.None).Length - 1;
        }

        /// <summary>The steps the client has written down so far.</summary>
        private static string Said(string log)
        {
            if (!File.Exists(log))
            {
                return string.Empty;
            }
            using (FileStream stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
