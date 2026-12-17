using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class ExamStoreTests
{
    [Fact]
    public void Hours_only_block_an_exam_when_the_school_sets_them_on_the_requirement()
    {
        var editor = Editor(out var candidates, out var userId, out var database);
        var enrolmentId = Enrol(candidates, userId);
        ValidateDocuments(candidates, enrolmentId, userId, "", "");

        Assert.True(editor.Evaluate(enrolmentId, ExamTypes.Code, "2026-12-03").Accepted);

        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute(@"
UPDATE programme_exam_requirements SET theory_minutes_required = 60
WHERE exam_type = 'code' AND programme_id = (SELECT programme_id FROM enrolments WHERE id = $enrolmentId);", new { enrolmentId });
        }

        var decision = editor.Evaluate(enrolmentId, ExamTypes.Code, "2026-12-03");
        Assert.Contains("exam.minutesTheory", decision.Reasons);
        var saved = Pending(editor, enrolmentId, ExamTypes.Code, userId);
        Assert.Contains("exam.minutesTheory", saved.Errors);
        Assert.Equal(0, CountExams(database));
        Assert.Equal("active", Scalar(database, "SELECT status FROM enrolments WHERE id = $id;", enrolmentId));
    }

    [Fact]
    public void A_mandatory_document_that_is_not_validated_blocks_the_exam()
    {
        var editor = Editor(out var candidates, out var userId, out var database);
        var enrolmentId = Enrol(candidates, userId);
        ValidateDocuments(candidates, enrolmentId, userId, "national_id_copy", "");

        var decision = editor.Evaluate(enrolmentId, ExamTypes.Code, "2026-12-03");
        Assert.Contains("exam.document", decision.Reasons);
        Assert.Contains("national_id_copy", decision.Documents.Select(document => document.Code));
        var saved = Pending(editor, enrolmentId, ExamTypes.Code, userId);
        Assert.Contains("exam.document", saved.Errors);
        Assert.Equal(0, CountExams(database));
    }

    [Fact]
    public void An_expired_document_blocks_the_exam()
    {
        var editor = Editor(out var candidates, out var userId, out var database);
        var enrolmentId = Enrol(candidates, userId);
        ValidateDocuments(candidates, enrolmentId, userId, "", "2026-12-01");

        var decision = editor.Evaluate(enrolmentId, ExamTypes.Code, "2026-12-03");
        Assert.Contains("exam.document", decision.Reasons);
        Assert.False(decision.Accepted);
        Assert.Equal(0, CountExams(database));
    }

    [Fact]
    public void Exams_follow_the_phases_and_a_failure_keeps_the_phase()
    {
        var editor = Editor(out var candidates, out var userId, out var database);
        var enrolmentId = Enrol(candidates, userId);
        ValidateDocuments(candidates, enrolmentId, userId, "", "");
        Assert.Equal(Phases.Code, Phase(database, enrolmentId));

        var tooEarly = editor.Evaluate(enrolmentId, ExamTypes.Manoeuvres, "2026-12-03");
        Assert.Contains("exam.phase", tooEarly.Reasons);
        Assert.Contains("exam.phase", Pending(editor, enrolmentId, ExamTypes.Manoeuvres, userId).Errors);

        var first = Pending(editor, enrolmentId, ExamTypes.Code, userId);
        Assert.Empty(first.Errors);
        Assert.Empty(Result(editor, first.Id, enrolmentId, ExamTypes.Code, ExamResults.Failed, userId).Errors);
        Assert.Equal(Phases.Code, Phase(database, enrolmentId));

        var second = Pending(editor, enrolmentId, ExamTypes.Code, userId);
        Assert.Empty(second.Errors);
        Assert.Empty(Result(editor, second.Id, enrolmentId, ExamTypes.Code, ExamResults.Passed, userId).Errors);
        Assert.Equal(Phases.Manoeuvres, Phase(database, enrolmentId));
        Assert.Equal(2, editor.Attempts(enrolmentId).Single(attempt => attempt.Id == second.Id).AttemptNumber);
        Assert.Contains("exam.phase", editor.Evaluate(enrolmentId, ExamTypes.Code, "2026-12-03").Reasons);

        var manoeuvres = Pending(editor, enrolmentId, ExamTypes.Manoeuvres, userId);
        Assert.Empty(manoeuvres.Errors);
        Assert.Empty(Result(editor, manoeuvres.Id, enrolmentId, ExamTypes.Manoeuvres, ExamResults.Passed, userId).Errors);
        Assert.Equal(Phases.Circulation, Phase(database, enrolmentId));

        // The licence exam needs the programme paid in full.
        Assert.Contains("exam.balanceLicence", Pending(editor, enrolmentId, ExamTypes.Circulation, userId).Errors);
        TestSchool.PayInFull(database, enrolmentId, userId);
        var circulation = Pending(editor, enrolmentId, ExamTypes.Circulation, userId);
        Assert.Empty(circulation.Errors);
        Assert.Empty(Result(editor, circulation.Id, enrolmentId, ExamTypes.Circulation, ExamResults.Passed, userId).Errors);
        Assert.Equal(Phases.Licensed, Phase(database, enrolmentId));
        Assert.Equal("passed", Scalar(database, "SELECT status FROM enrolments WHERE id = $id;", enrolmentId));
        Assert.Contains("exam.phase", editor.Evaluate(enrolmentId, ExamTypes.Circulation, "2026-12-03").Reasons);
    }

    [Fact]
    public void Setting_a_phase_by_hand_is_audited_and_unknown_phases_are_refused()
    {
        var editor = Editor(out var candidates, out var userId, out var database);
        var enrolmentId = Enrol(candidates, userId);

        Assert.Contains("exam.phaseInvalid", editor.SetPhase(enrolmentId, "parking", userId, "2026-12-03T10:00:00"));
        Assert.Equal(Phases.Code, Phase(database, enrolmentId));

        Assert.Empty(editor.SetPhase(enrolmentId, Phases.Circulation, userId, "2026-12-03T10:00:00"));
        Assert.Equal(Phases.Circulation, Phase(database, enrolmentId));
        Assert.Equal("1", Scalar(database, "SELECT COUNT(*) FROM audit_events WHERE operation = 'enrolment.phase' AND entity_id = $id;", enrolmentId));
    }

    internal static ExamEditor Editor(out SqliteCandidateStore candidates, out Guid userId, out string database)
    {
        database = TestSchool.Create(out userId);
        candidates = new SqliteCandidateStore(database);
        return new ExamEditor(new SqliteExamStore(database));
    }

    internal static string Enrol(SqliteCandidateStore candidates, Guid userId, string family = "Benali", string sex = "M")
    {
        var candidateId = candidates.Register(new CandidateDraft
        {
            FamilyName = family,
            GivenName = "Amine",
            ArabicFamilyName = "بن علي",
            ArabicGivenName = "أمين",
            BirthDate = "02/01/2000",
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Oran",
            Sex = sex,
            CategoryId = ReferenceIds.CategoryB.ToString()
        }, userId, "2026-12-03T09:00:00");
        return candidates.Load(candidateId).Enrolments[0].Id;
    }

    internal static void ValidateDocuments(SqliteCandidateStore candidates, string enrolmentId, Guid userId, string leaveCode, string expiryOn)
    {
        var candidateId = candidates.Load(CandidateIdOf(candidates, enrolmentId)).Id;
        var file = candidates.Load(candidateId);
        foreach (var document in file.Enrolments.Single(enrolment => enrolment.Id == enrolmentId).Documents.Where(document => document.Mandatory))
        {
            if (document.Code == leaveCode)
            {
                continue;
            }

            var expiry = document.Code == "medical_certificate" ? expiryOn : "";
            candidates.SetDocumentStatus(document.Id, DocumentStatuses.Validated, expiry, userId, "2026-12-03T10:00:00");
        }
    }

    internal static string Phase(string database, string enrolmentId)
    {
        return Scalar(database, "SELECT phase FROM enrolments WHERE id = $id;", enrolmentId);
    }

    internal static string Scalar(string database, string sql, string id)
    {
        using var connection = SqliteSession.Open(database);
        return Convert.ToString(connection.ExecuteScalar(sql, new { id }), System.Globalization.CultureInfo.InvariantCulture) ?? "";
    }

    private static string CandidateIdOf(SqliteCandidateStore candidates, string enrolmentId)
    {
        return candidates.Search("").Select(summary => summary.Id)
            .First(id => candidates.Load(id).Enrolments.Any(enrolment => enrolment.Id == enrolmentId));
    }

    private static ExamSaveResult Pending(ExamEditor editor, string enrolmentId, string examType, Guid userId)
    {
        return editor.Save("", new ExamDraft
        {
            EnrolmentId = enrolmentId,
            ExamType = examType,
            Result = ExamResults.Pending,
            ExamDate = "07/12/2026",
            CentreName = "Centre d'Oran"
        }, userId, "2026-12-03", "2026-12-07T12:00:00");
    }

    private static ExamSaveResult Result(ExamEditor editor, string examId, string enrolmentId, string examType, string result, Guid userId)
    {
        return editor.Save(examId, new ExamDraft
        {
            EnrolmentId = enrolmentId,
            ExamType = examType,
            Result = result,
            ExamDate = "07/12/2026",
            CentreName = "Centre d'Oran"
        }, userId, "2026-12-03", "2026-12-07T13:00:00");
    }

    private static long CountExams(string database)
    {
        using var connection = SqliteSession.Open(database);
        return connection.ExecuteScalar<long>("SELECT COUNT(*) FROM examinations;");
    }
}

/// <summary>A migrated school database with its first administrator, shared by the exam tests.</summary>
internal static class TestSchool
{
    public static string Create(out Guid userId)
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-exams-" + Guid.NewGuid().ToString("N")));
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
            BackupFolder = Path.Combine(Path.GetTempPath(), "autoecole-backup-" + Guid.NewGuid().ToString("N"))
        };
        accounts.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
        userId = new SignInService(accounts).SignIn(request.Username, request.Password)!.UserId;
        return paths.DatabaseFile;
    }

    /// <summary>Pays what the enrolment owes (its programme price first of all), as the licence exam requires.</summary>
    public static void PayInFull(string database, string enrolmentId, Guid userId)
    {
        var ledger = new LedgerEditor(new SqliteLedgerStore(database));
        var balance = ledger.Statement(enrolmentId).BalanceMinor;
        if (balance <= 0)
        {
            return;
        }

        var cash = ledger.Methods().Single(method => method.Code == "cash").Id;
        Assert.Empty(ledger.Post(new LedgerDraft { EnrolmentId = enrolmentId, Kind = LedgerKinds.Payment, AmountMinor = balance, OccurredOn = "01/12/2026", PaymentMethodId = cash }, userId, "2026-12-01T09:00:00").Errors);
    }
}
