using System;
using CityGame.Voice;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Net;

namespace CityGame.Server
{
    /// <summary>
    /// The store behind the -nodb flag and the self-tests: follows the same rules as the database but forgets
    /// everything when the process ends. Set <see cref="Available"/> to false to imitate a database outage.
    /// Saving is in MemoryStore.Writes.cs.
    /// </summary>
    public sealed partial class MemoryStore : IGameStore
    {
        private sealed class Account
        {
            public AccountRecord record;
            public StoredPlayer player;
            public CharacterRecord character = new CharacterRecord();
            public List<NameHistoryEntry> history = new List<NameHistoryEntry>();
            public List<IdCardRecord> cards = new List<IdCardRecord>();
            public bool startingGrant;
            public bool usedCode;
            public long invitedBy;
            public List<VoiceMuteRow> voiceMutes = new List<VoiceMuteRow>();
            public DateTime? voiceMutedUntil;
        }

        private sealed class Row
        {
            public DateTime at;
            public string line;
        }

        private readonly object gate = new object();
        private readonly Dictionary<string, Account> byName = new Dictionary<string, Account>();
        private readonly Dictionary<long, Account> byId = new Dictionary<long, Account>();
        private readonly Dictionary<string, SavedShop> shops = new Dictionary<string, SavedShop>();
        private readonly List<IpBan> ipBans = new List<IpBan>();
        private readonly List<Row>[] logs = { new List<Row>(), new List<Row>(), new List<Row>() };
        private readonly Func<DateTime> clock;
        private SavedWorld world;
        private SavedTown town;
        private string lastBatch;
        private long nextId = 1;

        public MemoryStore(Func<DateTime> clock)
        {
            this.clock = clock;
        }

        public volatile bool Available = true;

        public string Description => "memory only (-nodb), nothing is saved";

        public void Prepare()
        {
            Ping();
        }

        public void Ping()
        {
            if (!Available)
            {
                throw new StoreUnavailableException("The test store is switched off.", null);
            }
        }

        public AccountRecord FindAccount(string username)
        {
            Ping();
            lock (gate)
            {
                if (!byName.TryGetValue(username.ToLowerInvariant(), out Account account))
                {
                    return null;
                }
                AccountRecord r = account.record;
                bool banned = r.banned && (!r.bannedUntil.HasValue || r.bannedUntil.Value > clock());
                return new AccountRecord
                {
                    id = r.id, username = r.username, email = r.email, passwordHash = r.passwordHash, passwordSalt = r.passwordSalt, iterations = r.iterations,
                    rulesVersion = r.rulesVersion, isAdmin = r.isAdmin, isInviter = r.isInviter, banned = banned, bannedUntil = banned ? r.bannedUntil : null, banReason = r.banReason
                };
            }
        }

        public bool CreateAccount(NewAccount account, out long accountId)
        {
            Ping();
            lock (gate)
            {
                accountId = 0;
                string key = account.username.ToLowerInvariant();
                if (byName.ContainsKey(key))
                {
                    return false;
                }
                accountId = nextId++;
                Account created = new Account
                {
                    record = new AccountRecord
                    {
                        id = accountId, username = account.username, email = account.email ?? string.Empty, passwordHash = account.passwordHash, passwordSalt = account.passwordSalt,
                        iterations = account.iterations, rulesVersion = account.rulesVersion
                    },
                    player = new StoredPlayer
                    {
                        displayName = account.username, cashCents = WalletAccounts.RegistrationCashCents, bankCents = WalletAccounts.RegistrationBankCents
                    }
                };
                byName.Add(key, created);
                byId.Add(accountId, created);
                return true;
            }
        }

        public void AcceptRules(long accountId, int rulesVersion)
        {
            Ping();
            lock (gate)
            {
                byId[accountId].record.rulesVersion = rulesVersion;
            }
        }

        public void TouchLogin(long accountId)
        {
            Ping();
        }

        public StoredPlayer LoadPlayer(long accountId)
        {
            Ping();
            lock (gate)
            {
                Account account = byId[accountId];
                StoredPlayer player = account.player;
                StoredPlayer result = new StoredPlayer
                {
                    displayName = player.displayName, position = player.position, cashCents = player.cashCents, bankCents = player.bankCents, health = player.health,
                    lastSavedAt = player.lastSavedAt,
                    character = StoredCharacter(account), voiceMutedUntil = account.voiceMutedUntil
                };
                for (int i = 0; i < account.voiceMutes.Count; i++)
                {
                    result.voiceMutes.Add(new VoiceMuteRow { mutedAccountId = account.voiceMutes[i].mutedAccountId, name = account.voiceMutes[i].name });
                }
                return result;
            }
        }

        public List<SavedShop> LoadShops()
        {
            Ping();
            lock (gate)
            {
                List<SavedShop> copy = new List<SavedShop>();
                foreach (SavedShop shop in shops.Values)
                {
                    copy.Add(new SavedShop
                    {
                        shopId = shop.shopId, ownerAccountId = shop.ownerAccountId, ownerName = shop.ownerName, fundsCents = shop.fundsCents,
                        boxItem = shop.boxItem, boxCount = shop.boxCount, boxUnitCost = shop.boxUnitCost, slots = (SavedSlot[])shop.slots.Clone()
                    });
                }
                return copy;
            }
        }

        public SavedWorld LoadWorld()
        {
            Ping();
            lock (gate)
            {
                return world;
            }
        }

        public SavedTown LoadTown()
        {
            Ping();
            lock (gate)
            {
                return town;
            }
        }

        public void BanAccount(long accountId, DateTime? until, string reason, string createdBy)
        {
            Ping();
            lock (gate)
            {
                AccountRecord record = byId[accountId].record;
                record.banned = true;
                record.bannedUntil = until;
                record.banReason = reason;
            }
        }

        public bool LiftAccountBan(long accountId)
        {
            Ping();
            lock (gate)
            {
                AccountRecord record = byId[accountId].record;
                bool wasBanned = record.banned;
                record.banned = false;
                return wasBanned;
            }
        }

        public void BanIp(string ip, DateTime? until, string reason, string createdBy)
        {
            LiftIpBan(ip);
            lock (gate)
            {
                ipBans.Add(new IpBan { ip = ip, reason = reason, until = until });
            }
        }

        public bool LiftIpBan(string ip)
        {
            Ping();
            lock (gate)
            {
                return ipBans.RemoveAll(ban => ban.ip == ip) > 0;
            }
        }

        public List<IpBan> LoadIpBans()
        {
            Ping();
            lock (gate)
            {
                return new List<IpBan>(ipBans);
            }
        }

        public void SetAdmin(long accountId, bool isAdmin)
        {
            Ping();
            lock (gate)
            {
                byId[accountId].record.isAdmin = isAdmin;
            }
        }

        public List<string> RecentLog(LogKind kind, int count)
        {
            Ping();
            lock (gate)
            {
                List<Row> rows = logs[(int)kind];
                List<string> lines = new List<string>();
                for (int i = rows.Count - 1; i >= 0 && lines.Count < count; i--)
                {
                    lines.Add(rows[i].line);
                }
                return lines;
            }
        }

        public int PurgeLogs(int loginDays, int moneyDays, int adminDays)
        {
            Ping();
            DateTime now = clock();
            lock (gate)
            {
                return logs[(int)LogKind.Login].RemoveAll(row => row.at < now.AddDays(-loginDays))
                    + logs[(int)LogKind.Money].RemoveAll(row => row.at < now.AddDays(-moneyDays))
                    + logs[(int)LogKind.Admin].RemoveAll(row => row.at < now.AddDays(-adminDays))
                    + ipBans.RemoveAll(ban => ban.until.HasValue && ban.until.Value < now.AddDays(-loginDays));
            }
        }
    }
}
