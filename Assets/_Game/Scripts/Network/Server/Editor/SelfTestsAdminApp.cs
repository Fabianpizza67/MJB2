using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// The private admin API without a network: pairing and its limits, that nothing tells whose account the owner's is, every request, council plans,
    /// money warnings and the notifications. With the environment variable CITY_FCM_KEY (a key file) Google also checks a message, without delivering it.
    /// </summary>
    public static class SelfTestsAdminApp
    {
        private const string Password = SelfTestsAuth.Password;
        private const string Email = "owner@example.com";
        private const string Home = "10.0.0.20";

        /// <summary>Plays the game: answers at once and remembers what was asked.</summary>
        private sealed class FakeGame : IAdminAppBackend
        {
            public readonly List<string> asked = new List<string>();

            public void FillStatus(AdminAppStatus status)
            {
                status.players = 3;
            }

            public List<AdminAppPlayer> AppPlayers()
            {
                return new List<AdminAppPlayer> { new AdminAppPlayer { name = "Somebody", minutes = 5 } };
            }

            public Task<string> AppKick(string name, string reason)
            {
                return Said("kick " + name + " " + reason);
            }

            public Task<string> AppBan(string name, string duration, string reason)
            {
                return Said("ban " + name + " " + duration + " " + reason);
            }

            public Task<string> AppUnban(string name)
            {
                return Said("unban " + name);
            }

            public List<AdminAppReport> AppReports()
            {
                return new List<AdminAppReport> { new AdminAppReport { id = 7, text = "hello" } };
            }

            public string AppClearReport(long id)
            {
                return Said("clear " + id).Result;
            }

            public List<AdminAppPicture> AppPictures()
            {
                return new List<AdminAppPicture> { new AdminAppPicture { id = 5, name = "a picture" }, new AdminAppPicture { id = 6 } };
            }

            public string AppJudgePicture(long id, bool keep)
            {
                return Said((keep ? "keep " : "remove ") + id).Result;
            }

            public string video;

            public AdminAppTv AppTv()
            {
                return new AdminAppTv { ok = true, videos = { new AdminAppTvRow { id = 3, kind = "waiting" } } };
            }

            public string AppTvAct(string command, List<string> args)
            {
                return Said(command + " " + string.Join("|", args)).Result;
            }

            public string AppVideoFile(long id)
            {
                return id == 3 ? video : null;
            }

            public Task<string> AppCommand(string line)
            {
                return Said("run " + line);
            }

            public string AppRestart()
            {
                return Said("restart").Result;
            }

            private Task<string> Said(string what)
            {
                asked.Add(what);
                return Task.FromResult(what);
            }
        }

        private sealed class Rig : IDisposable
        {
            public readonly SelfTestsAuth.Rig auth = new SelfTestsAuth.Rig(null);
            public readonly FakeGame game = new FakeGame();
            public readonly MainThreadCalls calls = new MainThreadCalls();
            public readonly List<string> log = new List<string>();
            public readonly AdminDevices devices;
            public readonly CouncilPlans plans;
            public readonly AdminAppApi api;
            public readonly AuthApi http;
            private readonly Thread gameThread;
            private volatile bool stop;
            public int failed;
            public int done;

            public Rig(string owner)
            {
                auth.Register("TheOwner", "10.0.0.2", email: Email);
                auth.Register("Another", "10.0.0.2", email: "other@example.com");
                devices = new AdminDevices(auth.store, owner, () => auth.now, log.Add);
                devices.PairingFailed += () => failed++;
                devices.PairingDone += () => done++;
                devices.Load();
                plans = new CouncilPlans(auth.store, 100000000, log.Add);
                InviteService invites = new InviteService(auth.store, auth.config, () => auth.now, (by, what) => log.Add(by + " " + what));
                api = new AdminAppApi(devices, auth.store, auth.queue, invites, plans, game, calls, () => auth.now);
                http = new AuthApi(new IPEndPoint(IPAddress.Loopback, 0), new string[0], auth.service);
                if (devices.Enabled)
                {
                    http.Admin = api.Handle;
                }
                gameThread = new Thread(() =>
                {
                    while (!stop)
                    {
                        calls.RunWaiting();
                        Thread.Sleep(1);
                    }
                }) { IsBackground = true };
                gameThread.Start();
            }

            public HttpReply Send(string method, string path, AdminAppRequest body = null, string token = null, string ip = Home)
            {
                HttpRequest request = new HttpRequest { method = method, path = path, remote = IPAddress.Parse(ip), body = body != null ? JsonUtility.ToJson(body) : string.Empty };
                if (token != null)
                {
                    request.headers["Authorization"] = "Bearer " + token;
                }
                return http.Handle(request);
            }

            public HttpReply Pair(string email, string password, string ip = Home)
            {
                return Send("POST", "/admin/pair", new AdminAppRequest { email = email, password = password, device = "Test phone" }, null, ip);
            }

            public string Paired()
            {
                return JsonUtility.FromJson<AdminAppPaired>(Pair(Email, Password).json).token;
            }

            public void Dispose()
            {
                stop = true;
                gameThread.Join(1000);
                auth.Dispose();
            }
        }

        public static void Run()
        {
            Off();
            Pairing();
            Limits();
            Requests();
            Console();
            Plans();
            Economy();
            Money();
            Texts();
            Key();
            Files();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "admin app: " + what);
        }

        private static void Off()
        {
            using (Rig rig = new Rig(string.Empty))
            {
                HttpReply reply = rig.Send("GET", "/admin/status");
                HttpReply nothing = rig.Send("GET", "/no-such-path");
                Check(reply.status == 404 && reply.json == nothing.json, "without an owner in the settings the paths do not exist");
                Check(rig.Pair(Email, Password).status == 404, "without an owner nobody can pair");
            }
        }

        private static void Pairing()
        {
            using (Rig rig = new Rig("theowner"))
            {
                string wrongPassword = Answer(rig.Pair(Email, "wrong password 1", "10.0.1.1"));
                string otherAccount = Answer(rig.Pair("other@example.com", Password, "10.0.1.2"));
                string unknown = Answer(rig.Pair("nobody@example.com", Password, "10.0.1.3"));
                string empty = Answer(rig.Send("POST", "/admin/pair", new AdminAppRequest(), null, "10.0.1.4"));
                Check(wrongPassword.StartsWith("401") && wrongPassword == otherAccount && otherAccount == unknown && unknown == empty, "every failed pairing has the same answer");
                Check(rig.failed == 4 && rig.devices.Current == null, "every failed pairing is reported and nothing is paired");
                Check(rig.Send("GET", "/admin/status").status == 401 && rig.Send("GET", "/admin/status", null, "cga_wrong").status == 401, "without a key nothing is answered");
                Check(Answer(rig.Send("GET", "/admin/status")) == Answer(rig.Send("GET", "/admin/no-such-path")), "without a key an unknown path looks the same");

                string token = rig.Paired();
                Check(!string.IsNullOrEmpty(token) && token.Length > 40, "the owner gets a long key");
                Check(rig.Send("GET", "/admin/status", null, token).status == 200, "the key works");
                Check(Answer(rig.Pair(Email, Password, "10.0.1.5")) == wrongPassword, "a second device is refused with the same answer, also with the right password");
                Check(rig.Send("GET", "/admin/status", null, token).status == 200, "the first device keeps working");
                AdminDevice stored = rig.auth.store.LoadAdminDevice();
                Check(stored.tokenHash.Length == 32 && stored.name == "Test phone", "the store has a hash and a name");
                string all = string.Join("\n", rig.log);
                Check(!all.Contains(token) && !all.Contains(Password) && !all.Contains(Email), "no key, password or address in the log");

                AdminDevices again = new AdminDevices(rig.auth.store, "TheOwner", () => rig.auth.now, rig.log.Add);
                again.Load();
                Check(again.Check(token) != null, "after a restart the device is still paired");
                AdminDevices other = new AdminDevices(rig.auth.store, "Another", () => rig.auth.now, rig.log.Add);
                other.Load();
                Check(other.Check(token) == null, "with another owner in the settings the old device does not count");

                Check(rig.devices.Revoke() == 1 && rig.Send("GET", "/admin/status", null, token).status == 401, "after revoke the key is worthless");
                string second = rig.Paired();
                Check(!string.IsNullOrEmpty(second) && second != token && rig.auth.store.LoadAdminDevices(10).Count == 2, "then another device can be paired");
                rig.Send("POST", "/admin/push-token", new AdminAppRequest { push_token = "address-1" }, second);
                rig.Send("POST", "/admin/push-token", new AdminAppRequest { push_token = "address-2" }, second);
                Check(rig.done == 1 && rig.auth.store.LoadAdminDevice().pushToken == "address-2", "the address for notifications is kept, and a new device is reported once");
                rig.devices.Revoke();
                Check(rig.auth.store.LoadAdminDevices(1)[0].pushToken == null, "revoke forgets the address for notifications");
            }
        }

        private static void Limits()
        {
            using (Rig rig = new Rig("TheOwner"))
            {
                int refused = 0;
                for (int i = 0; i < 5; i++)
                {
                    refused += rig.Pair(Email, "wrong password 1").status == 401 ? 1 : 0;
                }
                Check(refused == 5 && rig.Pair(Email, Password).status == 429, "after five wrong tries even the right password has to wait");
                rig.auth.now = rig.auth.now.AddMinutes(61);
                Check(rig.Pair(Email, Password).status == 200, "an hour later it works again");
                rig.devices.Revoke();
                int late = 0;
                for (int i = 0; i < 25; i++)
                {
                    late += rig.Pair(Email, "wrong password 1", "10.1." + i + ".1").status == 429 ? 1 : 0;
                }
                Check(late == 5, "many addresses together are limited too");
                rig.devices.Revoke();
                Check(rig.Pair(Email, Password).status == 200, "revoke on the server opens pairing at once");
            }
        }

        private static void Requests()
        {
            using (Rig rig = new Rig("TheOwner"))
            {
                string token = rig.Paired();
                AdminAppStatus status = JsonUtility.FromJson<AdminAppStatus>(rig.Send("GET", "/admin/status", null, token).json);
                Check(status.ok && status.players == 3 && status.protocol == GameVersion.Protocol, "status has the numbers");
                Check(status.disk_free_mb > 0 && status.disk_total_mb > status.disk_free_mb, "status has the disk (" + status.disk_free_mb + " of " + status.disk_total_mb + " MB)");
                Check(status.memory_used_mb > 0 || !File.Exists("/proc/self/status"), "status has the memory (Linux only)");
                Check(JsonUtility.FromJson<AdminAppPlayers>(rig.Send("GET", "/admin/players", null, token).json).players[0].name == "Somebody", "players");
                Check(JsonUtility.FromJson<AdminAppReports>(rig.Send("GET", "/admin/reports", null, token).json).reports[0].id == 7, "reports");
                rig.Send("POST", "/admin/kick", new AdminAppRequest { name = "A", reason = "b c" }, token);
                rig.Send("POST", "/admin/ban", new AdminAppRequest { name = "A", duration = "2d", reason = "b" }, token);
                rig.Send("POST", "/admin/unban", new AdminAppRequest { name = "A" }, token);
                rig.Send("POST", "/admin/reports/clear", new AdminAppRequest { id = 7 }, token);
                rig.Send("POST", "/admin/pictures/keep", new AdminAppRequest { id = 5 }, token);
                rig.Send("POST", "/admin/pictures/remove", new AdminAppRequest { id = 6 }, token);
                Check(string.Join("|", rig.game.asked) == "kick A b c|ban A 2d b|unban A|clear 7|keep 5|remove 6", "the actions reach the game");
                Check(rig.Send("GET", "/admin/kick", null, token).status == 405 && rig.Send("GET", "/admin/none", null, token).status == 404, "wrong requests are refused");

                AdminAppAnswer made = JsonUtility.FromJson<AdminAppAnswer>(rig.Send("POST", "/admin/invites/make", new AdminAppRequest { uses = "3", days = "2", note = "friends" }, token).json);
                AdminAppInvites invites = JsonUtility.FromJson<AdminAppInvites>(rig.Send("GET", "/admin/invites", null, token).json);
                Check(made.ok && invites.invites.Exists(i => i.invite == made.code && i.max_uses == 3 && i.note == "friends"), "an invite is made and listed");
                rig.Send("POST", "/admin/invites/cancel", new AdminAppRequest { code = made.code }, token);
                invites = JsonUtility.FromJson<AdminAppInvites>(rig.Send("GET", "/admin/invites", null, token).json);
                Check(!invites.invites.Exists(i => i.invite == made.code), "a cancelled invite is gone");
                Check(!JsonUtility.FromJson<AdminAppAnswer>(rig.Send("POST", "/admin/invites/make", new AdminAppRequest { uses = "x" }, token).json).ok, "a wrong invite is not ok");

                Television(rig, token);

                Check(rig.Send("POST", "/admin/restart", new AdminAppRequest(), token).status == 409 && !rig.game.asked.Contains("restart"), "restart asks first");
                Check(rig.Send("POST", "/admin/restart", new AdminAppRequest { confirm = true }, token).status == 200 && rig.game.asked.Contains("restart"), "restart after a yes");

                rig.auth.queue.AddNow(new AdminLogJob { admin = WarningRow.LogName, action = "Money: test" });
                rig.auth.queue.AddNow(new AdminLogJob { admin = "console", action = "something else" });
                rig.auth.queue.WaitUntilStored(5000);
                AdminAppWarnings warnings = JsonUtility.FromJson<AdminAppWarnings>(rig.Send("GET", "/admin/warnings", null, token).json);
                Check(warnings.warnings.Count == 1 && warnings.warnings[0].text == "Money: test" && warnings.warnings[0].at.EndsWith("Z"), "warnings, and only those");

                ((MemoryStore)rig.auth.store).Available = false;
                status = JsonUtility.FromJson<AdminAppStatus>(rig.Send("GET", "/admin/status", null, token).json);
                Check(status.ok && !status.database_ok && status.plans_waiting == -1, "status also works while the database is away");
                Check(rig.Send("GET", "/admin/economy", null, token).status == 503, "other requests say that the database is away");
                ((MemoryStore)rig.auth.store).Available = true;
            }
        }

        private static void Console()
        {
            using (Rig rig = new Rig("TheOwner"))
            {
                string token = rig.Paired();
                Check(rig.Send("POST", "/admin/console", new AdminAppRequest { command = "list" }, token).json.Contains("run list"), "a harmless command runs at once");
                string[] risky = { "stop", "givemoney A 5", "deletechar A confirm", "ban A 2d x", "adminapp revoke", "somethingnew", "/STOP" };
                for (int i = 0; i < risky.Length; i++)
                {
                    HttpReply asked = rig.Send("POST", "/admin/console", new AdminAppRequest { command = risky[i] }, token);
                    Check(asked.status == 409 && asked.json.Contains("\"confirm\"") && !rig.game.asked.Contains("run " + risky[i]), "'" + risky[i] + "' asks first");
                }
                Check(rig.Send("POST", "/admin/console", new AdminAppRequest { command = "givemoney A 5", confirm = true }, token).status == 200 && rig.game.asked.Contains("run givemoney A 5"),
                    "and runs after a yes");
                Check(rig.Send("POST", "/admin/console", new AdminAppRequest { command = "  " }, token).status == 400, "an empty command is refused");
                Check(AdminCommandRules.ForLog("say my secret") == "say ..." && AdminCommandRules.ForLog("banip 1.2.3.4 2d x") == "banip ..." && AdminCommandRules.ForLog("kick A b") == "kick A b",
                    "private words are not written in the log");
            }
        }

        private static void Plans()
        {
            using (Rig rig = new Rig("TheOwner"))
            {
                string token = rig.Paired();
                int told = 0;
                rig.plans.Waiting += () => told++;
                long first = rig.plans.VotePassed("Playground", "With a slide", "Park 3");
                long second = rig.plans.VotePassed("Tower", new string('x', 3000), "Dock 1");
                Check(told == 2 && rig.auth.store.CountWaitingPlans() == 2, "a voted plan waits and is told");
                Check(rig.Send("POST", "/admin/plans/approve", new AdminAppRequest { id = first, price_cents = 1250000 }, token).status == 200, "approve with a price");
                Check(rig.Send("POST", "/admin/plans/reject", new AdminAppRequest { id = first }, token).status == 409, "a decided plan cannot be decided again");
                Check(rig.Send("POST", "/admin/plans/approve", new AdminAppRequest { id = second, price_cents = -1 }, token).status == 409, "a price below zero is refused");
                Check(rig.Send("POST", "/admin/plans/reject", new AdminAppRequest { id = second }, token).status == 200, "reject");
                AdminAppPlans plans = JsonUtility.FromJson<AdminAppPlans>(rig.Send("GET", "/admin/plans", null, token).json);
                AdminAppPlan done = plans.plans.Find(p => p.id == first);
                Check(done.status == CouncilPlan.Approved && done.price_cents == 1250000 && plans.plans.Find(p => p.id == second).status == CouncilPlan.Rejected
                    && plans.plans.Find(p => p.id == second).price_cents == -1, "the decisions are kept");
                bool threw = false;
                try
                {
                    rig.plans.VotePassed("  ", "x", "y");
                }
                catch (ArgumentException)
                {
                    threw = true;
                }
                Check(threw, "a plan needs a title");
            }
        }

        private static void Economy()
        {
            using (Rig rig = new Rig("TheOwner"))
            {
                string token = rig.Paired();
                long id = rig.auth.store.FindAccount("Another").id;
                string player = WalletAccounts.ForAccount(id);
                rig.auth.queue.AddNow(new ShopCreateJob { shopId = AdminMoneyRules.CompanyPrefix + "1" });
                rig.auth.queue.AddNow(new MoneyJob { from = WalletAccounts.External, fromKind = MoneyKind.Bank, to = player, toKind = MoneyKind.Bank, amountCents = 100000, reason = "Daily pay" });
                rig.auth.queue.AddNow(new MoneyJob { from = player, fromKind = MoneyKind.Bank, to = WalletAccounts.External, toKind = MoneyKind.Bank, amountCents = 2500, reason = "Fuel" });
                rig.auth.queue.AddNow(new MoneyJob { from = player, fromKind = MoneyKind.Bank, to = WalletAccounts.ForShop(AdminMoneyRules.CompanyPrefix + "1"), toKind = MoneyKind.Bank, amountCents = 40000, reason = "To shop" });
                rig.auth.queue.WaitUntilStored(5000);
                AdminAppEconomy money = JsonUtility.FromJson<AdminAppEconomy>(rig.Send("GET", "/admin/economy", null, token).json);
                Check(money.total_cents == 97500 && money.bank_cents == 57500 && money.company_cents == 40000, "all money is counted once");
                Check(money.day_in_cents == 100000 && money.day_out_cents == 2500 && money.money_in[0].reason == "Daily pay" && money.money_out[0].reason == "Fuel", "money in and out");
                Check(money.biggest.Count == 3 && money.biggest[0].to == "Another" && money.biggest[0].from == "outside" && money.biggest[1].to == "company 1", "the biggest moves, with names");
                Check(AdminMoneyRules.CompanyPrefix == CityGame.Companies.Company.AccountPrefix, "companies are recognised");
            }
        }

        private static void Money()
        {
            DateTime now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            List<string> warned = new List<string>();
            MoneyWatch watch = new MoneyWatch(1000, 2500, () => now, (who, what) => warned.Add(who + " " + what));
            MoneyMove Move(string from, string to, long euros, string reason) => new MoneyMove { from = from, to = to, amountCents = euros * 100, reason = reason };
            watch.Look(Move("account:1", "account:2", 999, "Bank"));
            Check(warned.Count == 0, "normal moves give no warning");
            watch.Look(Move("account:1", "account:2", 1000, "Bank"));
            Check(warned.Count == 1 && warned[0].StartsWith("account:1 paid 1000.00 EUR"), "a large move gives one");
            watch.Look(Move("shop:company-1", "account:2", 600, "Pay"));
            Check(warned.Count == 2 && warned[1].StartsWith("account:2 got"), "much money within an hour gives one");
            watch.Look(Move("shop:company-1", "account:2", 600, "Pay"));
            Check(warned.Count == 2, "but only once");
            now = now.AddMinutes(61);
            watch.Look(Move("external", "account:2", 600, "Pay"));
            watch.Look(Move("external", "account:2", 900000, "Admin"));
            watch.Look(Move("account:2", "account:2", 900000, "Withdraw"));
            Check(warned.Count == 2, "a new hour starts again, and money of an admin or between own accounts does not count");
        }

        private static void Texts()
        {
            foreach (PushNotifier.Kind kind in Enum.GetValues(typeof(PushNotifier.Kind)))
            {
                PushMessage text = PushNotifier.TextOf(kind);
                Check(text.title.Length > 0 && text.title.Length <= 20 && text.body.Length <= 60 && text.body.IndexOfAny("0123456789@".ToCharArray()) < 0, "the text of " + kind + " is short");
            }
            string body = FcmSender.BodyOf("address \"x\"", PushNotifier.TextOf(PushNotifier.Kind.Plan), true);
            Check(body.Contains("\"validate_only\":true") && body.Contains("address \\\"x\\\"") && body.Contains("\"screen\":\"plans\"") && body.Contains("\"priority\":\"HIGH\""), "the message has the right form");
            FcmSender none = FcmSender.Load("no such file", () => DateTime.UtcNow, out string problem);
            Check(none == null && problem == "the file is not there", "a missing key file is no disaster");
            using (PushNotifier off = new PushNotifier(null, () => null, () => DateTime.UtcNow))
            {
                off.Tell(PushNotifier.Kind.Started);
                Check(!off.Ready, "without a key notifications are simply off");
            }
        }

        /// <summary>A new key is written in the form of a service account and read back; what it signs must be right for the original.</summary>
        private static void Key()
        {
            using (RSA original = RSA.Create())
            using (RSA read = RSA.Create())
            {
                original.KeySize = 2048;
                RSAParameters p = original.ExportParameters(true);
                byte[] zero = { 2, 1, 0 };
                byte[] inner = Der(0x30, zero, Number(p.Modulus), Number(p.Exponent), Number(p.D), Number(p.P), Number(p.Q), Number(p.DP), Number(p.DQ), Number(p.InverseQ));
                byte[] algorithm = { 0x30, 0x0D, 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01, 0x05, 0x00 };
                string pem = "-----BEGIN PRIVATE KEY-----\n" + Convert.ToBase64String(Der(0x30, zero, algorithm, Der(0x04, inner)), Base64FormattingOptions.InsertLineBreaks) + "\n-----END PRIVATE KEY-----\n";
                read.ImportParameters(RsaKeyFile.Read(pem));
                byte[] text = { 1, 2, 3, 4 };
                byte[] signature = read.SignData(text, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                Check(original.VerifyData(text, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), "a key from a file signs correctly");
                string[] bad = { null, string.Empty, "x", pem.Replace("MII", "AAA"), pem.Substring(0, 300) + "\n-----END PRIVATE KEY-----" };
                int refused = 0;
                for (int i = 0; i < bad.Length; i++)
                {
                    try
                    {
                        RsaKeyFile.Read(bad[i]);
                    }
                    catch (FormatException)
                    {
                        refused++;
                    }
                }
                Check(refused == bad.Length, "a damaged key gives a clear error");
            }
            string file = Environment.GetEnvironmentVariable("CITY_FCM_KEY");
            if (string.IsNullOrEmpty(file))
            {
                return;
            }
            using (FcmSender sender = FcmSender.Load(file, () => DateTime.UtcNow, out _))
            {
                Check(sender != null, "the real key file is readable");
                FcmSender.Result result = sender.Send("not-a-real-device", PushNotifier.TextOf(PushNotifier.Kind.Started), true, out string problem);
                Debug.Log("ADMIN APP: Google said " + result + ", " + problem);
                Check(result == FcmSender.Result.DeviceGone, "Google accepts the account and the message and only refuses the made up device (" + result + ", " + problem + ")");
            }
        }

        private static void Files()
        {
            string example = File.ReadAllText("server/server.config.example.json");
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(example);
            Check(example.Contains("\"admin_owner\": \"\"") && example.Contains("\"fcm_service_account_file\": \"\"") && config.warn_move_euros == new ServerConfig().warn_move_euros
                && config.warn_hour_euros == new ServerConfig().warn_hour_euros, "the example settings have no owner, no key and the standard limits");
            List<Migration> migrations = Migrations.Read("server/migrations");
            Migration ours = migrations.Find(m => m.number == 18);
            Migration boats = migrations.Find(m => m.number == 19);
            Check(boats != null && boats.statements.Count == 6 && boats.statements.TrueForAll(s => s.StartsWith("CREATE TABLE IF NOT EXISTS")), "migration 019 only adds tables and can run again");
            foreach (Life.LifeTable t in new[] { Life.LifeTables.Boats, Life.LifeTables.BoatKeys, Life.LifeTables.BoatRentals, Life.LifeTables.RaceStakes, Life.LifeTables.RaceRecords, Life.LifeTables.RaceLog })
            {
                string made = boats.statements.Find(s => s.StartsWith("CREATE TABLE IF NOT EXISTS " + t.name + " "));
                Check(made != null && System.Array.TrueForAll(t.columns, c => made.Contains("\n    " + c + " ") || made.Contains(" " + c + " ")), "table " + t.name + " has every column that the game writes");
            }
            Check(ours != null && ours.statements.Count == 2 && ours.statements.TrueForAll(s => s.StartsWith("CREATE TABLE IF NOT EXISTS")), "migration 018 only adds tables and can run again");
        }

        private static string Answer(HttpReply reply)
        {
            return reply.status + " " + reply.json;
        }

        private static byte[] Number(byte[] value)
        {
            byte[] signed = new byte[value.Length + 1];
            Buffer.BlockCopy(value, 0, signed, 1, value.Length);
            return Der(0x02, signed);
        }

        private static byte[] Der(byte kind, params byte[][] parts)
        {
            List<byte> content = new List<byte>();
            for (int i = 0; i < parts.Length; i++)
            {
                content.AddRange(parts[i]);
            }
            List<byte> all = new List<byte> { kind };
            if (content.Count < 0x80)
            {
                all.Add((byte)content.Count);
            }
            else
            {
                all.Add(0x82);
                all.Add((byte)(content.Count >> 8));
                all.Add((byte)content.Count);
            }
            all.AddRange(content);
            return all.ToArray();
        }

        private static void Television(Rig rig, string token)
        {
            Check(JsonUtility.FromJson<AdminAppTv>(rig.Send("GET", "/admin/tv", null, token).json).videos[0].id == 3, "television in one list");
            string[,] asks =
            {
                { "tv/cut", "cutchannel 3" }, { "tv/open", "openchannel 3" }, { "tv/recordings/delete", "deleterecording 3" }, { "tv/reports/close", "closetvreport 3" },
                { "tv/videos/fetch", "fetchvideo 3" }, { "tv/videos/approve", "approvevideo 3" }, { "tv/videos/reject", "rejectvideo 3|not good" }, { "tv/ban", "tvban Somebody|2" }
            };
            for (int i = 0; i < asks.GetLength(0); i++)
            {
                string path = "/admin/" + asks[i, 0];
                AdminAppRequest body = new AdminAppRequest { id = 3, reason = "not good", name = "Somebody", days = "2" };
                int before = rig.game.asked.Count;
                Check(rig.Send("POST", path, body).status == 401 && rig.Send("GET", path, null, token).status == 405 && rig.game.asked.Count == before, asks[i, 0] + " only for the paired device, and only as an action");
                Check(rig.Send("POST", path, body, token).status == 200 && rig.game.asked[before] == asks[i, 1], asks[i, 0] + " does " + asks[i, 1]);
            }
            byte[] film = new byte[AdminAppApi.VideoPiece + 1000];
            new System.Random(5).NextBytes(film);
            string file = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllBytes(file, film);
            rig.game.video = file;
            AdminAppRequest part = new AdminAppRequest { id = 3 };
            Check(rig.Send("POST", "/admin/tv/videos/part", part).status == 401, "the copy of a video only for the paired device");
            byte[] one = rig.Send("POST", "/admin/tv/videos/part", part, token).data;
            part.from = one.Length;
            byte[] two = rig.Send("POST", "/admin/tv/videos/part", part, token).data;
            bool same = one.Length + two.Length == film.Length;
            for (int i = 0; same && i < film.Length; i++)
            {
                same = film[i] == (i < one.Length ? one[i] : two[i - one.Length]);
            }
            Check(same && one.Length == AdminAppApi.VideoPiece, "the copy comes in pieces, the same to the last byte");
            part.from = film.Length;
            Check(rig.Send("POST", "/admin/tv/videos/part", part, token).status == 404, "nothing after the end");
            part.from = -1;
            Check(rig.Send("POST", "/admin/tv/videos/part", part, token).status == 404, "nothing before the beginning");
            part.from = 0;
            System.IO.File.Delete(file);
            Check(rig.Send("POST", "/admin/tv/videos/part", part, token).status == 404, "a copy that is deleted is not sent");
            part.id = 4;
            Check(rig.Send("POST", "/admin/tv/videos/part", part, token).status == 404, "no copy of something else");
        }
    }
}
