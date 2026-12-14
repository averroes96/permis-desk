using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoEcole.Application
{
    public static class DocumentStatuses
    {
        public const string Missing = "missing";
        public const string Submitted = "submitted";
        public const string UnderReview = "under_review";
        public const string Validated = "validated";
        public const string Rejected = "rejected";
        public const string Expired = "expired";

        public static bool Known(string status)
        {
            return status == Missing || status == Submitted || status == UnderReview || status == Validated || status == Rejected || status == Expired;
        }
    }

    public sealed class CandidateDraft
    {
        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string BirthDate { get; set; } = "";

        /// <summary>Optional; printed on the Annex 04 training card.</summary>
        public string BirthPlace { get; set; } = "";

        public string Phone { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Commune { get; set; } = "";

        public string Notes { get; set; } = "";

        public string CategoryId { get; set; } = "";

        public string PhotoRelativePath { get; set; } = "";

        /// <summary>"M", "F" or empty when not recorded. Model 01 counts candidates by sex.</summary>
        public string Sex { get; set; } = "";
    }

    public static class Sexes
    {
        public const string Male = "M";
        public const string Female = "F";

        public static bool Valid(string value)
        {
            return string.IsNullOrEmpty(value) || value == Male || value == Female;
        }
    }

    public sealed class CandidateSummary
    {
        public string Id { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string Phone { get; set; } = "";

        public string Status { get; set; } = "";
    }

    public sealed class EnrolmentDocument
    {
        public string Id { get; set; } = "";

        public string TypeId { get; set; } = "";

        public string Code { get; set; } = "";

        public string LabelFr { get; set; } = "";

        public string LabelAr { get; set; } = "";

        public bool Mandatory { get; set; }

        public string Status { get; set; } = "";

        public string ExpiryOn { get; set; } = "";

        public string FileRelativePath { get; set; } = "";
    }

    public sealed class EnrolmentRecord
    {
        public string Id { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string CategoryId { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string ProgrammeId { get; set; } = "";

        public string Status { get; set; } = "";

        /// <summary>code, manoeuvres, circulation or licensed (see <see cref="Phases"/>).</summary>
        public string Phase { get; set; } = Phases.Code;

        /// <summary>Number the road-safety delegation gives the file, e.g. 15204/26 (Model 01 "رقم التسجيل").</summary>
        public string DelegationFileNumber { get; set; } = "";

        /// <summary>Date the file was registered with the delegation, yyyy-MM-dd, or empty.</summary>
        public string DelegationFiledOn { get; set; } = "";

        /// <summary>yyyy-MM-dd: the day the enrolment was opened.</summary>
        public string RegisteredOn { get; set; } = "";

        public List<EnrolmentDocument> Documents { get; set; } = new List<EnrolmentDocument>();
    }

    public sealed class CandidateFile
    {
        public string Id { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string BirthDate { get; set; } = "";

        /// <summary>Optional; printed on the Annex 04 training card.</summary>
        public string BirthPlace { get; set; } = "";

        public string Phone { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Commune { get; set; } = "";

        public string Notes { get; set; } = "";

        public string PhotoRelativePath { get; set; } = "";

        public string Sex { get; set; } = "";

        public string Status { get; set; } = "";

        public List<EnrolmentRecord> Enrolments { get; set; } = new List<EnrolmentRecord>();

        public bool HasIncompleteMandatoryDocuments
        {
            get
            {
                return Enrolments.SelectMany(enrolment => enrolment.Documents)
                    .Any(document => document.Mandatory && document.Status != DocumentStatuses.Validated);
            }
        }
    }

    public interface ICandidateStore
    {
        IReadOnlyList<CandidateSummary> Search(string term);

        CandidateFile Load(string candidateId);

        string Register(CandidateDraft draft, Guid userId, string savedAt);

        void Update(string candidateId, CandidateDraft draft, string savedAt);

        string Enrol(string candidateId, string categoryId, Guid userId, string savedAt);

        void Archive(string candidateId, string savedAt);

        void SetDocumentStatus(string documentId, string status, string expiryOn, Guid userId, string savedAt);

        void AttachFile(string documentId, string relativePath, string sha256, string savedAt);

        void CopyFile(string sourceDocumentId, string targetEnrolmentId, string savedAt);

        int ExpireDue(string today, string savedAt);

        void SetDelegationFile(string enrolmentId, string fileNumber, string filedOn, string savedAt);
    }

    public static class CandidateRules
    {
        public static IReadOnlyList<string> Validate(CandidateDraft draft)
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(draft.FamilyName) || string.IsNullOrWhiteSpace(draft.GivenName)
                || string.IsNullOrWhiteSpace(draft.Phone) || string.IsNullOrWhiteSpace(draft.AddressLine)
                || string.IsNullOrWhiteSpace(draft.Commune))
            {
                errors.Add("candidate.required");
            }

            if (!DateTime.TryParseExact((draft.BirthDate ?? "").Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                errors.Add("candidate.date");
            }

            if (string.IsNullOrWhiteSpace(draft.CategoryId))
            {
                errors.Add("candidate.categoryMissing");
            }

            if (!Sexes.Valid((draft.Sex ?? "").Trim()))
            {
                errors.Add("candidate.sex");
            }

            return errors;
        }

        public static string ToIsoDate(string birthDate)
        {
            var date = DateTime.ParseExact(birthDate.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture);
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static string ToDisplayDate(string isoDate)
        {
            if (!DateTime.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return isoDate ?? "";
            }

            return date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }
    }

    public sealed class CandidateEditor
    {
        private readonly ICandidateStore _store;

        public CandidateEditor(ICandidateStore store)
        {
            _store = store;
        }

        public IReadOnlyList<CandidateSummary> Search(string term)
        {
            return _store.Search(term ?? "");
        }

        public CandidateFile Open(string candidateId, string today, string savedAt)
        {
            _store.ExpireDue(today, savedAt);
            return _store.Load(candidateId);
        }

        public IReadOnlyList<string> Register(CandidateDraft draft, Guid userId, string savedAt, out string candidateId)
        {
            candidateId = "";
            var errors = CandidateRules.Validate(draft);
            if (errors.Count > 0)
            {
                return errors;
            }

            candidateId = _store.Register(draft, userId, savedAt);
            return errors;
        }

        public IReadOnlyList<string> Update(string candidateId, CandidateDraft draft, string savedAt)
        {
            var errors = CandidateRules.Validate(draft);
            if (errors.Count > 0)
            {
                return errors;
            }

            _store.Update(candidateId, draft, savedAt);
            return errors;
        }

        public void Archive(string candidateId, string savedAt)
        {
            _store.Archive(candidateId, savedAt);
        }

        /// <summary>Records the delegation's file number and date (dd/MM/yyyy). Both empty clears them.</summary>
        public IReadOnlyList<string> SetDelegationFile(string enrolmentId, string fileNumber, string filedOn, string savedAt)
        {
            var number = (fileNumber ?? "").Trim();
            var day = (filedOn ?? "").Trim();
            var iso = "";
            if (day.Length > 0)
            {
                if (!DateTime.TryParseExact(day, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    return new[] { "candidate.delegationDate" };
                }

                iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            _store.SetDelegationFile(enrolmentId, number, iso, savedAt);
            return new string[0];
        }
    }
}
