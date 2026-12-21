using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Player;
using CityGame.Server;
using CityGame.Shop;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// City/Run Online Play Test: runs the online server in Play mode and a real second program (the client from
    /// City/Build/Test Client and Server) that registers, logs in, owns a shop, survives a server restart, and is
    /// kicked and banned, then drives a car (see OnlinePlayTest.Vehicles). Once without a database and once on the local MariaDB test
    /// database when there is one.
    /// </summary>
    [InitializeOnLoad]
    public static partial class OnlinePlayTest
    {
        private const string RunningKey = "CityGame.OnlinePlayTest.Running";
        private const string RolloverOnlyKey = "CityGame.OnlinePlayTest.RolloverOnly";
        private const string VoiceOnlyKey = "CityGame.OnlinePlayTest.VoiceOnly";
        internal const string ClientExe = "Builds/Test-Client/Game.exe";
        private const int GamePort = 17787;
        private const int AuthPort = 18090;
        private const byte Milk = 1;
        private const int Slot = 0;

        private static readonly List<string> Failures = new List<string>();
        private static int checks;
        private static string mode;

        static OnlinePlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        /// <summary>Only the part with the gears and the rollover, without a database: about two minutes.</summary>
        [MenuItem("City/Run Online Rollover Test", priority = 102)]
        public static void RunRollover()
        {
            SessionState.SetBool(RolloverOnlyKey, true);
            Run();
        }

        /// <summary>Only the voice test with two client programs (also from the command line without -quit; the editor exits when it is done).</summary>
        [MenuItem("City/Run Online Voice Test", priority = 103)]
        public static void RunVoice()
        {
            SessionState.SetBool(VoiceOnlyKey, true);
            Run();
        }

        [MenuItem("City/Run Online Play Test", priority = 102)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the online play test.");
                return;
            }
            if (!File.Exists(ClientExe))
            {
                Debug.LogError("ONLINE PLAYTEST: first run City/Build/Test Client and Server.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        private static async void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunningKey, false))
            {
                return;
            }
            SessionState.SetBool(RunningKey, false);
            Failures.Clear();
            checks = 0;
            Application.runInBackground = true;
            string database = "skipped";
            try
            {
                mode = "[-nodb] ";
                MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
                if (SessionState.GetBool(VoiceOnlyKey, false))
                {
                    SessionState.SetBool(VoiceOnlyKey, false);
                    await VoicePlayThrough(new ServerConfig(), memory);
                    await VoiceImpairedPlayThrough(new ServerConfig(), memory);
                    await VoiceModesPlayThrough(new ServerConfig(), memory);
                    await VoiceRealAudioPlayThrough(new ServerConfig(), memory);
                    Report("not used");
                    return;
                }
                if (SessionState.GetBool(RolloverOnlyKey, false))
                {
                    SessionState.SetBool(RolloverOnlyKey, false);
                    await RolloverPlayThrough(new ServerConfig(), memory);
                    Report("not used");
                    return;
                }
                await PlayThrough(new ServerConfig(), memory);
                await InvitePlayThrough(new ServerConfig(), memory);
                await CharacterPlayThrough(new ServerConfig(), memory);
                await AnimationPlayThrough(new ServerConfig(), memory);
                await VehiclePlayThrough(new ServerConfig(), memory);
                await CarSyncPlayThrough(new ServerConfig(), memory);
                await RolloverPlayThrough(new ServerConfig(), memory);
                await WorldPlayThrough(new ServerConfig(), memory);
                await PhonePlayThrough(new ServerConfig(), memory);
                await RoadsPlayThrough(new ServerConfig(), memory);
                await CabinPlayThrough(new ServerConfig(), memory);
                await VoicePlayThrough(new ServerConfig(), memory);
                await VoiceImpairedPlayThrough(new ServerConfig(), memory);
                await VoiceModesPlayThrough(new ServerConfig(), memory);
                await VoiceRealAudioPlayThrough(new ServerConfig(), memory);
                ServerConfig real = SelfTestsStore.FindTestDatabase(out string why);
                database = real != null ? "also ran" : "skipped: " + why;
                if (real != null)
                {
                    mode = "[MariaDB] ";
                    await PlayThrough(real, null);
                    await InvitePlayThrough(real, null);
                    await CharacterPlayThrough(real, null);
                    await AnimationPlayThrough(real, null);
                    await VehiclePlayThrough(real, null);
                    await RolloverPlayThrough(real, null);
                    await WorldPlayThrough(real, null);
                    await PhonePlayThrough(real, null);
                    await RoadsPlayThrough(real, null);
                    await CabinPlayThrough(real, null);
                }
            }
            catch (Exception e)
            {
                Failures.Add(mode + "threw " + e.GetType().Name + ": " + e.Message);
            }
            Report(database);
        }

        private static void Report(string database)
        {
            string text = (Failures.Count == 0 ? "ONLINE PLAYTEST PASS (" : "ONLINE PLAYTEST FAIL (") + checks + " checks, MariaDB " + database + ")";
            if (Failures.Count == 0)
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text + "\n - " + string.Join("\n - ", Failures));
            }
            EditorApplication.isPlaying = false;
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
            }
        }

        private static void Check(bool condition, string description)
        {
            checks++;
            if (!condition)
            {
                Failures.Add(mode + description);
            }
        }

        internal static async Task Until(Func<bool> condition, string what, float seconds = 60f)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            while (!condition())
            {
                if (EditorApplication.timeSinceStartup > end)
                {
                    throw new TimeoutException("waited too long for: " + what);
                }
                await Task.Delay(50);
            }
        }

        internal static async Task<ServerHost> StartServer(ServerConfig settings, IGameStore store)
        {
            settings.game_port = GamePort;
            settings.auth_bind = "127.0.0.1:" + AuthPort;
            settings.max_players = 4;
            // Not this computer: the test client counts as a normal player with its own address.
            settings.trusted_proxy_ips = new[] { "10.0.0.5" };
            ServerHost host = ServerHost.Launch(settings, store != null, store);
            await Until(() => host.Running, "server start");
            return host;
        }

        internal static async Task StopServer(ServerHost host)
        {
            UnityEngine.Object.Destroy(host.gameObject);
            await Until(() => ServerHost.Instance == null, "server stop");
            await ResetScene();
        }

        /// <summary>Ends the network and loads the scene again.</summary>
        internal static async Task ResetScene()
        {
            NetworkManager.Singleton.Shutdown();
            await Until(() => !NetworkManager.Singleton.ShutdownInProgress, "network stop");
            // A fresh scene, so nothing of the shop can survive in memory.
            UnityEngine.Object.Destroy(NetworkManager.Singleton.gameObject);
            await Task.Delay(200);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            await Until(() => NetworkManager.Singleton != null && UnityEngine.Object.FindFirstObjectByType<ShopController>() != null, "scene reload");
            await Task.Delay(500);
        }

        /// <summary>A step "register name password" without a code gets a new one from the running server. "none" as the code sends no code.</summary>
        internal static Process StartClient(string script, string log, string extra = "")
        {
            script = Regex.Replace(script, @"(^|;)(register \S+ [^\s;]+)(?=;|$)", step => step.Value + " " + SelfTestsAuth.NewInvite(ServerHost.Instance.Store));
            ProcessStartInfo info = new ProcessStartInfo(Path.GetFullPath(ClientExe),
                "-batchmode -nographics -logFile \"" + log + "\" -cityauth http://127.0.0.1:" + AuthPort + " -citygame 127.0.0.1:" + clientGamePort
                + " " + extra + " " + AutoClient.Flag + " \"" + script + "\"") { UseShellExecute = true };
            // Through the shell: a direct child would inherit the server's sockets and keep the port busy at the restart.
            return Process.Start(info);
        }

        private static string Refusal(byte[] payload)
        {
            NetworkManager.ConnectionApprovalResponse response = new NetworkManager.ConnectionApprovalResponse();
            NetworkManager.Singleton.ConnectionApprovalCallback(new NetworkManager.ConnectionApprovalRequest { ClientNetworkId = 900, Payload = payload }, response);
            return response.Approved || response.Pending ? null : response.Reason;
        }

        private static async Task PlayThrough(ServerConfig settings, IGameStore store)
        {
            string name = "P_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string account = name + " password1";
            string log = Path.GetFullPath("Temp/online-play-test.log");
            File.Delete(log);
            ServerHost host = await StartServer(settings, store);
            Check(Refusal(ConnectPayload.Write(GameVersion.Protocol + 1, "x")) == AuthTexts.UpdateGame, "connect: another version is refused");
            Check(Refusal(null) == AuthTexts.UpdateGame, "connect: without any data refused");
            Check(Refusal(ConnectPayload.Write(GameVersion.Protocol, "made-up-token")) == AuthTexts.LoginExpired, "connect: a made-up token is refused");

            Process client = StartClient("register " + account + ";login " + account + ";untiloffline;relogin " + account + ";wait 1;where;money;shop;untiloffline;login "
                + account + ";untiloffline;login " + account + ";relogin " + account + ";untiloffline;login " + account + ";quit", log);
            try
            {
                await Until(() => Player(host, name) != null, "first login");
                ulong id = host.Sessions.FindName(name).clientId;
                Check(Refusal(ConnectPayload.Write(GameVersion.Protocol, host.Tokens.Issue(host.Sessions.FindName(name).accountId, name, "192.0.2.1", false))) == AuthTexts.AlreadyOnline,
                    "connect: a second connection for the same account is refused");

                ShopController shop = ShopController.Instance;
                UseShop(host, shop, id);
                long cash = Wallets.Service.GetCash(Wallets.PlayerAccount(id));
                long bank = Wallets.Service.GetBank(Wallets.PlayerAccount(id));
                long funds = shop.Funds;
                // A test database can have a full shelf from an earlier run, so compare with what is there now.
                SlotState shelf = shop.GetSlot(Slot);
                byte box = shop.BoxItem;
                int boxed = shop.BoxCount;
                Check(shelf.item == Milk && shelf.count > 0 && shelf.price == 175 && box == Milk && boxed > 0, "shop: milk on the shelf and in the carried box");
                Vector3 place = shop.transform.TransformPoint(new Vector3(0f, 0.2f, -8f));
                Player(host, name).GetComponent<PlayerController>().ServerTeleport(place, 90f);
                await Task.Delay(1500);

                await StopServer(host);
                host = await StartServer(settings, store);
                shop = ShopController.Instance;
                SlotState slot = shop.GetSlot(Slot);
                Check(shop.OwnerName == name && shop.OwnerId == ShopController.NoClient, "restart: the shop still belongs to the owner, who is offline");
                Check(!shop.ServerClaim(12345), "restart: nobody else can claim it");
                Check(slot.item == shelf.item && slot.count == shelf.count && slot.price == 175 && shop.BoxItem == box && shop.BoxCount == boxed && shop.Funds == funds,
                    "restart: shelf, price, carried box and funds are back");

                await Until(() => Player(host, name) != null, "login after the restart");
                await Task.Delay(1000);
                id = host.Sessions.FindName(name).clientId;
                Vector3 now = Player(host, name).transform.position;
                Check(Vector2.Distance(new Vector2(now.x, now.z), new Vector2(place.x, place.z)) < 0.5f, "restart: the player stands where they were");
                Check(Wallets.Service.GetCash(Wallets.PlayerAccount(id)) == cash && Wallets.Service.GetBank(Wallets.PlayerAccount(id)) == bank, "restart: the money is the same");
                Check(shop.OwnerId == id && shop.IsStaff(id), "restart: the owner has their shop back");
                await Task.Delay(4000);

                await Punish(host, name);
            }
            finally
            {
                if (!client.WaitForExit(20000))
                {
                    client.Kill();
                }
            }
            CheckClientLog(log, name);
            List<string> money = host.Store.RecentLog(LogKind.Money, 200);
            Check(money.Count > 0, "money log: the shop order was written down");
            Check(host.Store.RecentLog(LogKind.Admin, 200).Exists(line => line.Contains("ban " + name)), "admin log: the ban was written down");
            await StopServer(host);
        }

        internal static NetworkObject Player(ServerHost host, string name)
        {
            OnlineSession session = host.Sessions.FindName(name);
            return session != null && session.entered ? PlayerRegistry.Get(session.clientId) : null;
        }

        private static void UseShop(ServerHost host, ShopController shop, ulong id)
        {
            PlayerController player = PlayerRegistry.Get(id).GetComponent<PlayerController>();
            Transform root = shop.transform;
            player.ServerTeleport(root.TransformPoint(new Vector3(-2f, 0.2f, 0.8f)), 0f);
            if (!shop.IsOwned || host.Sessions.FindClient(id).accountId == shop.OwnerAccountId)
            {
                shop.ServerClaim(id);
            }
            else
            {
                // A test database keeps the shop of the previous run.
                shop.ServerResetOwnership();
                shop.ServerClaim(id);
            }
            Check(shop.OwnerId == id, "shop: claimed by the player");
            player.ServerTeleport(root.TransformPoint(new Vector3(-3f, 0.2f, 12f)), 0f);
            Physics.SyncTransforms();
            Check(shop.ServerOrderBox(id, Milk), "shop: a box is ordered and paid");
            ShopInteractable slot = shop.FindTarget(ShopTargetKind.Slot, Slot);
            player.ServerTeleport(slot.transform.position + slot.transform.forward * 0.9f + Vector3.down * 0.6f, 0f);
            Physics.SyncTransforms();
            for (int i = 0; i < 12; i++)
            {
                shop.ServerStock(id, Slot, i > 0);
            }
            Check(shop.ServerSetPrice(id, Slot, 175), "shop: a price is set");
        }

        private static async Task Punish(ServerHost host, string name)
        {
            Check((await host.Admin.Execute("list")).Contains(name), "console: list shows the player");
            await host.Admin.Execute("kick " + name + " testing");
            await Until(() => host.Sessions.FindName(name) == null, "kick");
            await Until(() => Player(host, name) != null, "login after the kick");
            await Task.Delay(1000);
            await host.Admin.Execute("ban " + name + " 30m rude");
            await Until(() => host.Sessions.FindName(name) == null, "ban");
            await Task.Delay(4000);
            Check(host.Sessions.FindName(name) == null, "ban: the player stays out");
            await host.Admin.Execute("unban " + name);
            await Until(() => Player(host, name) != null, "login after the unban");
            await Task.Delay(1000);
            Check((await host.Admin.Execute("banip 10.0.0.5 1d mistake")).Contains("trusted_proxy_ips") && host.Sessions.FindName(name) != null,
                "IP ban: the address of the proxy is refused, nobody is kicked");
            await host.Admin.Execute("banip 127.0.0.1 30m house");
            await Until(() => host.Sessions.FindName(name) == null, "IP ban kicks the active player");
            await Task.Delay(3000);
            Check(host.Sessions.FindName(name) == null, "IP ban: logging in again is refused");
            await host.Admin.Execute("unban 127.0.0.1");
        }

        private static void CheckClientLog(string log, string name)
        {
            StringBuilder said = new StringBuilder();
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
            string text = said.ToString();
            Check(text.Contains("register ok") && text.Contains("login ok as " + name), "client: register and login worked");
            Check(text.Contains("shop owner '" + name + "' mine True"), "client: sees that the shop is theirs after the restart");
            Check(text.Contains("You were kicked. Reason: testing"), "client: is told about the kick");
            Check(text.Contains("login refused: You are banned for 30 min. Reason: rude"), "client: is told about the ban, its time and reason");
            Check(text.Contains("login refused: You are banned for 30 min. Reason: house"), "client: is told about the IP ban");
            if (Failures.Count > 0)
            {
                Debug.Log("Client log:\n" + text);
            }
        }
    }
}
