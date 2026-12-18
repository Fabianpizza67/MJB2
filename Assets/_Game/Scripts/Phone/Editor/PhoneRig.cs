using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Network.Server;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Phones.EditorTools
{
    /// <summary>
    /// A phone service on a real store with a clock and places the test controls, and a record of everything sent to each phone.
    /// <see cref="Restart"/> is a server restart: everything is read from the store again.
    /// </summary>
    public sealed class PhoneRig : IDisposable
    {
        public readonly IGameStore store;
        public readonly Func<IGameStore> reopen;
        public readonly WriteQueue queue;
        public readonly DbWalletService wallet;
        public readonly Dictionary<ulong, Vector3> where = new Dictionary<ulong, Vector3>();
        public readonly List<KeyValuePair<ulong, object>> sent = new List<KeyValuePair<ulong, object>>();
        public PhoneService service;
        public DateTime now = new DateTime(2030, 1, 2, 12, 0, 0, DateTimeKind.Utc);
        private ulong nextClient = 1;

        public PhoneRig(IGameStore store, Func<IGameStore> reopen)
        {
            this.store = store;
            this.reopen = reopen;
            queue = new WriteQueue(store);
            wallet = new DbWalletService(queue);
            Open();
        }

        private void Open()
        {
            service = new PhoneService(new PhoneSaver(queue), reopen().LoadPhoneDirectory(), 7)
            {
                UtcNow = () => now, HashInline = true, CharacterName = id => "Person " + id,
                Locate = id => where.TryGetValue(id, out Vector3 p) ? p : (Vector3?)null,
                CarsOf = entry => new PhoneCarsView { cars = new PhoneCarView[0], untracked = 1 }
            };
            service.Send = (client, section, view) => sent.Add(new KeyValuePair<ulong, object>(client, view));
            service.Listen(wallet);
        }

        public void Restart(params PhoneEntry[] leaving)
        {
            for (int i = 0; i < leaving.Length; i++)
            {
                service.Forget(leaving[i].clientId);
            }
            service.Listen(null);
            Store();
            sent.Clear();
            Open();
        }

        public void Store()
        {
            queue.Publish();
            if (!queue.WaitUntilStored(10000))
            {
                throw new TimeoutException("the store did not take the changes");
            }
        }

        public long Account(string name)
        {
            store.CreateAccount(new NewAccount
            {
                username = name, email = "a@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 600000, rulesVersion = 1
            }, out long id);
            return id;
        }

        /// <summary>Like a login: load from the store and hand the phone to the service. Opens the phone too, unless told not to.</summary>
        public PhoneEntry Login(long account, string name, bool open = true)
        {
            Store();
            IGameStore fresh = reopen();
            StoredPlayer player = fresh.LoadPlayer(account);
            string key = WalletAccounts.ForAccount(account);
            wallet.Load(key, player.cashCents, player.bankCents);
            PhoneEntry entry = service.Admit(nextClient++, account, name, key, fresh.LoadPhone(account));
            if (open)
            {
                service.Request(entry.clientId, PhoneOp.Open, new PhoneRequest());
            }
            return entry;
        }

        public PhoneResultView Ask(PhoneEntry entry, PhoneOp op, string number = "", string text = "", long id = 0, long id2 = 0, bool on = false, string text2 = "",
            string[] numbers = null)
        {
            sent.Clear();
            service.Request(entry.clientId, op, new PhoneRequest { number = number, text = text, id = id, id2 = id2, on = on, text2 = text2, numbers = numbers ?? new string[0] });
            return Last<PhoneResultView>(entry);
        }

        /// <summary>The newest view of a kind that was sent to a phone since the last request, or null.</summary>
        public T Last<T>(PhoneEntry entry) where T : class
        {
            for (int i = sent.Count - 1; i >= 0; i--)
            {
                if (sent[i].Key == entry.clientId && sent[i].Value is T view)
                {
                    return view;
                }
            }
            return null;
        }

        public bool Heard(PhoneEntry entry)
        {
            return sent.Exists(s => s.Key == entry.clientId);
        }

        public void Dispose()
        {
            service.Listen(null);
            queue.Dispose();
        }
    }
}
