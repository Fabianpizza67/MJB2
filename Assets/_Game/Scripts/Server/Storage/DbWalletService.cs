using System;
using System.Collections.Generic;
using CityGame.Economy;

namespace CityGame.Server
{
    /// <summary>
    /// The dedicated server's wallet. This server is the only writer, so balances are decided here in memory under
    /// one lock (never negative, no double spending) and every move is queued at once for the database, where it is
    /// one transaction that checks the balance again and writes the money log.
    /// </summary>
    public sealed class DbWalletService : IWalletService
    {
        private sealed class Balance
        {
            public long cash;
            public long bank;
        }

        private readonly object gate = new object();
        private readonly Dictionary<string, Balance> accounts = new Dictionary<string, Balance>();
        private readonly WriteQueue queue;

        public event Action<string> Changed;
        public event Action<MoneyMove> Moved;

        public DbWalletService(WriteQueue queue)
        {
            this.queue = queue;
        }

        public bool IsLoaded(string account)
        {
            lock (gate)
            {
                return accounts.ContainsKey(account);
            }
        }

        /// <summary>Takes over stored balances. Ignored when already known: the numbers in memory are newer.</summary>
        public void Load(string account, long cashCents, long bankCents)
        {
            lock (gate)
            {
                if (!accounts.ContainsKey(account))
                {
                    accounts.Add(account, new Balance { cash = cashCents, bank = bankCents });
                }
            }
        }

        /// <summary>
        /// Opens a shop that was never saved (always empty). Players get their wallet when they register, so
        /// an unknown player account is refused instead of getting new money.
        /// </summary>
        public bool Open(string account, long cashCents, long bankCents)
        {
            if (!WalletAccounts.TryGetShopId(account, out string shopId))
            {
                return false;
            }
            lock (gate)
            {
                if (accounts.ContainsKey(account))
                {
                    return false;
                }
                accounts.Add(account, new Balance());
                queue.Add(new ShopCreateJob { shopId = shopId });
            }
            Changed?.Invoke(account);
            return true;
        }

        public long GetCash(string account)
        {
            lock (gate)
            {
                return account != null && accounts.TryGetValue(account, out Balance balance) ? balance.cash : 0;
            }
        }

        public long GetBank(string account)
        {
            lock (gate)
            {
                return account != null && accounts.TryGetValue(account, out Balance balance) ? balance.bank : 0;
            }
        }

        public bool TryTransfer(string from, MoneyKind fromKind, string to, MoneyKind toKind, long amountCents, string reason)
        {
            return Transfer(from, fromKind, to, toKind, amountCents, reason, null);
        }

        public bool TryTransferBundled(string from, MoneyKind fromKind, string to, MoneyKind toKind, long amountCents, string reason, Action<MoneyMove> bundle)
        {
            return bundle != null && Transfer(from, fromKind, to, toKind, amountCents, reason, bundle);
        }

        /// <summary>The move in memory, then queued on its own (bundle null) or handed to the bundle to be stored with another change.</summary>
        private bool Transfer(string from, MoneyKind fromKind, string to, MoneyKind toKind, long amountCents, string reason, Action<MoneyMove> bundle)
        {
            if (amountCents <= 0 || amountCents > WalletAccounts.MaxBalanceCents || from == null || to == null
                || (from == to && fromKind == toKind) || !KindFits(from, fromKind) || !KindFits(to, toKind))
            {
                return false;
            }
            bool fromExternal = from == WalletAccounts.External;
            bool toExternal = to == WalletAccounts.External;
            if (fromExternal && toExternal)
            {
                return false;
            }
            lock (gate)
            {
                Balance source = null;
                Balance target = null;
                if ((!fromExternal && !accounts.TryGetValue(from, out source)) || (!toExternal && !accounts.TryGetValue(to, out target)))
                {
                    return false;
                }
                if (source != null && Get(source, fromKind) < amountCents)
                {
                    return false;
                }
                if (target != null && Get(target, toKind) > WalletAccounts.MaxBalanceCents - amountCents)
                {
                    return false;
                }
                if (source != null)
                {
                    Add(source, fromKind, -amountCents);
                }
                if (target != null)
                {
                    Add(target, toKind, amountCents);
                }
                if (bundle == null)
                {
                    queue.Add(new MoneyJob { from = from, fromKind = fromKind, to = to, toKind = toKind, amountCents = amountCents, reason = reason ?? string.Empty });
                }
            }
            MoneyMove done = new MoneyMove { from = from, fromKind = fromKind, to = to, toKind = toKind, amountCents = amountCents, reason = reason ?? string.Empty };
            bundle?.Invoke(done);
            if (!fromExternal)
            {
                Changed?.Invoke(from);
            }
            if (!toExternal && to != from)
            {
                Changed?.Invoke(to);
            }
            Moved?.Invoke(done);
            return true;
        }

        public bool AddCash(string account, long amountCents, string reason)
        {
            return TryTransfer(WalletAccounts.External, MoneyKind.Cash, account, MoneyKind.Cash, amountCents, reason);
        }

        /// <summary>Shops only have an account, no cash drawer.</summary>
        private static bool KindFits(string account, MoneyKind kind)
        {
            return kind == MoneyKind.Bank || (kind == MoneyKind.Cash && !WalletAccounts.TryGetShopId(account, out _));
        }

        private static long Get(Balance balance, MoneyKind kind)
        {
            return kind == MoneyKind.Cash ? balance.cash : balance.bank;
        }

        private static void Add(Balance balance, MoneyKind kind, long amount)
        {
            if (kind == MoneyKind.Cash)
            {
                balance.cash += amount;
            }
            else
            {
                balance.bank += amount;
            }
        }
    }
}
