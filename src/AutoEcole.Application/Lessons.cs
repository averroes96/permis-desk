using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoEcole.Application
{
    public static class LessonTypes
    {
        public const string Theory = "theory";
        public const string Practical = "practical";

        public static bool Known(string type)
        {
            return type == Theory || type == Practical;
        }
    }

    public static class LessonStatuses
    {
        public const string Scheduled = "scheduled";
        public const string Completed = "completed";
        public const string Cancelled = "cancelled";
        public const string CandidateAbsent = "candidate_absent";
        public const string InstructorAbsent = "instructor_absent";

        public static bool Known(string status)
        {
            return status == Scheduled || status == Completed || status == Cancelled || status == CandidateAbsent || status == InstructorAbsent;
        }

        public static bool OccupiesSlot(string status)
        {
            return status == Scheduled || status == Completed;
        }
    }

    public sealed class LessonDraft
    {
        public string EnrolmentId { get; set; } = "";

        public string InstructorId { get; set; } = "";

        public string VehicleId { get; set; } = "";

        public string LessonType { get; set; } = LessonTypes.Practical;

        public string Status { get; set; } = LessonStatuses.Scheduled;

        public string LessonDate { get; set; } = "";

        public string StartsAt { get; set; } = "";

        public string EndsAt { get; set; } = "";

        public string Comments { get; set; } = "";
    }

    public sealed class LessonRecord
    {
        public string Id { get; set; } = "";

        public string EnrolmentId { get; set; } = "";

        public string CandidateId { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string CategoryId { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string InstructorId { get; set; } = "";

        public string InstructorFamilyName { get; set; } = "";

        public string InstructorGivenName { get; set; } = "";

        public string VehicleId { get; set; } = "";

        public string RegistrationNumber { get; set; } = "";

        public string LessonType { get; set; } = "";

        public string Status { get; set; } = "";

        public string StartsAt { get; set; } = "";

        public string EndsAt { get; set; } = "";

        public int DurationMinutes { get; set; }

        public bool CountsTowardHours { get; set; }

        public string Transmission { get; set; } = "";

        public string Comments { get; set; } = "";
    }

    public sealed class EnrolmentOption
    {
        public string Id { get; set; } = "";

        public string CandidateId { get; set; } = "";

        public string CategoryId { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string CategoryNameFr { get; set; } = "";

        public string CategoryNameAr { get; set; } = "";

        public int LessonMinutes { get; set; }
    }

    public sealed class TrainingProgress
    {
        public int TheoryMinutes { get; set; }

        public int PracticalMinutes { get; set; }

        public int TheoryRequired { get; set; }

        public int PracticalRequired { get; set; }

        public bool PracticalRequirementMet
        {
            get { return PracticalRequired > 0 && PracticalMinutes >= PracticalRequired; }
        }
    }

    /// <summary>A candidate in a practical phase with no practical lesson booked ahead (Planning › À planifier).</summary>
    public sealed class PracticeDue
    {
        public string EnrolmentId { get; set; } = "";

        public string CandidateId { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public int PracticalMinutes { get; set; }

        /// <summary>From the programme; 0 when the programme sets no total.</summary>
        public int PracticalRequired { get; set; }

        /// <summary>yyyy-MM-dd of the last practical lesson given, or empty.</summary>
        public string LastPracticalOn { get; set; } = "";

        /// <summary>Practice still to do, in minutes; null when the programme sets no total.</summary>
        public int? RemainingMinutes => PracticalRequired > 0 ? Math.Max(0, PracticalRequired - PracticalMinutes) : (int?)null;
    }

    public sealed class LessonSaveResult
    {
        public string Id { get; set; } = "";

        public List<string> Errors { get; set; } = new List<string>();

        public List<string> Warnings { get; set; } = new List<string>();
    }

    public interface ILessonStore
    {
        IReadOnlyList<EnrolmentOption> OpenEnrolments();

        EnrolmentOption LoadEnrolment(string enrolmentId);

        IReadOnlyList<LessonRecord> Lessons(string fromInclusive, string toExclusive);

        /// <summary>Every lesson of one enrolment, oldest first.</summary>
        IReadOnlyList<LessonRecord> LessonsFor(string enrolmentId);

        LessonRecord Load(string id);

        TrainingProgress Progress(string enrolmentId);

        string Save(string id, LessonDraft draft, string startsAt, string endsAt, int durationMinutes, string updatedAt);

        /// <summary>
        /// Candidates in the manoeuvres or circulation phase, practice not complete, with no practical lesson booked from
        /// <paramref name="now"/> on: the longest without a lesson first.
        /// </summary>
        IReadOnlyList<PracticeDue> PracticeDue(string now, int limit);

        /// <summary>Exams waiting for a result between two days (yyyy-MM-dd, end excluded).</summary>
        IReadOnlyList<UpcomingExam> Exams(string fromDay, string toDayExclusive);
    }

    public static class LessonRules
    {
        public static IReadOnlyList<string> Validate(LessonDraft draft)
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(draft.EnrolmentId) || string.IsNullOrWhiteSpace(draft.InstructorId))
            {
                errors.Add("lesson.required");
            }

            if (!LessonTypes.Known(draft.LessonType))
            {
                errors.Add("lesson.typeInvalid");
            }

            if (!LessonStatuses.Known(draft.Status))
            {
                errors.Add("lesson.statusInvalid");
            }

            if (!FleetRules.OptionalDate(draft.LessonDate) || string.IsNullOrWhiteSpace(draft.LessonDate))
            {
                errors.Add("lesson.date");
            }

            if (!FleetRules.TimeFits(draft.StartsAt, draft.EndsAt))
            {
                errors.Add("lesson.time");
            }

            if (draft.LessonType == LessonTypes.Practical && string.IsNullOrWhiteSpace(draft.VehicleId))
            {
                errors.Add("lesson.vehicleRequired");
            }

            return errors.Distinct().ToList();
        }

        public static string Compose(string lessonDate, string time)
        {
            var date = DateTime.ParseExact(lessonDate.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture);
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T" + time.Trim();
        }

        public static int Duration(string startsAt, string endsAt)
        {
            return (FleetRules.Minutes(endsAt) ?? 0) - (FleetRules.Minutes(startsAt) ?? 0);
        }

        public static int Weekday(DateTime date)
        {
            return ((int)date.DayOfWeek + 6) % 7;
        }

        public static string DisplayDate(string startsAt)
        {
            return DateTime.ParseExact(startsAt.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        public static string Clock(string value)
        {
            return value.Length >= 16 ? value.Substring(11, 5) : "";
        }
    }

    public sealed class LessonEditor
    {
        private readonly ILessonStore _store;
        private readonly FleetEditor _fleet;

        public LessonEditor(ILessonStore store, IFleetStore fleet)
        {
            _store = store;
            _fleet = new FleetEditor(fleet);
        }

        public IReadOnlyList<EnrolmentOption> OpenEnrolments()
        {
            return _store.OpenEnrolments();
        }

        public IReadOnlyList<LessonRecord> Lessons(DateTime anchor, bool week)
        {
            var start = week ? anchor.Date.AddDays(-LessonRules.Weekday(anchor)) : anchor.Date;
            var end = week ? start.AddDays(7) : start.AddDays(1);
            return _store.Lessons(start.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture), end.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture));
        }

        public LessonRecord Open(string id)
        {
            return _store.Load(id);
        }

        public IReadOnlyList<LessonRecord> LessonsFor(string enrolmentId)
        {
            return _store.LessonsFor(enrolmentId);
        }

        public TrainingProgress Progress(string enrolmentId)
        {
            return _store.Progress(enrolmentId);
        }

        public IReadOnlyList<PracticeDue> PracticeDue(DateTime now, int limit = 6)
        {
            return _store.PracticeDue(now.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture), limit);
        }

        /// <summary>The exams of the week that holds <paramref name="day"/> (Monday to Sunday).</summary>
        public IReadOnlyList<UpcomingExam> ExamsOfWeek(DateTime day)
        {
            var start = day.Date.AddDays(-LessonRules.Weekday(day));
            return _store.Exams(start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), start.AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        public LessonSaveResult Save(string id, LessonDraft draft, string updatedAt)
        {
            var result = new LessonSaveResult();
            result.Errors.AddRange(LessonRules.Validate(draft));
            if (result.Errors.Count > 0)
            {
                return result;
            }

            var enrolment = _store.LoadEnrolment(draft.EnrolmentId);
            var date = DateTime.ParseExact(draft.LessonDate.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture);
            var decision = draft.LessonType == LessonTypes.Practical
                ? _fleet.CheckPractical(new AssignmentRequest
                {
                    CategoryId = enrolment.CategoryId,
                    InstructorId = draft.InstructorId,
                    VehicleId = draft.VehicleId,
                    Weekday = LessonRules.Weekday(date),
                    StartsAt = draft.StartsAt.Trim(),
                    EndsAt = draft.EndsAt.Trim(),
                    LessonDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                })
                : CheckTheory(draft, enrolment.CategoryId, date);
            if (!decision.Accepted)
            {
                result.Errors.AddRange(decision.Errors);
                return result;
            }

            result.Warnings.AddRange(decision.Warnings);
            var starts = LessonRules.Compose(draft.LessonDate, draft.StartsAt);
            var ends = LessonRules.Compose(draft.LessonDate, draft.EndsAt);
            try
            {
                result.Id = _store.Save(id, draft, starts, ends, LessonRules.Duration(draft.StartsAt, draft.EndsAt), updatedAt);
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("lesson.", StringComparison.Ordinal))
            {
                result.Errors.AddRange(exception.Message.Split('|'));
            }

            return result;
        }

        private AssignmentDecision CheckTheory(LessonDraft draft, string categoryId, DateTime date)
        {
            var decision = new AssignmentDecision();
            var instructor = _fleet.OpenInstructor(draft.InstructorId);
            if (instructor.EmploymentStatus != "active")
            {
                decision.Errors.Add("fleet.instructorInactive");
            }

            if (!instructor.CategoryIds.Contains(categoryId))
            {
                decision.Errors.Add("fleet.instructorCategory");
            }

            if (instructor.Availability.Count > 0 && !instructor.Availability.Any(window => window.Weekday == LessonRules.Weekday(date) && FleetRules.TimeFits(window.StartsAt, window.EndsAt) && Covers(window, draft.StartsAt, draft.EndsAt)))
            {
                decision.Warnings.Add("fleet.outsideHours");
            }

            decision.Accepted = decision.Errors.Count == 0;
            return decision;
        }

        private static bool Covers(AvailabilityWindow window, string startsAt, string endsAt)
        {
            var start = FleetRules.Minutes(startsAt);
            var end = FleetRules.Minutes(endsAt);
            var windowStart = FleetRules.Minutes(window.StartsAt);
            var windowEnd = FleetRules.Minutes(window.EndsAt);
            return start is int lessonStart && end is int lessonEnd && windowStart is int open && windowEnd is int close
                && lessonStart >= open && lessonEnd <= close;
        }
    }
}
