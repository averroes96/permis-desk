using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoEcole.Application
{
    /// <summary>
    /// One line of the candidates board: an open enrolment with what the school needs to decide the next
    /// step (its phase, last exam, missing documents, balance, and whether it already sits in a session).
    /// </summary>
    public sealed class CandidateBoardRow
    {
        public string EnrolmentId { get; set; } = "";

        public string CandidateId { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string Phone { get; set; } = "";

        public string Sex { get; set; } = "";

        public string DelegationFileNumber { get; set; } = "";

        /// <summary>yyyy-MM-dd</summary>
        public string RegisteredOn { get; set; } = "";

        public string Phase { get; set; } = Phases.Code;

        /// <summary>yyyy-MM-dd of the latest exam with a result, or empty.</summary>
        public string LastExamOn { get; set; } = "";

        public string LastExamType { get; set; } = "";

        public string LastExamResult { get; set; } = "";

        public int MissingDocuments { get; set; }

        public long BalanceMinor { get; set; }

        /// <summary>The pending exam in a session, if the candidate is already registered.</summary>
        public string PendingExaminationId { get; set; } = "";

        public string PendingExamOn { get; set; } = "";

        public string CategoryId { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        /// <summary>active or archived.</summary>
        public string CandidateStatus { get; set; } = "active";

        /// <summary>yyyy-MM-dd the circulation exam was passed, for a licensed candidate; empty otherwise.</summary>
        public string LicensedOn { get; set; } = "";

        public bool IsArchived => CandidateStatus == "archived";

        public bool IsLicensed => Phase == Phases.Licensed;

        public bool IsRegistered => PendingExaminationId.Length > 0;

        public bool HasCompleteFile => MissingDocuments == 0;
    }

    public interface ICandidateBoardStore
    {
        /// <summary>Candidates in training: active, with an open enrolment.</summary>
        IReadOnlyList<CandidateBoardRow> Rows();

        /// <summary>Former candidates: licensed, or archived.</summary>
        IReadOnlyList<CandidateBoardRow> Former();
    }

    public static class BoardFilters
    {
        public const string All = "all";
        public const string Ready = "ready";
        public const string Failed = "failed";
        public const string Blocked = "blocked";

        public static readonly IReadOnlyList<string> Ordered = new[] { All, Ready, Failed, Blocked };
    }

    public static class CandidateBoardRules
    {
        /// <summary>
        /// What is owed stops the candidate going to the exam: always before the circulation exam (no licence without full
        /// payment), and before the others when the school requires it.
        /// </summary>
        public static bool PaymentBlocks(CandidateBoardRow row, bool requirePaid)
        {
            return row.BalanceMinor > 0 && (requirePaid || row.Phase == Phases.Circulation);
        }

        /// <summary>Ready to be put on a session's list: file complete, nothing owed that blocks, not already registered.</summary>
        public static bool IsReady(CandidateBoardRow row, bool requirePaid)
        {
            return row.HasCompleteFile && !PaymentBlocks(row, requirePaid) && !row.IsRegistered && !row.IsLicensed && !row.IsArchived;
        }

        public static bool IsReady(CandidateBoardRow row)
        {
            return IsReady(row, false);
        }

        public static bool Matches(CandidateBoardRow row, string filter, bool requirePaid)
        {
            switch (filter)
            {
                case BoardFilters.Ready:
                    return IsReady(row, requirePaid);
                case BoardFilters.Failed:
                    return row.LastExamResult == ExamResults.Failed || row.LastExamResult == ExamResults.Absent;
                case BoardFilters.Blocked:
                    return !row.IsRegistered && (!row.HasCompleteFile || PaymentBlocks(row, requirePaid));
                default:
                    return true;
            }
        }

        public static bool Matches(CandidateBoardRow row, string filter)
        {
            return Matches(row, filter, false);
        }

        /// <summary>Search on Latin name, Arabic name, school code, delegation number or phone.</summary>
        public static bool MatchesSearch(CandidateBoardRow row, string term)
        {
            var text = (term ?? "").Trim();
            if (text.Length == 0)
            {
                return true;
            }

            var haystack = string.Join(" ", row.FamilyName, row.GivenName, row.ArabicFamilyName, row.ArabicGivenName,
                row.FamilyName + " " + row.GivenName, row.GivenName + " " + row.FamilyName, row.PublicCode, row.DelegationFileNumber, row.Phone);
            return haystack.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>A phase tab's rows; a search looks in every phase.</summary>
        public static IReadOnlyList<CandidateBoardRow> Visible(IEnumerable<CandidateBoardRow> rows, string phase, string filter, string search, bool requirePaid)
        {
            var term = search ?? "";
            var searching = term.Trim().Length > 0;
            return rows.Where(row => (searching || row.Phase == phase) && Matches(row, filter, requirePaid) && MatchesSearch(row, term)).ToList();
        }

        public static IReadOnlyList<CandidateBoardRow> Visible(IEnumerable<CandidateBoardRow> rows, string phase, string filter, string search)
        {
            return Visible(rows, phase, filter, search, false);
        }
    }
}
