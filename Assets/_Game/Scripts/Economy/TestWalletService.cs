using System;
using System.Collections.Generic;

namespace CityGame.Economy
{
    /// <summary>
    /// Test wallet: everything lives in server memory and is gone when the server stops.
    /// Amounts are capped far above anything a test can reach, so a balance can never overflow.
    /// </summary>
    public class TestWalletService : IWalletService
    {
        public const long MaxBalanceCents = 1000000000000L;

        private class Balance
        {
            public long cash;
            public long bank;
        }

        private readonly Dictionary<string, Balance> accounts = new Dictionary<string, Balance>();

        public event Action<string> Changed;
        public event Action<MoneyMove> Moved;

        public bool Open(string account, long cashCents, long bankCents)
        {
            if (string.IsNullOrEmpty(account) || account == Wallets.External || accounts.ContainsKey(account))
            {
                return false;
            }
            accounts.Add(account, new Balance { cash = Math.Max(0, cashCents), bank = Math.Max(0, bankCents) });
            Changed?.Invoke(account);
            return true;
        }

        public long GetCash(string account)
        {
            return account != null && accounts.TryGetValue(account, out Balance balance) ? balance.cash : 0;
        }

        public long GetBank(string account)
        {
            return account != null && accounts.TryGetValue(account, out Balance balance) ? balance.bank : 0;
        }

        public bool TryTransfer(string from, MoneyKind fromKind, string to, MoneyKind toKind, long amountCents, string reason)
        {
            if (amountCents <= 0 || amountCents > MaxBalanceCents || from == null || to == null)
            {
                return false;
            }
            if (from == to && fromKind == toKind)
            {
                return false;
            }

            bool fromExternal = from == Wallets.External;
            bool toExternal = to == Wallets.External;
            Balance source = null;
            Balance target = null;
            if (!fromExternal && !accounts.TryGetValue(from, out source))
            {
                return false;
            }
            if (!toExternal && !accounts.TryGetValue(to, out target))
            {
                return false;
            }
            if (source != null && Get(source, fromKind) < amountCents)
            {
                return false;
            }
            if (target != null && Get(target, toKind) > MaxBalanceCents - amountCents)
            {
                return false;
            }

            if (source != null)
            {
                Set(source, fromKind, Get(source, fromKind) - amountCents);
            }
            if (target != null)
            {
                Set(target, toKind, Get(target, toKind) + amountCents);
            }
            if (!fromExternal)
            {
                Changed?.Invoke(from);
            }
            if (!toExternal && to != from)
            {
                Changed?.Invoke(to);
            }
            Moved?.Invoke(new MoneyMove { from = from, fromKind = fromKind, to = to, toKind = toKind, amountCents = amountCents, reason = reason ?? string.Empty });
            return true;
        }

        public bool AddCash(string account, long amountCents, string reason)
        {
            return TryTransfer(Wallets.External, MoneyKind.Cash, account, MoneyKind.Cash, amountCents, reason);
        }

        /// <summary>Nothing is stored in host mode, so the bundle only receives the move.</summary>
        public bool TryTransferBundled(string from, MoneyKind fromKind, string to, MoneyKind toKind, long amountCents, string reason, Action<MoneyMove> bundle)
        {
            if (!TryTransfer(from, fromKind, to, toKind, amountCents, reason))
            {
                return false;
            }
            bundle?.Invoke(new MoneyMove { from = from, fromKind = fromKind, to = to, toKind = toKind, amountCents = amountCents, reason = reason ?? string.Empty });
            return true;
        }

        private static long Get(Balance balance, MoneyKind kind)
        {
            return kind == MoneyKind.Cash ? balance.cash : balance.bank;
        }

        private static void Set(Balance balance, MoneyKind kind, long value)
        {
            if (kind == MoneyKind.Cash)
            {
                balance.cash = value;
            }
            else
            {
                balance.bank = value;
            }
        }
    }
}
