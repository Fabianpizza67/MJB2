using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Phones
{
    /// <summary>One connected player's phone on the server.</summary>
    public sealed class PhoneEntry
    {
        public ulong clientId;

        /// <summary>The account id, or a negative number for a player of a development host session (nothing is saved then).</summary>
        public long key;
        public string username = string.Empty;
        public string wallet = string.Empty;
        public PhoneRecord record;
        public StoredPhone data;

        /// <summary>The PIN was entered (or there is none) since logging in.</summary>
        public bool unlocked;

        /// <summary>The player opened the phone and may see it: from now on changes are sent.</summary>
        public bool watching;
        public int wrongPins;
        public bool pinBusy;
        public DateTime pinWaitUntil;
        public DateTime nextShare;
        public DateTime nextCall;
        public DateTime nextCars;
        public DateTime nextBrandCars;
        public readonly Queue<DateTime> texts = new Queue<DateTime>();
        public CallSession call;
        public bool callSpeaker;
        public bool callMicOff;
    }

    /// <summary>
    /// Server only: every rule about phones. Clients only ask (see <see cref="Request"/>); everything they send is checked here.
    /// Works the same in host mode (no persistence), with -nodb and with the database. What is in memory is newer than the store, so
    /// a chat that is already loaded for another member is never replaced by a stored copy.
    /// Chats are in PhoneService.Chats.cs, calls in .Calls.cs, blocks and reports in .Reports.cs, the rest of the apps in .Apps.cs,
    /// what is sent in .Views.cs and the admin tools in .Admin.cs.
    /// </summary>
    public sealed partial class PhoneService
    {
        private const double MarkerSaveSeconds = 5d;

        private static PhoneService current;
        private static NetworkManager hookedManager;

        private readonly Dictionary<ulong, PhoneEntry> entries = new Dictionary<ulong, PhoneEntry>();
        private readonly Dictionary<long, PhoneEntry> online = new Dictionary<long, PhoneEntry>();
        private readonly Dictionary<long, PhoneRecord> phones = new Dictionary<long, PhoneRecord>();
        private readonly Dictionary<string, PhoneRecord> byNumber = new Dictionary<string, PhoneRecord>(StringComparer.Ordinal);
        private readonly Dictionary<long, HashSet<string>> blocks = new Dictionary<long, HashSet<string>>();
        private readonly Dictionary<long, PhoneConversation> chats = new Dictionary<long, PhoneConversation>();
        private readonly HashSet<KeyValuePair<long, long>> changedMarkers = new HashSet<KeyValuePair<long, long>>();
        private readonly List<PhoneReport> reports;
        private readonly IPhonePersistence persistence;
        private readonly System.Random random;
        private IWalletService wallet;
        private long lastId;
        private DateTime nextMarkerSave;

        /// <summary>Lines for the server log.</summary>
        public static event Action<string> Logged;

        /// <summary>A player sent a report (a chat or a voice).</summary>
        public static event Action ReportMade;

        /// <summary>Sends a section to a client. Set by PhoneRunner; the self-tests listen here.</summary>
        public Action<ulong, PhoneSection, object> Send = (client, section, view) => { };

        // Replaceable for the self-tests.
        public Func<DateTime> UtcNow = () => DateTime.UtcNow;
        public Func<ulong, Vector3?> Locate = DefaultLocate;
        public Func<ulong, string> CharacterName = DefaultName;
        public Func<PhoneEntry, PhoneCarsView> CarsOf = PhoneCars.Of;

        /// <summary>Self-tests: PIN hashes are made at once instead of on a worker thread.</summary>
        public bool HashInline;

        public PhoneService(IPhonePersistence persistence, PhoneDirectory directory, int seed)
        {
            this.persistence = persistence;
            random = new System.Random(seed);
            directory = directory ?? new PhoneDirectory();
            reports = directory.reports;
            lastId = directory.lastId;
            for (int i = 0; i < directory.phones.Count; i++)
            {
                phones[directory.phones[i].accountId] = directory.phones[i];
                byNumber[directory.phones[i].number] = directory.phones[i];
            }
            for (int i = 0; i < directory.blocks.Count; i++)
            {
                BlocksOf(directory.blocks[i].Key).Add(directory.blocks[i].Value);
            }
        }

        private static PhoneConfig Config => PlayerConfigStore.Current.phone;

        /// <summary>The running service. Created on first use in host mode; the online server calls <see cref="Begin"/>.</summary>
        public static PhoneService Current => current ?? Begin(null, null);

        public static bool Exists => current != null;

        public int PhoneCount => phones.Count;

        public static PhoneService Begin(IPhonePersistence persistence, PhoneDirectory directory)
        {
            current = new PhoneService(persistence, directory, Environment.TickCount);
            current.Listen(Wallets.Service);
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager != hookedManager)
            {
                hookedManager = manager;
                manager.OnServerStopped += OnServerStopped;
            }
            return current;
        }

        public static void End()
        {
            if (current != null)
            {
                current.SaveMarkers();
                current.Listen(null);
                current = null;
            }
        }

        private static void OnServerStopped(bool wasHost)
        {
            if (hookedManager != null)
            {
                hookedManager.OnServerStopped -= OnServerStopped;
            }
            hookedManager = null;
            End();
        }

        /// <summary>Follows the bank moves of a wallet (null stops).</summary>
        public void Listen(IWalletService service)
        {
            if (wallet != null)
            {
                wallet.Moved -= OnMoneyMoved;
            }
            wallet = service;
            if (wallet != null)
            {
                wallet.Moved += OnMoneyMoved;
            }
        }

        private static void Log(string line)
        {
            if (Logged != null)
            {
                Logged(line);
            }
            else
            {
                Debug.Log("[Phones] " + line);
            }
        }

        private static Vector3? DefaultLocate(ulong clientId)
        {
            NetworkObject player = Player.PlayerRegistry.Get(clientId);
            return player != null ? player.transform.position : (Vector3?)null;
        }

        private static string DefaultName(ulong clientId)
        {
            CharacterEntry character = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            return character != null && character.record.finished ? character.record.FullName : "Unknown";
        }

        public PhoneEntry Find(ulong clientId)
        {
            return entries.TryGetValue(clientId, out PhoneEntry entry) ? entry : null;
        }

        public PhoneRecord RecordOf(long key)
        {
            return phones.TryGetValue(key, out PhoneRecord record) ? record : null;
        }

        private PhoneEntry Online(long key)
        {
            return online.TryGetValue(key, out PhoneEntry entry) ? entry : null;
        }

        private long NextId()
        {
            return ++lastId;
        }

        private void Store(PhoneChange change)
        {
            persistence?.Store(change);
        }

        private void SaveRecord(PhoneRecord record)
        {
            Store(new PhoneSaved { phone = record.Copy() });
        }

        /// <summary>The player's phone when they log in (made now when they have none): offline messages count as delivered from here on.</summary>
        public PhoneEntry Admit(ulong clientId, long key, string username, string walletAccount, StoredPhone stored)
        {
            Forget(clientId);
            if (!phones.TryGetValue(key, out PhoneRecord record))
            {
                string number = PhoneNumbers.Generate(random, byNumber.ContainsKey);
                if (number == null)
                {
                    Log("No free phone number was found for " + username + ".");
                    return null;
                }
                record = new PhoneRecord { accountId = key, number = number };
                phones.Add(key, record);
                byNumber.Add(number, record);
                SaveRecord(record);
                Log(username + " got the phone number " + number + ".");
            }
            record.owner = username ?? string.Empty;
            PhoneEntry entry = new PhoneEntry
            {
                clientId = clientId, key = key, username = record.owner, wallet = walletAccount, record = record, data = stored ?? new StoredPhone(),
                unlocked = !record.HasPin
            };
            entries[clientId] = entry;
            online[key] = entry;
            TakeChats(entry);
            return entry;
        }

        /// <summary>Server, when the player leaves: ends a running call and drops chats nobody online uses.</summary>
        public void Forget(ulong clientId)
        {
            PhoneEntry entry = Find(clientId);
            if (entry == null)
            {
                return;
            }
            if (entry.call != null)
            {
                Leave(entry.call, entry, "The other phone is gone.");
            }
            entries.Remove(clientId);
            if (Online(entry.key) == entry)
            {
                online.Remove(entry.key);
            }
            SaveMarkers();
            for (int i = 0; i < entry.data.conversations.Count; i++)
            {
                PhoneConversation chat = entry.data.conversations[i];
                bool used = false;
                for (int m = 0; m < chat.members.Count && !used; m++)
                {
                    used = online.ContainsKey(chat.members[m].accountId);
                }
                if (!used && persistence != null)
                {
                    chats.Remove(chat.id);
                }
            }
        }

        /// <summary>Server, a few times per second: call time-outs and the delivered and read markers.</summary>
        public void Tick()
        {
            DateTime now = UtcNow();
            TickCalls(now);
            if (changedMarkers.Count > 0 && now >= nextMarkerSave)
            {
                nextMarkerSave = now.AddSeconds(MarkerSaveSeconds);
                SaveMarkers();
            }
        }

        private void MarkerChanged(PhoneConversation chat, PhoneMember member)
        {
            if (persistence != null)
            {
                changedMarkers.Add(new KeyValuePair<long, long>(chat.id, member.accountId));
            }
        }

        private void SaveMarkers()
        {
            foreach (KeyValuePair<long, long> changed in changedMarkers)
            {
                PhoneMember member = chats.TryGetValue(changed.Key, out PhoneConversation chat) ? chat.Member(changed.Value) : null;
                if (member != null)
                {
                    Store(new MemberSaved { conversationId = changed.Key, member = member.Copy() });
                }
            }
            changedMarkers.Clear();
        }

        private void OnMoneyMoved(MoneyMove move)
        {
            if (move.fromKind == MoneyKind.Bank)
            {
                AddBankRow(move.from, move.reason, -move.amountCents);
            }
            if (move.toKind == MoneyKind.Bank)
            {
                AddBankRow(move.to, move.reason, move.amountCents);
            }
        }

        private void AddBankRow(string account, string reason, long cents)
        {
            foreach (PhoneEntry entry in entries.Values)
            {
                if (entry.wallet == account)
                {
                    List<BankTransaction> rows = entry.data.bank;
                    rows.Insert(0, new BankTransaction { atUtc = UtcNow(), description = reason, amountCents = cents });
                    if (rows.Count > StoredPhone.KeepTransactions)
                    {
                        rows.RemoveAt(rows.Count - 1);
                    }
                    return;
                }
            }
        }
    }
}
