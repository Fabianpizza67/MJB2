#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using CityGame.Life;
using CityGame.Phones;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server
{
    /// <summary>What the admin API asks of the game, the console commands to look after it, and the council's test plan.</summary>
    public sealed partial class ServerAdmin : IAdminAppBackend
    {
        private const string AppHelp =
              "  adminapp list                        the device that may use the admin API, and earlier ones\n"
            + "  adminapp revoke                      removes it; after this another one can be paired\n"
            + "  testplan [title]                     a council plan to try approving and rejecting with\n";

        private const int AnnounceSeconds = 30;
        private const int QuietRestartSeconds = 1;
        private const int DevicesShown = 10;
        private bool restarting;

        public static bool IsAppCommand(string name)
        {
            return name == "adminapp" || name == "testplan";
        }

        private async Task<string> RunAppCommand(ServerCommand command)
        {
            if (command.name == "testplan")
            {
                string title = command.args.Count > 0 ? command.Rest(0) : "New playground";
                long id = await Task.Run(() => host.Council.VotePassed(title, "A plan made with the console to try things with. Nothing is built.", "Test plot"));
                Log(ConsoleName, "testplan " + id);
                return "Council plan " + id + " is waiting for a decision.";
            }
            AdminDevices devices = host.AppDevices;
            if (!devices.Enabled)
            {
                return "The admin API is off: admin_owner in " + ServerConfig.FileName + " is empty.";
            }
            switch (command.Rest(0))
            {
                case "list":
                    return Describe(await Task.Run(() => host.Store.LoadAdminDevices(DevicesShown)));
                case "revoke":
                    string address = devices.Current?.pushToken;
                    int revoked = await Task.Run(() => devices.Revoke());
                    if (revoked == 0)
                    {
                        return "No device was paired. Pairing is open again, also after too many wrong tries.";
                    }
                    Log(ConsoleName, "adminapp revoke");
                    host.Push.Tell(PushNotifier.Kind.Unpaired, address);
                    return "The device is removed. Another one can be paired now.";
                default:
                    return "Use: adminapp list, or adminapp revoke";
            }
        }

        private static string Describe(List<AdminDevice> devices)
        {
            if (devices.Count == 0)
            {
                return "No device was ever paired.";
            }
            List<string> lines = new List<string>();
            for (int i = 0; i < devices.Count; i++)
            {
                AdminDevice d = devices[i];
                lines.Add("  " + d.name + ", paired " + Day(d.pairedAt) + (d.revokedAt.HasValue ? ", removed " + Day(d.revokedAt.Value)
                    : ", last seen " + Day(d.lastSeenAt) + ", notifications " + (string.IsNullOrEmpty(d.pushToken) ? "off" : "on") + "  (paired now)"));
            }
            return string.Join("\n", lines);
        }

        private static string Day(DateTime at)
        {
            return at.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";
        }

        // ---------------------------------------------------------------- the admin API

        public void FillStatus(AdminAppStatus status)
        {
            status.uptime_seconds = (long)Time.realtimeSinceStartupAsDouble;
            status.players = host.Sessions.Count;
            status.max_players = host.Config.max_players;
            status.tick_ms = host.Health.AverageTickMs;
            status.worst_tick_ms = host.Health.WorstTickMs;
            status.target_tick_rate = Application.targetFrameRate;
            status.pictures_reported = LifeWorld.Current != null ? LifeWorld.Current.Pictures.Waiting().Count : 0;
            status.tv_reports = LifeWorld.Current != null ? LifeWorld.Current.Tv.Reports.Count : 0;
            status.tv_videos = LifeWorld.Current != null ? LifeWorld.Current.Tv.VideosWaiting : 0;
            status.reports_open = PhoneService.Exists ? PhoneService.Current.OpenReports().Count : 0;
        }

        public List<AdminAppPlayer> AppPlayers()
        {
            List<AdminAppPlayer> players = new List<AdminAppPlayer>();
            List<OnlineSession> online = host.Sessions.Snapshot();
            for (int i = 0; i < online.Count; i++)
            {
                players.Add(new AdminAppPlayer
                {
                    name = online[i].username, character = ServerHost.CharacterNameOf(online[i].clientId) ?? string.Empty, admin = online[i].isAdmin,
                    minutes = (int)(DateTime.UtcNow - online[i].connectedAt).TotalMinutes
                });
            }
            return players;
        }

        public Task<string> AppKick(string name, string reason)
        {
            return Task.FromResult(Kick(AdminDevices.LogName, name, reason));
        }

        public Task<string> AppBan(string name, string duration, string reason)
        {
            return Ban(AdminDevices.LogName, name, duration, reason);
        }

        public Task<string> AppUnban(string name)
        {
            return Unban(AdminDevices.LogName, name);
        }

        public List<AdminAppReport> AppReports()
        {
            List<AdminAppReport> rows = new List<AdminAppReport>();
            if (!PhoneService.Exists)
            {
                return rows;
            }
            List<PhoneReport> open = PhoneService.Current.OpenReports();
            for (int i = open.Count - 1; i >= 0 && rows.Count < DevicesShown * 5; i--)
            {
                rows.Add(new AdminAppReport
                {
                    id = open[i].id, at = open[i].atUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture), text = open[i].context.TrimEnd('\n'),
                    reporter = PhoneService.Current.NameFor(open[i].reporterId), reported = PhoneService.Current.NameFor(open[i].reportedId)
                });
            }
            if (rows.Count > 0)
            {
                // Like the command report: reading private texts is written down.
                Log(AdminDevices.LogName, "read " + rows.Count + " open report(s)");
            }
            return rows;
        }

        public string AppClearReport(long id)
        {
            if (id <= 0 || !PhoneService.Exists || PhoneService.Current.ClearReports(id) == 0)
            {
                return "There is no such open report.";
            }
            Log(AdminDevices.LogName, "clearreport " + id);
            return "The report is dealt with.";
        }

        public List<AdminAppPicture> AppPictures()
        {
            List<AdminAppPicture> rows = new List<AdminAppPicture>();
            LifeWorld life = LifeWorld.Current;
            if (life != null)
            {
                foreach (CityGame.Pictures.Picture p in life.Pictures.Waiting())
                {
                    rows.Add(new AdminAppPicture
                    {
                        id = p.id, name = p.name, owner = life.Person(p.owner).username, reporter = life.Person(p.reporter).username, design = p.kind == CityGame.Pictures.PictureKind.Design,
                        at = p.reportedAt.HasValue ? p.reportedAt.Value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) : string.Empty
                    });
                }
            }
            return rows;
        }

        public string AppJudgePicture(long id, bool keep)
        {
            LifeWorld life = LifeWorld.Current;
            return life == null ? "The world is not running." : keep ? life.Pictures.KeepIt(AdminDevices.LogName, id) ?? "Everybody sees this picture again." : life.Pictures.Remove(AdminDevices.LogName, id) ?? "This picture is gone for good.";
        }

        public async Task<string> AppCommand(string line)
        {
            Log(AdminDevices.LogName, "command: " + AdminCommandRules.ForLog(line));
            try
            {
                return await Execute(line);
            }
            catch (StoreUnavailableException)
            {
                return "The database is not reachable right now.";
            }
            catch (Exception e)
            {
                ServerLog.Error("Admin app command failed: " + e.GetType().Name + ".");
                return "That did not work: " + e.Message;
            }
        }

        public string AppRestart()
        {
            if (restarting)
            {
                return "The server is restarting already.";
            }
            restarting = true;
            Log(AdminDevices.LogName, "restart");
            bool somebody = host.Sessions.Count > 0;
            if (somebody)
            {
                Say("The server restarts in " + AnnounceSeconds + " seconds. It is back in about a minute.");
            }
            RestartAfter(somebody ? AnnounceSeconds : QuietRestartSeconds);
            return somebody ? "The players were told. The server restarts in " + AnnounceSeconds + " seconds." : "Nobody is online. The server restarts now.";
        }

        /// <summary>A little later, so this answer can still leave.</summary>
        private async void RestartAfter(int seconds)
        {
            await Task.Delay(seconds * 1000);
            if (host != null)
            {
                host.Stop(true);
            }
        }
    }
}
#endif
