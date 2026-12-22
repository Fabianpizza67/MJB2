using System;
using System.Threading;
using CityGame.Net;

namespace CityGame.Server
{
    /// <summary>
    /// The rules of registering and logging in. Blocking, called on the auth API's worker threads. A wrong name and
    /// a wrong password give the same answer after the same amount of work; details such as "banned" or "already
    /// online" are only told to someone who knows the password.
    /// </summary>
    public sealed class AuthService
    {
        private const int FreeAttemptsPerName = 5;
        private const int FreeAttemptsPerIp = 10;
        private const int FreeRegistrationsPerIp = 5;
        private const int HashWaitMs = 8000;
        private const string NameTaken = "This username is already taken. Your invite code was not used.";

        private readonly IGameStore store;
        private readonly WriteQueue queue;
        private readonly SessionTokens tokens;
        private readonly OnlineSessions sessions;
        private readonly IpBanList ipBans;
        private readonly Func<DateTime> clock;
        private readonly AttemptLimiter loginByIp;
        private readonly AttemptLimiter loginByName;
        private readonly AttemptLimiter registerByIp;
        private readonly AttemptLimiter inviteByIp;
        private readonly byte[] dummySalt = PasswordHasher.NewSalt();

        /// <summary>One password hash at a time: hashing is heavy on purpose and the VM has one core.</summary>
        private readonly SemaphoreSlim hashing = new SemaphoreSlim(1, 1);

        /// <summary>The rules version players must have accepted (settable for the self-tests).</summary>
        public int RulesVersion { get; set; } = GameVersion.Rules;

        public AuthService(IGameStore store, WriteQueue queue, SessionTokens tokens, OnlineSessions sessions, IpBanList ipBans, ServerConfig config, Func<DateTime> clock)
        {
            this.store = store;
            this.queue = queue;
            this.tokens = tokens;
            this.sessions = sessions;
            this.ipBans = ipBans;
            this.clock = clock;
            loginByIp = new AttemptLimiter(FreeAttemptsPerIp, clock);
            loginByName = new AttemptLimiter(FreeAttemptsPerName, clock);
            registerByIp = new AttemptLimiter(FreeRegistrationsPerIp, clock);
            inviteByIp = new AttemptLimiter(() => new AttemptLimiter.Window
            {
                tries = config.invite_wrong_tries, windowSeconds = config.invite_wrong_window_minutes * 60, blockSeconds = config.invite_wrong_block_minutes * 60
            }, clock);
        }

        /// <summary>
        /// Makes an account, only with an invite code. When logging in with Discord or Google is added: somebody who comes in that way for the first
        /// time gets a new account too, so that path must also ask for a code, use the same limit on wrong codes and go through RegisterAccount.
        /// </summary>
        public AuthResponse Register(AuthRequest request, string ip)
        {
            AuthResponse refused = CheckDoor(request, ip);
            if (refused != null)
            {
                return refused;
            }
            string problem = AccountRules.CheckUsername(request.username) ?? AccountRules.CheckPassword(request.password) ?? AccountRules.CheckEmail(request.email);
            if (problem != null)
            {
                return Refuse(AuthCodes.Invalid, problem);
            }
            if (request.accept_rules != RulesVersion)
            {
                return Refuse(AuthCodes.RulesRequired, "You must accept the rules to create an account.");
            }
            string key = ClientAddress.LimitKey(ip);
            int wait = inviteByIp.Begin(key);
            if (wait > 0)
            {
                return TooMany(wait);
            }
            wait = registerByIp.Begin(key);
            if (wait > 0)
            {
                inviteByIp.Undo(key);
                return TooMany(wait);
            }
            string code = InviteCodes.Normalize(request.invite_code);
            string invitedBy;
            bool wrongCode = false;
            try
            {
                // Before the name: without a code nobody learns which names exist.
                if (code == null || !store.IsInviteUsable(code))
                {
                    wrongCode = true;
                    return RefuseInvite(request.username, ip, key);
                }
                if (store.FindAccount(request.username) != null)
                {
                    return Refuse(AuthCodes.NameTaken, NameTaken);
                }
                byte[] salt = PasswordHasher.NewSalt();
                if (!TryHash(request.password, salt, PasswordHasher.Iterations, out byte[] hash))
                {
                    return Refuse(AuthCodes.Unavailable, AuthTexts.Unavailable);
                }
                NewAccount account = new NewAccount
                {
                    username = request.username, email = request.email, passwordHash = hash, passwordSalt = salt,
                    iterations = PasswordHasher.Iterations, rulesVersion = request.accept_rules
                };
                RegisterResult result = store.RegisterAccount(account, code, out _, out invitedBy);
                if (result == RegisterResult.NameTaken)
                {
                    return Refuse(AuthCodes.NameTaken, NameTaken);
                }
                if (result == RegisterResult.BadInvite)
                {
                    // It was good a moment ago: somebody else took the last use.
                    wrongCode = true;
                    return RefuseInvite(request.username, ip, key);
                }
            }
            catch (StoreUnavailableException)
            {
                return Refuse(AuthCodes.Unavailable, AuthTexts.Unavailable);
            }
            finally
            {
                // A wrong code counts only as a wrong code, and everything else only as a registration.
                (wrongCode ? registerByIp : inviteByIp).Undo(key);
            }
            LogLogin(request.username, ip, "registered");
            LogInvite("invite used " + InviteCodes.Masked(code) + " by " + request.username + ", invited by " + (invitedBy.Length > 0 ? invitedBy : "console"));
            return new AuthResponse { ok = true, code = AuthCodes.Ok, message = "Account created. You can log in now.", username = request.username };
        }

        public AuthResponse Login(AuthRequest request, string ip)
        {
            AuthResponse refused = CheckDoor(request, ip);
            if (refused != null)
            {
                return refused;
            }
            if (AccountRules.CheckUsername(request.username) != null || string.IsNullOrEmpty(request.password)
                || request.password.Length > AccountRules.MaxPassword)
            {
                return Refuse(AuthCodes.WrongLogin, AuthTexts.WrongLogin);
            }
            string ipKey = ClientAddress.LimitKey(ip);
            string nameKey = request.username.ToLowerInvariant();
            int wait = loginByIp.Begin(ipKey);
            if (wait > 0)
            {
                return TooMany(wait);
            }
            wait = loginByName.Begin(nameKey);
            if (wait > 0)
            {
                loginByIp.Undo(ipKey);
                return TooMany(wait);
            }
            try
            {
                AccountRecord account = store.FindAccount(request.username);
                bool usable = account != null && account.passwordHash != null && account.passwordSalt != null && account.iterations > 0;
                // Unknown names cost the same time, so they cannot be told apart from wrong passwords.
                if (!TryHash(request.password, usable ? account.passwordSalt : dummySalt, usable ? account.iterations : PasswordHasher.Iterations, out byte[] hash))
                {
                    loginByIp.Undo(ipKey);
                    loginByName.Undo(nameKey);
                    return Refuse(AuthCodes.Unavailable, AuthTexts.Unavailable);
                }
                if (!usable || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(hash, account.passwordHash))
                {
                    LogLogin(request.username, ip, "failed: wrong login");
                    return Refuse(AuthCodes.WrongLogin, AuthTexts.WrongLogin);
                }
                // The address keeps its earlier failures: one own account must not buy unlimited guesses on others.
                loginByIp.Undo(ipKey);
                loginByName.Reset(nameKey);
                return Admit(account, request, ip);
            }
            catch (StoreUnavailableException)
            {
                loginByIp.Undo(ipKey);
                loginByName.Undo(nameKey);
                return Refuse(AuthCodes.Unavailable, AuthTexts.Unavailable);
            }
        }

        /// <summary>The password was right: may this player come in now?</summary>
        private AuthResponse Admit(AccountRecord account, AuthRequest request, string ip)
        {
            if (account.banned)
            {
                LogLogin(account.username, ip, "refused: banned");
                return Refuse(AuthCodes.Banned, BanDuration.Describe(account.banReason, account.bannedUntil, clock()));
            }
            if (account.rulesVersion < RulesVersion)
            {
                if (request.accept_rules != RulesVersion)
                {
                    return Refuse(AuthCodes.RulesRequired, "The rules have changed. Please read and accept them.");
                }
                store.AcceptRules(account.id, RulesVersion);
            }
            if (!sessions.FreeForLogin(account.id))
            {
                LogLogin(account.username, ip, "refused: already online");
                return Refuse(AuthCodes.AlreadyOnline, AuthTexts.AlreadyOnline);
            }
            if (sessions.IsFull)
            {
                return Refuse(AuthCodes.ServerFull, AuthTexts.ServerFull);
            }
            store.TouchLogin(account.id);
            return new AuthResponse
            {
                ok = true, code = AuthCodes.Ok, message = string.Empty, username = account.username,
                token = tokens.Issue(account.id, account.username, ip, account.isAdmin)
            };
        }

        /// <summary>Checks that need no account: game version, IP ban, database available.</summary>
        private AuthResponse CheckDoor(AuthRequest request, string ip)
        {
            if (request.protocol != GameVersion.Protocol)
            {
                return Refuse(AuthCodes.UpdateGame, AuthTexts.UpdateGame);
            }
            IpBan ban = ipBans.Find(ip);
            if (ban != null)
            {
                return Refuse(AuthCodes.Banned, BanDuration.Describe(ban.reason, ban.until, clock()));
            }
            return queue.Healthy ? null : Refuse(AuthCodes.Unavailable, AuthTexts.Unavailable);
        }

        private bool TryHash(string password, byte[] salt, int iterations, out byte[] hash)
        {
            hash = null;
            if (!hashing.Wait(HashWaitMs))
            {
                return false;
            }
            try
            {
                hash = PasswordHasher.Hash(password, salt, iterations);
                return true;
            }
            finally
            {
                hashing.Release();
            }
        }

        private void LogLogin(string name, string ip, string result)
        {
            queue.AddNow(new LoginLogJob { name = name, ip = ip, result = result });
        }

        /// <summary>One answer for every reason. The typed code is never written down; the whole address only in the login log, which is kept shorter.</summary>
        private AuthResponse RefuseInvite(string name, string ip, string key)
        {
            int count = inviteByIp.Failures(key);
            LogLogin(name, ip, "refused: invite code, try " + count);
            LogInvite("wrong invite code from " + ClientAddress.Masked(ip) + ", try " + count);
            return Refuse(AuthCodes.BadInvite, AuthTexts.BadInvite);
        }

        private void LogInvite(string action)
        {
            queue.AddNow(new AdminLogJob { admin = "register", action = action });
        }

        private static AuthResponse TooMany(int seconds)
        {
            AuthResponse response = Refuse(AuthCodes.TooMany, "Too many attempts. Try again in " + seconds + " seconds.");
            response.retry_seconds = seconds;
            return response;
        }

        private static AuthResponse Refuse(string code, string message)
        {
            return new AuthResponse { ok = false, code = code, message = message };
        }
    }
}
