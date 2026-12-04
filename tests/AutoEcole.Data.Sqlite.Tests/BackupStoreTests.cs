using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class BackupStoreTests
{
    [Fact]
    public void Backup_then_delete_the_data_directory_then_restore_returns_the_same_records_and_files()
    {
        var school = School();
        var photo = Encoding.UTF8.GetBytes("photo-amine");
        var receipt = Encoding.UTF8.GetBytes("%PDF-receipt");
        var photoPath = Path.Combine(school.Paths.Root, "Documents", "Candidates", "amine.bin");
        var receiptPath = Path.Combine(school.Paths.Root, "Documents", "Receipts", "REC-1.pdf");
        Directory.CreateDirectory(Path.GetDirectoryName(photoPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(receiptPath)!);
        File.WriteAllBytes(photoPath, photo);
        File.WriteAllBytes(receiptPath, receipt);
        var instructorId = Guid.NewGuid().ToString();
        var lessonId = Guid.NewGuid().ToString();
        using (var connection = SqliteSession.Open(school.Paths.DatabaseFile))
        {
            connection.Execute(@"
UPDATE candidates SET photo_relative_path = 'Candidates/amine.bin' WHERE id = $id;
INSERT INTO instructors (id, family_name, given_name, phone, address_line, qualifications, employment_status)
VALUES ($instructorId, 'Kaci', 'Yanis', '0555111111', 'Rue 2', 'B', 'active');
INSERT INTO lessons (id, enrolment_id, instructor_id, lesson_type, status, starts_at, ends_at, duration_minutes, counts_toward_hours, updated_at)
VALUES ($lessonId, $enrolmentId, $instructorId, 'theory', 'completed', '2026-12-03T08:00', '2026-12-03T09:00', 60, 1, '2026-12-03T09:00:00');",
                new { id = school.CandidateId, instructorId, lessonId, enrolmentId = school.EnrolmentId });
        }

        var ledger = new LedgerEditor(new SqliteLedgerStore(school.Paths.DatabaseFile));
        var cash = ledger.Methods().Single(method => method.Code == "cash").Id;
        var posted = ledger.Post(new LedgerDraft
        {
            EnrolmentId = school.EnrolmentId,
            Kind = LedgerKinds.Payment,
            AmountMinor = 50000,
            OccurredOn = "03/12/2026",
            PaymentMethodId = cash
        }, school.UserId, "2026-12-03T12:00:00");
        Assert.Empty(posted.Errors);
        var created = school.Editor.Create(BackupKinds.Manual, "", "2026-12-03T13:00:00");
        Assert.Empty(created.Errors);
        Assert.True(File.Exists(created.Path));

        SqliteConnection.ClearAllPools();
        Directory.Delete(school.Paths.Root, true);
        Assert.False(File.Exists(school.Paths.DatabaseFile));

        var restored = school.Editor.Restore(created.Path, "", school.UserId.ToString(), "2026-12-03T14:00:00");
        Assert.Empty(restored.Errors);
        using var check = SqliteSession.Open(school.Paths.DatabaseFile);
        Assert.Equal("Benali", check.ExecuteScalar<string>("SELECT family_name FROM candidates;"));
        Assert.Equal(1, check.ExecuteScalar<long>("SELECT COUNT(*) FROM enrolments;"));
        Assert.Equal(50000, check.ExecuteScalar<long>("SELECT amount_minor FROM financial_transactions;"));
        Assert.Equal(lessonId, check.ExecuteScalar<string>("SELECT id FROM lessons;"));
        Assert.Equal("Candidates/amine.bin", check.ExecuteScalar<string>("SELECT photo_relative_path FROM candidates;"));
        Assert.Equal(1, check.ExecuteScalar<long>("SELECT COUNT(*) FROM audit_events WHERE operation = 'backup.restore';"));
        Assert.Equal(photo, File.ReadAllBytes(photoPath));
        Assert.Equal(receipt, File.ReadAllBytes(receiptPath));
    }

    [Fact]
    public void A_checksum_mismatch_is_refused_and_an_incomplete_archive_rolls_back_to_the_pre_restore_copy()
    {
        var school = School();
        var created = school.Editor.Create(BackupKinds.Manual, "", "2026-12-03T13:00:00");
        var broken = Rewrite(created.Path, flipDatabase: true);
        using (var connection = SqliteSession.Open(school.Paths.DatabaseFile))
        {
            connection.Execute("UPDATE backup_records SET sha256 = $sha WHERE path = $path;", new { sha = Hash(broken), path = created.Path });
        }

        var refused = school.Editor.Restore(created.Path, "", school.UserId.ToString(), "2026-12-03T14:00:00");
        Assert.Contains("backup.checksum", refused.Errors);
        Assert.True(File.Exists(refused.SafetyPath));
        using (var connection = SqliteSession.Open(school.Paths.DatabaseFile))
        {
            Assert.Equal("Benali", connection.ExecuteScalar<string>("SELECT family_name FROM candidates;"));
        }

        Rewrite(created.Path, flipDatabase: false);
        using (var connection = SqliteSession.Open(school.Paths.DatabaseFile))
        {
            connection.Execute("UPDATE backup_records SET sha256 = $sha WHERE path = $path;", new { sha = Hash(created.Path), path = created.Path });
        }

        var incomplete = school.Editor.Restore(created.Path, "", school.UserId.ToString(), "2026-12-03T15:00:00");
        Assert.Contains("backup.incomplete", incomplete.Errors);
        Assert.True(File.Exists(incomplete.SafetyPath));
        using var after = SqliteSession.Open(school.Paths.DatabaseFile);
        Assert.Equal("Benali", after.ExecuteScalar<string>("SELECT family_name FROM candidates;"));
        Assert.Equal(1, after.ExecuteScalar<long>("SELECT COUNT(*) FROM enrolments;"));
    }

    [Fact]
    public void Retention_deletes_the_oldest_automatic_file_and_keeps_manual_backups()
    {
        var school = School();
        school.Store.SetSetting("backup.daily_retention", "2");
        var manual = school.Editor.Create(BackupKinds.Manual, "", "2026-01-01T08:00:00");
        var oldest = school.Editor.Create(BackupKinds.Daily, "", "2026-12-01T08:00:00");
        school.Editor.Create(BackupKinds.Daily, "", "2026-12-02T08:00:00");
        school.Editor.Create(BackupKinds.Daily, "", "2026-12-03T08:00:00");

        Assert.False(File.Exists(oldest.Path));
        Assert.True(File.Exists(manual.Path));
        Assert.Equal(2, school.Editor.List().Count(row => row.Kind == BackupKinds.Daily));
        Assert.Equal(1, school.Editor.List().Count(row => row.Kind == BackupKinds.Manual));
    }

    [Fact]
    public void A_wrong_password_is_refused_and_the_right_one_restores_the_archive()
    {
        var school = School();
        var created = school.Editor.Create(BackupKinds.Manual, "clef-ecole", "2026-12-03T13:00:00");
        Assert.Equal((byte)'A', File.ReadAllBytes(created.Path)[0]);
        var wrong = school.Editor.Restore(created.Path, "autre", school.UserId.ToString(), "2026-12-03T14:00:00");
        Assert.Contains("backup.passwordWrong", wrong.Errors);
        using (var connection = SqliteSession.Open(school.Paths.DatabaseFile))
        {
            Assert.Equal("Benali", connection.ExecuteScalar<string>("SELECT family_name FROM candidates;"));
        }

        using (var connection = SqliteSession.Open(school.Paths.DatabaseFile))
        {
            connection.Execute("UPDATE candidates SET family_name = 'Parti' WHERE id = $id;", new { id = school.CandidateId });
        }

        var restored = school.Editor.Restore(created.Path, "clef-ecole", school.UserId.ToString(), "2026-12-03T15:00:00");
        Assert.Empty(restored.Errors);
        using var after = SqliteSession.Open(school.Paths.DatabaseFile);
        Assert.Equal("Benali", after.ExecuteScalar<string>("SELECT family_name FROM candidates;"));
    }

    [Fact]
    public void Schedule_and_disk_warning_follow_the_retention_rules()
    {
        var now = new DateTime(2026, 12, 3, 9, 0, 0);
        var due = BackupRules.Due(now, Array.Empty<BackupRow>());
        Assert.Contains(BackupKinds.Daily, due);
        Assert.Contains(BackupKinds.Weekly, due);
        Assert.Contains(BackupKinds.Monthly, due);

        var caughtUp = BackupRules.Due(now, new[]
        {
            new BackupRow { Kind = BackupKinds.Daily, CreatedAt = "2026-12-03T08:00:00" },
            new BackupRow { Kind = BackupKinds.Weekly, CreatedAt = "2026-12-01T08:00:00" },
            new BackupRow { Kind = BackupKinds.Monthly, CreatedAt = "2026-12-01T08:00:00" }
        });
        Assert.Empty(caughtUp);

        var weekAgain = BackupRules.Due(now, new[]
        {
            new BackupRow { Kind = BackupKinds.Daily, CreatedAt = "2026-12-03T08:00:00" },
            new BackupRow { Kind = BackupKinds.Weekly, CreatedAt = "2026-11-20T08:00:00" },
            new BackupRow { Kind = BackupKinds.Monthly, CreatedAt = "2026-12-01T08:00:00" }
        });
        Assert.Equal(new[] { BackupKinds.Weekly }, weekAgain);

        Assert.True(BackupRules.OnlyOnSystemDisk(@"C:\ProgramData\AutoEcoleManager", new[] { @"C:\Backups\a.aembak" }));
        Assert.False(BackupRules.OnlyOnSystemDisk(@"C:\ProgramData\AutoEcoleManager", new[] { @"D:\Backups\a.aembak" }));
        Assert.True(BackupRules.OnlyOnSystemDisk(@"C:\ProgramData\AutoEcoleManager", Array.Empty<string>()));
        var expired = BackupRules.Expired(new[]
        {
            new BackupRow { Id = "new", Kind = BackupKinds.Daily, CreatedAt = "2026-12-03T08:00:00" },
            new BackupRow { Id = "mid", Kind = BackupKinds.Daily, CreatedAt = "2026-12-02T08:00:00" },
            new BackupRow { Id = "old", Kind = BackupKinds.Daily, CreatedAt = "2026-12-01T08:00:00" },
            new BackupRow { Id = "hand", Kind = BackupKinds.Manual, CreatedAt = "2026-01-01T08:00:00" }
        }, BackupKinds.Daily, 2);
        Assert.Equal(new[] { "old" }, expired.Select(row => row.Id).ToArray());
        Assert.Empty(BackupRules.Expired(new[] { new BackupRow { Kind = BackupKinds.Manual, CreatedAt = "2026-01-01T08:00:00" } }, BackupKinds.Manual, 1));
    }

    private static string Rewrite(string archive, bool flipDatabase)
    {
        using var stream = File.Open(archive, FileMode.Open, FileAccess.ReadWrite);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Update);
        var entry = zip.GetEntry("Database/autoecole.db");
        Assert.NotNull(entry);
        byte[] data;
        using (var input = entry!.Open())
        using (var memory = new MemoryStream())
        {
            input.CopyTo(memory);
            data = memory.ToArray();
        }

        entry.Delete();
        if (flipDatabase)
        {
            data[0] ^= 0xFF;
            var created = zip.CreateEntry("Database/autoecole.db");
            using var output = created.Open();
            output.Write(data, 0, data.Length);
        }

        return archive;
    }

    private static string Hash(string path)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }

    private static SchoolFixture School()
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m11-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
        var accounts = new SqliteSchoolStore(paths.DatabaseFile);
        var request = new FirstRunRequest
        {
            Language = "fr",
            SchoolName = "École El Amel",
            AddressLine = "12 rue des Frères",
            Wilaya = "Oran",
            Commune = "Oran",
            Phone = "041000000",
            Username = "amina",
            DisplayName = "Amina Bensalem",
            Password = "route-1842",
            ConfirmPassword = "route-1842",
            BackupFolder = Path.Combine(Path.GetTempPath(), "autoecole-m11-backups-" + Guid.NewGuid().ToString("N"))
        };
        accounts.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
        var userId = new SignInService(accounts).SignIn(request.Username, request.Password)!.UserId;
        var candidates = new SqliteCandidateStore(paths.DatabaseFile);
        var candidateId = candidates.Register(new CandidateDraft
        {
            FamilyName = "Benali",
            GivenName = "Amine",
            BirthDate = "02/01/2000",
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Oran",
            CategoryId = ReferenceIds.CategoryB.ToString()
        }, userId, "2026-12-03T09:00:00");
        var store = new SqliteBackupStore(paths.DatabaseFile);
        return new SchoolFixture(paths, store, new BackupEditor(store, paths), userId, candidateId, candidates.Load(candidateId).Enrolments[0].Id);
    }

    private sealed class SchoolFixture
    {
        public SchoolFixture(DataPaths paths, SqliteBackupStore store, BackupEditor editor, Guid userId, string candidateId, string enrolmentId)
        {
            Paths = paths;
            Store = store;
            Editor = editor;
            UserId = userId;
            CandidateId = candidateId;
            EnrolmentId = enrolmentId;
        }

        public DataPaths Paths { get; }

        public SqliteBackupStore Store { get; }

        public BackupEditor Editor { get; }

        public Guid UserId { get; }

        public string CandidateId { get; }

        public string EnrolmentId { get; }
    }
}
