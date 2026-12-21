using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

/// <summary>Annex 04: the "registered at the school" date the manager can type, and the history the school may write by hand.</summary>
public class TrainingCardOptionsTests
{
    private const string Saved = "2026-12-10T09:00:00";

    [Fact]
    public void The_school_registration_date_defaults_to_the_day_the_candidate_was_created_until_one_is_typed()
    {
        var sessions = ExamSessionStoreTests.Sessions(out var candidates, out var userId, out var database);
        var enrolmentId = ExamStoreTests.Enrol(candidates, userId);
        var editor = new CandidateEditor(candidates);

        // The enrolment is opened later than the file was created (a second course): the default is still the file's day.
        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute("UPDATE enrolments SET registered_on = '2026-12-08' WHERE id = $enrolmentId;", new { enrolmentId });
        }

        var file = Open(candidates, enrolmentId, out var enrolment);
        Assert.Equal("2026-12-03", file.CreatedOn);
        Assert.Equal("", enrolment.SchoolRegisteredOn);
        Assert.Equal("2026/12/03", Card(file, enrolment).RegisteredOn);

        // Typed by the manager.
        Assert.Empty(editor.SetSchoolRegistration(enrolmentId, "15/11/2026", Saved));
        file = Open(candidates, enrolmentId, out enrolment);
        Assert.Equal("2026-11-15", enrolment.SchoolRegisteredOn);
        Assert.Equal("2026/11/15", Card(file, enrolment).RegisteredOn);
        Assert.Equal("2026-12-08", enrolment.RegisteredOn); // balances, receipts and the board still use the enrolment's own day.

        // Emptied: back to the day the file was created.
        Assert.Empty(editor.SetSchoolRegistration(enrolmentId, "  ", Saved));
        file = Open(candidates, enrolmentId, out enrolment);
        Assert.Equal("", enrolment.SchoolRegisteredOn);
        Assert.Equal("2026/12/03", Card(file, enrolment).RegisteredOn);
    }

    [Fact]
    public void A_school_registration_date_must_be_a_real_day_and_not_in_the_future()
    {
        ExamSessionStoreTests.Sessions(out var candidates, out var userId, out _);
        var enrolmentId = ExamStoreTests.Enrol(candidates, userId);
        var editor = new CandidateEditor(candidates);

        Assert.Equal(new[] { "candidate.schoolRegisteredDate" }, editor.SetSchoolRegistration(enrolmentId, "2026-11-15", Saved));
        Assert.Equal(new[] { "candidate.schoolRegisteredDate" }, editor.SetSchoolRegistration(enrolmentId, "31/02/2026", Saved));
        Assert.Equal(new[] { "candidate.schoolRegisteredDate" }, editor.SetSchoolRegistration(enrolmentId, "11/12/2026", Saved));
        Assert.Empty(editor.SetSchoolRegistration(enrolmentId, "10/12/2026", Saved));
        Open(candidates, enrolmentId, out var enrolment);
        Assert.Equal("2026-12-10", enrolment.SchoolRegisteredOn);
    }

    [Fact]
    public void The_enrolment_card_saves_both_dates_or_neither()
    {
        ExamSessionStoreTests.Sessions(out var candidates, out var userId, out _);
        var enrolmentId = ExamStoreTests.Enrol(candidates, userId);
        var editor = new CandidateEditor(candidates);

        Assert.Equal(new[] { "candidate.schoolRegisteredDate" }, editor.SetEnrolmentDates(enrolmentId, "15204/26", "20/10/2026", "bad", Saved));
        Assert.Equal(new[] { "candidate.delegationDate", "candidate.schoolRegisteredDate" }, editor.SetEnrolmentDates(enrolmentId, "15204/26", "bad", "bad", Saved));
        Open(candidates, enrolmentId, out var enrolment);
        Assert.Equal("", enrolment.DelegationFileNumber);
        Assert.Equal("", enrolment.DelegationFiledOn);
        Assert.Equal("", enrolment.SchoolRegisteredOn);

        Assert.Empty(editor.SetEnrolmentDates(enrolmentId, " 15204/26 ", "20/10/2026", "15/11/2026", Saved));
        Open(candidates, enrolmentId, out enrolment);
        Assert.Equal("15204/26", enrolment.DelegationFileNumber);
        Assert.Equal("2026-10-20", enrolment.DelegationFiledOn);
        Assert.Equal("2026-11-15", enrolment.SchoolRegisteredOn);
    }

    [Fact]
    public void The_card_history_is_filled_from_the_app_unless_the_school_turns_it_off()
    {
        var sessions = ExamSessionStoreTests.Sessions(out _, out _, out _);

        Assert.True(sessions.Settings().TrainingCardFromApp);
        Assert.Empty(sessions.SaveSettings("15", false, "", false));
        Assert.False(sessions.Settings().TrainingCardFromApp);

        // The other rules are untouched, and saving them again without the option keeps the card on its default.
        Assert.Equal(15, sessions.Settings().MaxPerList);
        Assert.Empty(sessions.SaveSettings("15", false, "Chlef", true));
        Assert.True(sessions.Settings().TrainingCardFromApp);
        Assert.Equal("Chlef", sessions.Settings().DefaultCentre);
    }

    private static CandidateFile Open(SqliteCandidateStore candidates, string enrolmentId, out EnrolmentRecord enrolment)
    {
        var id = candidates.Search("").Select(summary => summary.Id)
            .First(candidateId => candidates.Load(candidateId).Enrolments.Any(item => item.Id == enrolmentId));
        var file = candidates.Load(id);
        enrolment = file.Enrolments.Single(item => item.Id == enrolmentId);
        return file;
    }

    private static TrainingCardForm Card(CandidateFile file, EnrolmentRecord enrolment)
    {
        return OfficialForms.TrainingCard(new SchoolHeading { Name = "École" }, file, enrolment, new LessonRecord[0], new ExamRecord[0]);
    }
}
