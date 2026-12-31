using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Network;
using CityGame.Player;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What a player's screen has to show anew.</summary>
    public enum LifeView : byte
    {
        Items = 0,
        Needs = 1,

        /// <summary>The lines in the corner and the marker in the world.</summary>
        Task = 2,

        /// <summary>One of the pages on the phone.</summary>
        Phone = 3,

        /// <summary>The own body: injuries, breath, and what is in the blood.</summary>
        Body = 4
    }

    /// <summary>The daily life of one person: hunger, thirst and time played.</summary>
    public sealed class Citizen
    {
        public long id;
        public float hunger = 100f;
        public float thirst = 100f;
        public double onlineSeconds;

        /// <summary>Drew a weapon or committed a crime: not left alone any more, however new.</summary>
        public bool unprotected;
        public bool kitsMoved;

        /// <summary>The Dutch day of the last free meal, and how many there were on it.</summary>
        public string foodDay = string.Empty;
        public int foodTaken;
    }

    /// <summary>
    /// Server only: items, hunger, shops, jobs, the law and the first hour, all decided in memory on the game thread and stored with the money that
    /// belongs to it. Clients only ask. Works the same in host mode, where nothing is stored. This file: who is who, and storing.
    /// </summary>
    public sealed partial class LifeWorld
    {
        private static LifeWorld current;

        private readonly ILifePersistence persistence;
        private readonly Dictionary<long, Citizen> citizens = new Dictionary<long, Citizen>();
        private readonly Dictionary<long, LifePerson> people = new Dictionary<long, LifePerson>();

        public readonly LifeConfig config;
        public readonly System.Random random = new System.Random();
        public ItemService Items { get; }

        /// <summary>Lines for the server log.</summary>
        public static event Action<string> Logged;

        /// <summary>Something that a player sees changed (account id).</summary>
        public event Action<long, LifeView> Changed;

        // Replaceable for the self-tests.
        public Func<ulong, long> OwnerOf = VehicleService.OwnerIdOf;
        public Func<long, ulong> ClientOf;
        public Func<ulong, string> WalletOf = Wallets.PlayerAccount;
        public Func<ulong, DeskKind, bool> CanReach = RoomDesks.CanReach;
        public Func<ulong, ulong> InFrontOf = PlayerCharacter.PersonInFront;
        public Func<ulong, Vector3?> Where = DefaultWhere;
        public Action<ulong, string> Tell = PlayerMessages.Send;
        public Action<ulong, Vector3, float> Place = DefaultPlace;
        public Func<DateTime> Now = () => DateTime.UtcNow;

        /// <summary>Shows somebody a page without being asked (connection, key of the page).</summary>
        public Action<ulong, string> ShowPage = (client, key) => LifeNet.Instance?.ServerShow(client, key);

        public LifeWorld(ILifePersistence persistence, LifeData data, LifeConfig config = null)
        {
            this.persistence = persistence;
            this.config = config ?? new LifeConfig();
            ClientOf = DefaultClientOf;
            data = data ?? new LifeData();
            for (int i = 0; i < data.people.Count; i++)
            {
                people[data.people[i].id] = data.people[i];
            }
            Items = new ItemService(this, data)
            {
                Blocked = Blocked, Clock = () => Clock(), Keep = (id, def) => def != null && def.police && Player(id)?.duty == Jobs.Police ? "That belongs to the police. Hand it in at the lockers." : null
            };
            Items.PackChanged += OnPackChanged;
            foreach (LifeRow row in data.Rows(LifeTables.Citizens))
            {
                citizens[row.Long(0)] = new Citizen
                {
                    id = row.Long(0), hunger = Mathf.Clamp(row.Float(1), 0f, 100f), thirst = Mathf.Clamp(row.Float(2), 0f, 100f), onlineSeconds = row.Double(3),
                    kitsMoved = row.Bool(5), foodDay = row.Text(6), foodTaken = row.Int(7), unprotected = row.Bool(8)
                };
                Items.PackOf(row.Long(0)).Backpack = row.Bool(4);
            }
            LoadParts(data);
        }

        partial void LoadParts(LifeData data);

        public static bool Exists => current != null;

        /// <summary>The running one. Made on first use in host mode; the online server calls <see cref="Begin"/>.</summary>
        public static LifeWorld Current => current ?? (current = new LifeWorld(null, null));

        public static LifeWorld Begin(ILifePersistence persistence, LifeData data, LifeConfig config)
        {
            current = new LifeWorld(persistence, data, config);
            return current;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void End()
        {
            current = null;
        }

        public bool Saves => persistence != null;

        public static void Log(string line)
        {
            if (Logged != null)
            {
                Logged(line);
            }
            else
            {
                Debug.Log("[Life] " + line);
            }
        }

        // ---------------------------------------------------------------- who is who

        private static Vector3? DefaultWhere(ulong clientId)
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            return player != null ? player.transform.position : (Vector3?)null;
        }

        private static void DefaultPlace(ulong clientId, Vector3 position, float yaw)
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            if (player == null)
            {
                return;
            }
            World.Interiors.InteriorStreamer.Instance?.EnsureSolid(position);
            player.GetComponent<PlayerLife>()?.ServerFree();
            if (VehicleService.Exists)
            {
                VehicleService.Current.LeaveCargo(clientId);
            }
            if (VehicleService.Exists && VehicleService.Current.SeatOf(clientId, out VehicleEntry car) >= 0)
            {
                VehicleService.Current.TryExit(car.net, clientId, true);
            }
            if (Exists)
            {
                Current.GetOff(clientId);
            }
            player.GetComponent<PlayerController>().ServerTeleport(position, yaw);
        }

        /// <summary>Puts somebody who gets off a boat beside it. Replaceable for the self-tests.</summary>
        public Action<ulong, Vector3> PutBeside = (clientId, position) =>
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            if (player != null)
            {
                player.GetComponent<PlayerController>().ServerTeleport(position, player.transform.eulerAngles.y);
            }
        };

        private ulong DefaultClientOf(long owner)
        {
            if (CharacterService.Exists)
            {
                foreach (CharacterEntry entry in CharacterService.Current.Entries)
                {
                    if (OwnerOf(entry.clientId) == owner)
                    {
                        return entry.clientId;
                    }
                }
            }
            return ulong.MaxValue;
        }

        public bool Online(long owner)
        {
            return ClientOf(owner) != ulong.MaxValue;
        }

        public void TellOwner(long owner, string text)
        {
            ulong client = ClientOf(owner);
            if (client != ulong.MaxValue)
            {
                Tell(client, text);
            }
        }

        public Citizen Of(long owner)
        {
            if (!citizens.TryGetValue(owner, out Citizen citizen))
            {
                citizen = new Citizen { id = owner };
                citizens.Add(owner, citizen);
            }
            return citizen;
        }

        /// <summary>Name and citizen number, also of somebody who is not here now. Never null.</summary>
        public LifePerson Person(long owner)
        {
            if (!people.TryGetValue(owner, out LifePerson person))
            {
                person = new LifePerson { id = owner, username = "player " + Math.Abs(owner) };
                people.Add(owner, person);
            }
            return person;
        }

        public IEnumerable<LifePerson> People => people.Values;

        /// <summary>By username, full name or citizen number. Null when nobody, or more than one, is called that.</summary>
        public LifePerson FindPerson(string text)
        {
            text = (text ?? string.Empty).Trim();
            LifePerson found = null;
            foreach (LifePerson person in people.Values)
            {
                if (string.Equals(person.username, text, StringComparison.OrdinalIgnoreCase) || person.citizen.Length > 0 && person.citizen == text)
                {
                    return person;
                }
                if (person.name.Length > 0 && string.Equals(person.name, text, StringComparison.OrdinalIgnoreCase))
                {
                    if (found != null)
                    {
                        return null;
                    }
                    found = person;
                }
            }
            return found;
        }

        /// <summary>Keeps the name and number of somebody who is playing up to date.</summary>
        public void Know(long owner, string username, string name, string citizen)
        {
            LifePerson person = Person(owner);
            person.username = username ?? string.Empty;
            person.name = name ?? string.Empty;
            person.citizen = citizen ?? string.Empty;
        }

        public string NameOf(long owner)
        {
            LifePerson person = Person(owner);
            return person.name.Length > 0 ? person.name : person.username;
        }

        // ---------------------------------------------------------------- storing

        public void Store(LifeChange change)
        {
            if (!change.Empty)
            {
                persistence?.Store(change);
            }
        }

        public void WriteCitizen(long owner, LifeChange change)
        {
            Citizen c = Of(owner);
            change.Write(LifeTables.Citizens, owner, Math.Round(c.hunger, 2), Math.Round(c.thirst, 2), Math.Floor(c.onlineSeconds), Items.PackOf(owner).Backpack, c.kitsMoved,
                c.foodDay, c.foodTaken, c.unprotected);
        }

        public void LogAdmin(string by, string action)
        {
            persistence?.LogAdmin(by, action);
            Log("Admin action by " + by + ": " + action);
        }

        public void Notify(long owner, LifeView view)
        {
            Changed?.Invoke(owner, view);
        }

        /// <summary>Takes money from somebody (bank first, else cash) as part of a change. Null when paid, else what to say.</summary>
        public string Pay(ulong clientId, long cents, bool cashFirst, string reason, LifeChange change)
        {
            if (cents <= 0)
            {
                return null;
            }
            string account = WalletOf(clientId);
            IWalletService wallet = Wallets.Service;
            MoneyKind first = cashFirst ? MoneyKind.Cash : MoneyKind.Bank;
            MoneyKind second = cashFirst ? MoneyKind.Bank : MoneyKind.Cash;
            if (cents >= config.crime.check_from_cents && DirtyCash.In(account, cents))
            {
                // Nobody takes that much in notes without looking at them.
                return wallet.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cents, reason, change.money.Add) ? null
                    : Fees.NotEnough(cents) + " Stolen notes are not taken here.";
            }
            bool paid = wallet.TryTransferBundled(account, first, WalletAccounts.External, MoneyKind.Bank, cents, reason, change.money.Add)
                || wallet.TryTransferBundled(account, second, WalletAccounts.External, MoneyKind.Bank, cents, reason, change.money.Add);
            return paid ? null : Fees.NotEnough(cents);
        }
    }
}
