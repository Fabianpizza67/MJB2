using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CityGame.Server
{
    /// <summary>
    /// The private admin API: everything under /admin/ on the login port. Only the paired device gets an answer, everybody else the same "not paired",
    /// also for paths that do not exist. Runs on the web threads; whatever touches the game goes through <see cref="MainThreadCalls"/>.
    /// Every call is written to the server log, and every action also to the admin log, by the code that does it.
    /// </summary>
    public sealed partial class AdminAppApi
    {
        private const string Root = "/admin/";
        private const string Bearer = "Bearer ";
        private const int MaxPushToken = 512;
        private const int WarningsShown = 100;
        private const int RefusalLogSeconds = 60;

        private static readonly InviteService.Person Owner = new InviteService.Person { name = AdminDevices.LogName, isAdmin = true };

        private readonly AdminDevices devices;
        private readonly IGameStore store;
        private readonly WriteQueue queue;
        private readonly InviteService invites;
        private readonly CouncilPlans plans;
        private readonly IAdminAppBackend game;
        private readonly MainThreadCalls calls;
        private readonly Func<DateTime> clock;
        private readonly object refusalGate = new object();
        private DateTime lastRefusalLog;

        /// <summary>True when notifications can be sent (for the status screen).</summary>
        public Func<bool> PushReady { get; set; } = () => false;

        /// <summary>The folder whose disk is shown.</summary>
        public string DataFolder { get; set; } = ".";

        public AdminAppApi(AdminDevices devices, IGameStore store, WriteQueue queue, InviteService invites, CouncilPlans plans, IAdminAppBackend game, MainThreadCalls calls, Func<DateTime> clock)
        {
            this.devices = devices;
            this.store = store;
            this.queue = queue;
            this.invites = invites;
            this.plans = plans;
            this.game = game;
            this.calls = calls;
            this.clock = clock;
        }

        public HttpReply Handle(HttpRequest request, string ip)
        {
            string path = request.path.Substring(Root.Length);
            AdminAppRequest body = Body(request);
            if (path == "pair" && request.method == "POST")
            {
                return Pair(body, ip);
            }
            AdminDevice device = devices.Check(TokenOf(request));
            if (device == null)
            {
                LogRefusal(ip);
                return Refuse(401, "not_paired", "This device is not paired.");
            }
            if (path != "tv/videos/part" || body == null || body.from == 0)
            {
                // The further pieces of a video are not written down: it is one thing that somebody looks at.
                ServerLog.Info("Admin app: " + request.method + " " + (IsKnown(path) ? path : "unknown path"));
            }
            try
            {
                return Answer(path, request.method == "POST", body, device);
            }
            catch (StoreUnavailableException)
            {
                return Refuse(503, "database", "The database is not reachable right now.");
            }
            catch (TimeoutException)
            {
                return Refuse(503, "busy", "The server is busy or stopping. Try again in a moment.");
            }
        }

        private const int PicturesShown = 20;
        private const int PictureSide = 256;
        private const int MostPictureSide = 1024;

        private static readonly string[] Views = { "status", "players", "invites", "economy", "reports", "pictures", "warnings", "plans", "tv" };

        private static readonly string[] Actions =
        {
            "kick", "ban", "unban", "invites/make", "invites/cancel", "reports/clear", "pictures/keep", "pictures/remove", "plans/approve", "plans/reject", "console", "restart", "push-token", "tv/videos/part"
        };

        private static bool IsKnown(string path)
        {
            return Array.IndexOf(Views, path) >= 0 || IsAction(path);
        }

        private static bool IsAction(string path)
        {
            return Array.IndexOf(Actions, path) >= 0 || TvCommand(path) != null;
        }

        private HttpReply Answer(string path, bool post, AdminAppRequest body, AdminDevice device)
        {
            if (!IsKnown(path))
            {
                return Refuse(404, "unknown", "The server does not know this request.");
            }
            if (post != IsAction(path))
            {
                return Refuse(405, "method", "Wrong kind of request.");
            }
            if (post && body == null)
            {
                return Refuse(400, "bad_request", "Bad request.");
            }
            string tv = TvCommand(path);
            if (tv != null)
            {
                return TvAct(tv, body);
            }
            switch (path)
            {
                case "tv":
                    return Json(calls.Ask(() => game.AppTv()));
                case "tv/videos/part":
                    return VideoPart(body);
                case "status":
                    return Status();
                case "players":
                    return Json(new AdminAppPlayers { ok = true, players = calls.Ask(() => game.AppPlayers()) });
                case "invites":
                    return Invites();
                case "economy":
                    return Json(Economy(store.LoadEconomy()));
                case "reports":
                    return Json(new AdminAppReports { ok = true, reports = calls.Ask(() => game.AppReports()) });
                case "pictures":
                    return Pictures();
                case "warnings":
                    return Warnings();
                case "plans":
                    return Plans();
                case "kick":
                    return Done(calls.Ask(() => game.AppKick(body.name ?? string.Empty, body.reason)));
                case "ban":
                    return Done(calls.Ask(() => game.AppBan(body.name ?? string.Empty, body.duration ?? string.Empty, body.reason)));
                case "unban":
                    return Done(calls.Ask(() => game.AppUnban(body.name ?? string.Empty)));
                case "invites/make":
                {
                    string text = invites.Make(Owner, body.uses, body.days, body.note, out string code);
                    return Json(new AdminAppAnswer { ok = code != null, code = code != null ? CityGame.Net.InviteCodes.Format(code) : string.Empty, message = text });
                }
                case "invites/cancel":
                    return Done(invites.Cancel(Owner, body.code ?? string.Empty));
                case "reports/clear":
                    return Done(calls.Ask(() => game.AppClearReport(body.id)));
                case "pictures/keep":
                case "pictures/remove":
                    return Done(calls.Ask(() => game.AppJudgePicture(body.id, path == "pictures/keep")));
                case "plans/approve":
                    return Decided(plans.Approve(body.id, body.price_cents, AdminDevices.LogName), "The plan is approved.");
                case "plans/reject":
                    return Decided(plans.Reject(body.id, AdminDevices.LogName), "The plan is rejected.");
                case "console":
                    return Console(body);
                case "restart":
                    return body.confirm ? Done(calls.Ask(() => game.AppRestart())) : Refuse(409, "confirm", "Restart the server? Everybody who is playing is disconnected for about a minute.");
                default:
                    return PushToken(body, device);
            }
        }

        private HttpReply Pair(AdminAppRequest body, string ip)
        {
            if (body == null)
            {
                return Refuse(400, "bad_request", "Bad request.");
            }
            switch (devices.Pair(body.email, body.password, body.device, ip, out string token, out int wait))
            {
                case AdminDevices.PairResult.Paired:
                    return Json(new AdminAppPaired { ok = true, message = "This device is paired.", token = token });
                case AdminDevices.PairResult.TooMany:
                    return Refuse(429, "too_many", "Too many attempts. Try again in " + Math.Max(1, (wait + 59) / 60) + " minutes.");
                case AdminDevices.PairResult.Unavailable:
                    return Refuse(503, "unavailable", "The server cannot do this right now. Try again in a moment.");
                default:
                    return Refuse(401, "refused", AdminDevices.PairRefused);
            }
        }

        private HttpReply Status()
        {
            AdminAppStatus status = new AdminAppStatus
            {
                ok = true, build = CityGame.Net.GameVersion.PublishedBuild, protocol = CityGame.Net.GameVersion.Protocol, database_ok = queue.Healthy, changes_waiting = queue.Waiting,
                errors = ServerLog.ErrorCount, warnings = ServerLog.WarningCount, problems = ServerLog.RecentProblems(), push_on = PushReady()
            };
            ServerHealth.Memory(out status.memory_used_mb, out status.memory_total_mb, out status.memory_free_mb);
            ServerHealth.Disk(DataFolder, out status.disk_free_mb, out status.disk_total_mb);
            calls.Ask(() =>
            {
                game.FillStatus(status);
                return true;
            });
            try
            {
                status.plans_waiting = store.CountWaitingPlans();
                List<WarningRow> newest = store.LoadWarnings(1);
                status.newest_warning = newest.Count > 0 ? newest[0].id : 0;
            }
            catch (StoreUnavailableException)
            {
                // The screen must also work while the database is away: that is when it is needed.
                status.plans_waiting = -1;
                status.newest_warning = -1;
                status.database_ok = false;
            }
            return Json(status);
        }

        private HttpReply Invites()
        {
            AdminAppInvites answer = new AdminAppInvites { ok = true };
            List<InviteRecord> found = invites.List(Owner, true);
            DateTime now = clock();
            for (int i = 0; i < found.Count; i++)
            {
                answer.invites.Add(new AdminAppInvite
                {
                    invite = CityGame.Net.InviteCodes.Format(found[i].code), made_by = found[i].createdByName ?? string.Empty, note = found[i].note, status = found[i].Status(now),
                    expires = found[i].expiresAt.HasValue ? Time(found[i].expiresAt.Value) : string.Empty, uses = found[i].uses, max_uses = found[i].maxUses
                });
            }
            return Json(answer);
        }

        /// <summary>The pictures come straight from the database: reading and packing them again must not stop the game.</summary>
        private HttpReply Pictures()
        {
            List<AdminAppPicture> rows = calls.Ask(() => game.AppPictures());
            AdminAppPictures answer = new AdminAppPictures { ok = true, waiting = rows.Count };
            for (int i = 0; i < rows.Count && i < PicturesShown; i++)
            {
                byte[] data = store.LoadPictureData(rows[i].id);
                CityGame.Pictures.PictureFile file = data != null ? CityGame.Pictures.PictureFile.Load(data, MostPictureSide) : null;
                rows[i].png = file != null ? Convert.ToBase64String(CityGame.Pictures.PngWriter.Write(file.Dots(PictureSide))) : string.Empty;
                answer.pictures.Add(rows[i]);
            }
            return Json(answer);
        }

        private HttpReply Warnings()
        {
            AdminAppWarnings answer = new AdminAppWarnings { ok = true };
            List<WarningRow> rows = store.LoadWarnings(WarningsShown);
            for (int i = 0; i < rows.Count; i++)
            {
                answer.warnings.Add(new AdminAppWarning { id = rows[i].id, at = Time(rows[i].at), text = rows[i].text });
            }
            return Json(answer);
        }

        private HttpReply Plans()
        {
            AdminAppPlans answer = new AdminAppPlans { ok = true };
            List<CouncilPlan> found = plans.Shown();
            for (int i = 0; i < found.Count; i++)
            {
                CouncilPlan p = found[i];
                answer.plans.Add(new AdminAppPlan
                {
                    id = p.id, title = p.title, description = p.description, plot = p.plot, status = p.status, price_cents = p.priceCents ?? -1, created = Time(p.createdAt),
                    decided = p.decidedAt.HasValue ? Time(p.decidedAt.Value) : string.Empty
                });
            }
            return Json(answer);
        }

        private static AdminAppEconomy Economy(EconomyOverview o)
        {
            AdminAppEconomy answer = new AdminAppEconomy
            {
                ok = true, total_cents = o.TotalCents, cash_cents = o.cashCents, bank_cents = o.bankCents, company_cents = o.companyCents, shop_cents = o.shopCents,
                town_cents = o.townCents, day_in_cents = o.inCents, day_out_cents = o.outCents, move_days = EconomyOverview.MoveDays
            };
            AddGroups(o.moneyIn, answer.money_in);
            AddGroups(o.moneyOut, answer.money_out);
            for (int i = 0; i < o.biggest.Count; i++)
            {
                answer.biggest.Add(new AdminAppMove { at = Time(o.biggest[i].at), from = o.biggest[i].from, to = o.biggest[i].to, cents = o.biggest[i].cents, reason = o.biggest[i].reason });
            }
            return answer;
        }

        private static void AddGroups(List<MoneyGroup> from, List<AdminAppMoneyGroup> to)
        {
            for (int i = 0; i < from.Count; i++)
            {
                to.Add(new AdminAppMoneyGroup { reason = from[i].reason, cents = from[i].cents, count = from[i].count });
            }
        }

        private HttpReply Console(AdminAppRequest body)
        {
            string line = ServerLog.Clean(body.command).Trim();
            if (line.Length == 0)
            {
                return Refuse(400, "empty", "Type a command first. help shows all of them.");
            }
            string question = AdminCommandRules.Question(line);
            if (question != null && !body.confirm)
            {
                return Refuse(409, "confirm", question);
            }
            string output = calls.Ask(() => game.AppCommand(line));
            return Done(string.IsNullOrEmpty(output) ? "Done." : output);
        }

        private HttpReply PushToken(AdminAppRequest body, AdminDevice device)
        {
            string token = (body.push_token ?? string.Empty).Trim();
            if (token.Length == 0 || token.Length > MaxPushToken || token != ServerLog.Clean(token))
            {
                return Refuse(400, "bad_request", "Bad request.");
            }
            devices.SetPushToken(device, token);
            return Done("Notifications go to this device.");
        }

        private void LogRefusal(string ip)
        {
            lock (refusalGate)
            {
                if ((clock() - lastRefusalLog).TotalSeconds < RefusalLogSeconds)
                {
                    return;
                }
                lastRefusalLog = clock();
            }
            ServerLog.Info("Admin app: a request without a valid key was refused, from " + ClientAddress.Masked(ip) + " (more within a minute are not written down).");
        }

        private static string TokenOf(HttpRequest request)
        {
            string header = request.Header("authorization");
            return header != null && header.StartsWith(Bearer, StringComparison.Ordinal) ? header.Substring(Bearer.Length).Trim() : null;
        }

        private static AdminAppRequest Body(HttpRequest request)
        {
            try
            {
                return JsonUtility.FromJson<AdminAppRequest>(request.body);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static string Time(DateTime at)
        {
            return at.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        }

        private static HttpReply Done(string message)
        {
            return Json(new AdminAppAnswer { ok = true, message = message });
        }

        private static HttpReply Decided(string problem, string done)
        {
            return problem == null ? Done(done) : Refuse(409, "refused", problem);
        }

        private static HttpReply Refuse(int status, string code, string message)
        {
            return new HttpReply(status, JsonUtility.ToJson(new AdminAppAnswer { ok = false, code = code, message = message }));
        }

        private static HttpReply Json(AdminAppAnswer answer)
        {
            return new HttpReply(200, JsonUtility.ToJson(answer));
        }
    }
}
