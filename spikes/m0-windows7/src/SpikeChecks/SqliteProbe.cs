using System;
using System.IO;
using Microsoft.Data.Sqlite;

namespace AutoEcole.Spike.M0
{
    public static class SqliteProbe
    {
        public const string SampleText = "Amine بن علي";

        public static CheckResult Run(string databasePath)
        {
            try
            {
                var directory = Path.GetDirectoryName(databasePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                if (File.Exists(databasePath))
                {
                    File.Delete(databasePath);
                }

                var connectionString = new SqliteConnectionStringBuilder
                {
                    DataSource = databasePath,
                    Mode = SqliteOpenMode.ReadWriteCreate
                }.ToString();

                using (var connection = new SqliteConnection(connectionString))
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "PRAGMA foreign_keys = ON;";
                        command.ExecuteNonQuery();
                    }

                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "CREATE TABLE spike_sample (id INTEGER PRIMARY KEY, note TEXT NOT NULL);";
                        command.ExecuteNonQuery();
                    }

                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "INSERT INTO spike_sample (note) VALUES ($note);";
                        command.Parameters.AddWithValue("$note", SampleText);
                        command.ExecuteNonQuery();
                    }

                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "SELECT note FROM spike_sample WHERE id = 1;";
                        var stored = command.ExecuteScalar() as string;
                        if (!string.Equals(stored, SampleText, StringComparison.Ordinal))
                        {
                            return new CheckResult("sqlite", false, "Round-trip mismatch. Stored='" + stored + "'.");
                        }
                    }
                }

                return new CheckResult(
                    "sqlite",
                    true,
                    "Microsoft.Data.Sqlite wrote and read an Arabic and Latin name. Database=" + databasePath);
            }
            catch (Exception exception)
            {
                return new CheckResult("sqlite", false, exception.GetType().Name + ": " + exception.Message);
            }
        }
    }
}
