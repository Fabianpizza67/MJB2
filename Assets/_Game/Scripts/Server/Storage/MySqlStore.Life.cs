using System;
using System.Collections.Generic;
using System.Text;
using CityGame.Life;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>Items, hunger, jobs, fines and the rest of daily life: plain rows, see LifeTables.</summary>
    public sealed partial class MySqlStore
    {
        public LifeData LoadLife()
        {
            return Run(connection =>
            {
                LifeData data = new LifeData();
                using (MySqlCommand command = Command(connection, null,
                    "SELECT a.id, a.username, c.first_name, c.last_name, c.citizen_number, w.cash_cents, w.bank_cents FROM accounts a "
                    + "LEFT JOIN characters c ON c.account_id = a.id LEFT JOIN wallets w ON w.account_id = a.id"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        data.people.Add(new LifePerson
                        {
                            id = Convert.ToInt64(reader[0]), username = reader[1] as string ?? string.Empty,
                            name = ((reader[2] as string ?? string.Empty) + " " + (reader[3] as string ?? string.Empty)).Trim(), citizen = reader[4] as string ?? string.Empty,
                            cashCents = reader.IsDBNull(5) ? 0 : reader.GetInt64(5), bankCents = reader.IsDBNull(6) ? 0 : reader.GetInt64(6)
                        });
                    }
                }
                for (int t = 0; t < LifeTables.All.Length; t++)
                {
                    LifeTable table = LifeTables.All[t];
                    string sql = "SELECT " + string.Join(", ", table.columns) + " FROM " + table.name;
                    if (table.newest > 0)
                    {
                        sql += " ORDER BY " + (table == LifeTables.Pay ? "paid_at" : table.columns[0]) + " DESC LIMIT " + table.newest;
                    }
                    using (MySqlCommand command = Command(connection, null, sql))
                    using (MySqlDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            object[] values = new object[table.columns.Length];
                            reader.GetValues(values);
                            data.Add(table, values);
                        }
                    }
                }
                return data;
            });
        }

        public byte[] LoadPictureData(long id)
        {
            return Run(connection =>
            {
                using (MySqlCommand command = Command(connection, null, "SELECT data FROM picture_data WHERE picture_id = @0", id))
                {
                    return command.ExecuteScalar() as byte[];
                }
            });
        }

        private static void ApplyPicture(MySqlConnection connection, MySqlTransaction transaction, PictureDataJob job)
        {
            if (job.data == null)
            {
                Execute(connection, transaction, "DELETE FROM picture_data WHERE picture_id = @0", job.id);
            }
            else
            {
                Execute(connection, transaction, "INSERT INTO picture_data (picture_id, data) VALUES (@0, @1) ON DUPLICATE KEY UPDATE data = @1", job.id, job.data);
            }
        }

        private static void ApplyLife(MySqlConnection connection, MySqlTransaction transaction, LifeJob job)
        {
            for (int i = 0; i < job.change.rows.Count; i++)
            {
                RowChange row = job.change.rows[i];
                Execute(connection, transaction, LifeSql(row), row.values);
            }
            for (int i = 0; i < job.money.Count; i++)
            {
                ApplyJob(connection, transaction, job.money[i]);
            }
        }

        /// <summary>The statement for one row. Only names from LifeTables are put in the text; all values are parameters.</summary>
        public static string LifeSql(RowChange row)
        {
            LifeTable table = row.table;
            StringBuilder sql = new StringBuilder();
            if (row.delete)
            {
                sql.Append("DELETE FROM ").Append(table.name).Append(" WHERE ");
                for (int i = 0; i < table.keys; i++)
                {
                    sql.Append(i > 0 ? " AND " : string.Empty).Append(table.columns[i]).Append(" = @").Append(i);
                }
                return sql.ToString();
            }
            sql.Append("INSERT INTO ").Append(table.name).Append(" (").Append(string.Join(", ", table.columns)).Append(") VALUES (");
            for (int i = 0; i < table.columns.Length; i++)
            {
                sql.Append(i > 0 ? ", @" : "@").Append(i);
            }
            sql.Append(')');
            if (!table.once)
            {
                sql.Append(" ON DUPLICATE KEY UPDATE ");
                if (table.keys == table.columns.Length)
                {
                    // Only a key, like boat_keys: there is nothing to change, but the statement may not end here.
                    sql.Append(table.columns[0]).Append(" = @0");
                }
                for (int i = table.keys; i < table.columns.Length; i++)
                {
                    sql.Append(i > table.keys ? ", " : string.Empty).Append(table.columns[i]).Append(" = @").Append(i);
                }
            }
            return sql.ToString();
        }
    }
}
