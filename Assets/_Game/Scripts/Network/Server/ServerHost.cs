#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Phones;
using CityGame.Server;
using CityGame.Shop;
using CityGame.Vehicles;
using CityGame.World;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace CityGame.Network.Server
{
    /// <summary>
    /// The online server: reads the settings, opens the store, restores the world, starts the network and the auth
    /// API and shuts everything down cleanly. Exists only in server builds (and in the editor for testing).
    /// Connections are in ServerHost.Sessions.cs, saving in ServerHost.Saving.cs, admin work in ServerAdmin.cs.
    /// Runs late in the frame so all of a frame's changes are published to the store together.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public partial class ServerHost : MonoBehaviour
    {
        public const string NoDatabaseFlag = "-nodb";
        private const int StoreRetryMs = 5000;
        private const int ActiveFrameRate = 30;
        private const int EmptyFrameRate = 10;
        /// <summary>The network library itself gives up a little later than dead_connection_seconds, which is the rule that counts.</summary>
        private const int LibraryExtraMs = 5000;
        private const int PacketQueueSize = 512;
        private const float PurgeIntervalSeconds = 24f * 3600f;

        private ServerConfig config;
        private IGameStore store;
        private WriteQueue queue;
        private DbWalletService wallet;
        private OnlineSessions sessions;
        private SessionTokens tokens;
        private IpBanList ipBans;
        private AuthApi authApi;
        private ServerAdmin admin;
        private NetworkManager network;
        private float nextPurge;
        private bool running;
        private bool closed;

        public static ServerHost Instance { get; private set; }

        /// <summary>True once players can log in.</summary>
        public bool Running => running;

        public ServerConfig Config => config;
        public IGameStore Store => store;
        public WriteQueue Queue => queue;
        public DbWalletService Wallet => wallet;
        public OnlineSessions Sessions => sessions;
        public SessionTokens Tokens => tokens;
        public IpBanList IpBans => ipBans;
        public ServerAdmin Admin => admin;

#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootServerBuild()
        {
            bool noDatabase = Array.IndexOf(Environment.GetCommandLineArgs(), NoDatabaseFlag) >= 0;
            ServerConfig settings;
            try
            {
                settings = ServerConfig.Load(Path.Combine(BaseFolder, ServerConfig.FileName), Environment.GetEnvironmentVariable);
            }
            catch (FormatException e)
            {
                Debug.LogError("[Server] Settings problem: " + e.Message);
                Application.Quit(1);
                return;
            }
            Launch(settings, noDatabase);
        }
#endif

        /// <summary>The folder with the executable (the project folder in the editor).</summary>
        public static string BaseFolder => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        public static string MigrationsFolder => Path.Combine(BaseFolder, Application.isEditor ? "server/migrations" : "migrations");

        /// <summary>Starts the server. The self-tests pass their own store to keep it over a restart.</summary>
        public static ServerHost Launch(ServerConfig settings, bool noDatabase, IGameStore existingStore = null)
        {
            GameObject host = new GameObject("ServerHost");
            DontDestroyOnLoad(host);
            ServerHost server = host.AddComponent<ServerHost>();
            server.Begin(settings, noDatabase, existingStore);
            return server;
        }

        private static DateTime UtcNow()
        {
            return DateTime.UtcNow;
        }

        private async void Begin(ServerConfig settings, bool noDatabase, IGameStore existingStore)
        {
            Instance = this;
            config = settings;
            network = NetworkManager.Singleton;
            if (!Application.isEditor)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = ActiveFrameRate;
                Time.fixedDeltaTime = 1f / ActiveFrameRate;
                Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
                Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            }
            ServerLog.Open(Path.IsPathRooted(config.log_dir) ? config.log_dir : Path.Combine(BaseFolder, config.log_dir), config.login_log_days);
            store = existingStore ?? (noDatabase ? (IGameStore)new MemoryStore(UtcNow) : new MySqlStore(config, MigrationsFolder));
            sessions = new OnlineSessions(config.max_players);
            tokens = new SessionTokens(UtcNow);
            ipBans = new IpBanList(UtcNow);
            ServerLog.Info("Starting. Protocol " + GameVersion.Protocol + ", store: " + store.Description + ".");
            try
            {
                await Open();
            }
            catch (Exception e)
            {
                ServerLog.Error("The server could not start: " + e.Message);
                Quit(1);
            }
        }

        private async Task Open()
        {
            await Task.Run(() => PasswordHasher.WarmUp());
            ServerLog.Info("Password hashing: " + PasswordHasher.ProviderName + ".");
            while (true)
            {
                try
                {
                    await Task.Run(() => store.Prepare());
                    break;
                }
                catch (StoreUnavailableException e)
                {
                    ServerLog.Warning(e.Message + " Is MariaDB running and are the db_ settings right? Trying again.");
                }
                await Task.Delay(StoreRetryMs);
                if (this == null || closed)
                {
                    return;
                }
            }
            List<SavedShop> shops = await Task.Run(() => store.LoadShops());
            SavedWorld world = await Task.Run(() => store.LoadWorld());
            List<IpBan> bans = await Task.Run(() => store.LoadIpBans());
            HashSet<string> citizenNumbers = await Task.Run(() => store.LoadCitizenNumbers());
            SavedVehicles vehicles = await Task.Run(() => store.LoadVehicles());
            PhoneDirectory phones = await Task.Run(() => store.LoadPhoneDirectory());
            CityGame.Homes.SavedHomes homes = await Task.Run(() => store.LoadHomes());
            CityGame.Life.LifeData life = await Task.Run(() => store.LoadLife());
            SavedTown town = await Task.Run(() => store.LoadTown());
            if (this == null || closed)
            {
                return;
            }
            for (int i = 0; i < bans.Count; i++)
            {
                ipBans.Set(bans[i]);
            }
            queue = new WriteQueue(store);
            wallet = new DbWalletService(queue);
            for (int i = 0; i < shops.Count; i++)
            {
                wallet.Load(WalletAccounts.ForShop(shops[i].shopId), 0, shops[i].fundsCents);
            }
            Wallets.SetService(wallet);
            ShopController.Persistence = new ShopSaver(shops, queue);
            CharacterService.Begin(new CharacterSaver(queue), citizenNumbers);
            CharacterService.Logged += ServerLog.Info;
            StartVehicles(vehicles);
            StartHomes(homes);
            StartLife(life, town);
            StartPhones(phones);
            RestoreWorld(world);
            StartNetwork();
            admin = new ServerAdmin(this);
            PlayerAdminBackend.Current = admin;
            AuthService service = new AuthService(store, queue, tokens, sessions, ipBans, config, UtcNow);
            await StartAdminApp();
            if (this == null || closed)
            {
                return;
            }
            authApi = new AuthApi(config.AuthEndPoint(), config.trusted_proxy_ips, service);
            ConnectAdminApp();
            authApi.Start();
            running = true;
            if (!Application.isEditor)
            {
                ServerConsole.StartReading();
            }
            ServerLog.Info("Ready: game on UDP port " + config.game_port + ", login API on TCP port " + config.AuthEndPoint().Port + ", at most "
                + config.max_players + " players. Nightly backups go to " + config.backup_dir + ". Type help for commands.");
            if (config.trusted_proxy_ips.Length == 0)
            {
                ServerLog.Info("trusted_proxy_ips is empty: forwarding headers are ignored (right without a proxy, wrong behind nginx).");
            }
            push.Tell(PushNotifier.Kind.Started);
        }

        /// <summary>The cars: the runtime vehicles.config.json next to the executable, then every stored car (spawned once the network runs).</summary>
        private void StartVehicles(SavedVehicles vehicles)
        {
            string problem = VehicleConfigStore.LoadRuntime(BaseFolder);
            if (problem != null)
            {
                ServerLog.Warning(VehicleConfigStore.FileName + ": " + problem);
            }
            VehicleService service = VehicleService.Begin(new VehicleSaver(queue), vehicles);
            service.MinHandlingLevel = config.min_handling_level;
            service.WarningCount = config.vehicle_warning_count;
            VehicleService.Logged += ServerLog.Info;
            ServerLog.Info("Vehicles: " + vehicles.vehicles.Count + " stored car(s), " + VehicleConfigStore.Current.models.Length + " models, handling level at least "
                + service.MinHandlingLevel + ".");
        }

        /// <summary>The phones: player.config.json next to the executable, then every number, block and open report.</summary>
        private void StartPhones(PhoneDirectory phones)
        {
            string problem = PlayerConfigStore.LoadRuntime(BaseFolder);
            if (problem != null)
            {
                ServerLog.Warning(PlayerConfigStore.FileName + ": " + problem);
            }
            PhoneService.Logged += ServerLog.Info;
            PhoneService.Begin(new PhoneSaver(queue), phones);
            CityGame.Voice.VoiceService voice = CityGame.Voice.VoiceService.Reset();
            CityGame.Voice.VoiceServerLink.Apply(config);
            voice.Persist = change => queue.Add(CityGame.Voice.VoiceServerLink.JobOf(change));
            CityGame.Voice.VoiceService.Logged += ServerLog.Info;
            ServerLog.Info("Phones: " + phones.phones.Count + " number(s), " + phones.reports.Count + " open report(s).");
        }

        private void StartNetwork()
        {
            UnityTransport transport = network.GetComponent<UnityTransport>();
            transport.SetConnectionData("0.0.0.0", (ushort)config.game_port, "0.0.0.0");
            transport.DisconnectTimeoutMS = config.dead_connection_seconds * 1000 + LibraryExtraMs;
            transport.MaxPacketQueueSize = PacketQueueSize;
            network.NetworkConfig.ConnectionApproval = true;
            HookSessions();
            if (!network.StartServer())
            {
                throw new InvalidOperationException("UDP port " + config.game_port + " could not be opened. Is another server running?");
            }
            WatchConnections();
        }

        private void Update()
        {
            if (!running)
            {
                return;
            }
            admin.RunConsole();
            UpdateAdminApp();
            UpdateSessions();
            UpdateSaving();
            if (!Application.isEditor)
            {
                int rate = sessions.Count > 0 ? ActiveFrameRate : EmptyFrameRate;
                if (Application.targetFrameRate != rate)
                {
                    Application.targetFrameRate = rate;
                }
            }
            if (Time.unscaledTime >= nextPurge)
            {
                nextPurge = Time.unscaledTime + PurgeIntervalSeconds;
                PurgeLogs();
            }
        }

        private void LateUpdate()
        {
            queue?.Publish();
        }

        private async void PurgeLogs()
        {
            try
            {
                int rows = await Task.Run(() => store.PurgeLogs(config.login_log_days, config.money_log_days, config.admin_log_days));
                if (rows > 0)
                {
                    ServerLog.Info("Deleted " + rows.ToString(CultureInfo.InvariantCulture) + " old log rows.");
                }
            }
            catch (Exception e)
            {
                ServerLog.Warning("Old log rows could not be deleted now (" + e.Message + "). Next try in a day.");
            }
        }

        /// <summary>The stop command: tells the players, saves everything and ends the process. With <paramref name="comeBack"/> the service starts it again.</summary>
        public async void Stop(bool comeBack = false)
        {
            if (!running)
            {
                return;
            }
            running = false;
            ServerLog.Info("Stopping.");
            authApi.Dispose();
            List<OnlineSession> online = sessions.Snapshot();
            if (CityGame.Life.LifeWorld.Exists)
            {
                // Before the players are sent away one by one: that would look as if they all quit the race.
                CityGame.Life.LifeWorld.Current.Races.Stop();
            }
            SaveEverything();
            for (int i = 0; i < online.Count; i++)
            {
                Disconnect(online[i], "The server is restarting. Try again in a minute.");
            }
            // A moment for the goodbye messages to leave; their players are saved as they go.
            await Task.Delay(1000);
            Close();
            Quit(comeBack ? ComeBackCode : 0);
        }

        private void Quit(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(code);
#endif
        }

        private void OnApplicationQuit()
        {
            Close();
        }

        private void OnDestroy()
        {
            Close();
        }

        /// <summary>Saves what is left and releases everything. Also the path for a plain SIGTERM or window close.</summary>
        private void Close()
        {
            if (closed)
            {
                return;
            }
            closed = true;
            running = false;
            StopAdminApp();
            authApi?.Dispose();
            if (queue != null)
            {
                if (CityGame.Life.LifeWorld.Exists)
                {
                    CityGame.Life.LifeWorld.Current.LeaveAll();
                }
                if (VehicleService.Exists)
                {
                    VehicleService.Current.SaveAll(true);
                }
                SaveEverything();
                PhoneService.End();
                queue.Publish();
                bool stored = queue.WaitUntilStored(20000);
                ServerLog.Info(stored ? "Everything is saved. Bye." : "The database did not answer in time; the last changes are lost.");
                queue.Dispose();
            }
            UnhookSessions();
            ShopController.Persistence = null;
            CharacterService.Logged -= ServerLog.Info;
            CharacterService.End();
            VehicleService.Logged -= ServerLog.Info;
            VehicleService.End();
            StopHomes();
            StopLife();
            PhoneService.Logged -= ServerLog.Info;
            PhoneService.End();
            CityGame.Voice.VoiceService.Logged -= ServerLog.Info;
            CityGame.Voice.VoiceService.Reset();
            PlayerAdminBackend.Current = null;
            PlayerAccounts.Clear();
            ServerLog.Close();
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
#endif
