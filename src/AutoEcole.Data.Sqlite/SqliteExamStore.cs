using System;
using System.Collections.Generic;
using System.Linq;
using AutoEcole.Application;
using Dapper;
using Microsoft.Data.Sqlite;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteExamStore : IExamStore
    {
        private readonly string _databaseFile;

        public SqliteExamStore(string databaseFile)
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

        public ExamSnapshot Snapshot(string enrolmentId, string examType)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return LoadSnapshot(connection, null, enrolmentId, examType);
            }
        }

        public IReadOnlyList<ExamRecord> Attempts(string enrolmentId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<ExamRow>(@"
SELECT id AS Id, enrolment_id AS EnrolmentId, exam_type AS ExamType, exam_on AS ExamOn,
       centre_name AS CentreName, attempt_number AS AttemptNumber, result AS Result, COALESCE(comments, '') AS Comments
FROM examinations
WHERE enrolment_id = $enrolmentId
ORDER BY exam_type, attempt_number;", new { enrolmentId }).Select(Finish).ToList();
            }
        }

        public string Save(string id, ExamDraft draft, string examOn, Guid userId, string today, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                if (ExamResults.RequiresEligibility(draft.Result))
                {
                    var decision = ExamRules.Evaluate(LoadSnapshot(connection, transaction, draft.EnrolmentId, draft.ExamType), today);
                    if (!decision.Accepted)
                    {
                        throw new InvalidOperationException(string.Join("|", decision.Reasons));
                    }
                }
                else if (connection.ExecuteScalar<long>("SELECT COUNT(*) FROM enrolments WHERE id = $id;", new { id = draft.EnrolmentId }, transaction) == 0)
                {
                    throw new InvalidOperationException("exam.enrolmentMissing");
                }

                var savedId = (string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString() : id) ?? "";
                try
                {
                    if (string.IsNullOrEmpty(id))
                    {
                        var attempt = connection.ExecuteScalar<long>(@"
SELECT COALESCE(MAX(attempt_number), 0) + 1 FROM examinations
WHERE enrolment_id = $enrolmentId AND exam_type = $examType;", new { enrolmentId = draft.EnrolmentId, examType = draft.ExamType }, transaction);
                        connection.Execute(@"
INSERT INTO examinations (
    id, enrolment_id, category_id, exam_type, exam_on, centre_name, attempt_number, result, comments, recorded_by_user_id, created_at
) VALUES (
    $id, $enrolmentId, (SELECT category_id FROM enrolments WHERE id = $enrolmentId), $examType, $examOn, $centre, $attempt, $result, $comments, $userId, $savedAt
);", new
                        {
                            id = savedId,
                            enrolmentId = draft.EnrolmentId,
                            examType = draft.ExamType,
                            examOn,
                            centre = draft.CentreName.Trim(),
                            attempt,
                            result = draft.Result,
                            comments = string.IsNullOrWhiteSpace(draft.Comments) ? null : draft.Comments.Trim(),
                            userId = userId.ToString(),
                            savedAt
                        }, transaction);
                    }
                    else
                    {
                        connection.Execute(@"
UPDATE examinations
SET exam_type = $examType, exam_on = $examOn, centre_name = $centre, result = $result, comments = $comments
WHERE id = $id;", new
                        {
                            id = savedId,
                            examType = draft.ExamType,
                            examOn,
                            centre = draft.CentreName.Trim(),
                            result = draft.Result,
                            comments = string.IsNullOrWhiteSpace(draft.Comments) ? null : draft.Comments.Trim()
                        }, transaction);
                    }
                }
                catch (SqliteException exception) when (exception.SqliteErrorCode == 19 && exception.Message.IndexOf("UNIQUE", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    throw new InvalidOperationException("exam.attemptTaken");
                }

                if (ExamResults.RequiresEligibility(draft.Result))
                {
                    connection.Execute(@"
UPDATE enrolments
SET status = 'exam_ready', updated_at = $savedAt
WHERE id = $enrolmentId AND status IN ('draft', 'active', 'training_complete', 'suspended');", new { enrolmentId = draft.EnrolmentId, savedAt }, transaction);
                }

                if (draft.Result == ExamResults.Passed)
                {
                    AdvanceAfterPass(connection, transaction, draft.EnrolmentId, draft.ExamType, savedAt);
                }

                transaction.Commit();
                return savedId;
            }
        }

        public void SetPhase(string enrolmentId, string phase, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var previous = connection.ExecuteScalar<string>("SELECT phase FROM enrolments WHERE id = $id;", new { id = enrolmentId }, transaction);
                if (previous == null)
                {
                    throw new InvalidOperationException("exam.enrolmentMissing");
                }

                if (phase == Phases.Licensed && Balance(connection, transaction, enrolmentId) > 0)
                {
                    throw new InvalidOperationException("exam.balanceLicence");
                }

                WritePhase(connection, transaction, enrolmentId, phase, savedAt);
                connection.Execute(@"
INSERT INTO audit_events (id, occurred_at, user_id, operation, entity_type, entity_id, summary)
VALUES ($id, $savedAt, $userId, 'enrolment.phase', 'enrolment', $enrolmentId, $summary);", new
                {
                    id = Guid.NewGuid().ToString(),
                    savedAt,
                    userId = userId.ToString(),
                    enrolmentId,
                    summary = "{\"from\":\"" + previous + "\",\"to\":\"" + phase + "\"}"
                }, transaction);
                transaction.Commit();
            }
        }

        /// <summary>What the enrolment still owes, in centimes.</summary>
        internal static long Balance(System.Data.IDbConnection connection, System.Data.IDbTransaction? transaction, string enrolmentId)
        {
            return connection.ExecuteScalar<long>(@"
SELECT COALESCE(SUM(CASE WHEN effect = 'increase_balance' THEN amount_minor ELSE -amount_minor END), 0)
FROM financial_transactions WHERE enrolment_id = $enrolmentId;", new { enrolmentId }, transaction);
        }

        /// <summary>A pass of the current phase's exam moves the enrolment on; any other pass changes nothing.</summary>
        internal static void AdvanceAfterPass(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string enrolmentId, string examType, string savedAt)
        {
            var phase = connection.ExecuteScalar<string>("SELECT phase FROM enrolments WHERE id = $id;", new { id = enrolmentId }, transaction) ?? "";
            if (phase == examType)
            {
                WritePhase(connection, transaction, enrolmentId, Phases.After(phase), savedAt);
            }
        }

        private static void WritePhase(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string enrolmentId, string phase, string savedAt)
        {
            connection.Execute(@"
UPDATE enrolments
SET phase = $phase,
    status = CASE WHEN $phase = 'licensed' THEN 'passed'
                  WHEN status = 'passed' THEN 'active'
                  ELSE status END,
    updated_at = $savedAt
WHERE id = $enrolmentId;", new { enrolmentId, phase, savedAt }, transaction);
        }

        internal static ExamSnapshot LoadSnapshot(System.Data.IDbConnection connection, System.Data.IDbTransaction? transaction, string enrolmentId, string examType)
        {
            var snapshot = new ExamSnapshot { ExamType = examType };
            var programmeId = connection.ExecuteScalar<string>("SELECT programme_id FROM enrolments WHERE id = $id;", new { id = enrolmentId }, transaction) ?? "";
            if (programmeId.Length == 0)
            {
                return snapshot;
            }

            snapshot.Found = true;
            snapshot.Phase = connection.ExecuteScalar<string>("SELECT phase FROM enrolments WHERE id = $id;", new { id = enrolmentId }, transaction) ?? "";
            var programme = connection.QuerySingle<MinutePair>(@"
SELECT theory_minutes_required AS Theory, practical_minutes_required AS Practical
FROM training_programmes WHERE id = $id;", new { id = programmeId }, transaction);
            snapshot.ProgrammeTheoryMinutes = (int)programme.Theory;
            snapshot.ProgrammePracticalMinutes = (int)programme.Practical;
            var done = connection.QuerySingle<MinutePair>(@"
SELECT
    COALESCE((SELECT SUM(duration_minutes) FROM lessons WHERE enrolment_id = $id AND lesson_type = 'theory' AND counts_toward_hours = 1), 0) AS Theory,
    COALESCE((SELECT SUM(duration_minutes) FROM lessons WHERE enrolment_id = $id AND lesson_type = 'practical' AND counts_toward_hours = 1), 0) AS Practical;", new { id = enrolmentId }, transaction);
            snapshot.TheoryMinutes = (int)done.Theory;
            snapshot.PracticalMinutes = (int)done.Practical;
            var requirement = connection.QuerySingleOrDefault<RequirementRow>(@"
SELECT is_mandatory AS Mandatory,
       CASE WHEN theory_minutes_required IS NULL THEN 0 ELSE 1 END AS TheorySet,
       COALESCE(theory_minutes_required, 0) AS TheoryMinutes,
       CASE WHEN practical_minutes_required IS NULL THEN 0 ELSE 1 END AS PracticalSet,
       COALESCE(practical_minutes_required, 0) AS PracticalMinutes
FROM programme_exam_requirements
WHERE programme_id = $programmeId AND exam_type = $examType;", new { programmeId, examType }, transaction);
            if (requirement != null)
            {
                snapshot.RequirementFound = true;
                snapshot.RequirementMandatory = requirement.Mandatory == 1;
                snapshot.TheoryOverrideSet = requirement.TheorySet == 1;
                snapshot.TheoryOverride = (int)requirement.TheoryMinutes;
                snapshot.PracticalOverrideSet = requirement.PracticalSet == 1;
                snapshot.PracticalOverride = (int)requirement.PracticalMinutes;
            }

            snapshot.Documents = connection.Query<DocumentRow>(@"
SELECT r.is_mandatory AS Mandatory, cd.status AS Status, COALESCE(cd.expiry_on, '') AS ExpiryOn,
       d.code AS Code, d.label_fr AS LabelFr, d.label_ar AS LabelAr
FROM candidate_documents cd
JOIN document_types d ON d.id = cd.document_type_id
JOIN programme_document_requirements r ON r.programme_id = $programmeId AND r.document_type_id = cd.document_type_id
WHERE cd.enrolment_id = $enrolmentId;", new { programmeId, enrolmentId }, transaction).Select(row => new ExamDocumentFact
            {
                Mandatory = row.Mandatory == 1,
                Status = row.Status,
                ExpiryOn = row.ExpiryOn,
                Code = row.Code,
                LabelFr = row.LabelFr,
                LabelAr = row.LabelAr
            }).ToList();
            snapshot.BalanceMinor = Balance(connection, transaction, enrolmentId);
            snapshot.RequirePaid = connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'exam.require_paid';", null, transaction) == "1";
            return snapshot;
        }

        private static ExamRecord Finish(ExamRow row)
        {
            return new ExamRecord
            {
                Id = row.Id,
                EnrolmentId = row.EnrolmentId,
                ExamType = row.ExamType,
                ExamOn = row.ExamOn,
                CentreName = row.CentreName,
                AttemptNumber = (int)row.AttemptNumber,
                Result = row.Result,
                Comments = row.Comments
            };
        }

        private sealed class MinutePair
        {
            public long Theory { get; set; }

            public long Practical { get; set; }
        }

        private sealed class RequirementRow
        {
            public long Mandatory { get; set; }

            public long TheorySet { get; set; }

            public long TheoryMinutes { get; set; }

            public long PracticalSet { get; set; }

            public long PracticalMinutes { get; set; }
        }

        private sealed class DocumentRow
        {
            public long Mandatory { get; set; }

            public string Status { get; set; } = "";

            public string ExpiryOn { get; set; } = "";

            public string Code { get; set; } = "";

            public string LabelFr { get; set; } = "";

            public string LabelAr { get; set; } = "";
        }

        private sealed class ExamRow
        {
            public string Id { get; set; } = "";

            public string EnrolmentId { get; set; } = "";

            public string ExamType { get; set; } = "";

            public string ExamOn { get; set; } = "";

            public string CentreName { get; set; } = "";

            public long AttemptNumber { get; set; }

            public string Result { get; set; } = "";

            public string Comments { get; set; } = "";
        }
    }
}
