using System;
using System.Collections.Generic;
using System.Text;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>
    /// Self-test helpers for scratch databases (the migration test). They refuse anything that is not a database on this
    /// computer whose name ends with "_test", so they can never touch a real database.
    /// </summary>
    public static class DatabaseTools
    {
        public const string TestSuffix = "_test";

        private static string Connection(ServerConfig config, string database)
        {
            Guard(config, database);
            return new MySqlConnectionStringBuilder
            {
                Server = config.db_host, Port = (uint)config.db_port, UserID = config.db_user, Password = config.db_password, Database = database ?? string.Empty,
                SslMode = MySqlSslMode.None, ConnectionTimeout = 5, DefaultCommandTimeout = 30, DateTimeKind = MySqlDateTimeKind.Utc, Pooling = false
            }.ConnectionString;
        }

        private static void Guard(ServerConfig config, string database)
        {
            bool local = config.db_host == "127.0.0.1" || config.db_host == "localhost" || config.db_host == "::1";
            if (!local || (database != null && !database.EndsWith(TestSuffix, StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("Scratch databases must be on this computer and end with " + TestSuffix + ".");
            }
            for (int i = 0; database != null && i < database.Length; i++)
            {
                char c = database[i];
                if (!(char.IsLetterOrDigit(c) || c == '_'))
                {
                    throw new InvalidOperationException("Scratch database names may only contain letters, digits and _.");
                }
            }
        }

        /// <summary>Drops (if there) and creates an empty database.</summary>
        public static void Recreate(ServerConfig config, string database)
        {
            using (MySqlConnection connection = new MySqlConnection(Connection(config, null)))
            {
                Guard(config, database);
                connection.Open();
                Run(connection, "DROP DATABASE IF EXISTS `" + database + "`");
                Run(connection, "CREATE DATABASE `" + database + "` CHARACTER SET utf8mb4");
            }
        }

        public static void Drop(ServerConfig config, string database)
        {
            using (MySqlConnection connection = new MySqlConnection(Connection(config, null)))
            {
                Guard(config, database);
                connection.Open();
                Run(connection, "DROP DATABASE IF EXISTS `" + database + "`");
            }
        }

        /// <summary>Runs statements (separated by semicolons at line ends) in the given database.</summary>
        public static void Execute(ServerConfig config, string database, string script)
        {
            using (MySqlConnection connection = new MySqlConnection(Connection(config, database)))
            {
                connection.Open();
                List<string> statements = Migrations.Split(script);
                for (int i = 0; i < statements.Count; i++)
                {
                    Run(connection, statements[i]);
                }
            }
        }

        /// <summary>Every row of a query as one line, the columns separated by |.</summary>
        public static List<string> Rows(ServerConfig config, string database, string query)
        {
            List<string> rows = new List<string>();
            using (MySqlConnection connection = new MySqlConnection(Connection(config, database)))
            {
                connection.Open();
                using (MySqlCommand command = new MySqlCommand(query, connection))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        StringBuilder line = new StringBuilder();
                        for (int c = 0; c < reader.FieldCount; c++)
                        {
                            if (c > 0)
                            {
                                line.Append('|');
                            }
                            object value = reader.GetValue(c);
                            line.Append(value is DBNull ? "NULL" : value is byte[] bytes ? Convert.ToBase64String(bytes) : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
                        }
                        rows.Add(line.ToString());
                    }
                }
            }
            return rows;
        }

        private static void Run(MySqlConnection connection, string sql)
        {
            using (MySqlCommand command = new MySqlCommand(sql, connection))
            {
                command.ExecuteNonQuery();
            }
        }
    }
}
