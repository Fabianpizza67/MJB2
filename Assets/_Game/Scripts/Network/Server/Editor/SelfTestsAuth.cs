using System;
using System.Net;
using System.Text;
using CityGame.Core.EditorTools;
using CityGame.Net;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>Logins without a network: hashing, rules for names, limits, tokens, sessions, bans, proxy addresses.</summary>
    public static class SelfTestsAuth
    {
        public const string Password = "correct horse 1";
        private const string Proxy = "10.0.0.5";

        /// <summary>A complete auth service with a clock the tests can move.</summary>
        public sealed class Rig : IDisposable
        {
            public DateTime now = DateTime.UtcNow;
            public readonly IGameStore store;
            public readonly WriteQueue queue;
            public readonly SessionTokens tokens;
            public readonly OnlineSessions sessions;
            public readonly IpBanList ipBans;
            public readonly AuthService service;
            public readonly ServerConfig config = new ServerConfig();

            public Rig(IGameStore store)
            {
                this.store = store ?? new MemoryStore(Now);
                queue = new WriteQueue(this.store);
                tokens = new SessionTokens(Now);
                sessions = new OnlineSessions(4);
                ipBans = new IpBanList(Now);
                service = new AuthService(this.store, queue, tokens, sessions, ipBans, config, Now);
            }

            private DateTime Now()
            {
                return now;
            }

            /// <summary>A new code, straight into the store.</summary>
            public string Invite(int uses = 1, DateTime? expires = null)
            {
                return NewInvite(store, uses, expires);
            }

            /// <summary>Without a code it gets a new one that works.</summary>
            public AuthResponse Register(string name, string ip, string password = Password, string email = "a@example.com", int rules = GameVersion.Rules, string code = null)
            {
                return service.Register(new AuthRequest
                {
                    protocol = GameVersion.Protocol, username = name, password = password, email = email, accept_rules = rules, invite_code = code ?? Invite()
                }, ip);
            }

            public AuthResponse Login(string name, string ip, string password = Password, int rules = 0, int protocol = GameVersion.Protocol)
            {
                return service.Login(new AuthRequest { protocol = protocol, username = name, password = password, accept_rules = rules }, ip);
            }

            public void Dispose()
            {
                queue.Dispose();
            }
        }

        /// <summary>Puts a code in the store, as from the console. Also for the tests with real clients.</summary>
        public static string NewInvite(IGameStore store, int uses = 1, DateTime? expires = null)
        {
            string code = string.Empty;
            byte[] random = Guid.NewGuid().ToByteArray();
            for (int i = 0; i < InviteCodes.Length; i++)
            {
                code += InviteCodes.Alphabet[random[i] % InviteCodes.Alphabet.Length];
            }
            store.CreateInvite(new InviteRecord { code = code, createdAt = DateTime.UtcNow, expiresAt = expires, maxUses = uses }, -1);
            return code;
        }

        public static void Run()
        {
            Hashing();
            Validation();
            Limits();
            Tokens();
            Sessions();
            Durations();
            ProxyAddresses();
            Payload();
            using (Rig rig = new Rig(null))
            {
                SelfTestsAccounts.Run(rig, "[-nodb] ");
            }
            ApiAddresses();
        }

        private static void Check(bool condition, string description)
        {
            SelfTests.Check(condition, description);
        }

        private static void Hashing()
        {
            byte[] salt = PasswordHasher.NewSalt();
            byte[] hash = PasswordHasher.Hash(Password, salt, PasswordHasher.Iterations);
            Check(PasswordHasher.Iterations >= 600000 && salt.Length == 16 && hash.Length == 32, "hash: 600,000 rounds, 16-byte salt, 32-byte hash");
            Check(PasswordHasher.Verify(Password, salt, PasswordHasher.Iterations, hash), "hash: the right password verifies");
            Check(!PasswordHasher.Verify(Password + "x", salt, PasswordHasher.Iterations, hash), "hash: a wrong password does not");
            Check(Convert.ToBase64String(PasswordHasher.NewSalt()) != Convert.ToBase64String(salt), "hash: every salt is different");
            byte[] own = PasswordHasher.Managed(Encoding.UTF8.GetBytes("passwordPASSWORDpassword"),
                Encoding.ASCII.GetBytes("saltSALTsaltSALTsaltSALTsaltSALTsalt"), 4096);
            Check(BitConverter.ToString(own).Replace("-", string.Empty).ToLowerInvariant() == "348c89dbcbd32b2f32d814b8116e84cf2b17347ebc1800181c4e2a1fb8dd53e1",
                "hash: the built-in fallback matches the published PBKDF2-SHA256 test value");
        }

        private static void Validation()
        {
            Check(AccountRules.CheckUsername("Bob_1") == null && AccountRules.CheckUsername("abc") == null, "username: normal names are fine");
            Check(AccountRules.CheckUsername("ab") != null && AccountRules.CheckUsername(new string('a', 17)) != null, "username: 3 to 16 characters");
            Check(AccountRules.CheckUsername("a b c") != null && AccountRules.CheckUsername("a'--") != null && AccountRules.CheckUsername("josé") != null
                && AccountRules.CheckUsername(null) != null, "username: only letters, digits and underscore");
            Check(AccountRules.CheckPassword("1234567") != null && AccountRules.CheckPassword("12345678") == null
                && AccountRules.CheckPassword(new string('a', 5000)) != null, "password: at least 8, not endless");
            Check(AccountRules.CheckEmail("a@example.com") == null && AccountRules.CheckEmail("nope") != null && AccountRules.CheckEmail("") != null
                && AccountRules.CheckEmail("a@b") != null, "email: basic check");
        }

        private static void Limits()
        {
            DateTime now = DateTime.UtcNow;
            AttemptLimiter limiter = new AttemptLimiter(5, () => now);
            int waits = 0;
            for (int i = 0; i < 5; i++)
            {
                waits += limiter.Begin("k");
            }
            Check(waits == 0, "limit: 5 attempts are free");
            Check(limiter.Begin("k") == AttemptLimiter.FirstBlockSeconds, "limit: then 15 seconds of waiting");
            Check(limiter.Begin("other") == 0, "limit: somebody else is not affected");
            now = now.AddSeconds(16);
            Check(limiter.Begin("k") == 0 && limiter.Begin("k") == 30, "limit: the next failure doubles it");
            for (int i = 0; i < 12; i++)
            {
                now = now.AddSeconds(AttemptLimiter.MaxBlockSeconds + 1);
                limiter.Begin("k");
            }
            Check(limiter.Begin("k") == AttemptLimiter.MaxBlockSeconds, "limit: never longer than 15 minutes");
            limiter.Reset("k");
            Check(limiter.Begin("k") == 0, "limit: a correct login clears it");
        }

        private static void Tokens()
        {
            DateTime now = DateTime.UtcNow;
            SessionTokens tokens = new SessionTokens(() => now);
            string token = tokens.Issue(7, "bob", "192.0.2.1", false);
            Check(token.Length >= 32 && SessionTokens.TokenBytes >= 16, "token: at least 128 random bits");
            Check(tokens.Consume(token + "x") == null && tokens.Consume(null) == null, "token: a made-up token is refused");
            LoginTicket ticket = tokens.Consume(token);
            Check(ticket != null && ticket.accountId == 7 && ticket.ip == "192.0.2.1", "token: carries the account and the real address");
            Check(tokens.Consume(token) == null, "token: works only once");
            string late = tokens.Issue(7, "bob", "192.0.2.1", false);
            now = now.AddSeconds(SessionTokens.LifetimeSeconds + 1);
            Check(tokens.Consume(late) == null, "token: expires after " + SessionTokens.LifetimeSeconds + " seconds");
            string revoked = tokens.Issue(8, "eve", "192.0.2.9", false);
            tokens.Revoke(0, "192.0.2.9");
            Check(tokens.Consume(revoked) == null, "token: an IP ban also cancels tokens that were already given out");
        }

        private static void Sessions()
        {
            OnlineSessions sessions = new OnlineSessions(2);
            OnlineSession first = new OnlineSession { accountId = 1, username = "a", clientId = 11 };
            Check(sessions.Reserve(first) == OnlineSessions.ReserveResult.Ok, "session: first login enters");
            Check(sessions.Reserve(new OnlineSession { accountId = 1, username = "a", clientId = 12 }) == OnlineSessions.ReserveResult.AlreadyOnline,
                "session: one per account");
            Check(sessions.Reserve(new OnlineSession { accountId = 2, username = "b", clientId = 13 }) == OnlineSessions.ReserveResult.Ok
                && sessions.Reserve(new OnlineSession { accountId = 3, username = "c", clientId = 14 }) == OnlineSessions.ReserveResult.Full, "session: server full");
            sessions.Release(first);
            Check(!sessions.IsOnline(1) && sessions.Reserve(new OnlineSession { accountId = 3, username = "c", clientId = 14 }) == OnlineSessions.ReserveResult.Ok,
                "session: leaving makes room");
            TakingOver();
        }

        /// <summary>The login service asks from another thread; here a second thread plays the game that ends connections.</summary>
        private static void TakingOver()
        {
            OnlineSessions sessions = new OnlineSessions(4);
            OnlineSession old = new OnlineSession { accountId = 5, username = "e", clientId = 21 };
            sessions.Reserve(old);
            Check(sessions.FreeForLogin(6) && !sessions.FreeForLogin(5), "take over: a free account at once, and never without a game thread");
            sessions.TakeOverSilenceMs = 600;
            using (System.Threading.Timer alive = new System.Threading.Timer(_ => old.HeardAt = OnlineSessions.Now, null, 0, 50))
            {
                Check(!sessions.FreeForLogin(5) && !old.LeaveAsked && sessions.IsOnline(5), "take over: a living connection is left alone and the login is refused");
            }
            System.Threading.Thread.Sleep(100);
            using (System.Threading.Timer game = new System.Threading.Timer(_ =>
            {
                if (old.LeaveAsked)
                {
                    sessions.Release(old);
                }
            }, null, 0, 20))
            {
                long from = OnlineSessions.Now;
                Check(sessions.FreeForLogin(5) && !sessions.IsOnline(5), "take over: a silent connection makes place");
                Check(OnlineSessions.Now - from < 2000, "take over: soon after the silence");
            }
        }

        private static void Durations()
        {
            DateTime now = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Check(BanDuration.TryParse("30m", now, out DateTime? half) && half == now.AddMinutes(30), "ban time: 30m");
            Check(BanDuration.TryParse("2d", now, out DateTime? days) && days == now.AddDays(2), "ban time: 2d");
            Check(BanDuration.TryParse("perm", now, out DateTime? perm) && perm == null, "ban time: perm");
            Check(!BanDuration.TryParse("soon", now, out _) && !BanDuration.TryParse("-5m", now, out _) && !BanDuration.TryParse("99999999999d", now, out _),
                "ban time: nonsense is refused");
            string text = BanDuration.Describe("spam", half, now);
            Check(text.Contains("spam") && text.Contains("30"), "ban text: has the reason and the remaining time");
        }

        private static void ProxyAddresses()
        {
            string[] trusted = { Proxy };
            IPAddress proxy = IPAddress.Parse(Proxy);
            IPAddress stranger = IPAddress.Parse("198.51.100.7");
            Check(ClientAddress.Resolve(proxy, "203.0.113.9", null, trusted) == "203.0.113.9", "proxy: X-Forwarded-For counts when nginx sends it");
            Check(ClientAddress.Resolve(proxy, null, "203.0.113.9", trusted) == "203.0.113.9", "proxy: X-Real-IP counts when nginx sends it");
            Check(ClientAddress.Resolve(stranger, "203.0.113.9", "203.0.113.9", trusted) == "198.51.100.7", "proxy: the same headers from anyone else are ignored");
            Check(ClientAddress.Resolve(proxy, "1.2.3.4, 203.0.113.9", null, trusted) == "203.0.113.9",
                "proxy: an address the player put in the header is not believed");
            Check(ClientAddress.Resolve(proxy, "203.0.113.9", null, new string[0]) == Proxy, "proxy: an empty trusted_proxy_ips trusts nobody");
            Check(ClientAddress.Resolve(proxy, "garbage", null, trusted) == Proxy, "proxy: a broken header falls back to the socket address");
        }

        private static void Payload()
        {
            byte[] data = ConnectPayload.Write(3, "abc");
            Check(ConnectPayload.TryRead(data, out int protocol, out string token) && protocol == 3 && token == "abc", "connect data: version and token arrive");
            Check(!ConnectPayload.TryRead(null, out _, out _) && !ConnectPayload.TryRead(new byte[5000], out _, out _)
                && !ConnectPayload.TryRead(new byte[] { 1, 2, 3 }, out _, out _), "connect data: rubbish is refused without an error");
        }

        /// <summary>The whole way through the HTTP handler: the address from the header is the one that gets banned.</summary>
        private static void ApiAddresses()
        {
            using (Rig rig = new Rig(null))
            using (AuthApi api = new AuthApi(new IPEndPoint(IPAddress.Loopback, 0), new[] { Proxy }, rig.service))
            {
                rig.Register("api_user", "192.0.2.1");
                rig.ipBans.Set(new IpBan { ip = "203.0.113.50", reason = "x", until = null });
                Check(Ask(api, Proxy, "203.0.113.50").code == AuthCodes.Banned, "API: a banned player behind nginx is refused");
                Check(Ask(api, Proxy, "203.0.113.51").ok, "API: the next player behind the same nginx gets in");
                Check(Ask(api, "198.51.100.7", "203.0.113.50").ok, "API: a spoofed header from a stranger does not count");
                rig.ipBans.Set(new IpBan { ip = "198.51.100.7", reason = "x", until = null });
                Check(Ask(api, "198.51.100.7", "203.0.113.51").code == AuthCodes.Banned, "API: a banned stranger cannot hide behind a spoofed header");
                HttpRequest broken = new HttpRequest { method = "POST", path = "/login", body = "{not json", remote = IPAddress.Parse(Proxy) };
                Check(Read(api.Handle(broken)).code == AuthCodes.BadRequest, "API: a broken request gets a normal answer");
            }
        }

        private static AuthResponse Ask(AuthApi api, string socket, string forwarded)
        {
            HttpRequest request = new HttpRequest { method = "POST", path = "/login", remote = IPAddress.Parse(socket) };
            request.headers["X-Forwarded-For"] = forwarded;
            request.body = JsonUtility.ToJson(new AuthRequest { protocol = GameVersion.Protocol, username = "api_user", password = Password });
            return Read(api.Handle(request));
        }

        private static AuthResponse Read(HttpReply reply)
        {
            return JsonUtility.FromJson<AuthResponse>(reply.json);
        }
    }
}
