using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteLedgerStore : ILedgerStore
    {
        private readonly string _databaseFile;

        public SqliteLedgerStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public IReadOnlyList<EnrolmentOption> OpenEnrolments()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<EnrolmentOption>(@"
SELECT e.id AS Id, e.candidate_id AS CandidateId, e.category_id AS CategoryId, e.public_code AS PublicCode,
       c.family_name AS FamilyName, c.given_name AS GivenName,
       COALESCE(c.arabic_family_name, '') AS ArabicFamilyName, COALESCE(c.arabic_given_name, '') AS ArabicGivenName,
       cat.code AS CategoryCode, cat.name_fr AS CategoryNameFr, cat.name_ar AS CategoryNameAr,
       p.default_lesson_minutes AS LessonMinutes
FROM enrolments e
JOIN candidates c ON c.id = e.candidate_id
JOIN licence_categories cat ON cat.id = e.category_id
JOIN training_programmes p ON p.id = e.programme_id
WHERE c.status = 'active'
  AND e.status IN ('draft', 'active', 'training_complete', 'exam_ready', 'suspended')
ORDER BY c.family_name, c.given_name, e.public_code;").ToList();
            }
        }

        public IReadOnlyList<PaymentMethodOption> Methods()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<PaymentMethodOption>(@"
SELECT id AS Id, code AS Code, label_fr AS LabelFr, label_ar AS LabelAr
FROM payment_methods
WHERE is_active = 1
ORDER BY code;").ToList();
            }
        }

        public IReadOnlyList<LedgerRow> Entries(string enrolmentId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<LedgerDbRow>(SelectSql + " WHERE t.enrolment_id = $enrolmentId ORDER BY t.occurred_on, t.created_at, t.public_code;", new { enrolmentId })
                    .Select(Finish)
                    .ToList();
            }
        }

        public LedgerStatement Statement(string enrolmentId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var balance = connection.ExecuteScalar<long>(@"
SELECT COALESCE(SUM(CASE WHEN effect = 'increase_balance' THEN amount_minor ELSE -amount_minor END), 0)
FROM financial_transactions
WHERE enrolment_id = $enrolmentId;", new { enrolmentId });
                return new LedgerStatement { BalanceMinor = balance };
            }
        }

        public string Post(LedgerDraft draft, string occurredOn, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                EnsureEnrolment(connection, transaction, draft.EnrolmentId);
                string? methodId = null;
                if (draft.Kind == LedgerKinds.Payment || draft.Kind == LedgerKinds.Refund)
                {
                    var active = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM payment_methods WHERE id = $id AND is_active = 1;", new { id = draft.PaymentMethodId }, transaction);
                    if (active == 0)
                    {
                        throw new InvalidOperationException("ledger.methodMissing");
                    }

                    methodId = draft.PaymentMethodId;
                }

                var savedId = Guid.NewGuid().ToString();
                connection.Execute(@"
INSERT INTO financial_transactions (
    id, public_code, enrolment_id, kind, charge_code, amount_minor, effect, currency_code, occurred_on,
    payment_method_id, external_reference, recorded_by_user_id, notes, created_at
) VALUES (
    $id, $publicCode, $enrolmentId, $kind, $chargeCode, $amount, $effect, 'DZD', $occurredOn,
    $methodId, $reference, $userId, $notes, $savedAt
);", new
                {
                    id = savedId,
                    publicCode = NextCode(connection, transaction, "transaction"),
                    enrolmentId = draft.EnrolmentId,
                    kind = draft.Kind,
                    chargeCode = draft.Kind == LedgerKinds.Charge ? draft.ChargeCode : null,
                    amount = draft.AmountMinor,
                    effect = LedgerKinds.Effect(draft.Kind),
                    occurredOn,
                    methodId,
                    reference = Blank(draft.ExternalReference),
                    userId = userId.ToString(),
                    notes = Blank(draft.Notes),
                    savedAt
                }, transaction);
                transaction.Commit();
                return savedId;
            }
        }

        public string Reverse(string transactionId, string occurredOn, string notes, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var original = connection.QuerySingleOrDefault<OriginalRow>(@"
SELECT id AS Id, enrolment_id AS EnrolmentId, amount_minor AS AmountMinor, effect AS Effect
FROM financial_transactions WHERE id = $id;", new { id = transactionId }, transaction);
                if (original == null || string.IsNullOrEmpty(original.EnrolmentId))
                {
                    throw new InvalidOperationException("ledger.missing");
                }

                var taken = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM financial_transactions WHERE reverses_transaction_id = $id;", new { id = transactionId }, transaction);
                if (taken > 0)
                {
                    throw new InvalidOperationException("ledger.alreadyReversed");
                }

                var savedId = Guid.NewGuid().ToString();
                connection.Execute(@"
INSERT INTO financial_transactions (
    id, public_code, enrolment_id, kind, amount_minor, effect, currency_code, occurred_on,
    reverses_transaction_id, recorded_by_user_id, notes, created_at
) VALUES (
    $id, $publicCode, $enrolmentId, 'reversal', $amount, $effect, 'DZD', $occurredOn,
    $reverses, $userId, $notes, $savedAt
);", new
                {
                    id = savedId,
                    publicCode = NextCode(connection, transaction, "transaction"),
                    enrolmentId = original.EnrolmentId,
                    amount = original.AmountMinor,
                    effect = LedgerKinds.Opposite(original.Effect),
                    occurredOn,
                    reverses = original.Id,
                    userId = userId.ToString(),
                    notes = Blank(notes),
                    savedAt
                }, transaction);
                connection.Execute(@"
INSERT INTO audit_events (id, occurred_at, user_id, operation, entity_type, entity_id, summary)
VALUES ($id, $savedAt, $userId, 'ledger.reverse', 'financial_transaction', $entityId, $summary);", new
                {
                    id = Guid.NewGuid().ToString(),
                    savedAt,
                    userId = userId.ToString(),
                    entityId = savedId,
                    summary = "{\"reverses\":\"" + original.Id + "\",\"amountMinor\":" + original.AmountMinor.ToString(CultureInfo.InvariantCulture) + "}"
                }, transaction);
                transaction.Commit();
                return savedId;
            }
        }

        private static void EnsureEnrolment(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string enrolmentId)
        {
            var found = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM enrolments WHERE id = $id;", new { id = enrolmentId }, transaction);
            if (found == 0)
            {
                throw new InvalidOperationException("ledger.enrolmentMissing");
            }
        }

        private static string NextCode(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string key)
        {
            var row = connection.QuerySingle<SequenceRow>("SELECT prefix AS Prefix, next_value AS NextValue FROM number_sequences WHERE key = $key;", new { key }, transaction);
            connection.Execute("UPDATE number_sequences SET next_value = next_value + 1 WHERE key = $key;", new { key }, transaction);
            return row.Prefix + "-" + row.NextValue.ToString(CultureInfo.InvariantCulture);
        }

        private static string? Blank(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private const string SelectSql = @"
SELECT t.id AS Id, t.public_code AS PublicCode, COALESCE(t.enrolment_id, '') AS EnrolmentId, t.kind AS Kind,
       COALESCE(t.charge_code, '') AS ChargeCode, t.amount_minor AS AmountMinor, t.effect AS Effect, t.currency_code AS CurrencyCode,
       t.occurred_on AS OccurredOn, COALESCE(t.payment_method_id, '') AS PaymentMethodId,
       COALESCE(m.label_fr, '') AS MethodLabelFr, COALESCE(m.label_ar, '') AS MethodLabelAr,
       COALESCE(t.external_reference, '') AS ExternalReference, COALESCE(t.notes, '') AS Notes,
       CASE WHEN EXISTS (SELECT 1 FROM financial_transactions r WHERE r.reverses_transaction_id = t.id) THEN 1 ELSE 0 END AS Reversed,
       COALESCE((SELECT r.public_code FROM financial_transactions r WHERE r.reverses_transaction_id = t.id), '') AS ReversedByCode,
       COALESCE(o.public_code, '') AS ReversesCode,
       COALESCE(rc.public_number, '') AS ReceiptNumber
FROM financial_transactions t
LEFT JOIN payment_methods m ON m.id = t.payment_method_id
LEFT JOIN financial_transactions o ON o.id = t.reverses_transaction_id
LEFT JOIN receipts rc ON rc.transaction_id = t.id";

        private static LedgerRow Finish(LedgerDbRow row)
        {
            return new LedgerRow
            {
                Id = row.Id,
                PublicCode = row.PublicCode,
                EnrolmentId = row.EnrolmentId,
                Kind = row.Kind,
                ChargeCode = row.ChargeCode,
                AmountMinor = row.AmountMinor,
                Effect = row.Effect,
                CurrencyCode = row.CurrencyCode,
                OccurredOn = row.OccurredOn,
                PaymentMethodId = row.PaymentMethodId,
                MethodLabelFr = row.MethodLabelFr,
                MethodLabelAr = row.MethodLabelAr,
                ExternalReference = row.ExternalReference,
                Notes = row.Notes,
                Reversed = row.Reversed == 1,
                ReversedByCode = row.ReversedByCode,
                ReversesCode = row.ReversesCode,
                ReceiptNumber = row.ReceiptNumber
            };
        }

        private sealed class SequenceRow
        {
            public string Prefix { get; set; } = "";

            public long NextValue { get; set; }
        }

        private sealed class OriginalRow
        {
            public string Id { get; set; } = "";

            public string EnrolmentId { get; set; } = "";

            public long AmountMinor { get; set; }

            public string Effect { get; set; } = "";
        }

        private sealed class LedgerDbRow
        {
            public string Id { get; set; } = "";

            public string PublicCode { get; set; } = "";

            public string EnrolmentId { get; set; } = "";

            public string Kind { get; set; } = "";

            public string ChargeCode { get; set; } = "";

            public long AmountMinor { get; set; }

            public string Effect { get; set; } = "";

            public string CurrencyCode { get; set; } = "";

            public string OccurredOn { get; set; } = "";

            public string PaymentMethodId { get; set; } = "";

            public string MethodLabelFr { get; set; } = "";

            public string MethodLabelAr { get; set; } = "";

            public string ExternalReference { get; set; } = "";

            public string Notes { get; set; } = "";

            public long Reversed { get; set; }

            public string ReversedByCode { get; set; } = "";

            public string ReversesCode { get; set; } = "";

            public string ReceiptNumber { get; set; } = "";
        }
    }
}
