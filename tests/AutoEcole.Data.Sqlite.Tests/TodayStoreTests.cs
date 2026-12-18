using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class TodayStoreTests
{
    private const string Today = "2026-12-14";

    [Fact]
    public void Snapshot_counts_today_takings_files_to_check_balances_vehicles_and_exams()
    {
        var exams = ExamStoreTests.Editor(out var candidates, out var userId, out var database);
        var ledger = new LedgerEditor(new SqliteLedgerStore(database));
        var cash = ledger.Methods().Single(method => method.Code == "cash").Id;

        // Benali owes 45 000 DA since 1 November and paid 5 000 today; a second payment today was cancelled.
        var benali = ExamStoreTests.Enrol(candidates, userId, "Benali");
        // Enrolled on 1 November: the programme's price is owed from then.
        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute("UPDATE enrolments SET registered_on = '2026-11-01' WHERE id = $id;", new { id = benali });
        }

        Post(ledger, userId, benali, LedgerKinds.Charge, 4500000, "01/11/2026", chargeCode: "training_package");
        Post(ledger, userId, benali, LedgerKinds.Payment, 500000, "14/12/2026", cash);
        var cancelled = Post(ledger, userId, benali, LedgerKinds.Payment, 200000, "14/12/2026", cash);
        Assert.Empty(ledger.Reverse(cancelled, "14/12/2026", "", userId, "2026-12-14T10:00:00").Errors);

        // Khelifi handed in a medical certificate nobody has checked; owes money only since last week.
        var khelifi = ExamStoreTests.Enrol(candidates, userId, "Khelifi", "F");
        Post(ledger, userId, khelifi, LedgerKinds.Charge, 500000, "10/12/2026", chargeCode: "registration_fee");
        var certificate = ExamStoreTests.Scalar(database, @"
SELECT d.id FROM candidate_documents d JOIN document_types t ON t.id = d.document_type_id
WHERE d.enrolment_id = $id AND t.code = 'medical_certificate';", khelifi);
        candidates.SetDocumentStatus(certificate, DocumentStatuses.Submitted, "", userId, "2026-12-13T09:00:00");

        // Benali's file is complete and booked for the code exam on Thursday.
        ExamStoreTests.ValidateDocuments(candidates, benali, userId, "", "2027-12-01");
        Assert.Empty(exams.Save("", new ExamDraft { EnrolmentId = benali, ExamType = ExamTypes.Code, ExamDate = "17/12/2026", CentreName = "Chlef" }, userId, Today, "2026-12-14T11:00:00").Errors);

        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute(@"
INSERT INTO vehicles (id, registration_number, brand, model, vehicle_type, transmission, insurance_expires_on, inspection_expires_on, status)
VALUES ('v1', '67890-119-31', 'Peugeot', '208', 'car', 'manual', '2026-12-26', '2027-06-01', 'available'),
       ('v2', '12345-120-16', 'Renault', 'Clio', 'car', 'manual', '2027-05-01', NULL, 'available');");
        }

        var snapshot = new SqliteTodayStore(database).Snapshot(Today);

        Assert.Equal(500000, snapshot.PaidTodayMinor);
        Assert.Equal(1, snapshot.PaymentsToday);
        Assert.Equal(1, snapshot.IncompleteFiles);
        var document = Assert.Single(snapshot.DocumentsToCheck);
        Assert.Equal("Khelifi", document.FamilyName);
        Assert.Equal(2, snapshot.Balances.Count);
        var late = Assert.Single(TodayRules.Overdue(snapshot.Balances, Today));
        Assert.Equal("Benali", late.FamilyName);
        // 3 400 000 for the programme (the training package charge is in it), less the 500 000 paid.
        Assert.Equal(2900000, late.BalanceMinor);
        Assert.Equal(43, TodayRules.DaysBetween(late.OwedSince, Today));
        var vehicle = Assert.Single(snapshot.VehicleDeadlines);
        Assert.Equal("insurance", vehicle.Kind);
        Assert.Equal("2026-12-26", vehicle.DueOn);
        var exam = Assert.Single(snapshot.ExamsThisWeek);
        Assert.Equal(ExamTypes.Code, exam.ExamType);
        Assert.Equal("2026-12-17", exam.ExamOn);
    }

    private static string Post(LedgerEditor ledger, Guid userId, string enrolmentId, string kind, long amountMinor, string day, string methodId = "", string chargeCode = "")
    {
        var saved = ledger.Post(new LedgerDraft
        {
            EnrolmentId = enrolmentId,
            Kind = kind,
            ChargeCode = chargeCode,
            AmountMinor = amountMinor,
            OccurredOn = day,
            PaymentMethodId = methodId
        }, userId, "2026-12-14T09:00:00");
        Assert.Empty(saved.Errors);
        return saved.Id;
    }
}
