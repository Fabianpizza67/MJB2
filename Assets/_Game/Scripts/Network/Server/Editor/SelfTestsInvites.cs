using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CityGame.Core.EditorTools;
using CityGame.Net;
using CityGame.Server;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Invite codes: how they are written, registering with good and bad codes, two people at once, the limit on wrong codes, and what inviters and
    /// admins may do. On the -nodb store and, through <see cref="RunOn"/>, on the test database.
    /// </summary>
    public static class SelfTestsInvites
    {
        private const string Password = SelfTestsAuth.Password;

        /// <summary>A password that the rules refuse.</summary>
        private const string TooShort = "short";

        public static void Run()
        {
            Writing();
            Settings();
            using (SelfTestsAuth.Rig rig = new SelfTestsAuth.Rig(null))
            {
                RunOn(rig, "[-nodb] ");
                EndsByItself(rig);
            }
        }

        public static void RunOn(SelfTestsAuth.Rig rig, string mode)
        {
            string id = Guid.NewGuid().ToString("N").Substring(0, 8);
            Registering(rig, mode, id);
            Failing(rig, mode, id);
            AtTheSameTime(rig, mode, id);
            WrongCodes(rig, mode, id);
            Rights(rig, mode, id);
            WhoInvitedWhom(rig, mode, id);
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "invites: " + what);
        }

        private static void Writing()
        {
            const string code = "ABCDEFGH2345";
            Check(InviteCodes.Format(code) == "ABCD-EFGH-2345" && InviteCodes.Format("abcde") == "ABCD-E" && InviteCodes.Format("ABCD-") == "ABCD" && InviteCodes.Format("") == "", "shown in groups of four");
            string[] same = { code, "abcd-efgh-2345", " ABCD EFGH 2345 ", "abcdefgh2345", "Ab-Cd-Ef-Gh-23-45", "ABCD\u2013EFGH\u20132345" };
            for (int i = 0; i < same.Length; i++)
            {
                Check(InviteCodes.Normalize(same[i]) == code, "'" + same[i] + "' is the same code");
            }
            string[] bad = { null, "", "ABCD", "ABCD-EFGH-234", "ABCD-EFGH-23456", "0BCD-EFGH-2345", "OBCD-EFGH-2345", "1BCD-EFGH-2345", "IBCD-EFGH-2345", "LBCD-EFGH-2345" };
            for (int i = 0; i < bad.Length; i++)
            {
                Check(InviteCodes.Normalize(bad[i]) == null && AccountRules.CheckInviteCode(bad[i]) != null, "'" + bad[i] + "' is not a code");
            }
            Check(InviteCodes.Format("OI10-LLLL") == "OI10-LLLL", "a wrong character stays visible");
            Check(InviteCodes.FormattedCursor("ABCDE", 5) == 6 && InviteCodes.FormattedCursor("ABCD", 4) == 4 && InviteCodes.FormattedCursor("abcdefgh2345", 12) == 14
                && InviteCodes.FormattedCursor("", 0) == 0 && InviteCodes.FormattedCursor("ABXCD-EFGH", 3) == 3, "the text cursor moves along with the dashes");
            Check(InviteCodes.Masked(code) == "...2345" && InviteCodes.Masked("x") == "...", "logs get the last four characters");
            Check(InviteCodes.Alphabet.Length == 31 && InviteCodes.Alphabet.IndexOfAny("0O1IL".ToCharArray()) < 0, "no look-alikes in the alphabet");
        }

        private static void Settings()
        {
            ServerConfig config = new ServerConfig();
            Check(config.inviter_max_active_invites == 10 && config.inviter_max_uses_per_invite == 5 && config.inviter_max_expiry_days == 30, "settings: the standard limits");
            Check(config.invite_wrong_tries == 10 && config.invite_wrong_window_minutes == 10 && config.invite_wrong_block_minutes == 15, "settings: the standard limit on wrong codes");
            string example = File.ReadAllText("server/server.config.example.json");
            Check(example.Contains("\"inviter_max_active_invites\": 10") && example.Contains("\"inviter_max_uses_per_invite\": 5") && example.Contains("\"inviter_max_expiry_days\": 30")
                && example.Contains("\"invite_wrong_tries\": 10"), "settings: the example file has them");
            ServerConfig other = ServerConfig.Load("no such file", name => name == "CITY_INVITER_MAX_USES_PER_INVITE" ? "3" : name == "CITY_MAX_PLAYERS" ? "7" : null);
            config.TakeInviteSettings(other);
            Check(config.inviter_max_uses_per_invite == 3 && config.max_players != 7, "settings: reloadconfig takes the invite settings and nothing else");
        }

        private static void Registering(SelfTestsAuth.Rig rig, string mode, string id)
        {
            string none = rig.Register("IA" + id, "198.51.100.1", code: string.Empty).code;
            string invalid = rig.Register("IA" + id, "198.51.100.1", code: "ABCD-EFGH-2345").code;
            Check(none == AuthCodes.BadInvite && invalid == AuthCodes.BadInvite && rig.store.FindAccount("IA" + id) == null, mode + "no code and an unknown code are refused");

            string code = rig.Invite();
            string typed = " " + InviteCodes.Format(code).ToLowerInvariant().Replace("-", " - ") + " ";
            Check(rig.Register("IA" + id, "198.51.100.1", code: typed).ok && rig.Login("IA" + id, "198.51.100.1").ok, mode + "lower case, spaces and dashes are fine, and the account can log in without a code");
            Check(rig.Register("IB" + id, "198.51.100.2", code: code).code == AuthCodes.BadInvite, mode + "a code for one use works once");

            string two = rig.Invite(2);
            Check(rig.Register("IB" + id, "198.51.100.2", code: two).ok && rig.Register("IC" + id, "198.51.100.2", code: InviteCodes.Format(two)).ok
                && rig.Register("ID" + id, "198.51.100.2", code: two).code == AuthCodes.BadInvite, mode + "a code for two uses works twice, not three times");

            string expired = rig.Invite(5, DateTime.UtcNow.AddMinutes(-1));
            string cancelled = rig.Invite(5);
            rig.store.CancelInvite(cancelled, null);
            AuthResponse a = rig.Register("ID" + id, "198.51.100.3", code: expired);
            AuthResponse b = rig.Register("ID" + id, "198.51.100.3", code: cancelled);
            AuthResponse c = rig.Register("ID" + id, "198.51.100.3", code: "ABCD-EFGH-2345");
            Check(a.code == AuthCodes.BadInvite && b.code == AuthCodes.BadInvite, mode + "expired and cancelled codes are refused");
            Check(a.message == b.message && b.message == c.message && a.message == AuthTexts.BadInvite, mode + "the answer is the same for every kind of bad code");
            Check(rig.Register("IA" + id, "198.51.100.3", code: "ABCD-EFGH-2345").code == AuthCodes.BadInvite, mode + "without a good code nobody learns that a name is taken");
            Check(rig.Login("IA" + id, "198.51.100.3").ok && rig.Login("IB" + id, "198.51.100.3").ok, mode + "cancelling and using up codes does nothing to accounts");
        }

        private static void Failing(SelfTestsAuth.Rig rig, string mode, string id)
        {
            string code = rig.Invite();
            AuthResponse taken = rig.Register("IA" + id, "198.51.100.4", code: code);
            Check(taken.code == AuthCodes.NameTaken && Uses(rig, code) == 0, mode + "name taken: the code is not used");
            Check(rig.store.RegisterAccount(Account("ia" + id), code, out _, out _) == RegisterResult.NameTaken && Uses(rig, code) == 0, mode + "name taken at the last moment: the use is given back");
            Check(rig.Register("IE" + id, "198.51.100.4", email: "nothing", code: code).code == AuthCodes.Invalid && rig.Register("IE" + id, "198.51.100.4", password: TooShort, code: code).code == AuthCodes.Invalid
                && rig.Register("IE" + id, "198.51.100.4", rules: 0, code: code).code == AuthCodes.RulesRequired && Uses(rig, code) == 0, mode + "a bad email, a bad password or no rules: the code is not used");
            Check(rig.Register("IE" + id, "198.51.100.4", code: code).ok && Uses(rig, code) == 1, mode + "then the same code still works");
        }

        private static void AtTheSameTime(SelfTestsAuth.Rig rig, string mode, string id)
        {
            const int people = 8;
            int wrong = 0;
            for (int round = 0; round < 10; round++)
            {
                string code = rig.Invite();
                int won = 0;
                int made = 0;
                int r = round;
                Together(people, i =>
                {
                    string name = "R" + r + i + id;
                    if (rig.store.RegisterAccount(Account(name), code, out _, out _) == RegisterResult.Ok)
                    {
                        Interlocked.Increment(ref won);
                    }
                });
                for (int i = 0; i < people; i++)
                {
                    made += rig.store.FindAccount("R" + r + i + id) != null ? 1 : 0;
                }
                wrong += won == 1 && made == 1 && Uses(rig, code) == 1 ? 0 : 1;
            }
            Check(wrong == 0, mode + "8 people take the last use at the same time, 10 times: always exactly one gets it and an account (wrong: " + wrong + ")");

            string last = rig.Invite();
            AuthResponse[] answers = new AuthResponse[2];
            Together(2, i => answers[i] = rig.Register("IF" + i + id.Substring(1), "198.51.100." + (20 + i), code: last));
            Check((answers[0].ok ? 1 : 0) + (answers[1].ok ? 1 : 0) == 1 && (answers[0].ok ? answers[1] : answers[0]).code == AuthCodes.BadInvite, mode + "the same through the whole registration");
        }

        private static void WrongCodes(SelfTestsAuth.Rig rig, string mode, string id)
        {
            const string ip = "203.0.113.77";
            string good = rig.Invite(3);
            int refusedAt = 0;
            for (int i = 1; i <= 12 && refusedAt == 0; i++)
            {
                refusedAt = rig.Register("IG" + id, ip, code: "ABCD-EFGH-2345").code == AuthCodes.TooMany ? i : 0;
            }
            AuthResponse blocked = rig.Register("IG" + id, ip, code: good);
            Check(refusedAt == 11 && blocked.code == AuthCodes.TooMany && blocked.retry_seconds > 14 * 60 && Uses(rig, good) == 0, mode + "after 10 wrong codes the address waits 15 minutes, also with a good code (refused at try " + refusedAt + ")");
            Check(rig.Register("IG" + id, "203.0.113.78", code: good).ok, mode + "another address is not affected");
            Check(rig.Login("IA" + id, ip).ok, mode + "logging in still works from the blocked address");
            rig.queue.WaitUntilStored(10000);
            List<string> admin = rig.store.RecentLog(LogKind.Admin, 200);
            Check(admin.Exists(l => l.Contains("wrong invite code from 203.0.113.x, try 10")) && !admin.Exists(l => l.Contains(ip)), mode + "the admin log has the count and the address without its end");
            Check(rig.store.RecentLog(LogKind.Login, 200).Exists(l => l.Contains(ip) && l.Contains("refused: invite code, try 10")), mode + "the login log has the whole address");
            Check(!admin.Exists(l => l.Contains("ABCD-EFGH") || l.Contains("ABCDEFGH") || l.Contains(good)), mode + "no log has a whole code");
            DateTime before = rig.now;
            rig.now = rig.now.AddMinutes(15).AddSeconds(1);
            Check(rig.Register("IH" + id, ip, code: "ABCD-EFGH-2345").code == AuthCodes.BadInvite && rig.Register("IH" + id, ip, code: good).ok, mode + "after the 15 minutes it works again, and counting starts again");
            rig.now = before;

            DateTime now = DateTime.UtcNow;
            AttemptLimiter limiter = new AttemptLimiter(() => new AttemptLimiter.Window { tries = 3, windowSeconds = 600, blockSeconds = 900 }, () => now);
            limiter.Begin("k");
            limiter.Begin("k");
            now = now.AddSeconds(601);
            Check(limiter.Begin("k") == 0 && limiter.Failures("k") == 1, "limit: wrong tries of more than 10 minutes ago do not count");
            limiter.Begin("k");
            limiter.Begin("k");
            Check(limiter.Begin("k") == 900, "limit: three in the window is blocked");
        }

        private static void Rights(SelfTestsAuth.Rig rig, string mode, string id)
        {
            List<string> log = new List<string>();
            InviteService service = new InviteService(rig.store, rig.config, () => rig.now, (by, line) =>
            {
                lock (log)
                {
                    log.Add(by + ": " + line);
                }
            });
            InviteService.Person admin = new InviteService.Person { name = "console", isAdmin = true };
            InviteService.Person one = Person(rig, "IA" + id, true);
            InviteService.Person two = Person(rig, "IB" + id, true);
            InviteService.Person nobody = Person(rig, "IC" + id, false);

            service.Make(nobody, "1", "1", "", out string none);
            service.Make(admin, "", "", "", out string standard);
            InviteRecord made = rig.store.LoadInvites(null, true, 5).Find(i => i.code == standard);
            Check(none == null && service.List(nobody, false).Count == 0 && service.Cancel(nobody, standard) == InviteService.NotAllowed, mode + "somebody without a role can do nothing");
            Check(made.maxUses == 1 && made.createdById == 0 && Math.Abs((made.expiresAt.Value - rig.now).TotalDays - 7) < 0.01, mode + "without more words a code has 1 use and 7 days");
            service.Make(admin, "500", "never", "for\teverybody\n", out string big);
            made = rig.store.LoadInvites(null, true, 5).Find(i => i.code == big);
            Check(made.maxUses == 500 && made.expiresAt == null && made.note == "for everybody", mode + "an admin has no limits, and a note is one line");

            string[][] tooMuch = { new[] { "6", "7" }, new[] { "0", "7" }, new[] { "-1", "7" }, new[] { "1", "31" }, new[] { "1", "never" }, new[] { "1", "0" }, new[] { "x", "7" }, new[] { "1", "1.5" } };
            foreach (string[] wish in tooMuch)
            {
                service.Make(one, wish[0], wish[1], "", out string refused);
                Check(refused == null, mode + "an inviter may not make a code with " + wish[0] + " uses and " + wish[1] + " days");
            }
            int good = 0;
            Together(14, i =>
            {
                service.Make(one, "5", "30", "n" + i, out string code);
                if (code != null)
                {
                    Interlocked.Increment(ref good);
                }
            });
            string text = service.Make(one, "1", "1", "", out string eleventh);
            Check(good == 10 && eleventh == null && text.Contains("10"), mode + "an inviter has at most 10 active codes, also when asking 14 times at once (got " + good + ")");
            service.Make(two, "2", "3", "mine", out string ofTwo);
            List<InviteRecord> listOne = service.List(one, false);
            Check(listOne.Count == 10 && listOne.TrueForAll(i => i.createdById == one.accountId) && service.List(two, false).Count == 1, mode + "an inviter sees only their own codes");
            Check(service.List(admin, true).Exists(i => i.code == ofTwo) && service.List(admin, true).Exists(i => i.code == big), mode + "an admin sees the codes of everybody");
            string foreign = service.Cancel(one, ofTwo);
            Check(foreign == service.Cancel(one, "ABCD-EFGH-2345") && foreign == service.Cancel(one, ofTwo.Substring(8)) && rig.store.IsInviteUsable(ofTwo),
                mode + "an inviter cannot cancel a code of somebody else, and does not learn that it exists");
            service.Cancel(one, InviteCodes.Format(listOne[0].code).ToLowerInvariant());
            service.Make(one, "1", "1", "", out string again);
            Check(!rig.store.IsInviteUsable(listOne[0].code) && again != null, mode + "an inviter can cancel an own code and then make another");
            Check(service.Cancel(admin, ofTwo.Substring(8)).Contains("is cancelled") && !rig.store.IsInviteUsable(ofTwo), mode + "an admin cancels any code, here with its last four characters");
            Check(service.Rows(service.List(one, false)).Exists(r => r.Contains("\tcancelled\t")) && !service.Rows(service.List(one, true)).Exists(r => r.Contains("\tcancelled\t")), mode + "the list with and without codes that are over");

            Check(service.SetInviter(one, nobody.name, true, out _) == InviteService.NotAllowed && !rig.store.FindAccount(nobody.name).isInviter, mode + "an inviter cannot make inviters");
            service.SetInviter(admin, nobody.name, true, out _);
            Check(rig.store.FindAccount(nobody.name).isInviter && !rig.store.FindAccount(nobody.name).isAdmin && rig.store.LoadInviters().Contains(nobody.name), mode + "an admin makes somebody an inviter, which is not an admin");
            string gone = service.SetInviter(admin, one.name, false, out _);
            Check(gone.Contains("Codes that still work: 10") || gone.Contains("is not an inviter"), mode + "removing an inviter tells about codes that still work (" + gone + ")");
            service.SetInviter(admin, nobody.name, false, out _);
            Check(!rig.store.FindAccount(nobody.name).isInviter && service.SetInviter(admin, "nobody here", true, out _).Contains("no account or character"), mode + "removing works, unknown names do not");
            string all = string.Join("\n", log);
            Check(all.Contains("console: invite made ..." + big.Substring(8) + ", 500 uses, never ends") && all.Contains(one.name + ": invite cancelled") && all.Contains("inviter added " + nobody.name)
                && all.Contains("inviter removed " + nobody.name), mode + "the log has codes made and cancelled, and inviters");
            Check(!all.Contains(big) && !all.Contains(InviteCodes.Format(big)) && !service.Text(service.List(admin, false)).Contains(InviteCodes.Format(big)), mode + "the log and the console list never have a whole code");
        }

        private static void WhoInvitedWhom(SelfTestsAuth.Rig rig, string mode, string id)
        {
            InviteService service = new InviteService(rig.store, rig.config, () => rig.now, (by, line) => { });
            InviteService.Person maker = Person(rig, "IB" + id, false);
            maker.isInviter = true;
            service.Make(maker, "1", "1", "", out string code);
            Check(rig.Register("IK" + id, "198.51.100.9", code: code).ok, mode + "somebody comes in with the code of an inviter");
            rig.queue.WaitUntilStored(10000);
            Check(service.WhoInvited("IK" + id).Contains("was invited by: IB" + id) && service.WhoInvited("IB" + id).Contains("Invited by IB" + id + ": IK" + id), mode + "whoinvited, both ways");
            Check(service.WhoInvited("IA" + id).Contains("the server console"), mode + "whoinvited: a code from the console");
            rig.store.CreateAccount(Account("OLD" + id), out _);
            Check(service.WhoInvited("OLD" + id).Contains("before the invite codes"), mode + "whoinvited: an older account");
            Check(rig.store.RecentLog(LogKind.Admin, 200).Exists(l => l.Contains("invite used ..." + code.Substring(8) + " by IK" + id + ", invited by IB" + id)), mode + "the admin log has who used it and who invited them");
        }

        private static void EndsByItself(SelfTestsAuth.Rig rig)
        {
            string code = rig.Invite(1, rig.now.AddDays(7));
            rig.now = rig.now.AddDays(7).AddSeconds(1);
            Check(rig.Register("late_one", "198.51.100.60", code: code).code == AuthCodes.BadInvite, "a code ends by itself after its days");
        }

        private static InviteService.Person Person(SelfTestsAuth.Rig rig, string name, bool inviter)
        {
            AccountRecord account = rig.store.FindAccount(name);
            return new InviteService.Person { accountId = account.id, name = account.username, isInviter = inviter };
        }

        private static NewAccount Account(string name)
        {
            return new NewAccount { username = name, email = "i@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 600000, rulesVersion = 1 };
        }

        private static int Uses(SelfTestsAuth.Rig rig, string code)
        {
            return rig.store.LoadInvites(null, false, 100000).Find(i => i.code == code).uses;
        }

        /// <summary>Runs the same work on so many threads, all let go at the same moment.</summary>
        private static void Together(int count, Action<int> work)
        {
            Thread[] threads = new Thread[count];
            Exception failed = null;
            using (ManualResetEventSlim go = new ManualResetEventSlim(false))
            {
                for (int i = 0; i < count; i++)
                {
                    int me = i;
                    threads[i] = new Thread(() =>
                    {
                        go.Wait();
                        try
                        {
                            work(me);
                        }
                        catch (Exception e)
                        {
                            failed = e;
                        }
                    });
                    threads[i].Start();
                }
                go.Set();
                for (int i = 0; i < count; i++)
                {
                    threads[i].Join();
                }
            }
            if (failed != null)
            {
                throw failed;
            }
        }
    }
}
