#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>
    /// givemoney and takemoney, and the same from the F10 panel: reading the line, finding the character (also one that is not playing now) and moving the money through the normal
    /// wallet. The wallet decides in one step, so a balance can never go below zero, and stores the move with its bank history row.
    /// </summary>
    public static class AdminMoney
    {
        /// <summary>How these moves are called in the money log and the bank app.</summary>
        public const string Label = "Admin";
        public const string PlayerText = "Admin adjusted your balance";

        /// <summary>One command line, checked.</summary>
        public sealed class Order
        {
            public bool give;
            public string name;
            public long cents;
            public MoneyKind kind = MoneyKind.Bank;
        }

        public static string Usage(bool give)
        {
            return "Use: " + (give ? "givemoney" : "takemoney") + " <character name> <euros> [cash]   (for example 12.50)";
        }

        /// <summary>Reads "Jan Smit 12.50 cash". Null with a reason when the line is not right.</summary>
        public static Order Read(bool give, List<string> args, long maxEuros, out string problem)
        {
            Order order = new Order { give = give };
            int count = args.Count;
            if (count > 0 && string.Equals(args[count - 1], "cash", StringComparison.OrdinalIgnoreCase))
            {
                order.kind = MoneyKind.Cash;
                count--;
            }
            else if (count > 0 && string.Equals(args[count - 1], "bank", StringComparison.OrdinalIgnoreCase))
            {
                count--;
            }
            if (count < 2)
            {
                problem = Usage(give);
                return null;
            }
            string amount = args[count - 1];
            order.name = string.Join(" ", args.GetRange(0, count - 1));
            if (amount.StartsWith("-", StringComparison.Ordinal))
            {
                problem = "The amount must be more than zero.";
                return null;
            }
            if (!Money.TryParseEuros(amount, long.MaxValue / 1000, out order.cents))
            {
                problem = "\"" + amount + "\" is not an amount in euros. " + Usage(give);
                return null;
            }
            if (order.cents <= 0)
            {
                problem = "The amount must be more than zero.";
                return null;
            }
            if (order.cents > maxEuros * 100)
            {
                problem = "At most " + Money.Format(maxEuros * 100) + " per command (admin_money_max_euros in server.config.json).";
                return null;
            }
            problem = null;
            return order;
        }

        /// <summary>The fields of the F10 panel: a name, "give bank", "give cash", "take bank" or "take cash", and the amount.</summary>
        public static Order ReadPanel(string name, string what, string amount, long maxEuros, out string problem)
        {
            string[] words = what.Split(' ');
            if (words.Length != 2 || (words[0] != "give" && words[0] != "take") || (words[1] != "bank" && words[1] != "cash"))
            {
                problem = "Choose give or take, and bank or cash.";
                return null;
            }
            List<string> args = new List<string>(name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            amount = amount.Replace(" ", string.Empty);
            if (args.Count == 0 || amount.Length == 0)
            {
                problem = "Fill in a player and an amount.";
                return null;
            }
            args.Add(amount);
            args.Add(words[1]);
            return Read(words[0] == "give", args, maxEuros, out problem);
        }

        /// <summary>What the panel asks before it does anything.</summary>
        public static string Question(Order order, CharacterInfo who)
        {
            return (order.give ? "Give " : "Take ") + Money.Format(order.cents) + (order.kind == MoneyKind.Cash ? " in cash " : " in the bank ")
                + (order.give ? "to " : "from ") + who.character.FullName + " (" + who.username + ")?";
        }

        /// <summary>The one finished character that is meant. Null with the reason when there is none or more than one.</summary>
        public static CharacterInfo Find(Order order, List<CharacterInfo> stored, IEnumerable<CharacterEntry> online, out string problem)
        {
            List<CharacterInfo> found = Match(order.name, stored, online);
            problem = CheckOne(order.name, found);
            return problem == null ? found[0] : null;
        }

        /// <summary>
        /// The whole command on the game thread, so nothing can happen in between. <paramref name="stored"/> is what the store knows about the name
        /// and <paramref name="online"/> who is playing. Gives the answer for the console; <paramref name="who"/> is null when nothing changed.
        /// </summary>
        public static string Run(Order order, List<CharacterInfo> stored, IEnumerable<CharacterEntry> online, DbWalletService wallet, Action<string> log, out CharacterInfo who)
        {
            who = null;
            CharacterInfo one = Find(order, stored, online, out string problem);
            if (one == null)
            {
                return problem;
            }
            string account = WalletAccounts.ForAccount(one.accountId);
            if (!wallet.IsLoaded(account))
            {
                if (!stored.Contains(one))
                {
                    return one.username + " is just coming in. Try again in a moment.";
                }
                // Money of somebody who was not here since the server started cannot have changed, so the stored numbers are right.
                wallet.Load(account, one.cashCents, one.bankCents);
            }
            string name = one.character.FullName;
            problem = Move(wallet, account, name, order, out long before, out long after);
            if (problem != null)
            {
                return problem;
            }
            who = one;
            log(LogLine(order, one, before, after));
            return name + " (" + one.username + ") " + (order.give ? "got " : "lost ") + Money.Format(order.cents)
                + (order.kind == MoneyKind.Cash ? " in cash: " : " in the bank: ") + Money.Format(before) + " -> " + Money.Format(after) + ".";
        }

        /// <summary>
        /// Everybody with this character name, or the one account with this username. Who is online can have a newer name than the store, so for
        /// them only <paramref name="online"/> counts.
        /// </summary>
        private static List<CharacterInfo> Match(string name, List<CharacterInfo> stored, IEnumerable<CharacterEntry> online)
        {
            List<CharacterInfo> found = new List<CharacterInfo>();
            HashSet<long> playing = new HashSet<long>();
            foreach (CharacterEntry entry in online)
            {
                playing.Add(entry.accountId);
                if (CharacterInfo.IsCalled(entry.username, entry.record, name))
                {
                    found.Add(new CharacterInfo { accountId = entry.accountId, username = entry.username, character = entry.record });
                }
            }
            for (int i = 0; i < stored.Count; i++)
            {
                if (!playing.Contains(stored[i].accountId))
                {
                    found.Add(stored[i]);
                }
            }
            return found;
        }

        /// <summary>Null when it is exactly one finished character, otherwise the reason.</summary>
        private static string CheckOne(string name, List<CharacterInfo> found)
        {
            if (found.Count == 0)
            {
                return "There is no character called " + name + ".";
            }
            if (found.Count > 1)
            {
                List<string> names = new List<string>();
                for (int i = 0; i < found.Count; i++)
                {
                    names.Add(found[i].username);
                }
                return found.Count + " characters are called " + name + ". Use the username instead: " + string.Join(", ", names) + ".";
            }
            return found[0].character.finished ? null : found[0].username + " has no character yet.";
        }

        /// <summary>Moves the money between the character and the world outside the economy. Null when it worked, otherwise the reason.</summary>
        public static string Move(IWalletService wallet, string account, string who, Order order, out long before, out long after)
        {
            before = Balance(wallet, account, order.kind);
            after = before;
            string place = order.kind == MoneyKind.Cash ? " in cash" : " in the bank";
            bool moved = order.give
                ? wallet.TryTransfer(WalletAccounts.External, order.kind, account, order.kind, order.cents, Label)
                : wallet.TryTransfer(account, order.kind, WalletAccounts.External, order.kind, order.cents, Label);
            if (!moved)
            {
                return !order.give && before < order.cents
                    ? who + " has only " + Money.Format(before) + place + ". A balance cannot go below zero, so nothing was taken."
                    : "The wallet refused this, nothing was changed (" + who + " has " + Money.Format(before) + place + ").";
            }
            after = Balance(wallet, account, order.kind);
            return null;
        }

        private static long Balance(IWalletService wallet, string account, MoneyKind kind)
        {
            return kind == MoneyKind.Cash ? wallet.GetCash(account) : wallet.GetBank(account);
        }

        /// <summary>The line for the admin log, with plain numbers so it can be searched.</summary>
        private static string LogLine(Order order, CharacterInfo who, long before, long after)
        {
            return (order.give ? "givemoney " : "takemoney ") + who.character.FullName + " (" + who.username + ") " + Plain(order.cents)
                + (order.kind == MoneyKind.Cash ? " cash" : " bank") + ", before " + Plain(before) + ", after " + Plain(after);
        }

        private static string Plain(long cents)
        {
            return (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
#endif
