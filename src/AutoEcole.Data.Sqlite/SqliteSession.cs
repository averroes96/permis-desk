using System.Data;
using Microsoft.Data.Sqlite;

namespace AutoEcole.Data.Sqlite
{
    public static class SqliteSession
    {
        public static string ConnectionString(string databaseFile)
        {
            return new SqliteConnectionStringBuilder
            {
                DataSource = databaseFile,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            }.ToString();
        }

        public static SqliteConnection Open(string databaseFile)
        {
            var connection = new SqliteConnection(ConnectionString(databaseFile));
            connection.Open();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
PRAGMA foreign_keys = ON;
PRAGMA journal_mode = WAL;
PRAGMA busy_timeout = 5000;
PRAGMA synchronous = NORMAL;";
                command.ExecuteNonQuery();
            }

            return connection;
        }

        public static long ForeignKeysEnabled(IDbConnection connection)
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "PRAGMA foreign_keys;";
                return (long)command.ExecuteScalar();
            }
        }
    }
}
