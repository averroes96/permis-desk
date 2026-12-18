using System;
using System.Linq;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class UpgradeStoreTests
{
    [Fact]
    public void Upgrade_from_the_previous_milestone_runs_migrations_and_keeps_rows()
    {
        var paths = NewPaths();
        var migrator = new SqliteMigrator(paths.DatabaseFile);
        migrator.MigrateUpTo(2);
        var userId = FirstRun(paths);
        string candidateId;
        string enrolmentId;
        using (var connection = SqliteSession.Open(paths.DatabaseFile))
        {
            enrolmentId = InsertEnrolment(connection, "Benali", out candidateId);
        }

        var ledger = new LedgerEditor(new SqliteLedgerStore(paths.DatabaseFile));
        var cash = ledger.Methods().Single(method => method.Code == "cash").Id;
        var posted = ledger.Post(new LedgerDraft
        {
            EnrolmentId = enrolmentId,
            Kind = LedgerKinds.Payment,
            AmountMinor = 50000,
            OccurredOn = "03/12/2026",
            PaymentMethodId = cash
        }, userId, "2026-12-03T12:00:00");
        Assert.Empty(posted.Errors);

        migrator.MigrateUp();

        using var after = SqliteSession.Open(paths.DatabaseFile);
        Assert.Equal("10", after.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'app.schema_version';"));
        Assert.Equal("Benali", after.ExecuteScalar<string>("SELECT family_name FROM candidates WHERE id = $id;", new { id = candidateId }));
        Assert.Equal(1, after.ExecuteScalar<long>("SELECT COUNT(*) FROM enrolments WHERE id = $id;", new { id = enrolmentId }));
        Assert.Equal(50000, after.ExecuteScalar<long>("SELECT amount_minor FROM financial_transactions;"));
        Assert.Equal("École El Amel", after.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'school.name';"));
    }

    [Fact]
    public void Upgrading_converts_theory_and_practical_exams_into_phases()
    {
        var paths = NewPaths();
        var migrator = new SqliteMigrator(paths.DatabaseFile);
        migrator.MigrateUpTo(3);
        var userId = FirstRun(paths);
        string codePassed, licensed, codeFailed;
        using (var connection = SqliteSession.Open(paths.DatabaseFile))
        {
            connection.Execute("UPDATE training_programmes SET defaults_source = 'school' WHERE id = $id;", new { id = ReferenceIds.ProgrammeB.ToString() });
            codePassed = InsertEnrolment(connection, "Benali", out _);
            licensed = InsertEnrolment(connection, "Hamidi", out _);
            codeFailed = InsertEnrolment(connection, "Rahmani", out _);
            InsertExam(connection, codePassed, "theory", "passed", userId);
            InsertExam(connection, licensed, "theory", "passed", userId);
            InsertExam(connection, licensed, "practical", "passed", userId);
            InsertExam(connection, codeFailed, "theory", "failed", userId);
        }

        migrator.MigrateUp();

        using var after = SqliteSession.Open(paths.DatabaseFile);
        Assert.Equal(Phases.Manoeuvres, Phase(after, codePassed));
        Assert.Equal(Phases.Licensed, Phase(after, licensed));
        Assert.Equal(Phases.Code, Phase(after, codeFailed));
        Assert.Equal(0, after.ExecuteScalar<long>("SELECT COUNT(*) FROM examinations WHERE exam_type IN ('theory', 'practical');"));
        Assert.Equal(2, after.ExecuteScalar<long>("SELECT COUNT(*) FROM examinations WHERE exam_type = 'code' AND result = 'passed';"));

        var requirements = after.Query<(string ExamType, long? Theory, long? Practical)>(@"
SELECT exam_type, theory_minutes_required, practical_minutes_required FROM programme_exam_requirements
WHERE programme_id = $id ORDER BY exam_type;", new { id = ReferenceIds.ProgrammeB.ToString() }).ToList();
        Assert.Equal(new[] { "circulation", "code", "manoeuvres" }, requirements.Select(row => row.ExamType));
        Assert.Equal(1800, requirements.Single(row => row.ExamType == "code").Theory);
        Assert.Equal(1800, requirements.Single(row => row.ExamType == "circulation").Practical);
        Assert.Null(requirements.Single(row => row.ExamType == "manoeuvres").Theory);
        Assert.Equal("15", after.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'exam.max_per_list';"));
    }

    [Fact]
    public void A_new_school_gets_three_exams_without_hour_minimums()
    {
        var paths = NewPaths();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
        using var connection = SqliteSession.Open(paths.DatabaseFile);
        var rows = connection.Query<(string ExamType, long? Theory, long? Practical)>(@"
SELECT exam_type, theory_minutes_required, practical_minutes_required FROM programme_exam_requirements
WHERE programme_id = $id ORDER BY exam_type;", new { id = ReferenceIds.ProgrammeB.ToString() }).ToList();
        Assert.Equal(new[] { "circulation", "code", "manoeuvres" }, rows.Select(row => row.ExamType));
        Assert.All(rows, row => Assert.True(row.Theory == null && row.Practical == null));
    }

    private static DataPaths NewPaths()
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-upgrade-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        return paths;
    }

    private static Guid FirstRun(DataPaths paths)
    {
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
            BackupFolder = Path.Combine(Path.GetTempPath(), "autoecole-upgrade-backups-" + Guid.NewGuid().ToString("N"))
        };
        accounts.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
        // Signing in reads columns of the current schema; on an older one the account is looked up directly.
        using var connection = SqliteSession.Open(paths.DatabaseFile);
        return Guid.Parse(connection.ExecuteScalar<string>("SELECT id FROM users WHERE username = $username;", new { username = request.Username })!);
    }

    /// <summary>Writes rows with the columns every older schema has, so the test does not depend on today's stores.</summary>
    private static string InsertEnrolment(System.Data.IDbConnection connection, string family, out string candidateId)
    {
        candidateId = Guid.NewGuid().ToString();
        var enrolmentId = Guid.NewGuid().ToString();
        connection.Execute(@"
INSERT INTO candidates (id, public_code, family_name, given_name, date_of_birth, phone, address_line, commune, status, created_at, updated_at)
VALUES ($id, $code, $family, 'Test', '2000-01-02', '0555000000', 'Rue 1', 'Oran', 'active', '2026-11-01T09:00:00', '2026-11-01T09:00:00');",
            new { id = candidateId, code = "AE-" + family, family });
        connection.Execute(@"
INSERT INTO enrolments (id, public_code, candidate_id, category_id, programme_id, registered_on, status, created_at, updated_at)
VALUES ($id, $code, $candidateId, $categoryId, $programmeId, '2026-11-01', 'active', '2026-11-01T09:00:00', '2026-11-01T09:00:00');",
            new { id = enrolmentId, code = "EN-" + family, candidateId, categoryId = ReferenceIds.CategoryB.ToString(), programmeId = ReferenceIds.ProgrammeB.ToString() });
        return enrolmentId;
    }

    private static void InsertExam(System.Data.IDbConnection connection, string enrolmentId, string examType, string result, Guid userId)
    {
        connection.Execute(@"
INSERT INTO examinations (id, enrolment_id, category_id, exam_type, exam_on, centre_name, attempt_number, result, recorded_by_user_id, created_at)
VALUES ($id, $enrolmentId, $categoryId, $examType, '2026-11-20', 'Oran', 1, $result, $userId, '2026-11-20T15:00:00');",
            new { id = Guid.NewGuid().ToString(), enrolmentId, categoryId = ReferenceIds.CategoryB.ToString(), examType, result, userId = userId.ToString() });
    }

    private static string Phase(System.Data.IDbConnection connection, string enrolmentId)
    {
        return connection.ExecuteScalar<string>("SELECT phase FROM enrolments WHERE id = $id;", new { id = enrolmentId }) ?? "";
    }
}
