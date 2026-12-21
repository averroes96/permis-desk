using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class AccountStoreTests
{
    [Fact]
    public void First_run_creates_an_owner_who_can_sign_in()
    {
        var store = NewStore();
        Assert.True(store.IsFirstRun());
        var request = Sample();
        Assert.Empty(FirstRunValidator.Validate(request, store.UsernameExists(request.Username)));
        store.SaveFirstRun(request, PasswordHasher.Hash(request.Password));

        Assert.False(store.IsFirstRun());
        Assert.Equal("École El Amel", store.Get("school.name"));
        Assert.Equal("ar", store.Get("ui.language"));
        var session = new SignInService(store).SignIn("amina", request.Password);
        Assert.NotNull(session);
        Assert.Equal("owner", session.RoleCode);
        Assert.True(session.Has("users.manage"));
        Assert.True(session.Has("finance.reverse"));
        Assert.Null(new SignInService(store).SignIn("amina", "wrong-password"));
    }

    [Fact]
    public void Each_setup_step_is_checked_on_its_own_and_the_approval_number_is_kept()
    {
        var store = NewStore();
        var empty = new FirstRunRequest { Language = "fr" };
        Assert.Equal(new[] { "wizard.school.name", "wizard.school.address", "wizard.school.wilaya", "wizard.school.commune", "wizard.school.phone" },
            FirstRunValidator.StepErrors(empty, FirstRunValidator.SchoolStep, false));
        var account = new FirstRunRequest { DisplayName = "", Username = "a b", Password = "court", ConfirmPassword = "autre" };
        Assert.Equal(new[] { "wizard.error.displayName", "wizard.error.username", "validation.passwordShort", "validation.passwordMismatch" },
            FirstRunValidator.StepErrors(account, FirstRunValidator.AccountStep, false));
        Assert.Equal(new[] { "validation.usernameTaken" },
            FirstRunValidator.StepErrors(Sample(), FirstRunValidator.AccountStep, true));
        Assert.Equal(new[] { "validation.backupFolder" },
            FirstRunValidator.StepErrors(new FirstRunRequest { BackupFolder = "relatif" }, FirstRunValidator.BackupStep, false));
        Assert.Empty(FirstRunValidator.StepErrors(Sample(), FirstRunValidator.SchoolStep, false));
        Assert.Empty(FirstRunValidator.StepErrors(Sample(), FirstRunValidator.BackupStep, false));

        var request = Sample();
        request.ApprovalNumber = " 02/2019/145 ";
        store.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
        Assert.Equal("02/2019/145", store.Get("school.approval_number"));
    }

    [Fact]
    public void The_trial_start_is_kept_in_the_database_and_survives_a_restart()
    {
        var paths = MigratedPaths();
        var store = new SqliteSchoolStore(paths.DatabaseFile);
        var start = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
        Assert.Equal(7, new TrialService(store).Check(start).DaysLeft);
        Assert.Equal("2026-12-21T09:00:00Z", store.Get(TrialService.StartedKey));

        // The application restarted on the fifth day: same database, same start.
        var restarted = new TrialService(new SqliteSchoolStore(paths.DatabaseFile));
        Assert.Equal(2, restarted.Check(start.AddDays(5).AddHours(1)).DaysLeft);
        Assert.Equal("2026-12-21T09:00:00Z", store.Get(TrialService.StartedKey));
        Assert.True(restarted.Check(start.AddDays(8)).IsExpired);
        // Putting the date back does not bring it back.
        Assert.True(new TrialService(new SqliteSchoolStore(paths.DatabaseFile)).Check(start.AddDays(1)).IsExpired);
    }

    [Fact]
    public void Receptionist_cannot_reverse_payments_or_manage_users()
    {
        var store = NewStore();
        var permissions = store.PermissionsForRoleCode("receptionist");

        Assert.DoesNotContain("finance.reverse", permissions);
        Assert.DoesNotContain("users.manage", permissions);
        Assert.Contains("candidates.write", permissions);
        Assert.Contains("finance.write", permissions);
    }

    [Fact]
    public void Changing_the_interface_language_does_not_change_stored_names()
    {
        var paths = MigratedPaths();
        var store = new SqliteSchoolStore(paths.DatabaseFile);
        store.SaveFirstRun(Sample(), PasswordHasher.Hash("route-1842"));
        using (var connection = SqliteSession.Open(paths.DatabaseFile))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = @"
INSERT INTO candidates (
    id, public_code, family_name, given_name, arabic_family_name, arabic_given_name, date_of_birth, phone, address_line, commune, status, created_at, updated_at
) VALUES (
    'cccccccc-cccc-4ccc-8ccc-ccccccccccc9', 'AE-1', 'Benali', 'Amine', 'بن علي', 'أمين', '2000-01-02', '0555000000', 'Rue 1', 'وهران', 'active', '2026-11-30T10:00:00', '2026-11-30T10:00:00'
);";
            command.ExecuteNonQuery();
        }

        store.Set("ui.language", "fr");

        using var read = SqliteSession.Open(paths.DatabaseFile);
        using var query = read.CreateCommand();
        query.CommandText = "SELECT arabic_family_name, family_name FROM candidates WHERE public_code = 'AE-1';";
        using var reader = query.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal("بن علي", reader.GetString(0));
        Assert.Equal("Benali", reader.GetString(1));
        Assert.Equal("École El Amel", store.Get("school.name"));
    }

    private static SqliteSchoolStore NewStore()
    {
        return new SqliteSchoolStore(MigratedPaths().DatabaseFile);
    }

    private static DataPaths MigratedPaths()
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m2-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
        return paths;
    }

    private static FirstRunRequest Sample()
    {
        var folder = Path.Combine(Path.GetTempPath(), "autoecole-backup-" + Guid.NewGuid().ToString("N"));
        return new FirstRunRequest
        {
            Language = "ar",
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
            BackupFolder = folder
        };
    }
}
