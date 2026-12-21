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

        /// <summary>yyyy-MM-dd the document was handed in (scan or paper), or empty.</summary>
        public string SubmittedOn { get; set; } = "";

        /// <summary>Free text; the reason when the document was refused.</summary>
        public string Comments { get; set; } = "";

        /// <summary>The document type has a validity date (a medical certificate): validating it needs one.</summary>
        public bool HasExpiry { get; set; }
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

        /// <summary>
        /// yyyy-MM-dd typed by the manager: the "registered at the school" date of Annex 04. Empty means
        /// the day the candidate's file was created (<see cref="CandidateFile.CreatedOn"/>).
        /// </summary>
        public string SchoolRegisteredOn { get; set; } = "";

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

        /// <summary>yyyy-MM-dd: the day the candidate's file was created.</summary>
        public string CreatedOn { get; set; } = "";

        public List<EnrolmentRecord> Enrolments { get; set; } = new List<EnrolmentRecord>();

        /// <summary>Sessions whose list (Model 01) is already at the delegation with this candidate on it, waiting for a result.</summary>
        public List<DepositedSession> DepositedSessions { get; set; } = new List<DepositedSession>();

        public bool HasIncompleteMandatoryDocuments
        {
            get
            {
                return Enrolments.SelectMany(enrolment => enrolment.Documents)
                    .Any(document => document.Mandatory && document.Status != DocumentStatuses.Validated);
            }
        }
    }

    /// <summary>A session list already deposited at the delegation; dates yyyy-MM-dd.</summary>
    public sealed class DepositedSession
    {
        public string ExamOn { get; set; } = "";

        public string DepositOn { get; set; } = "";
    }

    /// <summary>The identity fields, as named in the change history and its texts ("history.field.&lt;name&gt;").</summary>
    public static class CandidateFields
    {
        public const string Family = "family";
        public const string Given = "given";
        public const string ArabicFamily = "arabicFamily";
        public const string ArabicGiven = "arabicGiven";
        public const string Birth = "birth";
        public const string BirthPlace = "birthPlace";
        public const string Sex = "sex";
        public const string Phone = "phone";
        public const string Address = "address";
        public const string Commune = "commune";
        public const string Notes = "notes";
        public const string Photo = "photo";
        public const string Category = "category";

        /// <summary>Printed on the deposited list (Model 01) and the training card (Annex 04).</summary>
        public static bool Official(string field)
        {
            return field == Family || field == Given || field == ArabicFamily || field == ArabicGiven || field == Birth || field == Sex;
        }
    }

    /// <summary>One field changed; dates are yyyy-MM-dd, the photo only says it changed.</summary>
    public sealed class CandidateChange
    {
        public string Field { get; set; } = "";

        public string Before { get; set; } = "";

        public string After { get; set; } = "";
    }

    /// <summary>What the audit table says happened to a candidate.</summary>
    public static class CandidateOperations
    {
        public const string Create = "candidate.create";
        public const string Update = "candidate.update";
        public const string Enrol = "candidate.enrol";
        public const string Archive = "candidate.archive";
        public const string Restore = "candidate.restore";
    }

    public sealed class CandidateHistoryEntry
    {
        /// <summary>yyyy-MM-ddTHH:mm:ss.</summary>
        public string OccurredAt { get; set; } = "";

        public string UserName { get; set; } = "";

        /// <summary>One of <see cref="CandidateOperations"/>.</summary>
        public string Operation { get; set; } = "";

        public List<CandidateChange> Changes { get; set; } = new List<CandidateChange>();

        /// <summary>The enrolment opened, for a creation or a new enrolment (EN-0099).</summary>
        public string EnrolmentCode { get; set; } = "";

        public string CategoryCode { get; set; } = "";
    }

    /// <summary>Someone already on file under the same name; shown as a warning, never a refusal.</summary>
    public sealed class CandidateMatch
    {
        public string Id { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        /// <summary>yyyy-MM-dd.</summary>
        public string BirthDate { get; set; } = "";

        public string Status { get; set; } = "";

        /// <summary>The latest enrolment: its category and phase (licensed when the permit was obtained).</summary>
        public string CategoryCode { get; set; } = "";

        public string Phase { get; set; } = "";
    }

    public interface ICandidateStore
    {
        IReadOnlyList<CandidateSummary> Search(string term);

        CandidateFile Load(string candidateId);

        string Register(CandidateDraft draft, Guid userId, string savedAt);

        /// <summary>Saves the identity and records <paramref name="changes"/> in the history (nothing is recorded when empty).</summary>
        void Update(string candidateId, CandidateDraft draft, IReadOnlyList<CandidateChange> changes, Guid userId, string savedAt);

        string Enrol(string candidateId, string categoryId, Guid userId, string savedAt);

        void Archive(string candidateId, Guid userId, string savedAt);

        /// <summary>Brings an archived candidate back into the lists.</summary>
        void Restore(string candidateId, Guid userId, string savedAt);

        /// <summary>The candidate's history, newest first.</summary>
        IReadOnlyList<CandidateHistoryEntry> History(string candidateId);

        /// <summary>Candidates whose family and given names are the same, letter case and accents aside.</summary>
        IReadOnlyList<CandidateMatch> SameName(string familyName, string givenName);

        /// <param name="comments">The refusal reason; null leaves the comment as it is.</param>
        void SetDocumentStatus(string documentId, string status, string expiryOn, Guid userId, string savedAt, string? comments = null);

        void AttachFile(string documentId, string relativePath, string sha256, string savedAt);

        void CopyFile(string sourceDocumentId, string targetEnrolmentId, string savedAt);

        int ExpireDue(string today, string savedAt);

        void SetDelegationFile(string enrolmentId, string fileNumber, string filedOn, string savedAt);

        /// <summary>The Annex 04 "registered at the school" date (yyyy-MM-dd); empty goes back to the file's creation day.</summary>
        void SetSchoolRegistration(string enrolmentId, string registeredOn, string savedAt);
    }

    public static class CandidateRules
    {
        /// <summary>Under this age the parental authorization is a mandatory document (see migration 7).</summary>
        public const int MajorityAge = 18;

        public const string ParentalAuthorization = "parental_authorization";

        /// <summary>Whole years on <paramref name="today"/> for a dd/MM/yyyy or yyyy-MM-dd birth date; null when it is not a date.</summary>
        public static int? Age(string birthDate, string today)
        {
            var text = (birthDate ?? "").Trim();
            if (!DateTime.TryParseExact(text, new[] { "dd/MM/yyyy", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var born)
                || !DateTime.TryParseExact(today ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                return null;
            }

            var age = day.Year - born.Year;
            if (born.Date > day.AddYears(-age))
            {
                age--;
            }

            return age;
        }

        public static bool IsMinor(string birthDate, string today)
        {
            var age = Age(birthDate, today);
            return age.HasValue && age.Value < MajorityAge;
        }

        /// <summary>
        /// What is wrong, field by field (keys of <see cref="CandidateFields"/>), for a form that marks each field.
        /// The same rules as <see cref="Validate"/>.
        /// </summary>
        public static IReadOnlyDictionary<string, string> FieldErrors(CandidateDraft draft, bool needsCategory)
        {
            var errors = new Dictionary<string, string>();
            void Required(string field, string value)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    errors[field] = "candidate.field.required";
                }
            }

            Required(CandidateFields.Family, draft.FamilyName);
            Required(CandidateFields.Given, draft.GivenName);
            Required(CandidateFields.Phone, draft.Phone);
            Required(CandidateFields.Address, draft.AddressLine);
            Required(CandidateFields.Commune, draft.Commune);
            var birth = (draft.BirthDate ?? "").Trim();
            if (birth.Length == 0)
            {
                errors[CandidateFields.Birth] = "candidate.field.required";
            }
            else if (!DateTime.TryParseExact(birth, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                errors[CandidateFields.Birth] = "candidate.field.date";
            }

            var sex = (draft.Sex ?? "").Trim();
            if (sex.Length == 0 || !Sexes.Valid(sex))
            {
                errors[CandidateFields.Sex] = "candidate.field.sex";
            }

            if (needsCategory && string.IsNullOrWhiteSpace(draft.CategoryId))
            {
                errors[CandidateFields.Category] = "candidate.categoryMissing";
            }

            return errors;
        }

        /// <summary>The identity fields that differ between the file and the draft, in form order.</summary>
        public static IReadOnlyList<CandidateChange> Changes(CandidateFile file, CandidateDraft draft)
        {
            var changes = new List<CandidateChange>();
            void Compare(string field, string before, string after)
            {
                var was = (before ?? "").Trim();
                var now = (after ?? "").Trim();
                if (!string.Equals(was, now, StringComparison.Ordinal))
                {
                    changes.Add(new CandidateChange { Field = field, Before = was, After = now });
                }
            }

            Compare(CandidateFields.Family, file.FamilyName, draft.FamilyName);
            Compare(CandidateFields.Given, file.GivenName, draft.GivenName);
            Compare(CandidateFields.ArabicFamily, file.ArabicFamilyName, draft.ArabicFamilyName);
            Compare(CandidateFields.ArabicGiven, file.ArabicGivenName, draft.ArabicGivenName);
            Compare(CandidateFields.Birth, file.BirthDate, ToIsoDate(draft.BirthDate));
            Compare(CandidateFields.BirthPlace, file.BirthPlace, draft.BirthPlace);
            Compare(CandidateFields.Sex, file.Sex, draft.Sex);
            Compare(CandidateFields.Phone, file.Phone, draft.Phone);
            Compare(CandidateFields.Address, file.AddressLine, draft.AddressLine);
            Compare(CandidateFields.Commune, file.Commune, draft.Commune);
            Compare(CandidateFields.Notes, file.Notes, draft.Notes);
            if (!string.Equals(file.PhotoRelativePath ?? "", draft.PhotoRelativePath ?? "", StringComparison.Ordinal))
            {
                changes.Add(new CandidateChange { Field = CandidateFields.Photo });
            }

            return changes;
        }

        /// <summary>Upper case without accents, for comparing names typed differently.</summary>
        public static string NameKey(string name)
        {
            var decomposed = (name ?? "").Trim().Normalize(System.Text.NormalizationForm.FormD);
            var kept = decomposed.Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark).ToArray();
            return string.Join(" ", new string(kept).ToUpperInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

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

        /// <summary>Saves the identity when something changed, and records each change in the history.</summary>
        public IReadOnlyList<string> Update(string candidateId, CandidateDraft draft, Guid userId, string savedAt)
        {
            var errors = CandidateRules.Validate(draft);
            if (errors.Count > 0)
            {
                return errors;
            }

            var changes = CandidateRules.Changes(_store.Load(candidateId), draft);
            if (changes.Count > 0)
            {
                _store.Update(candidateId, draft, changes, userId, savedAt);
            }

            return errors;
        }

        public void Archive(string candidateId, Guid userId, string savedAt)
        {
            _store.Archive(candidateId, userId, savedAt);
        }

        public void Restore(string candidateId, Guid userId, string savedAt)
        {
            _store.Restore(candidateId, userId, savedAt);
        }

        public IReadOnlyList<CandidateHistoryEntry> History(string candidateId)
        {
            return _store.History(candidateId);
        }

        /// <summary>Others on file under the same name (a duplicate is allowed; the form only warns).</summary>
        public IReadOnlyList<CandidateMatch> PossibleDuplicates(string familyName, string givenName, string exceptCandidateId = "")
        {
            if (string.IsNullOrWhiteSpace(familyName) || string.IsNullOrWhiteSpace(givenName))
            {
                return Array.Empty<CandidateMatch>();
            }

            return _store.SameName(familyName, givenName).Where(match => match.Id != exceptCandidateId).ToList();
        }

        /// <summary>
        /// Accepts or refuses a document handed in. Accepting one whose type has a validity date needs that date
        /// (dd/MM/yyyy), not already past; refusing needs a reason, kept as the document's comment.
        /// </summary>
        public IReadOnlyList<string> ReviewDocument(string documentId, bool accepted, bool hasExpiry, string expiryOn, string reason, Guid userId, string today, string savedAt)
        {
            if (!accepted)
            {
                var why = (reason ?? "").Trim();
                if (why.Length == 0)
                {
                    return new[] { "candidate.reasonRequired" };
                }

                _store.SetDocumentStatus(documentId, DocumentStatuses.Rejected, "", userId, savedAt, why);
                return new string[0];
            }

            var iso = "";
            var day = (expiryOn ?? "").Trim();
            if (hasExpiry && day.Length == 0)
            {
                return new[] { "candidate.expiryRequired" };
            }

            if (day.Length > 0)
            {
                if (!DateTime.TryParseExact(day, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    return new[] { "candidate.expiryDate" };
                }

                iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (string.CompareOrdinal(iso, today) < 0)
                {
                    return new[] { "candidate.expiryPast" };
                }
            }

            _store.SetDocumentStatus(documentId, DocumentStatuses.Validated, iso, userId, savedAt, "");
            return new string[0];
        }

        /// <summary>The original was handed in on paper: the document waits for its check.</summary>
        public void MarkReceived(string documentId, Guid userId, string savedAt)
        {
            _store.SetDocumentStatus(documentId, DocumentStatuses.Submitted, "", userId, savedAt, "");
        }

        /// <summary>A scan was attached (or replaced): the document waits for its check again.</summary>
        public void AttachFile(string documentId, string relativePath, string sha256, string savedAt)
        {
            _store.AttachFile(documentId, relativePath, sha256, savedAt);
        }

        /// <summary>Reuses the scan of the same document from another enrolment of the candidate.</summary>
        public IReadOnlyList<string> CopyFile(string sourceDocumentId, string targetEnrolmentId, string savedAt)
        {
            try
            {
                _store.CopyFile(sourceDocumentId, targetEnrolmentId, savedAt);
                return new string[0];
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("candidate.", StringComparison.Ordinal))
            {
                return new[] { exception.Message };
            }
        }

        /// <summary>Opens a new enrolment in another category (one open enrolment per category).</summary>
        public IReadOnlyList<string> Enrol(string candidateId, string categoryId, Guid userId, string savedAt, out string enrolmentId)
        {
            enrolmentId = "";
            if (string.IsNullOrWhiteSpace(categoryId))
            {
                return new[] { "candidate.categoryMissing" };
            }

            try
            {
                enrolmentId = _store.Enrol(candidateId, categoryId, userId, savedAt);
                return new string[0];
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("candidate.", StringComparison.Ordinal))
            {
                return new[] { exception.Message };
            }
        }

        /// <summary>Records the delegation's file number and date (dd/MM/yyyy). Both empty clears them.</summary>
        public IReadOnlyList<string> SetDelegationFile(string enrolmentId, string fileNumber, string filedOn, string savedAt)
        {
            var number = (fileNumber ?? "").Trim();
            if (!TryIsoDay(filedOn, out var iso))
            {
                return new[] { "candidate.delegationDate" };
            }

            _store.SetDelegationFile(enrolmentId, number, iso, savedAt);
            return new string[0];
        }

        /// <summary>
        /// Sets the Annex 04 "registered at the school" date (dd/MM/yyyy, not in the future). Empty goes back
        /// to the day the candidate's file was created.
        /// </summary>
        public IReadOnlyList<string> SetSchoolRegistration(string enrolmentId, string registeredOn, string savedAt)
        {
            if (!TryIsoDay(registeredOn, out var iso) || IsAfter(iso, savedAt))
            {
                return new[] { "candidate.schoolRegisteredDate" };
            }

            _store.SetSchoolRegistration(enrolmentId, iso, savedAt);
            return new string[0];
        }

        /// <summary>
        /// The delegation file and the school registration date of the enrolment card, saved together: nothing
        /// is written unless both dates are valid.
        /// </summary>
        public IReadOnlyList<string> SetEnrolmentDates(string enrolmentId, string fileNumber, string filedOn, string schoolRegisteredOn, string savedAt)
        {
            var errors = new List<string>();
            if (!TryIsoDay(filedOn, out var filedIso))
            {
                errors.Add("candidate.delegationDate");
            }

            if (!TryIsoDay(schoolRegisteredOn, out var schoolIso) || IsAfter(schoolIso, savedAt))
            {
                errors.Add("candidate.schoolRegisteredDate");
            }

            if (errors.Count > 0)
            {
                return errors;
            }

            _store.SetDelegationFile(enrolmentId, (fileNumber ?? "").Trim(), filedIso, savedAt);
            _store.SetSchoolRegistration(enrolmentId, schoolIso, savedAt);
            return errors;
        }

        /// <summary>dd/MM/yyyy → yyyy-MM-dd; empty stays empty; anything else is refused.</summary>
        private static bool TryIsoDay(string typed, out string iso)
        {
            iso = "";
            var day = (typed ?? "").Trim();
            if (day.Length == 0)
            {
                return true;
            }

            if (!DateTime.TryParseExact(day, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return false;
            }

            iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return true;
        }

        private static bool IsAfter(string isoDay, string savedAt)
        {
            var stamp = savedAt ?? "";
            var today = stamp.Length >= 10 ? stamp.Substring(0, 10) : "";
            return isoDay.Length > 0 && today.Length > 0 && string.CompareOrdinal(isoDay, today) > 0;
        }
    }
}
