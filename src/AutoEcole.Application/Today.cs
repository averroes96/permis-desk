using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoEcole.Application
{
    /// <summary>A mandatory or optional document a candidate handed in and nobody has checked yet.</summary>
    public sealed class DocumentToCheck
    {
        public string CandidateId { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string LabelFr { get; set; } = "";

        public string LabelAr { get; set; } = "";

        /// <summary>yyyy-MM-dd the document was handed in, or empty.</summary>
        public string SubmittedOn { get; set; } = "";
    }

    /// <summary>An open enrolment that still owes money.</summary>
    public sealed class OpenBalance
    {
        public string CandidateId { get; set; } = "";

        public string EnrolmentId { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        /// <summary>EN-… and the category: filled by the Caisse's list, empty on the home screen.</summary>
        public string EnrolmentCode { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public long BalanceMinor { get; set; }

        /// <summary>yyyy-MM-dd of the first charge: how long the money has been owed.</summary>
        public string OwedSince { get; set; } = "";
    }

    public sealed class VehicleDeadline
    {
        public string VehicleId { get; set; } = "";

        public string Brand { get; set; } = "";

        public string Model { get; set; } = "";

        public string RegistrationNumber { get; set; } = "";

        /// <summary>"insurance" or "inspection".</summary>
        public string Kind { get; set; } = "";

        public string DueOn { get; set; } = "";
    }

    public sealed class UpcomingExam
    {
        public string CandidateId { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string ExamType { get; set; } = "";

        public string ExamOn { get; set; } = "";

        public string CentreName { get; set; } = "";
    }

    /// <summary>What the "Aujourd'hui" screen shows, read in one go.</summary>
    public sealed class TodaySnapshot
    {
        /// <summary>Payments minus refunds dated today, reversed entries left out.</summary>
        public long PaidTodayMinor { get; set; }

        public int PaymentsToday { get; set; }

        /// <summary>Receipts issued today (first print of each).</summary>
        public int ReceiptsToday { get; set; }

        /// <summary>Active candidates with at least one mandatory document not validated (or expired).</summary>
        public int IncompleteFiles { get; set; }

        public List<DocumentToCheck> DocumentsToCheck { get; set; } = new List<DocumentToCheck>();

        public List<OpenBalance> Balances { get; set; } = new List<OpenBalance>();

        public List<VehicleDeadline> VehicleDeadlines { get; set; } = new List<VehicleDeadline>();

        /// <summary>Pending exams from today to six days later, soonest first.</summary>
        public List<UpcomingExam> ExamsThisWeek { get; set; } = new List<UpcomingExam>();

        /// <summary>When the last backup failed (yyyy-MM-ddTHH:mm:ss); empty when the last one worked.</summary>
        public string BackupFailedAt { get; set; } = "";

        /// <summary>backup.failure.folder or backup.failure.other.</summary>
        public string BackupFailureKey { get; set; } = "";

        /// <summary>The newest backup on record, or empty.</summary>
        public string LastBackupAt { get; set; } = "";
    }

    public interface ITodayStore
    {
        TodaySnapshot Snapshot(string today);
    }

    public static class TodayRules
    {
        /// <summary>A balance is late once its first charge is this many days old.</summary>
        public const int OverdueDays = 30;

        public static IReadOnlyList<OpenBalance> Overdue(IEnumerable<OpenBalance> balances, string today)
        {
            return balances
                .Where(balance => balance.BalanceMinor > 0 && DaysBetween(balance.OwedSince, today) >= OverdueDays)
                .OrderByDescending(balance => DaysBetween(balance.OwedSince, today))
                .ToList();
        }

        /// <summary>Whole days from <paramref name="from"/> to <paramref name="to"/> (yyyy-MM-dd); 0 when a date is missing.</summary>
        public static int DaysBetween(string from, string to)
        {
            return TryDay(from, out var start) && TryDay(to, out var end) ? (int)(end - start).TotalDays : 0;
        }

        private static bool TryDay(string value, out DateTime day)
        {
            var text = value ?? "";
            return DateTime.TryParseExact(text.Length >= 10 ? text.Substring(0, 10) : text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
        }
    }

    public sealed class TodayEditor
    {
        private readonly ITodayStore _store;

        public TodayEditor(ITodayStore store)
        {
            _store = store;
        }

        public TodaySnapshot Snapshot(string today)
        {
            return _store.Snapshot(today);
        }
    }
}
