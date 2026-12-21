using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoEcole.Application
{
    /// <summary>
    /// An exam session is one sitting at an exam centre on one day. The school deposits the candidate list
    /// (official Model 01) a few days before; candidates are split into numbered lists ("المركبة الأولى" …),
    /// each capped by the school setting <c>exam.max_per_list</c> (15 by default). A vehicle on a list is optional.
    /// </summary>
    public static class SessionStatuses
    {
        public const string Draft = "draft";
        public const string Deposited = "deposited";
        public const string Completed = "completed";
    }

    public sealed class ExamSessionDraft
    {
        public string CategoryId { get; set; } = "";

        public string CentreName { get; set; } = "";

        /// <summary>dd/MM/yyyy</summary>
        public string ExamDate { get; set; } = "";

        /// <summary>dd/MM/yyyy, or empty until the list is deposited.</summary>
        public string DepositDate { get; set; } = "";

        public string InspectorName { get; set; } = "";

        public string Notes { get; set; } = "";
    }

    public sealed class ExamSessionSummary
    {
        public string Id { get; set; } = "";

        public string CategoryId { get; set; } = "";

        /// <summary>Candidates on each numbered list, in list order.</summary>
        public List<int> ListSizes { get; set; } = new List<int>();

        public int MaxPerList { get; set; }

        public string CategoryCode { get; set; } = "";

        public string CentreName { get; set; } = "";

        public string ExamOn { get; set; } = "";

        public string DepositOn { get; set; } = "";

        public string Status { get; set; } = "";

        public int CandidateCount { get; set; }
    }

    public sealed class ExamSessionEntry
    {
        public string ExaminationId { get; set; } = "";

        public string EnrolmentId { get; set; } = "";

        /// <summary>The candidate, to open their file from the list.</summary>
        public string CandidateId { get; set; } = "";

        public int Position { get; set; }

        public string DelegationFileNumber { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        /// <summary>yyyy-MM-dd</summary>
        public string BirthDate { get; set; } = "";

        public string Sex { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string ExamType { get; set; } = "";

        /// <summary>yyyy-MM-dd of the enrolment's previous exam of any kind; empty for a first attempt ("م.ج").</summary>
        public string LastExamOn { get; set; } = "";

        public string Result { get; set; } = "";
    }

    public sealed class ExamSessionList
    {
        public string Id { get; set; } = "";

        public int ListNumber { get; set; }

        public string VehicleId { get; set; } = "";

        public string InstructorId { get; set; } = "";

        public List<ExamSessionEntry> Entries { get; set; } = new List<ExamSessionEntry>();
    }

    public sealed class ExamSessionRecord
    {
        public string Id { get; set; } = "";

        public string CategoryId { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string CentreName { get; set; } = "";

        public string ExamOn { get; set; } = "";

        public string DepositOn { get; set; } = "";

        public string InspectorName { get; set; } = "";

        public string Status { get; set; } = "";

        public string Notes { get; set; } = "";

        public int MaxPerList { get; set; }

        public List<ExamSessionList> Lists { get; set; } = new List<ExamSessionList>();
    }

    /// <summary>One row of Model 01's summary: candidates examined and passed, men and women.</summary>
    public sealed class ExamTally
    {
        /// <summary>An exam type, or "total".</summary>
        public string ExamType { get; set; } = "";

        public int ExaminedMen { get; set; }

        public int ExaminedWomen { get; set; }

        public int PassedMen { get; set; }

        public int PassedWomen { get; set; }
    }

    public sealed class SessionSaveResult
    {
        public string Id { get; set; } = "";

        public List<string> Errors { get; set; } = new List<string>();
    }

    /// <summary>School rules for putting candidates on exam lists.</summary>
    public sealed class ExamEnrolmentSettings
    {
        public const int DefaultMaxPerList = 15;

        /// <summary>Rows on one list of Model 01 (one vehicle).</summary>
        public int MaxPerList { get; set; } = DefaultMaxPerList;

        /// <summary>Every exam needs the account settled first. The circulation exam always does, whatever this says.</summary>
        public bool RequirePaid { get; set; }

        /// <summary>The exam centre a new session starts with; empty to type it each time.</summary>
        public string DefaultCentre { get; set; } = "";

        /// <summary>
        /// Annex 04 comes with the lessons, the exams and the instructor filled in from the app. Off, the history
        /// part is printed empty for the school to write by hand. On unless the school says otherwise.
        /// </summary>
        public bool TrainingCardFromApp { get; set; } = true;
    }

    /// <summary>Where the next candidate put on a session goes: list number and how many are already on it.</summary>
    public sealed class SessionPlacement
    {
        public int ListNumber { get; set; }

        public int Count { get; set; }

        public int Max { get; set; }
    }

    public interface IExamSessionStore
    {
        ExamEnrolmentSettings Settings();

        void SaveSettings(ExamEnrolmentSettings settings);

        string Create(ExamSessionDraft draft, string examOn, string depositOn, Guid userId, string savedAt);

        void Update(string sessionId, ExamSessionDraft draft, string examOn, string depositOn, string savedAt);

        IReadOnlyList<ExamSessionSummary> Sessions(string fromDay);

        ExamSessionRecord? Load(string sessionId);

        /// <summary>Adds the enrolment for the exam of its current phase. Throws exam.* / session.* codes, joined by '|'.</summary>
        string Enrol(string sessionId, string enrolmentId, Guid userId, string today, string savedAt);

        /// <summary>Removes a candidate whose result is still pending.</summary>
        void Withdraw(string examinationId, string savedAt);

        void RecordResult(string examinationId, string result, string savedAt);
    }

    public static class ExamSessionRules
    {
        public static IReadOnlyList<string> Validate(ExamSessionDraft draft)
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(draft.CategoryId) || string.IsNullOrWhiteSpace(draft.CentreName))
            {
                errors.Add("session.required");
            }

            if (!TryIso(draft.ExamDate, out _))
            {
                errors.Add("session.date");
            }

            if (!string.IsNullOrWhiteSpace(draft.DepositDate) && !TryIso(draft.DepositDate, out _))
            {
                errors.Add("session.depositDate");
            }

            return errors;
        }

        public static bool TryIso(string display, out string iso)
        {
            iso = "";
            if (!DateTime.TryParseExact((display ?? "").Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return false;
            }

            iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return true;
        }

        /// <summary>
        /// Model 01 summary. "Examined" counts every candidate on the list except absent or cancelled ones,
        /// so it can be filled in at deposit time; "passed" counts recorded passes. Candidates whose sex is
        /// not recorded are left out of the men/women columns.
        /// </summary>
        /// <summary>A session takes candidates until its exam day, whatever its status.</summary>
        public static bool IsOpen(ExamSessionSummary session, string today)
        {
            return string.CompareOrdinal(session.ExamOn, today) >= 0;
        }

        /// <summary>Sessions a candidate of this category can still be put on, soonest first.</summary>
        public static IReadOnlyList<ExamSessionSummary> OpenFor(IEnumerable<ExamSessionSummary> sessions, string categoryCode, string today)
        {
            return sessions.Where(session => session.CategoryCode == categoryCode && IsOpen(session, today))
                .OrderBy(session => session.ExamOn, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>The first list with room, or the next list to open.</summary>
        public static SessionPlacement Placement(ExamSessionSummary session)
        {
            var max = session.MaxPerList > 0 ? session.MaxPerList : ExamEnrolmentSettings.DefaultMaxPerList;
            for (var index = 0; index < session.ListSizes.Count; index++)
            {
                if (session.ListSizes[index] < max)
                {
                    return new SessionPlacement { ListNumber = index + 1, Count = session.ListSizes[index], Max = max };
                }
            }

            return new SessionPlacement { ListNumber = session.ListSizes.Count + 1, Count = 0, Max = max };
        }

        public static IReadOnlyList<ExamTally> Tally(ExamSessionRecord session)
        {
            var entries = session.Lists.SelectMany(list => list.Entries).ToList();
            var rows = ExamTypes.All.Select(type => Count(type, entries.Where(entry => entry.ExamType == type))).ToList();
            rows.Add(Count("total", entries));
            return rows;
        }

        private static ExamTally Count(string examType, IEnumerable<ExamSessionEntry> entries)
        {
            var list = entries.ToList();
            Func<ExamSessionEntry, bool> examined = entry => entry.Result != ExamResults.Absent && entry.Result != ExamResults.Cancelled;
            Func<ExamSessionEntry, bool> passed = entry => entry.Result == ExamResults.Passed;
            return new ExamTally
            {
                ExamType = examType,
                ExaminedMen = list.Count(entry => entry.Sex == Sexes.Male && examined(entry)),
                ExaminedWomen = list.Count(entry => entry.Sex == Sexes.Female && examined(entry)),
                PassedMen = list.Count(entry => entry.Sex == Sexes.Male && passed(entry)),
                PassedWomen = list.Count(entry => entry.Sex == Sexes.Female && passed(entry))
            };
        }
    }

    public sealed class ExamSessionEditor
    {
        private readonly IExamSessionStore _store;

        public ExamSessionEditor(IExamSessionStore store)
        {
            _store = store;
        }

        public IReadOnlyList<ExamSessionSummary> Sessions(string fromDay)
        {
            return _store.Sessions(fromDay);
        }

        public ExamSessionRecord? Load(string sessionId)
        {
            return _store.Load(sessionId);
        }

        public SessionSaveResult Save(string sessionId, ExamSessionDraft draft, Guid userId, string savedAt)
        {
            var result = new SessionSaveResult();
            result.Errors.AddRange(ExamSessionRules.Validate(draft));
            if (result.Errors.Count > 0)
            {
                return result;
            }

            ExamSessionRules.TryIso(draft.ExamDate, out var examOn);
            ExamSessionRules.TryIso(draft.DepositDate, out var depositOn);
            if (string.IsNullOrEmpty(sessionId))
            {
                result.Id = _store.Create(draft, examOn, depositOn, userId, savedAt);
            }
            else
            {
                _store.Update(sessionId, draft, examOn, depositOn, savedAt);
                result.Id = sessionId;
            }

            return result;
        }

        public SessionSaveResult Enrol(string sessionId, string enrolmentId, Guid userId, string today, string savedAt)
        {
            return Guard(() => _store.Enrol(sessionId, enrolmentId, userId, today, savedAt));
        }

        public ExamEnrolmentSettings Settings()
        {
            return _store.Settings();
        }

        /// <summary>Rows per list (1 to 40), whether every exam needs the account settled, and how Annex 04 is filled.</summary>
        public IReadOnlyList<string> SaveSettings(string maxPerList, bool requirePaid, string defaultCentre = "", bool trainingCardFromApp = true)
        {
            if (!int.TryParse((maxPerList ?? "").Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var max) || max < 1 || max > 40)
            {
                return new[] { "session.maxPerList" };
            }

            _store.SaveSettings(new ExamEnrolmentSettings
            {
                MaxPerList = max,
                RequirePaid = requirePaid,
                DefaultCentre = (defaultCentre ?? "").Trim(),
                TrainingCardFromApp = trainingCardFromApp
            });
            return new string[0];
        }

        public SessionSaveResult Withdraw(string examinationId, string savedAt)
        {
            return Guard(() =>
            {
                _store.Withdraw(examinationId, savedAt);
                return examinationId;
            });
        }

        /// <summary>Records passed, failed or absent. A pass of the current phase's exam moves the candidate on.</summary>
        public SessionSaveResult RecordResult(string examinationId, string result, string savedAt)
        {
            if (result != ExamResults.Passed && result != ExamResults.Failed && result != ExamResults.Absent && result != ExamResults.Pending)
            {
                return new SessionSaveResult { Errors = { "exam.resultInvalid" } };
            }

            return Guard(() =>
            {
                _store.RecordResult(examinationId, result, savedAt);
                return examinationId;
            });
        }

        private static SessionSaveResult Guard(Func<string> action)
        {
            var result = new SessionSaveResult();
            try
            {
                result.Id = action();
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("exam.", StringComparison.Ordinal)
                || exception.Message.StartsWith("session.", StringComparison.Ordinal))
            {
                result.Errors.AddRange(exception.Message.Split('|'));
            }

            return result;
        }
    }
}
