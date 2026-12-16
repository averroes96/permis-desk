using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void The_school_profile_is_saved_with_its_receipt_prefix_and_approval_number()
    {
        var database = TestSchool.Create(out var userId);
        var store = new SqliteSchoolStore(database);
        var editor = new SchoolSettingsEditor(store);
        var profile = editor.Load();
        Assert.Equal("École El Amel", profile.Name);
        Assert.Equal("REC", profile.ReceiptPrefix);
        Assert.Equal(15, profile.IdleLockMinutes);

        profile.ApprovalNumber = " 02/2019/145 ";
        profile.ReceiptPrefix = "RC";
        profile.IdleLockMinutes = 30;
        Assert.Empty(editor.Save(profile, userId, "2026-12-15T10:00:00"));

        var saved = editor.Load();
        Assert.Equal("02/2019/145", saved.ApprovalNumber);
        Assert.Equal("RC", saved.ReceiptPrefix);
        Assert.Equal(30, store.IdleMinutes());
        Assert.Equal("02/2019/145", new SqliteOfficeStore(database).School().ApprovalNumber);
        Assert.Equal("RC-1", SchoolProfileRules.ReceiptNumber(saved.ReceiptPrefix, saved.NextReceiptNumber));
        Assert.Equal("school.update", Scalar(database, "SELECT operation FROM audit_events WHERE entity_type = 'school';"));

        profile.ReceiptPrefix = "R C";
        profile.Phone = "";
        Assert.Equal(new[] { "settings.school.required", "settings.school.receiptPrefixInvalid" }, editor.Save(profile, userId, "2026-12-15T10:05:00"));
    }

    [Fact]
    public void Accounts_are_added_changed_and_deactivated_with_the_last_manager_kept()
    {
        var database = TestSchool.Create(out var ownerId);
        var store = new SqliteSchoolStore(database);
        var users = new UserAdminEditor(store);

        Assert.Contains("validation.usernameTaken", users.Add(new NewUserDraft { Username = "AMINA", DisplayName = "X", RoleCode = Roles.Receptionist, Password = "route-1842", ConfirmPassword = "route-1842" }, ownerId, "2026-12-15T10:00:00", out _));
        Assert.Empty(users.Add(new NewUserDraft { Username = "nadia", DisplayName = "Nadia K.", RoleCode = Roles.Receptionist, Password = "accueil-2026", ConfirmPassword = "accueil-2026" }, ownerId, "2026-12-15T10:00:00", out var nadia));

        var signIn = new SignInService(store);
        Assert.Equal(Roles.Receptionist, signIn.SignIn("nadia", "accueil-2026")!.RoleCode);

        Assert.Empty(users.ResetPassword(nadia, "nouveau-2026", "nouveau-2026", ownerId, "2026-12-15T10:10:00"));
        Assert.Null(signIn.SignIn("nadia", "accueil-2026"));
        Assert.NotNull(signIn.SignIn("nadia", "nouveau-2026"));

        Assert.Equal(new[] { "users.self" }, users.SetActive(ownerId, false, ownerId, "2026-12-15T10:20:00"));
        Assert.Equal(new[] { "users.lastOwner" }, users.SetRole(ownerId, Roles.Accountant, ownerId, "2026-12-15T10:20:00"));
        Assert.Equal(new[] { "users.lastOwner" }, users.SetActive(ownerId, false, nadia, "2026-12-15T10:20:00"));

        Assert.Empty(users.SetRole(nadia, Roles.Owner, ownerId, "2026-12-15T10:30:00"));
        Assert.Empty(users.SetRole(ownerId, Roles.Accountant, nadia, "2026-12-15T10:35:00"));
        Assert.Empty(users.SetActive(ownerId, false, nadia, "2026-12-15T10:40:00"));
        Assert.Null(signIn.SignIn("amina", "route-1842"));

        var operations = Rows(database, "SELECT operation FROM audit_events WHERE entity_type = 'user' ORDER BY occurred_at, rowid;");
        Assert.Equal(new[] { "user.create", "user.password", "user.role", "user.role", "user.deactivate" }, operations);
    }

    [Fact]
    public void A_new_account_chooses_its_own_password_and_a_moniteur_is_linked_to_its_instructor()
    {
        var database = TestSchool.Create(out var ownerId);
        var store = new SqliteSchoolStore(database);
        var users = new UserAdminEditor(store);
        var signIn = new SignInService(store);
        Assert.False(signIn.SignIn("amina", "route-1842")!.MustChangePassword);

        Assert.Empty(users.Add(new NewUserDraft { Username = "karim", DisplayName = "Karim B.", RoleCode = Roles.Instructor, Password = "moniteur-26", ConfirmPassword = "moniteur-26" }, ownerId, "2026-12-16T09:00:00", out var karim));
        var session = signIn.SignIn("karim", "moniteur-26")!;
        Assert.True(session.MustChangePassword);
        Assert.True(session.Has(Permissions.LessonsRecord));
        Assert.False(session.Has(Permissions.ExamsManage));
        Assert.False(Screens.CanOpen(session.Has, Screens.Exams));
        Assert.True(Screens.CanOpen(session.Has, Screens.Planning));

        Assert.Equal(new[] { "password.same" }, signIn.ChooseOwnPassword(session, "moniteur-26", "moniteur-26", "moniteur-26", "2026-12-16T09:01:00"));
        Assert.Equal(new[] { "validation.passwordShort" }, signIn.ChooseOwnPassword(session, "moniteur-26", "court", "court", "2026-12-16T09:01:00"));
        Assert.Empty(signIn.ChooseOwnPassword(session, "moniteur-26", "le-mien-2026", "le-mien-2026", "2026-12-16T09:02:00"));
        Assert.False(session.MustChangePassword);
        Assert.False(signIn.SignIn("karim", "le-mien-2026")!.MustChangePassword);

        Assert.Empty(users.ResetPassword(karim, "remis-2026", "remis-2026", ownerId, "2026-12-16T09:05:00"));
        Assert.True(signIn.SignIn("karim", "remis-2026")!.MustChangePassword);

        var instructor = Guid.NewGuid();
        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute("INSERT INTO instructors (id, family_name, given_name, phone, address_line, qualifications, employment_status) VALUES ($id, 'Benali', 'Karim', '0550', 'Blida', 'B', 'active');", new { id = instructor.ToString() });
        }

        users.SetInstructor(karim, instructor, ownerId, "2026-12-16T09:10:00");
        Assert.Equal(instructor, signIn.SignIn("karim", "remis-2026")!.InstructorId);
        Assert.Empty(users.SetRole(karim, Roles.Receptionist, ownerId, "2026-12-16T09:15:00"));
        Assert.Null(users.Users().Single(user => user.Id == karim).InstructorId);

        var owner = signIn.SignIn("amina", "route-1842")!;
        Assert.True(owner.Has(Permissions.PhaseOverride));
        Assert.Contains(Permissions.CandidatesRead, store.PermissionsForRoleCode(Roles.Accountant));
        Assert.Contains(Permissions.ExamsManage, store.PermissionsForRoleCode(Roles.Receptionist));
        Assert.DoesNotContain(Permissions.PhaseOverride, store.PermissionsForRoleCode(Roles.Receptionist));

        var operations = Rows(database, "SELECT operation FROM audit_events WHERE entity_type = 'user' ORDER BY occurred_at, rowid;");
        Assert.Equal(new[] { "user.create", "user.password", "user.password", "user.instructor", "user.role" }, operations);
    }

    [Fact]
    public void A_failed_backup_is_kept_until_one_works()
    {
        var database = TestSchool.Create(out _);
        var root = Path.GetDirectoryName(Path.GetDirectoryName(database)!)!;
        var paths = DataPaths.FromRoot(root);
        Assert.Equal(database, paths.DatabaseFile);
        var blocked = Path.Combine(Path.GetTempPath(), "autoecole-not-a-folder-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(blocked, "a file where the folder should be");
        var store = new SqliteBackupStore(database);
        store.SetSetting("backup.folder", blocked);
        var backups = new BackupEditor(store, paths);

        var results = backups.RunScheduled(new DateTime(2026, 12, 15, 8, 2, 0));
        Assert.Equal("backup.failure.folder", Assert.Single(results).Errors.Single());
        var health = backups.Health();
        Assert.True(health.Failed);
        Assert.Equal("2026-12-15T08:02:00", health.FailedAt);
        Assert.Equal("", health.LastSuccessAt);
        var today = new SqliteTodayStore(database).Snapshot("2026-12-15");
        Assert.Equal("2026-12-15T08:02:00", today.BackupFailedAt);
        Assert.Equal("backup.failure.folder", today.BackupFailureKey);

        backups.ChangeFolder(Path.Combine(Path.GetTempPath(), "autoecole-backups-" + Guid.NewGuid().ToString("N")));
        Assert.Empty(backups.CreateSafely(BackupKinds.Manual, "", "2026-12-15T08:10:00").Errors);
        Assert.False(backups.Health().Failed);
        Assert.Equal("", new SqliteTodayStore(database).Snapshot("2026-12-15").BackupFailedAt);
    }

    private static string Scalar(string database, string sql)
    {
        using var connection = SqliteSession.Open(database);
        return connection.ExecuteScalar<string>(sql) ?? "";
    }

    private static string[] Rows(string database, string sql)
    {
        using var connection = SqliteSession.Open(database);
        return connection.Query<string>(sql).ToArray();
    }
}
