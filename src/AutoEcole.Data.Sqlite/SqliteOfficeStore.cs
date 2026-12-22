using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteOfficeStore : IDashboardStore, IPrintStore
    {
        private readonly string _databaseFile;

        public SqliteOfficeStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public DashboardCounts Counts(string today)
        {
            var day = DateTime.ParseExact(today, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var tomorrow = day.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var monthStart = new DateTime(day.Year, day.Month, 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var nextMonth = new DateTime(day.Year, day.Month, 1).AddMonths(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var warning = ExpiryWarningDays();
            var limit = day.AddDays(warning).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return new DashboardCounts
                {
                    TotalCandidates = (int)connection.ExecuteScalar<long>("SELECT COUNT(*) FROM candidates;"),
                    ActiveCandidates = (int)connection.ExecuteScalar<long>("SELECT COUNT(*) FROM candidates WHERE status = 'active';"),
                    IncompleteDocuments = (int)connection.ExecuteScalar<long>(@"
SELECT COUNT(DISTINCT c.id)
FROM candidates c
JOIN enrolments e ON e.candidate_id = c.id
JOIN candidate_documents d ON d.enrolment_id = e.id
JOIN candidate_document_requirements r ON r.document_id = d.id AND r.is_mandatory = 1
WHERE c.status = 'active'
  AND (d.status <> 'validated' OR (d.expiry_on IS NOT NULL AND d.expiry_on < $today));", new { today }),
                    TodaysLessons = (int)connection.ExecuteScalar<long>(@"
SELECT COUNT(*) FROM lessons WHERE starts_at >= $today AND starts_at < $tomorrow;", new { today, tomorrow }),
                    UpcomingExams = (int)connection.ExecuteScalar<long>(@"
SELECT COUNT(*) FROM examinations WHERE result = 'pending' AND exam_on >= $today;", new { today }),
                    TrainingComplete = (int)connection.ExecuteScalar<long>(@"
SELECT COUNT(*) FROM enrolments e
JOIN training_programmes p ON p.id = e.programme_id
WHERE COALESCE((SELECT SUM(duration_minutes) FROM lessons WHERE enrolment_id = e.id AND lesson_type = 'theory' AND counts_toward_hours = 1), 0) >= p.theory_minutes_required
  AND COALESCE((SELECT SUM(duration_minutes) FROM lessons WHERE enrolment_id = e.id AND lesson_type = 'practical' AND counts_toward_hours = 1), 0) >= p.practical_minutes_required;"),
                    MonthPaymentsMinor = connection.ExecuteScalar<long>(@"
SELECT COALESCE((SELECT SUM(amount_minor) FROM financial_transactions WHERE kind = 'payment' AND occurred_on >= $monthStart AND occurred_on < $nextMonth), 0)
     - COALESCE((SELECT SUM(r.amount_minor) FROM financial_transactions r
                 JOIN financial_transactions p ON p.id = r.reverses_transaction_id
                 WHERE r.kind = 'reversal' AND p.kind = 'payment' AND r.occurred_on >= $monthStart AND r.occurred_on < $nextMonth), 0);", new { monthStart, nextMonth }),
                    OutstandingMinor = connection.ExecuteScalar<long>(@"
SELECT COALESCE(SUM(b.balance_minor), 0)
FROM enrolment_balances b
JOIN enrolments e ON e.id = b.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
WHERE b.balance_minor > 0 AND c.status = 'active'
  AND e.status IN ('draft', 'active', 'training_complete', 'exam_ready', 'suspended');"),
                    VehicleReminders = (int)connection.ExecuteScalar<long>(@"
SELECT COUNT(*) FROM vehicles
WHERE (insurance_expires_on IS NOT NULL AND insurance_expires_on <= $limit)
   OR (inspection_expires_on IS NOT NULL AND inspection_expires_on <= $limit);", new { limit })
                };
            }
        }

        public SchoolHeading School()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var rows = connection.Query<SettingRow>("SELECT key AS Key, value AS Value FROM school_settings;").ToDictionary(row => row.Key, row => row.Value);
                string Read(string key)
                {
                    return rows.TryGetValue(key, out var value) ? value : "";
                }

                return new SchoolHeading
                {
                    Name = Read("school.name"),
                    AddressLine = Read("school.address_line"),
                    Wilaya = Read("school.wilaya"),
                    Commune = Read("school.commune"),
                    Phone = Read("school.phone"),
                    LogoPath = Read("school.logo_path"),
                    ApprovalNumber = Read("school.approval_number")
                };
            }
        }

        public ReceiptFacts Receipt(string transactionId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var row = connection.QuerySingle<ReceiptRow>(@"
SELECT t.id AS TransactionId, t.kind AS Kind, t.public_code AS PublicCode, t.amount_minor AS AmountMinor,
       t.currency_code AS CurrencyCode, t.occurred_on AS OccurredOn, t.enrolment_id AS EnrolmentId,
       COALESCE(m.label_fr, '') AS MethodLabelFr, COALESCE(m.label_ar, '') AS MethodLabelAr,
       c.family_name AS FamilyName, c.given_name AS GivenName,
       COALESCE(c.arabic_family_name, '') AS ArabicFamilyName, COALESCE(c.arabic_given_name, '') AS ArabicGivenName,
       e.public_code AS EnrolmentCode, c.public_code AS CandidateCode, lc.code AS CategoryCode,
       COALESCE(t.notes, '') AS Notes, t.created_at AS CreatedAt, COALESCE(u.display_name, '') AS IssuedBy,
       COALESCE(rc.public_number, '') AS ExistingNumber, COALESCE(rc.language, '') AS ExistingLanguage,
       COALESCE(rc.pdf_relative_path, '') AS ExistingPath
FROM financial_transactions t
JOIN enrolments e ON e.id = t.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
JOIN licence_categories lc ON lc.id = e.category_id
LEFT JOIN payment_methods m ON m.id = t.payment_method_id
LEFT JOIN receipts rc ON rc.transaction_id = t.id
LEFT JOIN users u ON u.id = rc.issued_by_user_id
WHERE t.id = $id;", new { id = transactionId });
                // The account as it stood when this entry was recorded, so a reprint shows the same figures.
                // Signs follow the effect, so reversals count against what they cancel.
                var position = connection.QuerySingle<PositionRow>(@"
SELECT (SELECT COALESCE((SELECT x.price_minor FROM enrolment_prices x
                         WHERE x.enrolment_id = $enrolmentId AND x.created_at <= $createdAt
                         ORDER BY x.created_at DESC, x.rowid DESC LIMIT 1), p.theory_price_minor + p.practical_price_minor)
        FROM enrolments e JOIN training_programmes p ON p.id = e.programme_id WHERE e.id = $enrolmentId)
     + COALESCE(SUM(CASE WHEN COALESCE(o.kind, t.kind) IN ('charge', 'discount')
                          AND COALESCE(o.charge_code, t.charge_code, '') NOT IN ('theory_training', 'practical_training', 'training_package')
                         THEN CASE WHEN t.effect = 'increase_balance' THEN t.amount_minor ELSE -t.amount_minor END ELSE 0 END), 0) AS Due,
       COALESCE(SUM(CASE WHEN COALESCE(o.kind, t.kind) IN ('payment', 'refund') AND t.id <> $id
                         THEN CASE WHEN t.effect = 'decrease_balance' THEN t.amount_minor ELSE -t.amount_minor END ELSE 0 END), 0) AS PaidBefore
FROM financial_transactions t
LEFT JOIN financial_transactions o ON o.id = t.reverses_transaction_id
WHERE t.enrolment_id = $enrolmentId
  AND (t.created_at < $createdAt OR (t.created_at = $createdAt AND t.public_code <= $code));",
                    new { id = transactionId, enrolmentId = row.EnrolmentId, createdAt = row.CreatedAt, code = row.PublicCode });
                var signed = row.Kind == "refund" ? -row.AmountMinor : row.AmountMinor;
                var balance = EnrolmentBalances.Read(connection, null, row.EnrolmentId).BalanceMinor;
                return new ReceiptFacts
                {
                    TransactionId = row.TransactionId,
                    Kind = row.Kind,
                    PublicCode = row.PublicCode,
                    AmountMinor = row.AmountMinor,
                    CurrencyCode = row.CurrencyCode,
                    OccurredOn = row.OccurredOn,
                    MethodLabelFr = row.MethodLabelFr,
                    MethodLabelAr = row.MethodLabelAr,
                    FamilyName = row.FamilyName,
                    GivenName = row.GivenName,
                    ArabicFamilyName = row.ArabicFamilyName,
                    ArabicGivenName = row.ArabicGivenName,
                    EnrolmentCode = row.EnrolmentCode,
                    EnrolmentId = row.EnrolmentId,
                    BalanceMinor = balance,
                    CandidateCode = row.CandidateCode,
                    CategoryCode = row.CategoryCode,
                    Notes = row.Notes,
                    IssuedBy = row.IssuedBy,
                    DueMinor = position.Due,
                    PaidBeforeMinor = position.PaidBefore,
                    BalanceAfterMinor = position.Due - position.PaidBefore - signed,
                    ExistingNumber = row.ExistingNumber,
                    ExistingLanguage = row.ExistingLanguage,
                    ExistingPath = row.ExistingPath
                };
            }
        }

        public string AllocateReceipt(string transactionId, string language, Guid userId, string issuedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var existing = connection.ExecuteScalar<string>("SELECT public_number FROM receipts WHERE transaction_id = $id;", new { id = transactionId }, transaction) ?? "";
                if (existing.Length > 0)
                {
                    return existing;
                }

                var row = connection.QuerySingle<SequenceRow>("SELECT prefix AS Prefix, next_value AS NextValue FROM number_sequences WHERE key = 'receipt';", transaction: transaction);
                connection.Execute("UPDATE number_sequences SET next_value = next_value + 1 WHERE key = 'receipt';", transaction: transaction);
                var number = row.Prefix + "-" + row.NextValue.ToString(CultureInfo.InvariantCulture);
                connection.Execute(@"
INSERT INTO receipts (id, transaction_id, public_number, language, pdf_relative_path, issued_at, issued_by_user_id)
VALUES ($id, $transactionId, $number, $language, $path, $issuedAt, $userId);", new
                {
                    id = Guid.NewGuid().ToString(),
                    transactionId,
                    number,
                    language,
                    path = "Documents/Receipts/" + number + ".pdf",
                    issuedAt,
                    userId = userId.ToString()
                }, transaction);
                transaction.Commit();
                return number;
            }
        }

        public IReadOnlyList<LedgerRow> Entries(string enrolmentId)
        {
            return new SqliteLedgerStore(_databaseFile).Entries(enrolmentId);
        }

        public LedgerStatement Statement(string enrolmentId)
        {
            return new SqliteLedgerStore(_databaseFile).Statement(enrolmentId);
        }

        public CandidateFile CandidateByEnrolment(string enrolmentId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var candidateId = connection.ExecuteScalar<string>("SELECT candidate_id FROM enrolments WHERE id = $id;", new { id = enrolmentId }) ?? "";
                return new SqliteCandidateStore(_databaseFile).Load(candidateId);
            }
        }

        public TrainingProgress Progress(string enrolmentId)
        {
            return new SqliteLessonStore(_databaseFile).Progress(enrolmentId);
        }

        public IReadOnlyList<LessonRecord> Lessons(string enrolmentId)
        {
            return new SqliteLessonStore(_databaseFile).LessonsFor(enrolmentId);
        }

        public IReadOnlyList<ExamRecord> Attempts(string enrolmentId)
        {
            return new SqliteExamStore(_databaseFile).Attempts(enrolmentId);
        }

        public IReadOnlyList<LessonRecord> LessonsOn(string day)
        {
            var next = DateTime.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1).ToString("yyyy-MM-dd'T'00:00", CultureInfo.InvariantCulture);
            return new SqliteLessonStore(_databaseFile).Lessons(day + "T00:00", next);
        }

        public IReadOnlyList<ExamPrepRow> UpcomingExams(string today)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<ExamPrepDbRow>(@"
SELECT x.exam_on AS ExamOn, c.given_name AS GivenName, c.family_name AS FamilyName,
       COALESCE(c.arabic_given_name, '') AS ArabicGivenName, COALESCE(c.arabic_family_name, '') AS ArabicFamilyName,
       x.exam_type AS ExamType, x.centre_name AS CentreName, x.attempt_number AS AttemptNumber
FROM examinations x
JOIN enrolments e ON e.id = x.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
WHERE x.result = 'pending' AND x.exam_on >= $today
ORDER BY x.exam_on, c.family_name;", new { today }).Select(row => new ExamPrepRow
                {
                    ExamOn = row.ExamOn,
                    GivenName = row.GivenName,
                    FamilyName = row.FamilyName,
                    ArabicGivenName = row.ArabicGivenName,
                    ArabicFamilyName = row.ArabicFamilyName,
                    ExamType = row.ExamType,
                    CentreName = row.CentreName,
                    AttemptNumber = (int)row.AttemptNumber
                }).ToList();
            }
        }

        public IReadOnlyList<LedgerRow> ReceiptChoices(string enrolmentId)
        {
            return Entries(enrolmentId).Where(row => row.Kind == LedgerKinds.Payment || row.Kind == LedgerKinds.Refund).ToList();
        }

        private int ExpiryWarningDays()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var raw = connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'vehicles.expiry_warning_days';");
                return int.TryParse(raw, out var days) && days > 0 ? days : 30;
            }
        }

        private sealed class SettingRow
        {
            public string Key { get; set; } = "";

            public string Value { get; set; } = "";
        }

        private sealed class ExamPrepDbRow
        {
            public string ExamOn { get; set; } = "";

            public string GivenName { get; set; } = "";

            public string FamilyName { get; set; } = "";

            public string ArabicGivenName { get; set; } = "";

            public string ArabicFamilyName { get; set; } = "";

            public string ExamType { get; set; } = "";

            public string CentreName { get; set; } = "";

            public long AttemptNumber { get; set; }
        }

        private sealed class SequenceRow
        {
            public string Prefix { get; set; } = "";

            public long NextValue { get; set; }
        }

        private sealed class ReceiptRow
        {
            public string TransactionId { get; set; } = "";

            public string Kind { get; set; } = "";

            public string PublicCode { get; set; } = "";

            public long AmountMinor { get; set; }

            public string CurrencyCode { get; set; } = "";

            public string OccurredOn { get; set; } = "";

            public string EnrolmentId { get; set; } = "";

            public string MethodLabelFr { get; set; } = "";

            public string MethodLabelAr { get; set; } = "";

            public string FamilyName { get; set; } = "";

            public string GivenName { get; set; } = "";

            public string ArabicFamilyName { get; set; } = "";

            public string ArabicGivenName { get; set; } = "";

            public string EnrolmentCode { get; set; } = "";

            public string ExistingNumber { get; set; } = "";

            public string ExistingLanguage { get; set; } = "";

            public string ExistingPath { get; set; } = "";

            public string CandidateCode { get; set; } = "";

            public string CategoryCode { get; set; } = "";

            public string Notes { get; set; } = "";

            public string CreatedAt { get; set; } = "";

            public string IssuedBy { get; set; } = "";
        }

        private sealed class PositionRow
        {
            public long Due { get; set; }

            public long PaidBefore { get; set; }
        }
    }
}
