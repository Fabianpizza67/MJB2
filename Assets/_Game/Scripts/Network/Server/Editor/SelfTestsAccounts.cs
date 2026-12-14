using System;
using CityGame.Core.EditorTools;
using CityGame.Net;
using CityGame.Server;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>Register, login, rules and bans. Runs on any store; names are unique so a test database can be reused.</summary>
    public static class SelfTestsAccounts
    {
        private const string TooShort = "short";

        public static void Run(SelfTestsAuth.Rig rig, string mode)
        {
            string id = Guid.NewGuid().ToString("N").Substring(0, 8);
            string name = "T_" + id;
            Registering(rig, mode, id, name);
            LoggingIn(rig, mode, id, name);
            Rules(rig, mode, name);
            OneSession(rig, mode, name);
            AccountBans(rig, mode, name);
            IpBans(rig, mode, id, name);

            int refusedAt = 0;
            for (int i = 1; i <= 8 && refusedAt == 0; i++)
            {
                // Every guess from another address: the limit on the name has to stop it.
                refusedAt = rig.Login(name, "192.0.2." + (100 + i), "guess number " + i).code == AuthCodes.TooMany ? i : 0;
            }
            Check(refusedAt == 6, mode + "limit: guessing one name is blocked after 5 wrong passwords (blocked at " + refusedAt + ")");
        }

        private static void Check(bool condition, string description)
        {
            SelfTests.Check(condition, description);
        }

        private static void Registering(SelfTestsAuth.Rig rig, string mode, string id, string name)
        {
            Check(rig.Register(name, "192.0.2.10").ok, mode + "register: a new account");
            Check(rig.Register(name.ToUpperInvariant(), "192.0.2.11").code == AuthCodes.NameTaken, mode + "register: the same name in capitals is taken");
            Check(rig.Register("U_" + id, "192.0.2.12", rules: 0).code == AuthCodes.RulesRequired, mode + "register: refused without accepting the rules");
            Check(rig.Register("U_" + id, "192.0.2.12", password: TooShort).code == AuthCodes.Invalid
                && rig.Register("x", "192.0.2.12").code == AuthCodes.Invalid && rig.Register("U_" + id, "192.0.2.12", email: "none").code == AuthCodes.Invalid,
                mode + "register: the server checks name, password and email itself");
        }

        private static void LoggingIn(SelfTestsAuth.Rig rig, string mode, string id, string name)
        {
            AuthResponse login = rig.Login(name, "192.0.2.20");
            LoginTicket ticket = rig.tokens.Consume(login.token);
            Check(login.ok && ticket != null && ticket.ip == "192.0.2.20", mode + "login: gives a token tied to the account and address");
            AuthResponse wrong = rig.Login(name, "192.0.2.21", "wrong password");
            AuthResponse unknown = rig.Login("N_" + id, "192.0.2.21", "wrong password");
            Check(wrong.code == AuthCodes.WrongLogin && unknown.code == AuthCodes.WrongLogin && wrong.message == unknown.message && string.IsNullOrEmpty(wrong.token),
                mode + "login: wrong password and unknown name give the same answer");
            Check(rig.Login(name, "192.0.2.22", protocol: GameVersion.Protocol + 1).code == AuthCodes.UpdateGame, mode + "login: another version must update");
            Check(!rig.Login(name + "' OR '1'='1", "192.0.2.22").ok, mode + "login: SQL in the name does nothing");
        }

        private static void Rules(SelfTestsAuth.Rig rig, string mode, string name)
        {
            rig.service.RulesVersion = GameVersion.Rules + 1;
            Check(rig.Login(name, "192.0.2.23").code == AuthCodes.RulesRequired, mode + "rules: a new version must be accepted again");
            Check(rig.Login(name, "192.0.2.23", rules: GameVersion.Rules + 1).ok && rig.Login(name, "192.0.2.23").ok, mode + "rules: accepting once is enough");
            rig.service.RulesVersion = GameVersion.Rules;
        }

        private static void OneSession(SelfTestsAuth.Rig rig, string mode, string name)
        {
            AccountRecord account = rig.store.FindAccount(name);
            OnlineSession session = new OnlineSession { accountId = account.id, username = name, clientId = 1, ip = "192.0.2.20" };
            rig.sessions.Reserve(session);
            Check(rig.Login(name, "192.0.2.24").code == AuthCodes.AlreadyOnline, mode + "login: refused while already logged in");
            rig.sessions.Release(session);
            Check(rig.Login(name, "192.0.2.24").ok, mode + "login: works again after leaving");
        }

        private static void AccountBans(SelfTestsAuth.Rig rig, string mode, string name)
        {
            long accountId = rig.store.FindAccount(name).id;
            rig.store.BanAccount(accountId, DateTime.UtcNow.AddMinutes(30), "test reason", "console");
            AuthResponse banned = rig.Login(name, "192.0.2.25");
            Check(banned.code == AuthCodes.Banned && banned.message.Contains("test reason"), mode + "ban: the player is told why");
            Check(rig.Login(name, "192.0.2.25", "wrong password").code == AuthCodes.WrongLogin, mode + "ban: only told to who knows the password");
            Check(rig.store.LiftAccountBan(accountId) && rig.Login(name, "192.0.2.25").ok, mode + "ban: unban works");
            rig.store.BanAccount(accountId, DateTime.UtcNow.AddSeconds(-2), "over", "console");
            Check(rig.Login(name, "192.0.2.25").ok, mode + "ban: ends by itself");
        }

        private static void IpBans(SelfTestsAuth.Rig rig, string mode, string id, string name)
        {
            rig.ipBans.Set(new IpBan { ip = "192.0.2.66", reason = "bad house", until = rig.now.AddMinutes(5) });
            Check(rig.Login(name, "192.0.2.66").code == AuthCodes.Banned && rig.Register("V_" + id, "192.0.2.66").code == AuthCodes.Banned,
                mode + "IP ban: login and register are refused");
            Check(rig.Login(name, "192.0.2.67").ok, mode + "IP ban: another address is not affected");
            rig.now = rig.now.AddMinutes(6);
            Check(rig.Login(name, "192.0.2.66").ok, mode + "IP ban: ends by itself");
            rig.store.BanIp("192.0.2.77", null, "stored", "console");
            Check(rig.store.LoadIpBans().Exists(ban => ban.ip == "192.0.2.77" && ban.until == null), mode + "IP ban: stored for the next start");
            Check(rig.store.LiftIpBan("192.0.2.77") && !rig.store.LoadIpBans().Exists(ban => ban.ip == "192.0.2.77"), mode + "IP ban: lifted");
        }
    }
}
