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

        public bool IsRegistered => PendingExaminationId.Length > 0;

        public bool HasCompleteFile => MissingDocuments == 0;
    }

    public interface ICandidateBoardStore
    {
        IReadOnlyList<CandidateBoardRow> Rows();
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
        /// <summary>Ready to be put on the next session's list: file complete and not already registered.</summary>
        public static bool IsReady(CandidateBoardRow row)
        {
            return row.HasCompleteFile && !row.IsRegistered && row.Phase != Phases.Licensed;
        }

        public static bool Matches(CandidateBoardRow row, string filter)
        {
            switch (filter)
            {
                case BoardFilters.Ready:
                    return IsReady(row);
                case BoardFilters.Failed:
                    return row.LastExamResult == ExamResults.Failed || row.LastExamResult == ExamResults.Absent;
                case BoardFilters.Blocked:
                    return !row.HasCompleteFile;
                default:
                    return true;
            }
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
                row.PublicCode, row.DelegationFileNumber, row.Phone);
            return haystack.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static IReadOnlyList<CandidateBoardRow> Visible(IEnumerable<CandidateBoardRow> rows, string phase, string filter, string search)
        {
            return rows.Where(row => row.Phase == phase && Matches(row, filter) && MatchesSearch(row, search)).ToList();
        }
    }
}
