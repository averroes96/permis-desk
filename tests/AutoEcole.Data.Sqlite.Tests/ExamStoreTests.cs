using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class ExamStoreTests
{
    [Fact]
    public void Missing_minutes_block_a_pending_exam_and_write_nothing()
    {
        var editor = Editor(out var candidates, out _, out var userId, out var database);
        var enrolmentId = Enrol(candidates, userId);
        var decision = editor.Evaluate(enrolmentId, LessonTypes.Theory, "2026-12-03");
        Assert.Contains("exam.minutesTheory", decision.Reasons);
        Assert.False(decision.Accepted);

        var saved = Pending(editor, enrolmentId, LessonTypes.Theory, userId);
        Assert.Contains("exam.minutesTheory", saved.Errors);
        Assert.Equal(0, CountExams(database));
        Assert.Equal("active", EnrolmentStatus(database, enrolmentId));
    }

    [Fact]
    public void A_mandatory_document_that_is_not_validated_blocks_the_exam()
    {
        var editor = Editor(out var candidates, out var lessons, out var userId, out var database);
        ShortenProgramme(database);
        var enrolmentId = Enrol(candidates, userId);
        Complete(lessons, enrolmentId, LessonTypes.Theory);
        Complete(lessons, enrolmentId, LessonTypes.Practical);
        ValidateDocuments(candidates, enrolmentId, userId, "national_id_copy", "");

        var decision = editor.Evaluate(enrolmentId, LessonTypes.Practical, "2026-12-03");
        Assert.Contains("exam.document", decision.Reasons);
        Assert.Contains("national_id_copy", decision.Documents.Select(document => document.Code));
        var saved = Pending(editor, enrolmentId, LessonTypes.Practical, userId);
        Assert.Contains("exam.document", saved.Errors);
        Assert.Equal(0, CountExams(database));
    }

    [Fact]
    public void An_expired_document_blocks_the_exam()
    {
        var editor = Editor(out var candidates, out var lessons, out var userId, out var database);
        ShortenProgramme(database);
        var enrolmentId = Enrol(candidates, userId);
        Complete(lessons, enrolmentId, LessonTypes.Theory);
        Complete(lessons, enrolmentId, LessonTypes.Practical);
        ValidateDocuments(candidates, enrolmentId, userId, "", "2026-12-01");

        var decision = editor.Evaluate(enrolmentId, LessonTypes.Theory, "2026-12-03");
        Assert.Contains("exam.document", decision.Reasons);
        Assert.False(decision.Accepted);
        Assert.Equal(0, CountExams(database));
    }

    [Fact]
    public void A_passed_theory_attempt_does_not_make_the_practical_exam_eligible_unless_that_requirement_says_so()
    {
        var editor = Editor(out var candidates, out var lessons, out var userId, out var database);
        ShortenProgramme(database);
        var enrolmentId = Enrol(candidates, userId);
        Complete(lessons, enrolmentId, LessonTypes.Theory);
        ValidateDocuments(candidates, enrolmentId, userId, "", "");

        var theory = Pending(editor, enrolmentId, LessonTypes.Theory, userId);
        Assert.Empty(theory.Errors);
        var passed = editor.Save(theory.Id, new ExamDraft
        {
            EnrolmentId = enrolmentId,
            ExamType = LessonTypes.Theory,
            Result = ExamResults.Passed,
            ExamDate = "07/12/2026",
            CentreName = "Centre d'Oran"
        }, userId, "2026-12-03", "2026-12-07T12:00:00");
        Assert.Empty(passed.Errors);

        var blocked = editor.Evaluate(enrolmentId, LessonTypes.Practical, "2026-12-03");
        Assert.Contains("exam.minutesPractical", blocked.Reasons);
        Assert.False(blocked.Accepted);
        var refused = Pending(editor, enrolmentId, LessonTypes.Practical, userId);
        Assert.Contains("exam.minutesPractical", refused.Errors);
        Assert.Equal(1, CountExams(database));

        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute(@"
UPDATE programme_exam_requirements
SET theory_minutes_required = 60, practical_minutes_required = 0
WHERE exam_type = 'practical'
  AND programme_id = (SELECT programme_id FROM enrolments WHERE id = $enrolmentId);", new { enrolmentId });
        }

        editor.Save(theory.Id, new ExamDraft
        {
            EnrolmentId = enrolmentId,
            ExamType = LessonTypes.Theory,
            Result = ExamResults.Cancelled,
            ExamDate = "07/12/2026",
            CentreName = "Centre d'Oran"
        }, userId, "2026-12-03", "2026-12-07T13:00:00");
        var allowed = editor.Evaluate(enrolmentId, LessonTypes.Practical, "2026-12-03");
        Assert.True(allowed.Accepted);

        var practical = Pending(editor, enrolmentId, LessonTypes.Practical, userId);
        Assert.Empty(practical.Errors);
        Assert.Equal("exam_ready", EnrolmentStatus(database, enrolmentId));
        Assert.Equal(1, editor.Attempts(enrolmentId).Single(attempt => attempt.ExamType == LessonTypes.Practical).AttemptNumber);
    }

    private static string LastDatabase = "";

    private static ExamEditor Editor(out SqliteCandidateStore candidates, out LessonEditor lessons, out Guid userId, out string database)
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m8-" + Guid.NewGuid().ToString("N")));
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
        candidates = new SqliteCandidateStore(paths.DatabaseFile);
        var fleetStore = new SqliteFleetStore(paths.DatabaseFile);
        lessons = new LessonEditor(new SqliteLessonStore(paths.DatabaseFile), fleetStore);
        database = paths.DatabaseFile;
        LastDatabase = database;
        return new ExamEditor(new SqliteExamStore(database));
    }

    private static void ShortenProgramme(string database)
    {
        var programmes = new SqliteProgrammeStore(database);
        var current = programmes.CurrentProgrammes().Single(programme => programme.CategoryCode == "B");
        Assert.Empty(new ProgrammeEditor(programmes).Save(current.CategoryId, new ProgrammeSave
        {
            TheoryMinutes = 60,
            PracticalMinutes = 60,
            LessonMinutes = 60,
            Documents = current.Documents.Select(document => new DocumentLine
            {
                TypeId = document.TypeId,
                Code = document.Code,
                LabelFr = document.LabelFr,
                LabelAr = document.LabelAr,
                Mandatory = document.Mandatory
            }).ToList()
        }, null, "2026-12-03T08:00:00"));
    }

    private static string Enrol(SqliteCandidateStore candidates, Guid userId)
    {
        var candidateId = candidates.Register(new CandidateDraft
        {
            FamilyName = "Benali",
            GivenName = "Amine",
            ArabicFamilyName = "بن علي",
            ArabicGivenName = "أمين",
            BirthDate = "02/01/2000",
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Oran",
            CategoryId = ReferenceIds.CategoryB.ToString()
        }, userId, "2026-12-03T09:00:00");
        return candidates.Load(candidateId).Enrolments[0].Id;
    }

    private static void Complete(LessonEditor lessons, string enrolmentId, string lessonType)
    {
        var fleet = new FleetEditor(new SqliteFleetStore(LastDatabase));
        var instructor = fleet.SaveInstructor("", new InstructorDraft
        {
            FamilyName = lessonType,
            GivenName = "Yanis",
            Phone = "0555111222",
            AddressLine = "Rue 2",
            Qualifications = "B",
            EmploymentStatus = "active",
            CategoryIds = new List<string> { ReferenceIds.CategoryB.ToString() },
            Availability = new List<AvailabilityWindow> { new AvailabilityWindow { Weekday = 0, StartsAt = "08:00", EndsAt = "18:00" } }
        }, out var instructorId);
        Assert.Empty(instructor);
        var vehicleId = "";
        if (lessonType == LessonTypes.Practical)
        {
            var vehicle = fleet.SaveVehicle("", new VehicleDraft
            {
                RegistrationNumber = "11111-116-16",
                Brand = "Renault",
                Model = "Clio",
                VehicleType = "Voiture",
                Transmission = "manual",
                Status = "available",
                CategoryIds = new List<string> { ReferenceIds.CategoryB.ToString() }
            }, out vehicleId);
            Assert.Empty(vehicle);
        }

        var start = lessonType == LessonTypes.Theory ? "08:00" : "10:00";
        var end = lessonType == LessonTypes.Theory ? "09:00" : "11:00";
        var saved = lessons.Save("", new LessonDraft
        {
            EnrolmentId = enrolmentId,
            InstructorId = instructorId,
            VehicleId = vehicleId,
            LessonType = lessonType,
            Status = LessonStatuses.Completed,
            LessonDate = "07/12/2026",
            StartsAt = start,
            EndsAt = end
        }, "2026-12-07T12:00:00");
        Assert.Empty(saved.Errors);
    }

    private static void ValidateDocuments(SqliteCandidateStore candidates, string enrolmentId, Guid userId, string leaveCode, string expiryOn)
    {
        var file = candidates.Load(CandidateId(LastDatabase, enrolmentId));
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

    private static long CountExams(string database)
    {
        using var connection = SqliteSession.Open(database);
        return connection.ExecuteScalar<long>("SELECT COUNT(*) FROM examinations;");
    }

    private static string CandidateId(string database, string enrolmentId)
    {
        using var connection = SqliteSession.Open(database);
        return connection.ExecuteScalar<string>("SELECT candidate_id FROM enrolments WHERE id = $id;", new { id = enrolmentId }) ?? "";
    }

    private static string EnrolmentStatus(string database, string enrolmentId)
    {
        using var connection = SqliteSession.Open(database);
        return connection.ExecuteScalar<string>("SELECT status FROM enrolments WHERE id = $id;", new { id = enrolmentId }) ?? "";
    }
}
