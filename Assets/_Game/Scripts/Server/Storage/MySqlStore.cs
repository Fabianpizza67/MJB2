using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>
    /// The MariaDB store: connection handling and migrations. Accounts and loading are in MySqlStore.Accounts.cs,
    /// saving in MySqlStore.Writes.cs, bans and logs in MySqlStore.Admin.cs.
    /// Every value goes in as a parameter, never as SQL text.
    /// </summary>
    public sealed partial class MySqlStore : IGameStore
    {
        private const int MaxPoolSize = 6;
        private const int DuplicateKey = 1062;

        private readonly string connectionString;
        private readonly string migrationsFolder;
        private readonly string database;

        public MySqlStore(ServerConfig config, string migrationsFolder)
        {
            this.migrationsFolder = migrationsFolder;
            database = config.db_name;
            bool local = config.db_host == "127.0.0.1" || config.db_host == "localhost" || config.db_host == "::1";
            connectionString = new MySqlConnectionStringBuilder
            {
                Server = config.db_host,
                Port = (uint)config.db_port,
                Database = config.db_name,
                UserID = config.db_user,
                Password = config.db_password,
                // The database lives on the same machine; anywhere else the connection must be encrypted.
                SslMode = local ? MySqlSslMode.None : MySqlSslMode.Required,
                Pooling = true,
                MinimumPoolSize = 1,
                MaximumPoolSize = MaxPoolSize,
                ConnectionTimeout = 5,
                DefaultCommandTimeout = 15,
                DateTimeKind = MySqlDateTimeKind.Utc,
                UseAffectedRows = false
            }.ConnectionString;
        }

        public string Description => "MariaDB database \"" + database + "\"";

        /// <summary>Runs work on a pooled connection and turns connection trouble into StoreUnavailableException.</summary>
        private T Run<T>(Func<MySqlConnection, T> work)
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    return work(connection);
                }
            }
            catch (MySqlException e) when (IsConnectionTrouble(e))
            {
                throw new StoreUnavailableException("The database is not reachable.", e);
            }
            catch (Exception e) when (e is IOException || e is SocketException || e is TimeoutException || e is ObjectDisposedException)
            {
                throw new StoreUnavailableException("The database connection broke.", e);
            }
        }

        private static bool IsConnectionTrouble(MySqlException e)
        {
            if (e.IsTransient || e.InnerException is IOException || e.InnerException is SocketException)
            {
                return true;
            }
            switch (e.ErrorCode)
            {
                case MySqlErrorCode.UnableToConnectToHost:
                case MySqlErrorCode.ConnectionCountError:
                case MySqlErrorCode.ServerShutdown:
                case MySqlErrorCode.CommandTimeoutExpired:
                case MySqlErrorCode.QueryInterrupted:
                case MySqlErrorCode.LockDeadlock:
                case MySqlErrorCode.LockWaitTimeout:
                case MySqlErrorCode.DiskFull:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Parameters are @0, @1, ... in the order given.</summary>
        private static MySqlCommand Command(MySqlConnection connection, MySqlTransaction transaction, string sql, params object[] values)
        {
            MySqlCommand command = new MySqlCommand(sql, connection, transaction);
            for (int i = 0; i < values.Length; i++)
            {
                command.Parameters.AddWithValue("@" + i, values[i] ?? DBNull.Value);
            }
            return command;
        }

        private static int Execute(MySqlConnection connection, MySqlTransaction transaction, string sql, params object[] values)
        {
            using (MySqlCommand command = Command(connection, transaction, sql, values))
            {
                return command.ExecuteNonQuery();
            }
        }

        private static DateTime? ReadTime(MySqlDataReader reader, string column)
        {
            int index = reader.GetOrdinal(column);
            return reader.IsDBNull(index) ? (DateTime?)null : reader.GetDateTime(index);
        }

        public void Ping()
        {
            Run(connection => Execute(connection, null, "DO 1"));
        }

        public void Prepare()
        {
            List<Migration> migrations = Migrations.Read(migrationsFolder);
            Run(connection =>
            {
                Execute(connection, null, "CREATE TABLE IF NOT EXISTS schema_migrations (number INT NOT NULL PRIMARY KEY, "
                    + "name VARCHAR(100) NOT NULL, applied_at DATETIME NOT NULL) ENGINE=InnoDB");
                for (int i = 0; i < migrations.Count; i++)
                {
                    ApplyMigration(connection, migrations[i]);
                }
                return 0;
            });
        }

        private static void ApplyMigration(MySqlConnection connection, Migration migration)
        {
            using (MySqlCommand check = Command(connection, null, "SELECT COUNT(*) FROM schema_migrations WHERE number = @0", migration.number))
            {
                if (Convert.ToInt64(check.ExecuteScalar()) > 0)
                {
                    return;
                }
            }
            // MariaDB commits CREATE/ALTER TABLE by itself, so scripts use IF NOT EXISTS: a half applied one can run again.
            using (MySqlTransaction transaction = connection.BeginTransaction())
            {
                for (int i = 0; i < migration.statements.Count; i++)
                {
                    Execute(connection, transaction, migration.statements[i]);
                }
                Execute(connection, transaction, "INSERT INTO schema_migrations (number, name, applied_at) VALUES (@0, @1, UTC_TIMESTAMP())",
                    migration.number, migration.name);
                transaction.Commit();
            }
            ServerLog.Info("Database updated: " + migration.name + ".");
        }
    }
}
