using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>What the player has to do with their character right now.</summary>
    public enum CharacterMode : byte
    {
        /// <summary>Not known yet (still connecting).</summary>
        Unknown = 0,
        /// <summary>No finished character: the full creator, the player waits outside the world.</summary>
        Create = 1,
        /// <summary>An admin asked for a new name: the name page of the creator, outside the world.</summary>
        Rename = 2,
        /// <summary>In the world.</summary>
        Playing = 3
    }

    /// <summary>One connected player's character on the server.</summary>
    public sealed class CharacterEntry
    {
        public ulong clientId;

        /// <summary>0 in development host mode (nothing is saved there).</summary>
        public long accountId;
        public string username = string.Empty;
        public string wallet = string.Empty;
        public CharacterRecord record = new CharacterRecord();

        /// <summary>Where a character that existed before goes back to after the creator (its saved position).</summary>
        public bool hasSavedSpot;
        public Vector3 savedSpot;
        public float savedYaw;

        public bool inWorld;
        public bool inArrivalArea;
        public bool holdingCard;

        public CharacterMode Mode => !record.finished ? CharacterMode.Create : record.mustRename ? CharacterMode.Rename : CharacterMode.Playing;

        /// <summary>Changes at the welcome desk are free: a new character that has not left the arrival area yet.</summary>
        public bool FreeRedo => inWorld && record.finished && !record.mustRename && !record.arrivalDone && inArrivalArea;
    }

    /// <summary>
    /// Server only: every rule about characters (creating, free redo in the arrival area, the town hall, the barber, the ID
    /// card and the admin tools). Everything the client sends is checked here; the client only asks. Each change and its
    /// fee are decided together and stored as one unit (see <see cref="ICharacterPersistence"/>). Works the same in host
    /// mode (no persistence), with -nodb and with the database. Services are in CharacterService.Services.cs, admin tools
    /// in CharacterService.Admin.cs.
    /// </summary>
    public sealed partial class CharacterService
    {
        public const string WaitingRoomName = "CharacterWaitingRoom";

        /// <summary>Players without a finished character wait here, below the city, out of everybody's sight.</summary>
        public static readonly Vector3 WaitingRoom = new Vector3(0f, -30f, 0f);

        private static CharacterService current;
        private static NetworkManager hookedManager;

        private readonly Dictionary<ulong, CharacterEntry> entries = new Dictionary<ulong, CharacterEntry>();
        private readonly HashSet<string> citizenNumbers;
        private readonly System.Random random;
        private readonly NameFilter filter;
        private readonly CharacterSettings settings;
        private readonly ICharacterPersistence persistence;
        private int hostCount;

        /// <summary>Raised (client id) after a character changed, so its network state can be refreshed.</summary>
        public event Action<ulong> Changed;

        /// <summary>Lines for the server log (name, gender and look changes, admin tools).</summary>
        public static event Action<string> Logged;

        /// <summary>Development host mode: true sends host and clients through the creator; false makes a test character at once.</summary>
        public static bool HostCreator { get; set; }

        /// <summary>Where the player is (server). Replaceable for the self-tests.</summary>
        public Func<ulong, Vector3?> Locate = DefaultLocate;

        /// <summary>Whether the player stands at a station (server). Replaceable for the self-tests.</summary>
        public Func<ulong, CivicStation, bool> CanReach = CivicStations.CanReach;

        /// <summary>Moves a player into the world (server). Replaceable for the self-tests.</summary>
        public Action<ulong, Vector3, float> Place = DefaultPlace;

        /// <summary>Shows a short message on a player's screen. Replaceable for the self-tests.</summary>
        public Action<ulong, string> Tell = PlayerMessages.Send;

        /// <summary>Disconnects a player with a reason (admin deletechar). Replaceable for the self-tests.</summary>
        public Action<ulong, string> Kick = DefaultKick;

        public CharacterService(ICharacterPersistence persistence, IEnumerable<string> usedNumbers, CharacterSettings settings, NameFilter filter, int seed)
        {
            this.persistence = persistence;
            this.settings = settings ?? CharacterSettings.Current;
            this.filter = filter ?? NameFilter.FromResources();
            citizenNumbers = usedNumbers != null ? new HashSet<string>(usedNumbers, StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
            random = new System.Random(seed);
        }

        /// <summary>The running service. Created on first use in host mode; the online server calls <see cref="Begin"/>.</summary>
        public static CharacterService Current
        {
            get
            {
                if (current == null)
                {
                    current = new CharacterService(null, null, null, null, Environment.TickCount);
                    HookServerStop();
                }
                return current;
            }
        }

        /// <summary>True while a service exists (without creating one).</summary>
        public static bool Exists => current != null;

        public CharacterSettings Settings => settings;
        public NameFilter Filter => filter;
        public bool Saves => persistence != null;

        /// <summary>Online server: starts the service with the store's citizen numbers.</summary>
        public static CharacterService Begin(ICharacterPersistence persistence, IEnumerable<string> usedNumbers)
        {
            current = new CharacterService(persistence, usedNumbers, null, null, Environment.TickCount);
            HookServerStop();
            return current;
        }

        public static void End()
        {
            current = null;
        }

        private static void HookServerStop()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager == hookedManager)
            {
                return;
            }
            hookedManager = manager;
            manager.OnServerStopped += OnServerStopped;
        }

        private static void OnServerStopped(bool wasHost)
        {
            if (hookedManager != null)
            {
                hookedManager.OnServerStopped -= OnServerStopped;
            }
            hookedManager = null;
            current = null;
        }

        public static void Log(string line)
        {
            if (Logged != null)
            {
                Logged(line);
            }
            else
            {
                Debug.Log("[Characters] " + line);
            }
        }

        public CharacterEntry Find(ulong clientId)
        {
            return entries.TryGetValue(clientId, out CharacterEntry entry) ? entry : null;
        }

        public CharacterEntry FindAccount(long accountId)
        {
            foreach (CharacterEntry entry in entries.Values)
            {
                if (entry.accountId == accountId && accountId != 0)
                {
                    return entry;
                }
            }
            return null;
        }

        public CharacterEntry FindName(string username)
        {
            foreach (CharacterEntry entry in entries.Values)
            {
                if (string.Equals(entry.username, username, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }
            return null;
        }

        public bool IsNumberUsed(string number)
        {
            return citizenNumbers.Contains(number);
        }

        /// <summary>Online server, during approval: the stored character of a registered account.</summary>
        public CharacterEntry Admit(ulong clientId, long accountId, string username, string wallet, CharacterRecord record, bool hasSavedSpot, Vector3 savedSpot, float savedYaw)
        {
            CharacterEntry entry = new CharacterEntry
            {
                clientId = clientId, accountId = accountId, username = username ?? string.Empty, wallet = wallet, record = record ?? new CharacterRecord(),
                hasSavedSpot = hasSavedSpot, savedSpot = savedSpot, savedYaw = savedYaw
            };
            entries[clientId] = entry;
            return entry;
        }

        /// <summary>
        /// Server, when the player object spawns: the entry from <see cref="Admit"/>, or in host mode a new one (a ready-made
        /// test character unless <see cref="HostCreator"/> is on).
        /// </summary>
        public CharacterEntry Attach(ulong clientId)
        {
            CharacterEntry entry = Find(clientId);
            if (entry != null)
            {
                return entry;
            }
            entry = Admit(clientId, 0, "Player " + clientId, Wallets.PlayerAccount(clientId), new CharacterRecord { startingMoneyGiven = true }, false, Vector3.zero, 0f);
            if (!HostCreator)
            {
                hostCount++;
                CharacterRecord record = entry.record;
                record.finished = true;
                record.arrivalDone = true;
                record.firstName = "Test";
                record.lastName = "Speler " + (char)('A' + (hostCount - 1) % 26);
                record.citizenNumber = NewCitizenNumber() ?? string.Empty;
                record.looks = RandomLooks();
                entry.inWorld = true;
            }
            return entry;
        }

        /// <summary>Server, when the player object goes away.</summary>
        public void Forget(ulong clientId)
        {
            entries.Remove(clientId);
        }

        /// <summary>Where the player object starts: false = in the world as usual; true = in the waiting room (creator open).</summary>
        public bool TryWaitingSpawn(ulong clientId, out Vector3 position, out float yaw)
        {
            CharacterEntry entry = Attach(clientId);
            position = WaitingRoom + new Vector3((clientId % 8) * 2.5f - 9f, 0.2f, (clientId / 8 % 8) * 2.5f - 9f);
            yaw = 0f;
            return entry.Mode != CharacterMode.Playing;
        }

        /// <summary>A random but always valid look (host-mode test characters and the perf test crowd).</summary>
        public CharacterLooks RandomLooks()
        {
            return RandomLooks(random);
        }

        public static CharacterLooks RandomLooks(System.Random rng)
        {
            return new CharacterLooks
            {
                bodyType = (byte)rng.Next(CharacterCatalog.BodyTypes.Length),
                skinTone = (byte)rng.Next(CharacterCatalog.SkinTones.Length),
                faceShape = (byte)rng.Next(CharacterCatalog.FaceShapes.Length),
                hairStyle = (byte)rng.Next(CharacterCatalog.HairStyles.Length),
                hairColor = (byte)rng.Next(CharacterCatalog.HairColors.Length),
                eyeColor = (byte)rng.Next(CharacterCatalog.EyeColors.Length),
                facialHair = (byte)rng.Next(CharacterCatalog.FacialHairStyles.Length),
                height = (byte)rng.Next(CharacterCatalog.HeightSteps),
                gender = (byte)rng.Next(CharacterCatalog.Genders.Length)
            };
        }

        /// <summary>A free citizen number (null when none was found, which in practice never happens).</summary>
        public string NewCitizenNumber()
        {
            string number = CitizenNumbers.Generate(random, citizenNumbers.Contains);
            if (number != null)
            {
                citizenNumbers.Add(number);
            }
            return number;
        }

        /// <summary>Self-tests: the next citizen numbers come from this generator.</summary>
        public void UseCitizenGenerator(Func<System.Random, Func<string, bool>, string> generator)
        {
            citizenGenerator = generator;
        }

        private Func<System.Random, Func<string, bool>, string> citizenGenerator;

        private string DrawCitizenNumber()
        {
            if (citizenGenerator == null)
            {
                return NewCitizenNumber();
            }
            string number = citizenGenerator(random, citizenNumbers.Contains);
            if (number != null)
            {
                citizenNumbers.Add(number);
            }
            return number;
        }

        // ---------------------------------------------------------------- the creator

        /// <summary>Finishes a new character (first time). Returns null when done, otherwise the reason.</summary>
        public string Finish(ulong clientId, string firstName, string lastName, CharacterLooks sent)
        {
            CharacterEntry entry = Find(clientId);
            if (entry == null)
            {
                return "You are not in the game yet.";
            }
            if (entry.record.finished)
            {
                return "Your character is already made.";
            }
            string problem = NameRules.CheckFull(firstName, lastName, filter) ?? AppearanceRules.Check(sent);
            if (problem != null)
            {
                return problem;
            }
            CharacterRecord next = entry.record.Copy();
            if (string.IsNullOrEmpty(next.citizenNumber))
            {
                next.citizenNumber = DrawCitizenNumber();
                if (next.citizenNumber == null)
                {
                    return "No citizen number could be made. Try again.";
                }
            }
            next.finished = true;
            next.mustRename = false;
            next.arrivalDone = false;
            next.firstName = firstName;
            next.lastName = lastName;
            next.looks = AppearanceRules.TakeChoices(entry.record.looks, sent);
            next.createdAtUtc = next.createdAtUtc ?? DateTime.UtcNow;

            CharacterChange change = new CharacterChange { history = History(next, "created", entry.username) };
            if (!next.startingMoneyGiven && settings.starting_money_cents > 0)
            {
                MoneyKind kind = settings.StartingMoneyToBank ? MoneyKind.Bank : MoneyKind.Cash;
                if (Wallets.Service.TryTransferBundled(WalletAccounts.External, kind, entry.wallet, kind, settings.starting_money_cents, "starting money",
                    move => change.money = move))
                {
                    next.startingMoneyGiven = true;
                    change.startingGrant = true;
                }
                else
                {
                    Log("Starting money could not be paid to " + entry.username + " (wallet " + entry.wallet + ").");
                }
            }
            change.state = next;
            Commit(entry, next, change);
            Log(entry.username + " made the character " + next.FullName + " (" + next.citizenNumber + ")" + (change.startingGrant ? ", starting money paid." : "."));
            EnterWorld(entry);
            return null;
        }

        /// <summary>Free redo of everything at the welcome desk, only for a new character still in the arrival area.</summary>
        public string Redo(ulong clientId, string firstName, string lastName, CharacterLooks sent)
        {
            CharacterEntry entry = Find(clientId);
            if (entry == null || entry.Mode != CharacterMode.Playing || !entry.inWorld)
            {
                return "You cannot do that now.";
            }
            RefreshArea(entry);
            if (entry.record.arrivalDone || !entry.inArrivalArea)
            {
                return "Free changes are only possible before you leave the arrival area. Visit the town hall or the barber.";
            }
            if (!CanReach(clientId, CivicStation.WelcomeDesk))
            {
                return "Walk up to the welcome desk first.";
            }
            string problem = NameRules.CheckFull(firstName, lastName, filter) ?? AppearanceRules.Check(sent);
            if (problem != null)
            {
                return problem;
            }
            CharacterRecord next = entry.record.Copy();
            bool renamed = next.firstName != firstName || next.lastName != lastName;
            bool newGender = next.looks.gender != sent.gender;
            next.firstName = firstName;
            next.lastName = lastName;
            next.looks = AppearanceRules.TakeChoices(entry.record.looks, sent);
            CharacterChange change = new CharacterChange { state = next };
            if (renamed)
            {
                change.history = History(next, "redo", entry.username);
            }
            if ((renamed || newGender) && next.HasValidCard)
            {
                // The printed card no longer matches; a new one can be collected for free.
                next.card.status = IdCardStatus.Replaced;
                change.invalidateCard = true;
            }
            Commit(entry, next, change);
            Log(entry.username + " redid the character for free" + (renamed ? ", new name " + next.FullName : string.Empty) + ".");
            return null;
        }

        /// <summary>The new name an admin asked for (forcerename), picked at login for free.</summary>
        public string Rename(ulong clientId, string firstName, string lastName)
        {
            CharacterEntry entry = Find(clientId);
            if (entry == null || entry.Mode != CharacterMode.Rename)
            {
                return "You cannot do that now.";
            }
            string problem = NameRules.CheckFull(firstName, lastName, filter);
            if (problem != null)
            {
                return problem;
            }
            if (firstName == entry.record.firstName && lastName == entry.record.lastName)
            {
                return "Pick a different name.";
            }
            CharacterRecord next = entry.record.Copy();
            next.firstName = firstName;
            next.lastName = lastName;
            next.mustRename = false;
            CharacterChange change = new CharacterChange { state = next, history = History(next, "forced rename", entry.username) };
            if (next.HasValidCard)
            {
                next.card.status = IdCardStatus.Replaced;
                change.invalidateCard = true;
            }
            Commit(entry, next, change);
            Log(entry.username + " picked a new name after an admin request: " + next.FullName + ".");
            EnterWorld(entry);
            return null;
        }

        // ---------------------------------------------------------------- shared steps

        /// <summary>Takes the new state into memory and hands the change to the store in this same frame.</summary>
        private void Commit(CharacterEntry entry, CharacterRecord next, CharacterChange change)
        {
            entry.record = next;
            if (!entry.record.HasValidCard)
            {
                entry.holdingCard = false;
            }
            if (persistence != null && entry.accountId != 0)
            {
                if (change.state != null)
                {
                    change.state = next.Copy();
                }
                persistence.Store(entry.accountId, change);
            }
            Changed?.Invoke(entry.clientId);
        }

        private static NameHistoryEntry History(CharacterRecord record, string reason, string by)
        {
            return new NameHistoryEntry
            {
                citizenNumber = record.citizenNumber, firstName = record.firstName, lastName = record.lastName, reason = reason, changedBy = by ?? string.Empty,
                atUtc = DateTime.UtcNow
            };
        }

        /// <summary>Puts a player who waited in the creator into the world: back to the saved place, or at the arrival spot.</summary>
        private void EnterWorld(CharacterEntry entry)
        {
            if (entry.inWorld)
            {
                return;
            }
            entry.inWorld = true;
            if (entry.hasSavedSpot)
            {
                Place(entry.clientId, entry.savedSpot, entry.savedYaw);
            }
            else
            {
                Vector3 spot = settings.ArrivalPosition + new Vector3((entry.clientId % 5) * 0.9f - 1.8f, 0f, 0f);
                Place(entry.clientId, spot, settings.arrival_yaw);
            }
            RefreshArea(entry);
            Changed?.Invoke(entry.clientId);
        }

        /// <summary>Server, a few times a second per player: inside or outside the arrival area. Leaving it once ends the free redo.</summary>
        public void RefreshArea(CharacterEntry entry)
        {
            if (!entry.inWorld)
            {
                return;
            }
            Vector3? where = Locate(entry.clientId);
            if (!where.HasValue)
            {
                return;
            }
            bool inside = settings.InArrivalArea(where.Value);
            bool changed = inside != entry.inArrivalArea;
            entry.inArrivalArea = inside;
            if (!inside && entry.record.finished && !entry.record.arrivalDone)
            {
                CharacterRecord next = entry.record.Copy();
                next.arrivalDone = true;
                Commit(entry, next, new CharacterChange { state = next });
                Tell(entry.clientId, "You left the arrival area. From now on changes cost money (town hall, barber).");
                return;
            }
            if (changed)
            {
                Changed?.Invoke(entry.clientId);
            }
        }

        private static Vector3? DefaultLocate(ulong clientId)
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            return player != null ? player.transform.position : (Vector3?)null;
        }

        private static void DefaultPlace(ulong clientId, Vector3 position, float yaw)
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            if (player != null)
            {
                player.GetComponent<PlayerController>().ServerTeleport(position, yaw);
            }
        }

        private static void DefaultKick(ulong clientId, string reason)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsServer && manager.ConnectedClients.ContainsKey(clientId) && clientId != NetworkManager.ServerClientId)
            {
                manager.DisconnectClient(clientId, reason);
            }
        }
    }
}
