using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace CityGame.Server
{
    /// <summary>
    /// Who may use the admin API: one device at a time, paired once with the email address and password of the owner's account (admin_owner in
    /// server.config.json). The device gets a long random key; only its hash is kept. A failed pairing gives the same answer after the same work
    /// whatever was wrong, so nobody can find out whose account the owner's is. Thread safe; blocking, so not for the game thread.
    /// </summary>
    public sealed class AdminDevices
    {
        /// <summary>The name in the admin log for everything that comes from the device. No username can have brackets.</summary>
        public const string LogName = "(admin app)";

        public const string PairRefused = "Pairing did not work. Check the email address and password. A device that was paired before must first be removed on the server.";

        private const string TokenStart = "cga_";
        private const int TokenBytes = 32;
        private const int MaxName = 40;
        private const int HashWaitMs = 8000;
        private const int TriesPerAddress = 5;
        private const int TriesTogether = 20;
        private const int WindowSeconds = 15 * 60;
        private const int BlockSeconds = 60 * 60;
        private const double SeenEveryMinutes = 5d;
        private const string Everybody = "all";

        public enum PairResult
        {
            Paired,
            Refused,
            TooMany,
            Unavailable
        }

        private readonly IGameStore store;
        private readonly string owner;
        private readonly Func<DateTime> clock;
        private readonly Action<string> log;
        private readonly AttemptLimiter byAddress;
        private readonly AttemptLimiter together;
        private readonly byte[] dummySalt = PasswordHasher.NewSalt();
        private readonly byte[] dummyHash = PasswordHasher.NewSalt();
        private readonly SemaphoreSlim hashing = new SemaphoreSlim(1, 1);
        private readonly object gate = new object();
        private AdminDevice device;

        /// <summary>A pairing was refused.</summary>
        public event Action PairingFailed;

        /// <summary>A newly paired device told where its notifications go, so it can be told that it is paired.</summary>
        public event Action PairingDone;

        public AdminDevices(IGameStore store, string owner, Func<DateTime> clock, Action<string> log)
        {
            this.store = store;
            this.owner = (owner ?? string.Empty).Trim();
            this.clock = clock;
            this.log = log;
            AttemptLimiter.Window perAddress = new AttemptLimiter.Window { tries = TriesPerAddress, windowSeconds = WindowSeconds, blockSeconds = BlockSeconds };
            AttemptLimiter.Window forAll = new AttemptLimiter.Window { tries = TriesTogether, windowSeconds = WindowSeconds, blockSeconds = BlockSeconds };
            byAddress = new AttemptLimiter(() => perAddress, clock);
            together = new AttemptLimiter(() => forAll, clock);
        }

        /// <summary>False = no owner in the settings: the admin API does not exist.</summary>
        public bool Enabled => owner.Length > 0;

        /// <summary>The paired device, or null.</summary>
        public AdminDevice Current
        {
            get
            {
                lock (gate)
                {
                    return device;
                }
            }
        }

        /// <summary>Reads the paired device. One of an account that is not the owner any more does not count.</summary>
        public void Load()
        {
            AdminDevice stored = Enabled ? store.LoadAdminDevice() : null;
            AccountRecord account = stored != null ? store.FindAccount(owner) : null;
            lock (gate)
            {
                device = stored != null && account != null && account.id == stored.accountId ? stored : null;
            }
        }

        public PairResult Pair(string email, string password, string deviceName, string ip, out string token, out int waitSeconds)
        {
            token = null;
            string key = ClientAddress.LimitKey(ip);
            waitSeconds = byAddress.Begin(key);
            if (waitSeconds > 0)
            {
                return PairResult.TooMany;
            }
            waitSeconds = together.Begin(Everybody);
            if (waitSeconds > 0)
            {
                byAddress.Undo(key);
                return PairResult.TooMany;
            }
            string why;
            try
            {
                AccountRecord account = store.FindAccount(owner);
                bool usable = account != null && account.passwordHash != null && account.passwordSalt != null && account.iterations > 0;
                if (!hashing.Wait(HashWaitMs))
                {
                    byAddress.Undo(key);
                    together.Undo(Everybody);
                    return PairResult.Unavailable;
                }
                byte[] hash;
                try
                {
                    hash = PasswordHasher.Hash(password ?? string.Empty, usable ? account.passwordSalt : dummySalt, usable ? account.iterations : PasswordHasher.Iterations);
                }
                finally
                {
                    hashing.Release();
                }
                bool rightPassword = CryptographicOperations.FixedTimeEquals(hash, usable ? account.passwordHash : dummyHash);
                bool rightEmail = usable && SameText(email, account.email);
                why = !usable ? "admin_owner is not an account" : rightPassword && rightEmail ? null : "wrong email or password";
                if (why == null)
                {
                    token = NewToken();
                    AdminDevice added = new AdminDevice
                    {
                        accountId = account.id, name = CleanName(deviceName), tokenHash = HashOf(token), pairedAt = clock(), lastSeenAt = clock()
                    };
                    lock (gate)
                    {
                        if (store.AddAdminDevice(added))
                        {
                            device = added;
                        }
                        else
                        {
                            token = null;
                            why = "a device is paired already (adminapp revoke removes it)";
                        }
                    }
                }
            }
            catch (StoreUnavailableException)
            {
                token = null;
                byAddress.Undo(key);
                together.Undo(Everybody);
                return PairResult.Unavailable;
            }
            if (why != null)
            {
                log("pairing refused from " + ClientAddress.Masked(ip) + ": " + why);
                PairingFailed?.Invoke();
                return PairResult.Refused;
            }
            byAddress.Reset(key);
            together.Undo(Everybody);
            log("paired a new device from " + ClientAddress.Masked(ip));
            return PairResult.Paired;
        }

        /// <summary>The device this key belongs to, or null.</summary>
        public AdminDevice Check(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length > 100)
            {
                return null;
            }
            AdminDevice paired = Current;
            if (paired == null || !CryptographicOperations.FixedTimeEquals(HashOf(token), paired.tokenHash))
            {
                return null;
            }
            bool write;
            lock (gate)
            {
                write = (clock() - paired.lastSeenAt).TotalMinutes >= SeenEveryMinutes;
                if (write)
                {
                    paired.lastSeenAt = clock();
                }
            }
            if (write)
            {
                try
                {
                    store.TouchAdminDevice(paired.id);
                }
                catch (StoreUnavailableException)
                {
                    // Only the "last seen" time is missed.
                }
            }
            return paired;
        }

        public void SetPushToken(AdminDevice paired, string pushToken)
        {
            store.SetAdminDevicePush(paired.id, pushToken);
            bool first;
            lock (gate)
            {
                first = paired.pushToken == null;
                paired.pushToken = pushToken;
            }
            if (first)
            {
                PairingDone?.Invoke();
            }
        }

        /// <summary>Unpairs the device and forgives earlier failed tries, so the owner can pair again at once. Returns how many were paired.</summary>
        public int Revoke()
        {
            int revoked;
            lock (gate)
            {
                revoked = store.RevokeAdminDevices();
                device = null;
            }
            together.Clear();
            byAddress.Clear();
            return revoked;
        }

        private static string NewToken()
        {
            byte[] random = new byte[TokenBytes];
            using (RandomNumberGenerator generator = RandomNumberGenerator.Create())
            {
                generator.GetBytes(random);
            }
            return TokenStart + Convert.ToBase64String(random).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static byte[] HashOf(string token)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return sha.ComputeHash(Encoding.UTF8.GetBytes(token));
            }
        }

        private static bool SameText(string typed, string stored)
        {
            // Hashed first, so both have the same length for the comparison.
            return CryptographicOperations.FixedTimeEquals(HashOf((typed ?? string.Empty).Trim().ToLowerInvariant()), HashOf((stored ?? string.Empty).ToLowerInvariant()))
                && !string.IsNullOrEmpty(stored);
        }

        private static string CleanName(string name)
        {
            name = ServerLog.Clean(name).Trim();
            return name.Length == 0 ? "device" : name.Length > MaxName ? name.Substring(0, MaxName) : name;
        }
    }
}
