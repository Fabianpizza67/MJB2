#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.IO;
using System.Threading.Tasks;
using CityGame.Economy;
using CityGame.Phones;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server
{
    /// <summary>The private admin API: who is paired, what it may ask, the warnings and the notifications. Without admin_owner none of it runs.</summary>
    public partial class ServerHost
    {
        /// <summary>Not 0, so the service manager starts the server again (Restart=on-failure).</summary>
        private const int ComeBackCode = 75;

        private readonly MainThreadCalls appCalls = new MainThreadCalls();
        private readonly ServerHealth health = new ServerHealth();
        private AdminDevices appDevices;
        private CouncilPlans council;
        private PushNotifier push;
        private FcmSender pushSender;
        private MoneyWatch moneyWatch;

        public AdminDevices AppDevices => appDevices;

        /// <summary>Where the town council hands in a plan that was voted for.</summary>
        public CouncilPlans Council => council;

        public PushNotifier Push => push;
        public ServerHealth Health => health;

        /// <summary>After the admin object exists and before the login API starts.</summary>
        private async Task StartAdminApp()
        {
            appDevices = new AdminDevices(store, config.admin_owner, UtcNow, line => LogApp(AdminDevices.LogName, line));
            council = new CouncilPlans(store, config.admin_money_max_euros * 100L, line => LogApp(AdminDevices.LogName, line));
            await Task.Run(() => appDevices.Load());
            if (this == null || closed)
            {
                return;
            }
            pushSender = appDevices.Enabled ? LoadPushKey() : null;
            push = new PushNotifier(pushSender, () => appDevices.Current, UtcNow);
            appDevices.PairingFailed += () => push.Tell(PushNotifier.Kind.PairingFailed);
            appDevices.PairingDone += () => push.Tell(PushNotifier.Kind.Paired);
            council.Waiting += () => push.Tell(PushNotifier.Kind.Plan);
            PhoneService.ReportMade += OnReportMade;
            CityGame.Life.LifeWorld.PictureReported += OnPictureReported;
            CityGame.Life.LifeWorld.TvNeedsAdmin += OnTvNeedsAdmin;
            RpcGuard.Suspicious += OnSuspicious;
            moneyWatch = new MoneyWatch(config.warn_move_euros, config.warn_hour_euros, UtcNow, (account, what) => Warn("Money: " + OwnerOf(account) + " " + what));
            wallet.Moved += moneyWatch.Look;
        }

        /// <summary>Hands /admin/ to the API, once the login API exists.</summary>
        private void ConnectAdminApp()
        {
            if (!appDevices.Enabled)
            {
                return;
            }
            InviteService invites = new InviteService(store, config, UtcNow, LogApp);
            AdminAppApi api = new AdminAppApi(appDevices, store, queue, invites, council, admin, appCalls, UtcNow) { PushReady = () => push.Ready, DataFolder = BaseFolder };
            authApi.Admin = api.Handle;
            ServerLog.Info("Admin API: on, " + (appDevices.Current != null ? "one device paired" : "no device paired") + ", notifications " + (pushSender != null ? "on." : "off."));
        }

        private static string FullPath(string path)
        {
            return Path.IsPathRooted(path) ? path : Path.Combine(BaseFolder, path);
        }

        private FcmSender LoadPushKey()
        {
            if (string.IsNullOrWhiteSpace(config.fcm_service_account_file))
            {
                ServerLog.Info("Notifications are off: fcm_service_account_file is empty.");
                return null;
            }
            FcmSender sender = FcmSender.Load(FullPath(config.fcm_service_account_file), UtcNow, out string problem);
            if (sender == null)
            {
                ServerLog.Warning("Notifications are off: fcm_service_account_file cannot be used, " + problem + ". Everything else works.");
            }
            return sender;
        }

        private void UpdateAdminApp()
        {
            appCalls.RunWaiting();
            health.Tick(Time.unscaledDeltaTime);
        }

        /// <summary>Stores a warning for the admin and sends a notification.</summary>
        private void Warn(string text)
        {
            queue.Add(new AdminLogJob { admin = WarningRow.LogName, action = text });
            ServerLog.Info("Warning for the admin: " + text);
            push.Tell(PushNotifier.Kind.Warning);
        }

        private void OnSuspicious(ulong clientId, string what)
        {
            OnlineSession session = sessions.FindClient(clientId);
            Warn("Cheating? " + (session != null ? session.username : "somebody who was logging in") + ": " + what);
        }

        private void OnReportMade()
        {
            push.Tell(PushNotifier.Kind.Report);
        }

        private void OnPictureReported()
        {
            push.Tell(PushNotifier.Kind.Picture);
        }

        private void OnTvNeedsAdmin(string what)
        {
            push.Tell(PushNotifier.Kind.Television);
        }

        private string OwnerOf(string account)
        {
            if (WalletAccounts.TryGetAccountId(account, out long id))
            {
                CityGame.Life.LifeWorld life = CityGame.Life.LifeWorld.Exists ? CityGame.Life.LifeWorld.Current : null;
                string name = life?.NameOf(id);
                return string.IsNullOrEmpty(name) ? "account " + id : name;
            }
            return AdminMoneyRules.NameOf(account);
        }

        /// <summary>From any thread.</summary>
        private void LogApp(string by, string action)
        {
            queue.AddNow(new AdminLogJob { admin = by, action = action });
            ServerLog.Info("Admin action by " + by + ": " + action);
        }

        private void StopAdminApp()
        {
            PhoneService.ReportMade -= OnReportMade;
            CityGame.Life.LifeWorld.PictureReported -= OnPictureReported;
            CityGame.Life.LifeWorld.TvNeedsAdmin -= OnTvNeedsAdmin;
            RpcGuard.Suspicious -= OnSuspicious;
            if (wallet != null && moneyWatch != null)
            {
                wallet.Moved -= moneyWatch.Look;
            }
            push?.Dispose();
            pushSender?.Dispose();
        }
    }
}
#endif
