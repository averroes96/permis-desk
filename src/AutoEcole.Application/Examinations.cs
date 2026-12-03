using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoEcole.Application
{
    public static class ExamResults
    {
        public const string Pending = "pending";
        public const string Passed = "passed";
        public const string Failed = "failed";
        public const string Cancelled = "cancelled";

        public static bool Known(string result)
        {
            return result == Pending || result == Passed || result == Failed || result == Cancelled;
        }

        public static bool RequiresEligibility(string result)
        {
            return result == Pending || result == Passed;
        }
    }

    public sealed class ExamDocumentFact
    {
        public bool Mandatory { get; set; }

        public string Status { get; set; } = "";

        public string ExpiryOn { get; set; } = "";

        public string Code { get; set; } = "";

        public string LabelFr { get; set; } = "";

        public string LabelAr { get; set; } = "";
    }

    public sealed class ExamSnapshot
    {
        public bool Found { get; set; }

        public string ExamType { get; set; } = "";

        public bool RequirementFound { get; set; }

        public bool RequirementMandatory { get; set; }

        public bool TheoryOverrideSet { get; set; }

        public int TheoryOverride { get; set; }

        public bool PracticalOverrideSet { get; set; }

        public int PracticalOverride { get; set; }

        public int ProgrammeTheoryMinutes { get; set; }

        public int ProgrammePracticalMinutes { get; set; }

        public int TheoryMinutes { get; set; }

        public int PracticalMinutes { get; set; }

        public List<ExamDocumentFact> Documents { get; set; } = new List<ExamDocumentFact>();
    }

    public sealed class BlockingDocument
    {
        public string Code { get; set; } = "";

        public string LabelFr { get; set; } = "";

        public string LabelAr { get; set; } = "";
    }

    public sealed class EligibilityDecision
    {
        public bool Accepted { get; set; }

        public List<string> Reasons { get; set; } = new List<string>();

        public List<BlockingDocument> Documents { get; set; } = new List<BlockingDocument>();
    }

    public sealed class ExamDraft
    {
        public string EnrolmentId { get; set; } = "";

        public string ExamType { get; set; } = LessonTypes.Theory;

        public string Result { get; set; } = ExamResults.Pending;

        public string ExamDate { get; set; } = "";

        public string CentreName { get; set; } = "";

        public string Comments { get; set; } = "";
    }

    public sealed class ExamRecord
    {
        public string Id { get; set; } = "";

        public string EnrolmentId { get; set; } = "";

        public string ExamType { get; set; } = "";

        public string ExamOn { get; set; } = "";

        public string CentreName { get; set; } = "";

        public int AttemptNumber { get; set; }

        public string Result { get; set; } = "";

        public string Comments { get; set; } = "";
    }

    public sealed class ExamSaveResult
    {
        public string Id { get; set; } = "";

        public List<string> Errors { get; set; } = new List<string>();
    }

    public interface IExamStore
    {
        IReadOnlyList<EnrolmentOption> OpenEnrolments();

        ExamSnapshot Snapshot(string enrolmentId, string examType);

        IReadOnlyList<ExamRecord> Attempts(string enrolmentId);

        string Save(string id, ExamDraft draft, string examOn, Guid userId, string today, string savedAt);
    }

    public static class ExamRules
    {
        public static EligibilityDecision Evaluate(ExamSnapshot snapshot, string today)
        {
            var decision = new EligibilityDecision();
            if (!snapshot.Found || !snapshot.RequirementFound || !snapshot.RequirementMandatory)
            {
                decision.Reasons.Add("exam.notRequired");
                return decision;
            }

            var theoryNeed = TheoryNeed(snapshot);
            var practicalNeed = PracticalNeed(snapshot);
            if (snapshot.TheoryMinutes < theoryNeed)
            {
                decision.Reasons.Add("exam.minutesTheory");
            }

            if (snapshot.PracticalMinutes < practicalNeed)
            {
                decision.Reasons.Add("exam.minutesPractical");
            }

            foreach (var document in snapshot.Documents.Where(document => document.Mandatory && !Satisfied(document, today)))
            {
                decision.Documents.Add(new BlockingDocument
                {
                    Code = document.Code,
                    LabelFr = document.LabelFr,
                    LabelAr = document.LabelAr
                });
            }

            if (decision.Documents.Count > 0)
            {
                decision.Reasons.Add("exam.document");
            }

            decision.Accepted = decision.Reasons.Count == 0;
            return decision;
        }

        public static int TheoryNeed(ExamSnapshot snapshot)
        {
            if (snapshot.ExamType == LessonTypes.Theory)
            {
                return snapshot.TheoryOverrideSet ? snapshot.TheoryOverride : snapshot.ProgrammeTheoryMinutes;
            }

            return snapshot.TheoryOverrideSet ? snapshot.TheoryOverride : 0;
        }

        public static int PracticalNeed(ExamSnapshot snapshot)
        {
            if (snapshot.ExamType == LessonTypes.Practical)
            {
                return snapshot.PracticalOverrideSet ? snapshot.PracticalOverride : snapshot.ProgrammePracticalMinutes;
            }

            return snapshot.PracticalOverrideSet ? snapshot.PracticalOverride : 0;
        }

        public static bool Satisfied(ExamDocumentFact document, string today)
        {
            if (document.Status != DocumentStatuses.Validated)
            {
                return false;
            }

            return string.IsNullOrWhiteSpace(document.ExpiryOn) || string.CompareOrdinal(document.ExpiryOn, today) >= 0;
        }
    }

    public sealed class ExamEditor
    {
        private readonly IExamStore _store;

        public ExamEditor(IExamStore store)
        {
            _store = store;
        }

        public IReadOnlyList<EnrolmentOption> OpenEnrolments()
        {
            return _store.OpenEnrolments();
        }

        public IReadOnlyList<ExamRecord> Attempts(string enrolmentId)
        {
            return _store.Attempts(enrolmentId);
        }

        public EligibilityDecision Evaluate(string enrolmentId, string examType, string today)
        {
            return ExamRules.Evaluate(_store.Snapshot(enrolmentId, examType), today);
        }

        public ExamSaveResult Save(string id, ExamDraft draft, Guid userId, string today, string savedAt)
        {
            var result = new ExamSaveResult();
            if (string.IsNullOrWhiteSpace(draft.EnrolmentId) || string.IsNullOrWhiteSpace(draft.CentreName))
            {
                result.Errors.Add("exam.required");
            }

            if (!LessonTypes.Known(draft.ExamType))
            {
                result.Errors.Add("exam.typeInvalid");
            }

            if (!ExamResults.Known(draft.Result))
            {
                result.Errors.Add("exam.resultInvalid");
            }

            if (string.IsNullOrWhiteSpace(draft.ExamDate) || !FleetRules.OptionalDate(draft.ExamDate))
            {
                result.Errors.Add("exam.date");
            }

            if (result.Errors.Count > 0)
            {
                return result;
            }

            try
            {
                result.Id = _store.Save(id, draft, FleetRules.ToIsoDate(draft.ExamDate), userId, today, savedAt);
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("exam.", StringComparison.Ordinal))
            {
                result.Errors.AddRange(exception.Message.Split('|'));
            }

            return result;
        }
    }
}
