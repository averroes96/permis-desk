using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class CandidateJourneyTests
{
    private static ExamRecord Exam(string type, string day, string result, int attempt = 1)
    {
        return new ExamRecord { Id = type + day, ExamType = type, ExamOn = day, Result = result, AttemptNumber = attempt };
    }

    [Fact]
    public void New_enrolment_is_registered_and_on_the_code()
    {
        var journey = CandidateJourneyRules.Build(new EnrolmentRecord { Phase = Phases.Code, RegisteredOn = "2026-10-12" }, new ExamRecord[0]);

        Assert.Equal(JourneySteps.All, journey.Steps.Select(step => step.Key));
        Assert.Equal(new[] { StepStates.Done, StepStates.Current, StepStates.Upcoming, StepStates.Upcoming, StepStates.Upcoming },
            journey.Steps.Select(step => step.State));
        Assert.Equal("2026-10-12", journey.Steps[0].Date);
        Assert.Null(journey.PendingExam);
        Assert.Null(journey.LastExam);
        Assert.Equal(0, journey.AttemptCount);
    }

    [Fact]
    public void Failed_attempts_stay_in_the_phase_and_the_booked_exam_is_pending()
    {
        var attempts = new[]
        {
            Exam(ExamTypes.Code, "2026-10-30", ExamResults.Passed),
            Exam(ExamTypes.Manoeuvres, "2026-11-25", ExamResults.Failed, 1),
            Exam(ExamTypes.Manoeuvres, "2026-12-02", ExamResults.Absent, 2),
            Exam(ExamTypes.Manoeuvres, "2026-12-16", ExamResults.Pending, 3)
        };

        var journey = CandidateJourneyRules.Build(new EnrolmentRecord { Phase = Phases.Manoeuvres, RegisteredOn = "2026-10-12T09:30:00" }, attempts);

        Assert.Equal("2026-10-12", journey.Steps[0].Date);
        Assert.Equal(StepStates.Done, journey.Steps[1].State);
        Assert.Equal("2026-10-30", journey.Steps[1].Date);
        Assert.Equal(StepStates.Current, journey.Steps[2].State);
        Assert.Equal(2, journey.Steps[2].Attempts);
        Assert.Equal(3, journey.AttemptCount);
        Assert.Equal("2026-12-16", journey.PendingExam!.ExamOn);
        Assert.Equal(ExamResults.Absent, journey.LastExam!.Result);
        Assert.Equal("2026-12-16", journey.History[0].ExamOn);
    }

    [Fact]
    public void Licence_is_dated_by_the_circulation_pass()
    {
        var attempts = new[]
        {
            Exam(ExamTypes.Code, "2026-10-30", ExamResults.Passed),
            Exam(ExamTypes.Manoeuvres, "2026-11-25", ExamResults.Passed),
            Exam(ExamTypes.Circulation, "2026-12-16", ExamResults.Passed)
        };

        var journey = CandidateJourneyRules.Build(new EnrolmentRecord { Phase = Phases.Licensed }, attempts);

        Assert.True(journey.IsLicensed);
        Assert.All(journey.Steps, step => Assert.Equal(StepStates.Done, step.State));
        Assert.Equal("2026-12-16", journey.Steps[4].Date);
        Assert.Null(journey.PendingExam);
    }

    [Fact]
    public void Phase_set_by_hand_has_no_pass_date()
    {
        var journey = CandidateJourneyRules.Build(new EnrolmentRecord { Phase = Phases.Circulation }, new ExamRecord[0]);

        Assert.Equal(StepStates.Done, journey.Steps[2].State);
        Assert.Equal("", journey.Steps[2].Date);
        Assert.Equal(StepStates.Current, journey.Steps[3].State);
    }
}
