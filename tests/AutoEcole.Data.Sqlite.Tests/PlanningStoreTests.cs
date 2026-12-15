using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class PlanningStoreTests
{
    [Fact]
    public void The_week_exams_are_those_of_monday_to_sunday()
    {
        var sessions = ExamSessionStoreTests.Sessions(out var candidates, out var userId, out var database);
        var sessionId = ExamSessionStoreTests.NewSession(sessions, userId);
        var enrolmentId = ExamSessionStoreTests.Ready(candidates, userId, "Benali", "M");
        Assert.Empty(sessions.Enrol(sessionId, enrolmentId, userId, "2026-12-10", "2026-12-10T09:00:00").Errors);
        var lessons = new LessonEditor(new SqliteLessonStore(database), new SqliteFleetStore(database));

        var exam = Assert.Single(lessons.ExamsOfWeek(new DateTime(2026, 12, 20)));
        Assert.Equal("2026-12-16", exam.ExamOn);
        Assert.Equal(ExamTypes.Code, exam.ExamType);
        Assert.Equal("Chlef", exam.CentreName);
        Assert.Empty(lessons.ExamsOfWeek(new DateTime(2026, 12, 21)));
    }
}
