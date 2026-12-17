using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class OfficeStoreTests
{
    [Fact]
    public void Dashboard_counts_match_the_fixture()
    {
        var office = Fixture(out var userId, out var readyEnrolment, out var database);
        var counts = office.Dashboard("2026-12-03");

        Assert.Equal(2, counts.TotalCandidates);
        Assert.Equal(2, counts.ActiveCandidates);
        Assert.Equal(1, counts.IncompleteDocuments);
        Assert.Equal(1, counts.TodaysLessons);
        Assert.Equal(1, counts.UpcomingExams);
        Assert.Equal(1, counts.TrainingComplete);
        Assert.Equal(50000, counts.MonthPaymentsMinor);
        Assert.Equal(100000, counts.OutstandingMinor);
        Assert.Equal(1, counts.VehicleReminders);
        Assert.Equal(2, counts.Reminders);
        Assert.Equal(userId, userId);
        Assert.False(string.IsNullOrEmpty(readyEnrolment));
        Assert.False(string.IsNullOrEmpty(database));
    }

    [Fact]
    public void A_receipt_keeps_the_payment_amount_the_balance_and_the_Arabic_name()
    {
        var office = Fixture(out var userId, out var enrolmentId, out var database);
        string paymentId;
        using (var connection = SqliteSession.Open(database))
        {
            paymentId = connection.ExecuteScalar<string>("SELECT id FROM financial_transactions WHERE kind = 'payment';") ?? "";
        }

        var first = office.IssueReceipt(paymentId, "ar", userId, "2026-12-03T15:00:00");
        var second = office.IssueReceipt(paymentId, "fr", userId, "2026-12-03T16:00:00");

        Assert.Equal(50000, first.AmountMinor);
        Assert.Equal(100000, first.BalanceMinor);
        Assert.Contains("بن علي", first.Fields.Single(field => field.CaptionKey == "doc.arabicName").Value);
        Assert.Equal("REC-1", first.Number);
        Assert.Equal("ar", first.Language);
        Assert.Equal(first.Number, second.Number);
        Assert.Equal("fr", second.Language);
        Assert.Equal("Documents/Receipts/REC-1.pdf", first.RelativePath);
        Assert.Equal("Documents/Receipts/REC-1-fr.pdf", second.RelativePath);
        Assert.Equal("DZD", new SqliteOfficeStore(database).Receipt(paymentId).CurrencyCode);
    }

    [Fact]
    public void The_receipt_preview_numbers_nothing_and_the_cash_journal_is_in_its_own_language()
    {
        var office = Fixture(out var userId, out var enrolmentId, out var database);
        string paymentId;
        using (var connection = SqliteSession.Open(database))
        {
            paymentId = connection.ExecuteScalar<string>("SELECT id FROM financial_transactions WHERE kind = 'payment';") ?? "";
        }

        var preview = office.PreviewReceipt(paymentId, "ar");
        Assert.Equal("", preview.Number);
        Assert.Equal("ar", preview.Language);
        using (var connection = SqliteSession.Open(database))
        {
            Assert.Equal(0, connection.ExecuteScalar<long>("SELECT COUNT(*) FROM receipts;"));
        }

        var issued = office.IssueReceipt(paymentId, "fr", userId, "2026-12-03T15:00:00");
        Assert.Equal("REC-1", issued.Number);
        Assert.Equal("REC-1", office.PreviewReceipt(paymentId, "ar").Number);
        Assert.Equal("ar", office.PreviewReceipt(paymentId, "ar").Language);

        var ledger = new LedgerEditor(new SqliteLedgerStore(database));
        var rows = ledger.Journal(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        var journal = office.CashJournal(rows, new DateTime(2026, 12, 1), new DateTime(2026, 12, 7), "ar");
        Assert.Equal(DocumentKinds.CashJournal, journal.Kind);
        Assert.True(journal.RightToLeft);
        Assert.Equal(rows.Count, journal.Rows.Count);
        Assert.Equal(6, journal.ColumnKeys.Count);
        Assert.Equal("01/12/2026 – 07/12/2026", journal.Fields.Single(field => field.CaptionKey == "doc.period").Value);
        Assert.Contains(journal.Rows, row => row[3].StartsWith("دفع", StringComparison.Ordinal) || row[3].Contains("دفعة"));
    }

    private static OfficeEditor Fixture(out Guid userId, out string readyEnrolment, out string database)
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m10-" + Guid.NewGuid().ToString("N")));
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
        database = paths.DatabaseFile;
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
        }, userId, "2026-12-01T08:00:00"));

        var candidates = new SqliteCandidateStore(database);
        var readyId = candidates.Register(Person("Benali", "Amine", "بن علي", "أمين"), userId, "2026-12-01T09:00:00");
        readyEnrolment = candidates.Load(readyId).Enrolments[0].Id;
        foreach (var document in candidates.Load(readyId).Enrolments[0].Documents.Where(document => document.Mandatory))
        {
            candidates.SetDocumentStatus(document.Id, DocumentStatuses.Validated, "", userId, "2026-12-01T09:30:00");
        }

        candidates.Register(Person("Cherif", "Lina", "شريف", "لينا"), userId, "2026-12-01T09:10:00");
        var fleetStore = new SqliteFleetStore(database);
        var fleet = new FleetEditor(fleetStore);
        var instructor = fleet.SaveInstructor("", new InstructorDraft
        {
            FamilyName = "Kaci",
            GivenName = "Yanis",
            Phone = "0555111222",
            AddressLine = "Rue 2",
            Qualifications = "B",
            EmploymentStatus = "active",
            CategoryIds = new List<string> { ReferenceIds.CategoryB.ToString() }
        }, out var instructorId);
        Assert.Empty(instructor);
        var vehicle = fleet.SaveVehicle("", new VehicleDraft
        {
            RegistrationNumber = "11111-116-16",
            Brand = "Renault",
            Model = "Clio",
            VehicleType = "Voiture",
            Transmission = "manual",
            InsuranceExpiresOn = "20/12/2026",
            Status = "available",
            CategoryIds = new List<string> { ReferenceIds.CategoryB.ToString() }
        }, out var vehicleId);
        Assert.Empty(vehicle);
        var lessons = new LessonEditor(new SqliteLessonStore(database), fleetStore);
        Assert.Empty(Lesson(lessons, readyEnrolment, instructorId, vehicleId, LessonTypes.Theory, "", "01/12/2026", "08:00", "09:00"));
        Assert.Empty(Lesson(lessons, readyEnrolment, instructorId, vehicleId, LessonTypes.Practical, vehicleId, "01/12/2026", "10:00", "11:00"));
        Assert.Empty(Lesson(lessons, readyEnrolment, instructorId, vehicleId, LessonTypes.Theory, "", "03/12/2026", "08:00", "09:00", LessonStatuses.Scheduled));

        var ledger = new LedgerEditor(new SqliteLedgerStore(database));
        var cash = ledger.Methods().Single(method => method.Code == "cash").Id;
        Assert.Empty(ledger.Post(new LedgerDraft
        {
            EnrolmentId = readyEnrolment,
            Kind = LedgerKinds.Charge,
            ChargeCode = "registration_fee",
            AmountMinor = 150000,
            OccurredOn = "03/12/2026"
        }, userId, "2026-12-03T11:00:00").Errors);
        Assert.Empty(ledger.Post(new LedgerDraft
        {
            EnrolmentId = readyEnrolment,
            Kind = LedgerKinds.Payment,
            AmountMinor = 50000,
            OccurredOn = "03/12/2026",
            PaymentMethodId = cash
        }, userId, "2026-12-03T11:05:00").Errors);

        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute(@"
INSERT INTO examinations (
    id, enrolment_id, category_id, exam_type, exam_on, centre_name, attempt_number, result, recorded_by_user_id, created_at
)
SELECT $id, id, category_id, 'theory', '2026-12-10', 'Centre d''Oran', 1, 'pending', $userId, '2026-12-03T12:00:00'
FROM enrolments WHERE id = $enrolmentId;", new { id = Guid.NewGuid().ToString(), userId = userId.ToString(), enrolmentId = readyEnrolment });
        }

        var store = new SqliteOfficeStore(database);
        return new OfficeEditor(store, store);
    }

    private static CandidateDraft Person(string family, string given, string arabicFamily, string arabicGiven)
    {
        return new CandidateDraft
        {
            FamilyName = family,
            GivenName = given,
            ArabicFamilyName = arabicFamily,
            ArabicGivenName = arabicGiven,
            BirthDate = "02/01/2000",
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Oran",
            CategoryId = ReferenceIds.CategoryB.ToString()
        };
    }

    private static IReadOnlyList<string> Lesson(LessonEditor lessons, string enrolmentId, string instructorId, string vehicleId, string type, string vehicle, string date, string start, string end, string status = LessonStatuses.Completed)
    {
        return lessons.Save("", new LessonDraft
        {
            EnrolmentId = enrolmentId,
            InstructorId = instructorId,
            VehicleId = type == LessonTypes.Practical ? vehicle : "",
            LessonType = type,
            Status = status,
            LessonDate = date,
            StartsAt = start,
            EndsAt = end
        }, "2026-12-03T10:00:00").Errors;
    }
}
