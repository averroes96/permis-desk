using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using AutoEcole.Licensing;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class LicenceStoreTests
{
    [Fact]
    public void Importing_a_licence_records_it_and_a_second_file_replaces_the_first()
    {
        var paths = MigratedPaths();
        var store = new SqliteSchoolStore(paths.DatabaseFile);
        var request = Sample();
        store.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
        var userId = new SignInService(store).SignIn(request.Username, request.Password)!.UserId;
        var records = new SqliteLicenceStore(paths.DatabaseFile);
        var activation = new LicenceActivationService(Verifier(), records);
        var fingerprint = MachineFingerprint.Compose("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", 0x10);

        var first = activation.Import(Issue("lic-1", fingerprint), fingerprint, userId, "2026-11-30T23:10:00");
        var second = activation.Import(Issue("lic-2", fingerprint), fingerprint, userId, "2026-11-30T23:20:00");
        var rejected = activation.Import(Tamper(Issue("lic-3", fingerprint)), fingerprint, userId, "2026-11-30T23:30:00");

        Assert.True(first.IsValid);
        Assert.True(second.IsValid);
        Assert.Equal(LicenceFailure.BadSignature, rejected.Failure);
        Assert.Equal("lic-2", records.ActiveLicenceId());

        using var connection = SqliteSession.Open(paths.DatabaseFile);
        using (var statuses = connection.CreateCommand())
        {
            statuses.CommandText = "SELECT licence_id, status FROM licence_records ORDER BY activated_at;";
            using var reader = statuses.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal("lic-1", reader.GetString(0));
            Assert.Equal("replaced", reader.GetString(1));
            Assert.True(reader.Read());
            Assert.Equal("lic-2", reader.GetString(0));
            Assert.Equal("active", reader.GetString(1));
            Assert.False(reader.Read());
        }

        using var audit = connection.CreateCommand();
        audit.CommandText = "SELECT COUNT(*) FROM audit_events WHERE operation = 'licence.activate';";
        Assert.Equal(2L, (long)audit.ExecuteScalar()!);

        using var delete = connection.CreateCommand();
        delete.CommandText = "DELETE FROM audit_events;";
        var error = Assert.Throws<SqliteException>(() => delete.ExecuteNonQuery());
        Assert.Contains("cannot be deleted", error.Message);
    }

    private static string Issue(string licenceId, string fingerprint)
    {
        return LicencePayload.Issue(PrivateKey(), licenceId, "École El Amel", "2026-11-30T23:00:00Z", fingerprint);
    }

    private static string Tamper(string text)
    {
        var lines = text.Split('\n');
        var payload = Convert.FromBase64String(lines[1]);
        payload[0] ^= 0x01;
        lines[1] = Convert.ToBase64String(payload);
        return string.Join("\n", lines);
    }

    private static RsaLicenceVerifier Verifier()
    {
        return new RsaLicenceVerifier(RsaKeyFile.Read(File.ReadAllText(Path.Combine(KeyDirectory(), "dev-licence-public.json")), false));
    }

    private static System.Security.Cryptography.RSAParameters PrivateKey()
    {
        return RsaKeyFile.Read(File.ReadAllText(Path.Combine(KeyDirectory(), "dev-licence-private.json")), true);
    }

    private static string KeyDirectory()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "keys"));
    }

    private static DataPaths MigratedPaths()
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m3-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
        return paths;
    }

    private static FirstRunRequest Sample()
    {
        return new FirstRunRequest
        {
            Language = "fr",
            SchoolName = "École El Amel",
            AddressLine = "12 rue des Frères",
            Wilaya = "Oran",
            Commune = "Oran",
            Phone = "041000000",
            Email = "",
            Username = "amina",
            DisplayName = "Amina Bensalem",
            Password = "route-1842",
            ConfirmPassword = "route-1842",
            BackupFolder = Path.Combine(Path.GetTempPath(), "autoecole-backup-" + Guid.NewGuid().ToString("N"))
        };
    }
}
