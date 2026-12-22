using System;
using System.Linq;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

/// <summary>The Code screen's results: saved per enrolment, read back, and only Code-phase candidates listed.</summary>
public class CodeStoreTests
{
    [Fact]
    public void Results_are_saved_and_read_back_for_the_candidates_in_the_code_phase()
    {
        ExamSessionStoreTests.Sessions(out var candidates, out var userId, out var database);
        var learning = ExamStoreTests.Enrol(candidates, userId, "Kaci");
        var driving = ExamStoreTests.Enrol(candidates, userId, "Meziane");
        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute("UPDATE enrolments SET phase = 'manoeuvres' WHERE id = $driving;", new { driving });
        }

        var store = new SqliteCodeStore(database);
        var desk = new CodeDesk(store, CodeBank.Load());

        var learner = Assert.Single(store.Learners());
        Assert.Equal(learning, learner.EnrolmentId);
        Assert.Equal("Kaci", learner.FamilyName);
        Assert.Equal("B", learner.CategoryCode);

        var series = desk.Series("", new Random(5));
        var answers = series.Select((question, index) => index == 0 ? (question.Correct + 1) % question.Answers.Count : question.Correct).ToList();
        desk.Record(learning, "", series, answers, userId.ToString(), new DateTime(2026, 12, 22, 9, 0, 0));
        var driver = desk.Series(CodeThemes.Driver, new Random(2));
        desk.Record(learning, CodeThemes.Driver, driver, driver.Select(_ => 0).ToList(), null, new DateTime(2026, 12, 22, 9, 30, 0));

        var results = store.Results(new[] { learning, driving });
        Assert.Equal(2, results.Count);
        var mock = results[0];
        Assert.Equal(CodeResultKinds.Mock, mock.Kind);
        Assert.Equal(19, mock.Score);
        Assert.Equal(20, mock.Total);
        Assert.Equal(new[] { series[0].Id }, mock.Mistakes);
        Assert.Equal(CodeThemes.Driver, results[1].Theme);
        Assert.Empty(store.Results(Array.Empty<string>()));

        var summary = Assert.Single(desk.Learners());
        Assert.Equal(2, summary.SeriesCount);
        Assert.Equal(CodeReadiness.InProgress, summary.Readiness);
    }

    [Fact]
    public void The_pass_mark_and_series_length_default_until_the_school_sets_them()
    {
        ExamSessionStoreTests.Sessions(out _, out _, out var database);
        var store = new SqliteCodeStore(database);

        Assert.Equal(16, store.Settings().PassMark);
        Assert.Equal(20, store.Settings().SeriesLength);

        using (var connection = SqliteSession.Open(database))
        {
            connection.Execute("INSERT INTO school_settings (key, value) VALUES ('code.pass_mark', '18'), ('code.series_length', 'lots');");
        }

        Assert.Equal(18, store.Settings().PassMark);
        Assert.Equal(20, store.Settings().SeriesLength);
    }
}
