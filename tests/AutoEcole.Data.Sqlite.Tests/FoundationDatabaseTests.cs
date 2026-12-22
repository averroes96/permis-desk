using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class FoundationDatabaseTests
{
    [Fact]
    public void Startup_migrates_an_empty_directory_and_writes_a_log()
    {
        var root = NewRoot();
        var report = FoundationStartup.Run(root, leaveLoggerOpen: false);

        Assert.True(report.Succeeded, report.Detail);
        Assert.True(File.Exists(report.DatabaseFile));
        Assert.Contains("Database ready", File.ReadAllText(report.LogFile));

        using var connection = SqliteSession.Open(report.DatabaseFile);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT MAX(Version) FROM VersionInfo;";
        Assert.Equal(12L, command.ExecuteScalar());
    }

    [Fact]
    public void Migrating_twice_keeps_the_same_schema()
    {
        var root = NewRoot();
        var paths = DataPaths.FromRoot(root);
        paths.EnsureDirectories();
        var migrator = new SqliteMigrator(paths.DatabaseFile);
        migrator.MigrateUp();
        migrator.MigrateUp();

        using var connection = SqliteSession.Open(paths.DatabaseFile);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM VersionInfo;";
        Assert.Equal(12L, command.ExecuteScalar());
    }

    [Fact]
    public void Opened_connection_enforces_foreign_keys()
    {
        var database = MigratedDatabase();
        using var connection = SqliteSession.Open(database);
        Assert.Equal(1L, SqliteSession.ForeignKeysEnabled(connection));

        using var command = connection.CreateCommand();
        command.CommandText = @"
INSERT INTO candidates (
    id, public_code, family_name, given_name, date_of_birth, phone, address_line, wilaya_code, commune, status, created_at, updated_at
) VALUES (
    'cccccccc-cccc-4ccc-8ccc-ccccccccccc1', 'AE-TEST-1', 'Benali', 'Amine', '2000-01-02', '0555123456', 'Rue 1', '99', 'Oran', 'active', '2026-11-30T10:00:00', '2026-11-30T10:00:00'
);";
        var error = Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        Assert.Contains("FOREIGN KEY", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Arabic_names_round_trip()
    {
        var database = MigratedDatabase();
        using var connection = SqliteSession.Open(database);
        using (var insert = connection.CreateCommand())
        {
            insert.CommandText = @"
INSERT INTO candidates (
    id, public_code, family_name, given_name, arabic_family_name, arabic_given_name, date_of_birth, phone, address_line, commune, status, created_at, updated_at
) VALUES (
    'cccccccc-cccc-4ccc-8ccc-ccccccccccc2', 'AE-TEST-2', 'Benali', 'Amine', 'بن علي', 'أمين', '2000-01-02', '0555123456', 'Rue 1', 'وهران', 'active', '2026-11-30T10:00:00', '2026-11-30T10:00:00'
);";
            insert.ExecuteNonQuery();
        }

        using var read = connection.CreateCommand();
        read.CommandText = "SELECT arabic_family_name, arabic_given_name, commune FROM candidates WHERE public_code = 'AE-TEST-2';";
        using var reader = read.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal("بن علي", reader.GetString(0));
        Assert.Equal("أمين", reader.GetString(1));
        Assert.Equal("وهران", reader.GetString(2));
    }

    [Fact]
    public void Ledger_rows_cannot_be_deleted_or_updated()
    {
        var database = MigratedDatabase();
        using var connection = SqliteSession.Open(database);
        InsertUser(connection);
        using (var insert = connection.CreateCommand())
        {
            insert.CommandText = @"
INSERT INTO financial_transactions (
    id, public_code, kind, charge_code, amount_minor, effect, currency_code, occurred_on, recorded_by_user_id, created_at
) VALUES (
    'dddddddd-dddd-4ddd-8ddd-ddddddddddd1', 'TR-TEST-1', 'charge', 'registration_fee', 150000, 'increase_balance', 'DZD', '2026-11-30',
    'eeeeeeee-eeee-4eee-8eee-eeeeeeeeeee1', '2026-11-30T10:00:00'
);";
            insert.ExecuteNonQuery();
        }

        using (var delete = connection.CreateCommand())
        {
            delete.CommandText = "DELETE FROM financial_transactions WHERE public_code = 'TR-TEST-1';";
            var error = Assert.Throws<SqliteException>(() => delete.ExecuteNonQuery());
            Assert.Contains("cannot be deleted", error.Message);
        }

        using (var update = connection.CreateCommand())
        {
            update.CommandText = "UPDATE financial_transactions SET notes = 'changed' WHERE public_code = 'TR-TEST-1';";
            var error = Assert.Throws<SqliteException>(() => update.ExecuteNonQuery());
            Assert.Contains("cannot be updated", error.Message);
        }

        using var zero = connection.CreateCommand();
        zero.CommandText = @"
INSERT INTO financial_transactions (
    id, public_code, kind, amount_minor, effect, occurred_on, recorded_by_user_id, created_at
) VALUES (
    'dddddddd-dddd-4ddd-8ddd-ddddddddddd2', 'TR-TEST-2', 'charge', 0, 'increase_balance', '2026-11-30',
    'eeeeeeee-eeee-4eee-8eee-eeeeeeeeeee1', '2026-11-30T10:00:00'
);";
        var amountError = Assert.Throws<SqliteException>(() => zero.ExecuteNonQuery());
        Assert.Contains("amount_minor must be positive", amountError.Message);
    }

    [Fact]
    public void Proposed_category_b_programme_is_seeded()
    {
        var database = MigratedDatabase();
        using var connection = SqliteSession.Open(database);
        using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT theory_minutes_required, practical_minutes_required, default_lesson_minutes, defaults_source
FROM training_programmes
WHERE id = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2';";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal(1800L, reader.GetInt64(0));
        Assert.Equal(1800L, reader.GetInt64(1));
        Assert.Equal(60L, reader.GetInt64(2));
        Assert.Equal("proposed", reader.GetString(3));
    }

    private static void InsertUser(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = @"
INSERT INTO users (
    id, username, display_name, password_hash, password_salt, password_iterations, role_id, is_active, created_at
) VALUES (
    'eeeeeeee-eeee-4eee-8eee-eeeeeeeeeee1', 'amina', 'Amina Bensalem', 'hash', 'salt', 100000,
    '11111111-1111-4111-8111-111111111111', 1, '2026-11-30T09:00:00'
);";
        command.ExecuteNonQuery();
    }

    private static string MigratedDatabase()
    {
        var paths = DataPaths.FromRoot(NewRoot());
        paths.EnsureDirectories();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
        return paths.DatabaseFile;
    }

    private static string NewRoot()
    {
        return Path.Combine(Path.GetTempPath(), "autoecole-m1-" + Guid.NewGuid().ToString("N"));
    }
}
