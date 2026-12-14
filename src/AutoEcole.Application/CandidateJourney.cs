using System.Collections.Generic;
using System.Linq;

namespace AutoEcole.Application
{
    public static class JourneySteps
    {
        public const string Registration = "registration";
        public const string Licensed = Phases.Licensed;

        /// <summary>Registration, the three exams in order, then the licence.</summary>
        public static readonly IReadOnlyList<string> All = new[] { Registration, ExamTypes.Code, ExamTypes.Manoeuvres, ExamTypes.Circulation, Licensed };
    }

    public static class StepStates
    {
        public const string Done = "done";
        public const string Current = "current";
        public const string Upcoming = "upcoming";
    }

    public sealed class JourneyStep
    {
        public string Key { get; set; } = "";

        public string State { get; set; } = StepStates.Upcoming;

        /// <summary>yyyy-MM-dd: registration day, or the day the exam was passed. Empty when unknown (phase set by hand).</summary>
        public string Date { get; set; } = "";

        /// <summary>Exams sat for this step (passed, failed or absent); 0 for registration and licence.</summary>
        public int Attempts { get; set; }
    }

    public sealed class CandidateJourney
    {
        public List<JourneyStep> Steps { get; set; } = new List<JourneyStep>();

        public string Phase { get; set; } = Phases.Code;

        public bool IsLicensed => Phase == Phases.Licensed;

        /// <summary>The booked exam of the current phase, waiting for its result.</summary>
        public ExamRecord? PendingExam { get; set; }

        /// <summary>The most recent exam with a result.</summary>
        public ExamRecord? LastExam { get; set; }

        /// <summary>Exams with a result (passed, failed or absent), all phases together.</summary>
        public int AttemptCount { get; set; }

        /// <summary>Every exam of the enrolment, most recent first.</summary>
        public List<ExamRecord> History { get; set; } = new List<ExamRecord>();
    }

    /// <summary>The candidate's path: Code → Manœuvres → Circulation → licence. A failure keeps the phase.</summary>
    public static class CandidateJourneyRules
    {
        public static CandidateJourney Build(EnrolmentRecord enrolment, IReadOnlyList<ExamRecord> attempts)
        {
            var phase = Phases.Known(enrolment.Phase) ? enrolment.Phase : Phases.Code;
            var reached = IndexOf(phase);
            var sat = attempts.Where(Sat).ToList();
            var journey = new CandidateJourney { Phase = phase, AttemptCount = sat.Count };
            journey.Steps.Add(new JourneyStep
            {
                Key = JourneySteps.Registration,
                State = StepStates.Done,
                Date = Day(enrolment.RegisteredOn)
            });
            for (var i = 0; i < ExamTypes.All.Count; i++)
            {
                var type = ExamTypes.All[i];
                journey.Steps.Add(new JourneyStep
                {
                    Key = type,
                    State = i < reached ? StepStates.Done : i == reached ? StepStates.Current : StepStates.Upcoming,
                    Date = i < reached ? PassedOn(attempts, type) : "",
                    Attempts = sat.Count(exam => exam.ExamType == type)
                });
            }

            journey.Steps.Add(new JourneyStep
            {
                Key = JourneySteps.Licensed,
                State = journey.IsLicensed ? StepStates.Done : StepStates.Upcoming,
                Date = journey.IsLicensed ? PassedOn(attempts, ExamTypes.Circulation) : ""
            });

            journey.PendingExam = journey.IsLicensed
                ? null
                : attempts.Where(exam => exam.Result == ExamResults.Pending && exam.ExamType == phase)
                    .OrderByDescending(exam => exam.ExamOn).FirstOrDefault();
            journey.LastExam = sat.OrderByDescending(exam => exam.ExamOn).ThenByDescending(exam => exam.AttemptNumber).FirstOrDefault();
            journey.History = attempts.OrderByDescending(exam => exam.ExamOn).ThenByDescending(exam => exam.AttemptNumber).ToList();
            return journey;
        }

        private static int IndexOf(string phase)
        {
            for (var i = 0; i < Phases.All.Count; i++)
            {
                if (Phases.All[i] == phase)
                {
                    return i;
                }
            }

            return 0;
        }

        private static bool Sat(ExamRecord exam)
        {
            return exam.Result == ExamResults.Passed || exam.Result == ExamResults.Failed || exam.Result == ExamResults.Absent;
        }

        private static string PassedOn(IReadOnlyList<ExamRecord> attempts, string type)
        {
            var passed = attempts.Where(exam => exam.ExamType == type && exam.Result == ExamResults.Passed)
                .OrderBy(exam => exam.ExamOn).FirstOrDefault();
            return passed == null ? "" : Day(passed.ExamOn);
        }

        private static string Day(string value)
        {
            var text = value ?? "";
            return text.Length >= 10 ? text.Substring(0, 10) : text;
        }
    }
}
