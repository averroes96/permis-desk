using System;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    /// <summary>Reads what the "Aujourd'hui" screen needs: today's takings, files to check, balances, vehicle deadlines, exams of the week.</summary>
    public sealed class SqliteTodayStore : ITodayStore
    {
        private const string OpenEnrolment = "e.status IN ('draft', 'active', 'training_complete', 'exam_ready', 'suspended') AND c.status = 'active'";

        private readonly string _databaseFile;

        public SqliteTodayStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public TodaySnapshot Snapshot(string today)
        {
            var day = DateTime.ParseExact(today, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var weekEnd = day.AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var warning = int.TryParse(connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'vehicles.expiry_warning_days';"), out var days) && days > 0 ? days : 30;
                var limit = day.AddDays(warning).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var snapshot = new TodaySnapshot();

                var takings = connection.QuerySingle<TakingsRow>(@"
SELECT COALESCE(SUM(CASE WHEN t.kind = 'payment' THEN t.amount_minor ELSE -t.amount_minor END), 0) AS NetMinor,
       COALESCE(SUM(CASE WHEN t.kind = 'payment' THEN 1 ELSE 0 END), 0) AS Payments
FROM financial_transactions t
WHERE t.kind IN ('payment', 'refund') AND t.occurred_on = $today
  AND NOT EXISTS (SELECT 1 FROM financial_transactions r WHERE r.reverses_transaction_id = t.id);", new { today });
                snapshot.PaidTodayMinor = takings.NetMinor;
                snapshot.PaymentsToday = (int)takings.Payments;
                snapshot.ReceiptsToday = (int)connection.ExecuteScalar<long>("SELECT COUNT(*) FROM receipts WHERE substr(issued_at, 1, 10) = $today;", new { today });

                snapshot.IncompleteFiles = (int)connection.ExecuteScalar<long>(@"
SELECT COUNT(DISTINCT c.id)
FROM candidates c
JOIN enrolments e ON e.candidate_id = c.id
JOIN candidate_documents d ON d.enrolment_id = e.id
JOIN candidate_document_requirements r ON r.document_id = d.id AND r.is_mandatory = 1
WHERE " + OpenEnrolment + @"
  AND (d.status <> 'validated' OR (d.expiry_on IS NOT NULL AND d.expiry_on < $today));", new { today });

                snapshot.DocumentsToCheck = connection.Query<DocumentToCheck>(@"
SELECT c.id AS CandidateId, c.family_name AS FamilyName, c.given_name AS GivenName,
       t.label_fr AS LabelFr, t.label_ar AS LabelAr, COALESCE(d.submitted_on, '') AS SubmittedOn
FROM candidate_documents d
JOIN enrolments e ON e.id = d.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
JOIN document_types t ON t.id = d.document_type_id
WHERE d.status IN ('submitted', 'under_review') AND " + OpenEnrolment + @"
ORDER BY COALESCE(d.submitted_on, ''), c.family_name, c.given_name;").ToList();

                snapshot.Balances = connection.Query<OpenBalance>(@"
SELECT c.id AS CandidateId, e.id AS EnrolmentId, c.family_name AS FamilyName, c.given_name AS GivenName,
       SUM(CASE WHEN t.effect = 'increase_balance' THEN t.amount_minor ELSE -t.amount_minor END) AS BalanceMinor,
       COALESCE(MIN(CASE WHEN t.kind = 'charge' THEN t.occurred_on END), MIN(t.occurred_on)) AS OwedSince
FROM financial_transactions t
JOIN enrolments e ON e.id = t.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
WHERE " + OpenEnrolment + @"
GROUP BY e.id
HAVING SUM(CASE WHEN t.effect = 'increase_balance' THEN t.amount_minor ELSE -t.amount_minor END) > 0;").ToList();

                snapshot.VehicleDeadlines = connection.Query<VehicleDeadline>(@"
SELECT id AS VehicleId, brand AS Brand, model AS Model, registration_number AS RegistrationNumber, 'insurance' AS Kind, insurance_expires_on AS DueOn
FROM vehicles WHERE insurance_expires_on IS NOT NULL AND insurance_expires_on <= $limit
UNION ALL
SELECT id, brand, model, registration_number, 'inspection', inspection_expires_on
FROM vehicles WHERE inspection_expires_on IS NOT NULL AND inspection_expires_on <= $limit
ORDER BY DueOn;", new { limit }).ToList();

                snapshot.ExamsThisWeek = connection.Query<UpcomingExam>(@"
SELECT c.id AS CandidateId, c.family_name AS FamilyName, c.given_name AS GivenName,
       COALESCE(c.arabic_family_name, '') AS ArabicFamilyName, COALESCE(c.arabic_given_name, '') AS ArabicGivenName,
       x.exam_type AS ExamType, x.exam_on AS ExamOn, x.centre_name AS CentreName
FROM examinations x
JOIN enrolments e ON e.id = x.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
WHERE x.result = 'pending' AND x.exam_on >= $today AND x.exam_on < $weekEnd
ORDER BY x.exam_on, c.family_name, c.given_name;", new { today, weekEnd }).ToList();
                snapshot.BackupFailedAt = connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'backup.failed_at';") ?? "";
                snapshot.BackupFailureKey = connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'backup.failure';") ?? "";
                snapshot.LastBackupAt = connection.ExecuteScalar<string>("SELECT MAX(created_at) FROM backup_records;") ?? "";
                return snapshot;
            }
        }

        private sealed class TakingsRow
        {
            public long NetMinor { get; set; }

            public long Payments { get; set; }
        }
    }
}
