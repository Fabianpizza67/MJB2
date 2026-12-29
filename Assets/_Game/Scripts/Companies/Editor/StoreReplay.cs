using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Companies.EditorTools
{
    /// <summary>
    /// What the database would have after all the stored changes of a test: the rows, and the balance of every account. Used to start "the next server"
    /// from it, and to see that what is stored is what was in memory.
    /// </summary>
    public sealed class StoreReplay
    {
        private readonly Dictionary<LifeTable, Dictionary<string, object[]>> rows = new Dictionary<LifeTable, Dictionary<string, object[]>>();
        public readonly Dictionary<string, long> money = new Dictionary<string, long>();
        public readonly LifeData data = new LifeData();
        public long low;

        /// <summary>One server, or several that ran after each other on the same store.</summary>
        public StoreReplay(params LifeRig[] servers)
        {
            LifeRig rig = servers[servers.Length - 1];
            for (int s = 0; s < servers.Length; s++)
            {
                for (int i = 0; i < servers[s].stored.Count; i++)
                {
                    Apply(servers[s].stored[i]);
                }
            }
            foreach (KeyValuePair<LifeTable, Dictionary<string, object[]>> table in rows)
            {
                foreach (object[] row in table.Value.Values)
                {
                    data.Add(table.Key, row);
                }
            }
            foreach (LifePerson person in rig.life.People)
            {
                data.people.Add(person);
            }
        }

        private void Apply(LifeChange change)
        {
            for (int i = 0; i < change.rows.Count; i++)
            {
                RowChange r = change.rows[i];
                if (!rows.TryGetValue(r.table, out Dictionary<string, object[]> table))
                {
                    rows.Add(r.table, table = new Dictionary<string, object[]>());
                }
                string key = string.Empty;
                for (int k = 0; k < r.table.keys; k++)
                {
                    key += r.values[k] + "|";
                }
                if (r.delete)
                {
                    table.Remove(key);
                    continue;
                }
                if (r.table.once && table.ContainsKey(key))
                {
                    SelfTests.Check(false, "stored once only: " + r.table.name + " " + key);
                }
                table[key] = r.values;
            }
            for (int i = 0; i < change.money.Count; i++)
            {
                MoneyMove m = change.money[i];
                Add(m.from, -m.amountCents);
                Add(m.to, m.amountCents);
            }
        }

        private void Add(string account, long cents)
        {
            money[account] = (money.TryGetValue(account, out long before) ? before : 0) + cents;
            if (account != WalletAccounts.External && account.StartsWith("shop:", StringComparison.Ordinal))
            {
                low = Math.Min(low, money[account]);
            }
        }

        public long Of(string account)
        {
            return money.TryGetValue(account, out long cents) ? cents : 0;
        }

        public int Count(LifeTable table)
        {
            return rows.TryGetValue(table, out Dictionary<string, object[]> list) ? list.Count : 0;
        }

        /// <summary>The same store as it was before a table existed.</summary>
        public LifeData Without(LifeTable gone)
        {
            LifeData less = new LifeData();
            less.people.AddRange(data.people);
            foreach (KeyValuePair<LifeTable, Dictionary<string, object[]>> table in rows)
            {
                foreach (object[] row in table.Value.Values)
                {
                    if (table.Key != gone)
                    {
                        less.Add(table.Key, row);
                    }
                }
            }
            return less;
        }

        public IEnumerable<LifeRow> Rows(LifeTable table)
        {
            return data.Rows(table);
        }
    }
}
