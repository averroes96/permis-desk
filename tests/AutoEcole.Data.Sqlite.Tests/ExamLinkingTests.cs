using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

/// <summary>Putting candidates on exam sessions: when a session is open, results, payment, list placement.</summary>
public class ExamLinkingTests
{
    [Fact]
    public void A_session_stays_open_until_its_day_and_results_wait_for_that_day()
    {
        var sessions = ExamSessionStoreTests.Sessions(out var candidates, out var userId, out _);
        var sessionId = ExamSessionStoreTests.NewSession(sessions, userId);
        var first = ExamSessionStoreTests.Ready(candidates, userId, "Benali", "M");
        var second = ExamSessionStoreTests.Ready(candidates, userId, "Hamidi", "F");
        var exam = sessions.Enrol(sessionId, first, userId, "2026-12-10", "2026-12-10T09:00:00").Id;

        // A result before the exam day is refused, so the session is never closed early.
        Assert.Contains("exam.resultTooEarly", sessions.RecordResult(exam, ExamResults.Passed, "2026-12-12T09:00:00").Errors);

        // Withdrawing the only candidate leaves an empty session that is still open.
        Assert.Empty(sessions.Withdraw(exam, "2026-12-12T09:00:00").Errors);
        Assert.Equal(SessionStatuses.Deposited, sessions.Load(sessionId)!.Status);
        Assert.Empty(sessions.Enrol(sessionId, second, userId, "2026-12-12", "2026-12-12T09:05:00").Errors);
        Assert.Single(ExamSessionRules.OpenFor(sessions.Sessions("2026-12-12"), "B", "2026-12-12"));

        // On the day, the last result completes it; the next day it takes nobody.
        var secondExam = sessions.Load(sessionId)!.Lists.Single().Entries.Single().ExaminationId;
        Assert.Empty(sessions.RecordResult(secondExam, ExamResults.Failed, "2026-12-16T15:00:00").Errors);
        Assert.Equal(SessionStatuses.Completed, sessions.Load(sessionId)!.Status);
        Assert.Empty(ExamSessionRules.OpenFor(sessions.Sessions("2026-12-17"), "B", "2026-12-17"));
        Assert.Contains("session.closed", sessions.Enrol(sessionId, first, userId, "2026-12-17", "2026-12-17T09:00:00").Errors);
    }

    [Fact]
    public void The_circulation_exam_always_needs_the_account_settled_and_the_others_when_the_school_says_so()
    {
        var sessions = ExamSessionStoreTests.Sessions(out var candidates, out var userId, out var database);
        var sessionId = ExamSessionStoreTests.NewSession(sessions, userId);
        var ledger = new LedgerEditor(new SqliteLedgerStore(database));
        var exams = new ExamEditor(new SqliteExamStore(database));
        var owing = ExamSessionStoreTests.Ready(candidates, userId, "Benali", "M");
        Assert.Empty(ledger.Post(new LedgerDraft { EnrolmentId = owing, Kind = LedgerKinds.Charge, ChargeCode = "training_package", AmountMinor = 4500000, OccurredOn = "01/12/2026" }, userId, "2026-12-01T09:00:00").Errors);

        // Code exam, setting off: the balance does not block.
        Assert.False(sessions.Settings().RequirePaid);
        var code = sessions.Enrol(sessionId, owing, userId, "2026-12-10", "2026-12-10T09:00:00");
        Assert.Empty(code.Errors);
        Assert.Empty(sessions.Withdraw(code.Id, "2026-12-10T09:01:00").Errors);

        // Setting on: it does.
        Assert.Empty(sessions.SaveSettings("15", true));
        Assert.True(sessions.Settings().RequirePaid);
        Assert.Contains("exam.balance", sessions.Enrol(sessionId, owing, userId, "2026-12-10", "2026-12-10T09:02:00").Errors);

        // Circulation, setting off again: still blocked, and the licence cannot be given by hand either.
        Assert.Empty(sessions.SaveSettings("15", false));
        Assert.Empty(exams.SetPhase(owing, Phases.Circulation, userId, "2026-12-10T09:03:00"));
        Assert.Contains("exam.balanceLicence", sessions.Enrol(sessionId, owing, userId, "2026-12-10", "2026-12-10T09:04:00").Errors);
        Assert.Contains("exam.balanceLicence", exams.SetPhase(owing, Phases.Licensed, userId, "2026-12-10T09:05:00"));

        // Paid in full: both go through.
        var cash = ledger.Methods().Single(method => method.Code == "cash").Id;
        Assert.Empty(ledger.Post(new LedgerDraft { EnrolmentId = owing, Kind = LedgerKinds.Payment, AmountMinor = 4500000, OccurredOn = "10/12/2026", PaymentMethodId = cash }, userId, "2026-12-10T09:06:00").Errors);
        Assert.Empty(sessions.Enrol(sessionId, owing, userId, "2026-12-10", "2026-12-10T09:07:00").Errors);
    }

    [Fact]
    public void Placement_is_the_first_list_with_room_and_the_settings_are_checked()
    {
        var sessions = ExamSessionStoreTests.Sessions(out var candidates, out var userId, out var database);
        Assert.Contains("session.maxPerList", sessions.SaveSettings("0", false));
        Assert.Contains("session.maxPerList", sessions.SaveSettings("abc", false));
        Assert.Empty(sessions.SaveSettings("2", false));
        var sessionId = ExamSessionStoreTests.NewSession(sessions, userId);
        foreach (var family in new[] { "Benali", "Hamidi", "Rahmani" })
        {
            Assert.Empty(sessions.Enrol(sessionId, ExamSessionStoreTests.Ready(candidates, userId, family, "M"), userId, "2026-12-10", "2026-12-10T09:00:00").Errors);
        }

        var summary = sessions.Sessions("2026-12-10").Single();
        Assert.Equal(new[] { 2, 1 }, summary.ListSizes);
        Assert.Equal(2, summary.MaxPerList);
        var placement = ExamSessionRules.Placement(summary);
        Assert.Equal(2, placement.ListNumber);
        Assert.Equal(1, placement.Count);
    }
}

public class FormerCandidatesTests
{
    [Fact]
    public void Licensed_and_archived_candidates_leave_the_board_for_the_former_list_and_can_come_back()
    {
        var database = TestSchool.Create(out var userId);
        var candidates = new SqliteCandidateStore(database);
        var editor = new CandidateEditor(candidates);
        var exams = new ExamEditor(new SqliteExamStore(database));
        var board = new SqliteCandidateBoardStore(database);
        var licensed = ExamStoreTests.Enrol(candidates, userId, "Benali");
        var archived = ExamStoreTests.Enrol(candidates, userId, "Hamidi", "F");
        ExamStoreTests.Enrol(candidates, userId, "Rahmani");
        TestSchool.PayInFull(database, licensed, userId);
        Assert.Empty(exams.SetPhase(licensed, Phases.Licensed, userId, "2026-12-10T09:00:00"));
        var archivedCandidate = board.Rows().Single(row => row.EnrolmentId == archived).CandidateId;
        editor.Archive(archivedCandidate, userId, "2026-12-10T09:00:00");

        Assert.Equal(new[] { "Rahmani" }, board.Rows().Select(row => row.FamilyName));
        var former = board.Former();
        Assert.Equal(new[] { "Benali", "Hamidi" }, former.Select(row => row.FamilyName));
        Assert.True(former[0].IsLicensed);
        Assert.True(former[1].IsArchived);
        Assert.Equal("B", former[0].CategoryCode);

        editor.Restore(archivedCandidate, userId, "2026-12-11T09:00:00");
        Assert.Contains(board.Rows(), row => row.EnrolmentId == archived);
    }

    [Fact]
    public void A_search_looks_in_every_phase_and_payment_blocks_follow_the_setting()
    {
        var rows = new[]
        {
            new CandidateBoardRow { FamilyName = "Benali", Phase = Phases.Code, BalanceMinor = 1000 },
            new CandidateBoardRow { FamilyName = "Hamidi", Phase = Phases.Circulation, BalanceMinor = 1000 },
            new CandidateBoardRow { FamilyName = "Rahmani", Phase = Phases.Manoeuvres }
        };

        Assert.Single(CandidateBoardRules.Visible(rows, Phases.Code, BoardFilters.All, "", false));
        Assert.Equal("Hamidi", CandidateBoardRules.Visible(rows, Phases.Code, BoardFilters.All, "hami", false).Single().FamilyName);
        Assert.True(CandidateBoardRules.IsReady(rows[0], false));
        Assert.False(CandidateBoardRules.IsReady(rows[0], true));
        Assert.False(CandidateBoardRules.IsReady(rows[1], false));
        Assert.True(CandidateBoardRules.Matches(rows[1], BoardFilters.Blocked, false));
        Assert.True(CandidateBoardRules.IsReady(rows[2], true));
    }
}
