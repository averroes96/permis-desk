using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class ExamSessionStoreTests
{
    [Fact]
    public void Enrolling_fills_lists_up_to_the_setting_and_takes_the_exam_of_the_current_phase()
    {
        var sessions = Sessions(out var candidates, out var userId, out var database);
        SetMaxPerList(database, 2);
        var sessionId = NewSession(sessions, userId);
        var ids = new[] { Ready(candidates, userId, "Benali", "M"), Ready(candidates, userId, "Hamidi", "F"), Ready(candidates, userId, "Rahmani", "M") };

        foreach (var id in ids)
        {
            Assert.Empty(sessions.Enrol(sessionId, id, userId, "2026-12-10", "2026-12-10T09:00:00").Errors);
        }

        var session = sessions.Load(sessionId)!;
        Assert.Equal(new[] { 1, 2 }, session.Lists.Select(list => list.ListNumber));
        Assert.Equal(new[] { 1, 2 }, session.Lists[0].Entries.Select(entry => entry.Position));
        Assert.Single(session.Lists[1].Entries);
        Assert.All(session.Lists.SelectMany(list => list.Entries), entry =>
        {
            Assert.Equal(ExamTypes.Code, entry.ExamType);
            Assert.Equal(ExamResults.Pending, entry.Result);
            Assert.Equal("", entry.LastExamOn);
            Assert.Equal("B", entry.CategoryCode);
            Assert.Equal(ExamStoreTests.Scalar(database, "SELECT candidate_id FROM enrolments WHERE id = $id;", entry.EnrolmentId), entry.CandidateId);
        });
        Assert.Equal("exam_ready", ExamStoreTests.Scalar(database, "SELECT status FROM enrolments WHERE id = $id;", ids[0]));

        Assert.Contains("session.duplicate", sessions.Enrol(sessionId, ids[0], userId, "2026-12-10", "2026-12-10T09:05:00").Errors);
        Assert.Equal(3, sessions.Sessions("2026-12-01").Single().CandidateCount);
    }

    [Fact]
    public void An_ineligible_candidate_is_refused_and_nothing_is_written()
    {
        var sessions = Sessions(out var candidates, out var userId, out var database);
        var sessionId = NewSession(sessions, userId);
        var enrolmentId = ExamStoreTests.Enrol(candidates, userId);
        ExamStoreTests.ValidateDocuments(candidates, enrolmentId, userId, "medical_certificate", "");

        var refused = sessions.Enrol(sessionId, enrolmentId, userId, "2026-12-10", "2026-12-10T09:00:00");
        Assert.Contains("exam.document", refused.Errors);
        Assert.Equal("0", ExamStoreTests.Scalar(database, "SELECT COUNT(*) FROM examinations WHERE enrolment_id = $id;", enrolmentId));
        Assert.Empty(sessions.Load(sessionId)!.Lists);
    }

    [Fact]
    public void Results_move_passed_candidates_on_and_fill_the_model_01_summary()
    {
        var sessions = Sessions(out var candidates, out var userId, out var database);
        var first = NewSession(sessions, userId);
        var man = Ready(candidates, userId, "Benali", "M");
        var woman = Ready(candidates, userId, "Hamidi", "F");
        var absent = Ready(candidates, userId, "Rahmani", "M");
        var manExam = sessions.Enrol(first, man, userId, "2026-12-10", "2026-12-10T09:00:00").Id;
        var womanExam = sessions.Enrol(first, woman, userId, "2026-12-10", "2026-12-10T09:00:00").Id;
        var absentExam = sessions.Enrol(first, absent, userId, "2026-12-10", "2026-12-10T09:00:00").Id;

        Assert.Contains("exam.resultInvalid", sessions.RecordResult(manExam, "maybe", "2026-12-16T15:00:00").Errors);
        Assert.Empty(sessions.RecordResult(manExam, ExamResults.Passed, "2026-12-16T15:00:00").Errors);
        Assert.Empty(sessions.RecordResult(womanExam, ExamResults.Failed, "2026-12-16T15:00:00").Errors);
        Assert.Equal(SessionStatuses.Deposited, sessions.Load(first)!.Status);
        Assert.Empty(sessions.RecordResult(absentExam, ExamResults.Absent, "2026-12-16T15:00:00").Errors);

        Assert.Equal(Phases.Manoeuvres, ExamStoreTests.Phase(database, man));
        Assert.Equal(Phases.Code, ExamStoreTests.Phase(database, woman));
        Assert.Equal(Phases.Code, ExamStoreTests.Phase(database, absent));

        var session = sessions.Load(first)!;
        Assert.Equal(SessionStatuses.Completed, session.Status);
        var tally = ExamSessionRules.Tally(session);
        var code = tally.Single(row => row.ExamType == ExamTypes.Code);
        Assert.Equal((1, 1, 1, 0), (code.ExaminedMen, code.ExaminedWomen, code.PassedMen, code.PassedWomen));
        var total = tally.Single(row => row.ExamType == "total");
        Assert.Equal((1, 1, 1, 0), (total.ExaminedMen, total.ExaminedWomen, total.PassedMen, total.PassedWomen));
        Assert.Contains("session.closed", sessions.Enrol(first, woman, userId, "2026-12-17", "2026-12-17T09:00:00").Errors);

        var second = sessions.Save("", new ExamSessionDraft
        {
            CategoryId = ReferenceIds.CategoryB.ToString(),
            CentreName = "Chlef",
            ExamDate = "23/12/2026"
        }, userId, "2026-12-17T09:00:00").Id;
        Assert.Equal(SessionStatuses.Draft, sessions.Load(second)!.Status);
        var retry = sessions.Enrol(second, woman, userId, "2026-12-17", "2026-12-17T09:00:00");
        var mover = sessions.Enrol(second, man, userId, "2026-12-17", "2026-12-17T09:00:00");
        Assert.Empty(retry.Errors);
        Assert.Empty(mover.Errors);
        var entries = sessions.Load(second)!.Lists.Single().Entries;
        Assert.Equal("2026-12-16", entries.Single(entry => entry.EnrolmentId == woman).LastExamOn);
        Assert.Equal(ExamTypes.Manoeuvres, entries.Single(entry => entry.EnrolmentId == man).ExamType);

        Assert.Empty(sessions.Withdraw(mover.Id, "2026-12-18T09:00:00").Errors);
        Assert.Single(sessions.Load(second)!.Lists.Single().Entries);
        Assert.Contains("session.notPending", sessions.Withdraw(manExam, "2026-12-18T09:00:00").Errors);
    }

    [Fact]
    public void A_session_needs_a_centre_and_valid_dates()
    {
        var sessions = Sessions(out _, out var userId, out _);
        var missing = sessions.Save("", new ExamSessionDraft { CategoryId = ReferenceIds.CategoryB.ToString(), ExamDate = "16/12/2026" }, userId, "2026-12-10T09:00:00");
        Assert.Contains("session.required", missing.Errors);
        var badDate = sessions.Save("", new ExamSessionDraft
        {
            CategoryId = ReferenceIds.CategoryB.ToString(),
            CentreName = "Chlef",
            ExamDate = "2026-12-16",
            DepositDate = "31/02/2026"
        }, userId, "2026-12-10T09:00:00");
        Assert.Contains("session.date", badDate.Errors);
        Assert.Contains("session.depositDate", badDate.Errors);
        Assert.Empty(sessions.Sessions("2000-01-01"));
    }

    [Fact]
    public void A_candidates_sex_and_delegation_file_are_kept()
    {
        Sessions(out var candidates, out var userId, out _);
        var editor = new CandidateEditor(candidates);
        var draft = new CandidateDraft
        {
            FamilyName = "Hamidi",
            GivenName = "Lina",
            BirthDate = "11/03/2005",
            Phone = "0555000001",
            AddressLine = "Rue 2",
            Commune = "Chlef",
            Sex = "X",
            CategoryId = ReferenceIds.CategoryB.ToString()
        };
        Assert.Contains("candidate.sex", editor.Register(draft, userId, "2026-12-10T09:00:00", out _));

        draft.Sex = Sexes.Female;
        Assert.Empty(editor.Register(draft, userId, "2026-12-10T09:00:00", out var candidateId));
        var enrolmentId = candidates.Load(candidateId).Enrolments[0].Id;
        Assert.Contains("candidate.delegationDate", editor.SetDelegationFile(enrolmentId, "15204/26", "2026-10-20", "2026-12-10T09:05:00"));
        Assert.Empty(editor.SetDelegationFile(enrolmentId, " 15204/26 ", "20/10/2026", "2026-12-10T09:05:00"));

        var file = candidates.Load(candidateId);
        Assert.Equal(Sexes.Female, file.Sex);
        Assert.Equal("15204/26", file.Enrolments[0].DelegationFileNumber);
        Assert.Equal("2026-10-20", file.Enrolments[0].DelegationFiledOn);
        Assert.Equal(Phases.Code, file.Enrolments[0].Phase);
    }

    internal static ExamSessionEditor Sessions(out SqliteCandidateStore candidates, out Guid userId, out string database)
    {
        database = TestSchool.Create(out userId);
        candidates = new SqliteCandidateStore(database);
        return new ExamSessionEditor(new SqliteExamSessionStore(database));
    }

    internal static string NewSession(ExamSessionEditor sessions, Guid userId)
    {
        var saved = sessions.Save("", new ExamSessionDraft
        {
            CategoryId = ReferenceIds.CategoryB.ToString(),
            CentreName = "Chlef",
            ExamDate = "16/12/2026",
            DepositDate = "13/12/2026"
        }, userId, "2026-12-10T08:00:00");
        Assert.Empty(saved.Errors);
        return saved.Id;
    }

    internal static string Ready(SqliteCandidateStore candidates, Guid userId, string family, string sex)
    {
        var enrolmentId = ExamStoreTests.Enrol(candidates, userId, family, sex);
        ExamStoreTests.ValidateDocuments(candidates, enrolmentId, userId, "", "");
        return enrolmentId;
    }

    internal static void SetMaxPerList(string database, int max)
    {
        using var connection = SqliteSession.Open(database);
        connection.Execute("UPDATE school_settings SET value = $max WHERE key = 'exam.max_per_list';", new { max = max.ToString(System.Globalization.CultureInfo.InvariantCulture) });
    }
}
