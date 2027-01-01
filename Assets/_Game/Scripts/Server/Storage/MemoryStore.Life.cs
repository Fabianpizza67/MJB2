using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;

namespace CityGame.Server
{
    /// <summary>The rows of daily life in memory, with the same keys as the tables.</summary>
    public sealed partial class MemoryStore
    {
        private readonly Dictionary<LifeTable, Dictionary<string, object[]>> life = new Dictionary<LifeTable, Dictionary<string, object[]>>();

        /// <summary>Self-tests: the next daily life change fails after its rows, like a database that breaks halfway.</summary>
        public bool BreakNextLife { get; set; }

        public LifeData LoadLife()
        {
            Ping();
            lock (gate)
            {
                LifeData data = new LifeData();
                foreach (KeyValuePair<long, Account> pair in byId)
                {
                    StoredPlayer player = pair.Value.player;
                    data.people.Add(new LifePerson
                    {
                        id = pair.Key, username = pair.Value.record.username, name = player.character.finished ? player.character.FullName : string.Empty,
                        citizen = player.character.citizenNumber ?? string.Empty, cashCents = player.cashCents, bankCents = player.bankCents
                    });
                }
                foreach (KeyValuePair<LifeTable, Dictionary<string, object[]>> table in life)
                {
                    foreach (object[] row in table.Value.Values)
                    {
                        data.Add(table.Key, (object[])row.Clone());
                    }
                }
                return data;
            }
        }

        private readonly Dictionary<long, byte[]> pictures = new Dictionary<long, byte[]>();

        public byte[] LoadPictureData(long id)
        {
            Ping();
            lock (gate)
            {
                return pictures.TryGetValue(id, out byte[] data) ? data : null;
            }
        }

        private void KeepPicture(PictureDataJob job)
        {
            if (job.data == null)
            {
                pictures.Remove(job.id);
            }
            else
            {
                pictures[job.id] = job.data;
            }
        }

        private static string KeyOf(RowChange row)
        {
            string key = string.Empty;
            for (int i = 0; i < row.table.keys; i++)
            {
                key += Convert.ToString(row.values[i], CultureInfo.InvariantCulture) + "|";
            }
            return key;
        }

        private Action ApplyLife(LifeJob job)
        {
            List<Action> undo = new List<Action>();
            Action all = () =>
            {
                for (int i = undo.Count - 1; i >= 0; i--)
                {
                    undo[i]();
                }
            };
            try
            {
                for (int i = 0; i < job.change.rows.Count; i++)
                {
                    RowChange row = job.change.rows[i];
                    if (!life.TryGetValue(row.table, out Dictionary<string, object[]> table))
                    {
                        table = new Dictionary<string, object[]>();
                        life.Add(row.table, table);
                    }
                    string key = KeyOf(row);
                    bool had = table.TryGetValue(key, out object[] before);
                    if (had && row.table.once && !row.delete)
                    {
                        throw new InvalidOperationException("There is already a row " + key + " in " + row.table.name + ".");
                    }
                    if (row.delete)
                    {
                        table.Remove(key);
                    }
                    else
                    {
                        table[key] = (object[])row.values.Clone();
                    }
                    undo.Add(() =>
                    {
                        if (had)
                        {
                            table[key] = before;
                        }
                        else
                        {
                            table.Remove(key);
                        }
                    });
                }
                if (BreakNextLife)
                {
                    BreakNextLife = false;
                    throw new InvalidOperationException("Broken on purpose.");
                }
                for (int i = 0; i < job.money.Count; i++)
                {
                    MoneyJob money = job.money[i];
                    ApplyJob(money);
                    undo.Add(() => UndoMoney(money));
                }
            }
            catch (Exception)
            {
                all();
                throw;
            }
            return all;
        }
    }
}
