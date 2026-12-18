using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class CandidateBoardStoreTests
{
    [Fact]
    public void The_board_shows_phase_file_balance_registration_and_last_exam()
    {
        var database = TestSchool.Create(out var userId);
        var candidates = new SqliteCandidateStore(database);
        var sessions = new ExamSessionEditor(new SqliteExamSessionStore(database));
        var board = new SqliteCandidateBoardStore(database);

        var ready = ExamStoreTests.Enrol(candidates, userId, "Benali", "M");
        ExamStoreTests.ValidateDocuments(candidates, ready, userId, "", "");
        var failing = ExamStoreTests.Enrol(candidates, userId, "Hamidi", "F");
        ExamStoreTests.ValidateDocuments(candidates, failing, userId, "", "");
        var incomplete = ExamStoreTests.Enrol(candidates, userId, "Rahmani", "M");
        ExamStoreTests.ValidateDocuments(candidates, incomplete, userId, "medical_certificate", "");
        Assert.Empty(new CandidateEditor(candidates).SetDelegationFile(failing, "14873/26", "28/09/2026", "2026-12-01T09:00:00"));

        var ledger = new LedgerEditor(new SqliteLedgerStore(database));
        Assert.Empty(ledger.Post(new LedgerDraft
        {
            EnrolmentId = incomplete,
            Kind = LedgerKinds.Charge,
            ChargeCode = "training_package",
            AmountMinor = 4500000,
            OccurredOn = "01/12/2026"
        }, userId, "2026-12-01T09:00:00").Errors);

        var first = sessions.Save("", new ExamSessionDraft { CategoryId = ReferenceIds.CategoryB.ToString(), CentreName = "Chlef", ExamDate = "02/12/2026" }, userId, "2026-11-28T09:00:00").Id;
        var failedExam = sessions.Enrol(first, failing, userId, "2026-11-28", "2026-11-28T09:00:00").Id;
        Assert.Empty(sessions.RecordResult(failedExam, ExamResults.Failed, "2026-12-02T15:00:00").Errors);
        var next = sessions.Save("", new ExamSessionDraft { CategoryId = ReferenceIds.CategoryB.ToString(), CentreName = "Chlef", ExamDate = "16/12/2026" }, userId, "2026-12-10T09:00:00").Id;
        Assert.Empty(sessions.Enrol(next, ready, userId, "2026-12-10", "2026-12-10T09:00:00").Errors);

        var rows = board.Rows();
        var readyRow = rows.Single(row => row.EnrolmentId == ready);
        var failingRow = rows.Single(row => row.EnrolmentId == failing);
        var incompleteRow = rows.Single(row => row.EnrolmentId == incomplete);

        Assert.True(readyRow.IsRegistered);
        Assert.Equal("2026-12-16", readyRow.PendingExamOn);
        Assert.False(CandidateBoardRules.IsReady(readyRow));
        Assert.Equal(("2026-12-02", ExamTypes.Code, ExamResults.Failed), (failingRow.LastExamOn, failingRow.LastExamType, failingRow.LastExamResult));
        Assert.Equal("14873/26", failingRow.DelegationFileNumber);
        Assert.Equal("F", failingRow.Sex);
        Assert.True(CandidateBoardRules.IsReady(failingRow));
        Assert.Equal(1, incompleteRow.MissingDocuments);
        // The programme's price (10 000 + 24 000 DA); a charge for the training package is already in it.
        Assert.Equal(3400000, incompleteRow.BalanceMinor);
        Assert.All(rows, row => Assert.Equal(Phases.Code, row.Phase));

        Assert.Equal(new[] { failing }, CandidateBoardRules.Visible(rows, Phases.Code, BoardFilters.Ready, "").Select(row => row.EnrolmentId));
        Assert.Equal(new[] { failing }, CandidateBoardRules.Visible(rows, Phases.Code, BoardFilters.Failed, "").Select(row => row.EnrolmentId));
        Assert.Equal(new[] { incomplete }, CandidateBoardRules.Visible(rows, Phases.Code, BoardFilters.Blocked, "").Select(row => row.EnrolmentId));
        Assert.Single(CandidateBoardRules.Visible(rows, Phases.Code, BoardFilters.All, "14873"));
        Assert.Equal(3, CandidateBoardRules.Visible(rows, Phases.Code, BoardFilters.All, "بن علي").Count);
        Assert.Empty(CandidateBoardRules.Visible(rows, Phases.Manoeuvres, BoardFilters.All, ""));

        var readyExam = sessions.Load(next)!.Lists.Single().Entries.Single().ExaminationId;
        Assert.Empty(sessions.RecordResult(readyExam, ExamResults.Passed, "2026-12-16T15:00:00").Errors);
        var moved = board.Rows().Single(row => row.EnrolmentId == ready);
        Assert.Equal(Phases.Manoeuvres, moved.Phase);
        Assert.False(moved.IsRegistered);
        Assert.Equal(ExamResults.Passed, moved.LastExamResult);
    }
}
