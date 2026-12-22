using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteExamSessionStore : IExamSessionStore
    {
        private readonly string _databaseFile;

        public SqliteExamSessionStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public string Create(ExamSessionDraft draft, string examOn, string depositOn, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var id = Guid.NewGuid().ToString();
                connection.Execute(@"
INSERT INTO exam_sessions (id, category_id, centre_name, deposit_on, exam_on, inspector_name, status, notes, created_by_user_id, created_at, updated_at)
VALUES ($id, $categoryId, $centre, $depositOn, $examOn, $inspector, $status, $notes, $userId, $savedAt, $savedAt);", new
                {
                    id,
                    categoryId = draft.CategoryId,
                    centre = draft.CentreName.Trim(),
                    depositOn = Blank(depositOn),
                    examOn,
                    inspector = Blank(draft.InspectorName),
                    status = string.IsNullOrEmpty(depositOn) ? SessionStatuses.Draft : SessionStatuses.Deposited,
                    notes = Blank(draft.Notes),
                    userId = userId.ToString(),
                    savedAt
                });
                return id;
            }
        }

        public void Update(string sessionId, ExamSessionDraft draft, string examOn, string depositOn, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(@"
UPDATE exam_sessions
SET centre_name = $centre, deposit_on = $depositOn, exam_on = $examOn, inspector_name = $inspector, notes = $notes,
    status = CASE WHEN status = 'completed' THEN status WHEN $depositOn IS NULL THEN 'draft' ELSE 'deposited' END,
    updated_at = $savedAt
WHERE id = $sessionId;", new
                {
                    sessionId,
                    centre = draft.CentreName.Trim(),
                    depositOn = Blank(depositOn),
                    examOn,
                    inspector = Blank(draft.InspectorName),
                    notes = Blank(draft.Notes),
                    savedAt
                }, transaction);
                // Pending entries follow the session's date and centre; recorded results keep theirs.
                connection.Execute(@"
UPDATE examinations
SET exam_on = $examOn, centre_name = $centre
WHERE result = 'pending' AND session_list_id IN (SELECT id FROM exam_session_lists WHERE session_id = $sessionId);",
                    new { sessionId, examOn, centre = draft.CentreName.Trim() }, transaction);
                transaction.Commit();
            }
        }

        public IReadOnlyList<ExamSessionSummary> Sessions(string fromDay)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var max = MaxPerList(connection, null);
                return connection.Query<SummaryRow>(@"
SELECT s.id AS Id, s.category_id AS CategoryId, c.code AS CategoryCode, s.centre_name AS CentreName, s.exam_on AS ExamOn,
       COALESCE(s.deposit_on, '') AS DepositOn, s.status AS Status,
       (SELECT COUNT(*) FROM examinations x JOIN exam_session_lists l ON l.id = x.session_list_id WHERE l.session_id = s.id) AS CandidateCount
FROM exam_sessions s
JOIN licence_categories c ON c.id = s.category_id
WHERE s.exam_on >= $fromDay
ORDER BY s.exam_on, s.created_at;", new { fromDay }).Select(row => new ExamSessionSummary
                {
                    Id = row.Id,
                    CategoryId = row.CategoryId,
                    MaxPerList = max,
                    ListSizes = connection.Query<long>(@"
SELECT (SELECT COUNT(*) FROM examinations x WHERE x.session_list_id = l.id)
FROM exam_session_lists l WHERE l.session_id = $id ORDER BY l.list_number;", new { id = row.Id }).Select(size => (int)size).ToList(),
                    CategoryCode = row.CategoryCode,
                    CentreName = row.CentreName,
                    ExamOn = row.ExamOn,
                    DepositOn = row.DepositOn,
                    Status = row.Status,
                    CandidateCount = (int)row.CandidateCount
                }).ToList();
            }
        }

        public ExamSessionRecord? Load(string sessionId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var session = connection.QuerySingleOrDefault<ExamSessionRecord>(@"
SELECT s.id AS Id, s.category_id AS CategoryId, c.code AS CategoryCode, s.centre_name AS CentreName, s.exam_on AS ExamOn,
       COALESCE(s.deposit_on, '') AS DepositOn, COALESCE(s.inspector_name, '') AS InspectorName, s.status AS Status,
       COALESCE(s.notes, '') AS Notes
FROM exam_sessions s
JOIN licence_categories c ON c.id = s.category_id
WHERE s.id = $sessionId;", new { sessionId });
                if (session == null)
                {
                    return null;
                }

                session.MaxPerList = MaxPerList(connection, null);
                session.Lists = connection.Query<ListRow>(@"
SELECT id AS Id, list_number AS ListNumber, COALESCE(vehicle_id, '') AS VehicleId, COALESCE(instructor_id, '') AS InstructorId
FROM exam_session_lists WHERE session_id = $sessionId ORDER BY list_number;", new { sessionId }).Select(row => new ExamSessionList
                {
                    Id = row.Id,
                    ListNumber = (int)row.ListNumber,
                    VehicleId = row.VehicleId,
                    InstructorId = row.InstructorId
                }).ToList();
                foreach (var list in session.Lists)
                {
                    list.Entries = connection.Query<EntryRow>(@"
SELECT x.id AS ExaminationId, x.enrolment_id AS EnrolmentId, c.id AS CandidateId, COALESCE(x.list_position, 0) AS Position,
       COALESCE(e.delegation_file_number, '') AS DelegationFileNumber,
       c.family_name AS FamilyName, c.given_name AS GivenName,
       COALESCE(c.arabic_family_name, '') AS ArabicFamilyName, COALESCE(c.arabic_given_name, '') AS ArabicGivenName,
       c.date_of_birth AS BirthDate, COALESCE(c.sex, '') AS Sex, cat.code AS CategoryCode, x.exam_type AS ExamType, x.result AS Result,
       COALESCE((SELECT MAX(y.exam_on) FROM examinations y
                 WHERE y.enrolment_id = x.enrolment_id AND y.id <> x.id AND y.exam_on < x.exam_on
                   AND y.result IN ('passed', 'failed', 'absent')), '') AS LastExamOn
FROM examinations x
JOIN enrolments e ON e.id = x.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
JOIN licence_categories cat ON cat.id = x.category_id
WHERE x.session_list_id = $listId
ORDER BY x.list_position, x.created_at;", new { listId = list.Id }).Select(row => new ExamSessionEntry
                    {
                        ExaminationId = row.ExaminationId,
                        EnrolmentId = row.EnrolmentId,
                        CandidateId = row.CandidateId,
                        Position = (int)row.Position,
                        DelegationFileNumber = row.DelegationFileNumber,
                        FamilyName = row.FamilyName,
                        GivenName = row.GivenName,
                        ArabicFamilyName = row.ArabicFamilyName,
                        ArabicGivenName = row.ArabicGivenName,
                        BirthDate = row.BirthDate,
                        Sex = row.Sex,
                        CategoryCode = row.CategoryCode,
                        ExamType = row.ExamType,
                        LastExamOn = row.LastExamOn,
                        Result = row.Result
                    }).ToList();
                }

                return session;
            }
        }

        public string Enrol(string sessionId, string enrolmentId, Guid userId, string today, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var session = connection.QuerySingleOrDefault<SessionRow>(@"
SELECT id AS Id, category_id AS CategoryId, centre_name AS CentreName, exam_on AS ExamOn, status AS Status
FROM exam_sessions WHERE id = $sessionId;", new { sessionId }, transaction);
                if (session == null)
                {
                    throw new InvalidOperationException("session.missing");
                }

                // A session takes candidates until its exam day, whatever its status says.
                if (string.CompareOrdinal(session.ExamOn, today) < 0)
                {
                    throw new InvalidOperationException("session.closed");
                }

                var enrolment = connection.QuerySingleOrDefault<EnrolmentRow>(
                    "SELECT category_id AS CategoryId, phase AS Phase FROM enrolments WHERE id = $enrolmentId;", new { enrolmentId }, transaction);
                if (enrolment == null)
                {
                    throw new InvalidOperationException("exam.enrolmentMissing");
                }

                if (enrolment.CategoryId != session.CategoryId)
                {
                    throw new InvalidOperationException("session.category");
                }

                var already = connection.ExecuteScalar<long>(@"
SELECT COUNT(*) FROM examinations x JOIN exam_session_lists l ON l.id = x.session_list_id
WHERE l.session_id = $sessionId AND x.enrolment_id = $enrolmentId;", new { sessionId, enrolmentId }, transaction);
                if (already > 0)
                {
                    throw new InvalidOperationException("session.duplicate");
                }

                var examType = ExamTypes.Known(enrolment.Phase) ? enrolment.Phase : "";
                if (examType.Length == 0)
                {
                    throw new InvalidOperationException("exam.phase");
                }

                var decision = ExamRules.Evaluate(SqliteExamStore.LoadSnapshot(connection, transaction, enrolmentId, examType), today);
                if (!decision.Accepted)
                {
                    throw new InvalidOperationException(string.Join("|", decision.Reasons));
                }

                var max = MaxPerList(connection, transaction);
                var list = connection.QuerySingleOrDefault<ListRow>(@"
SELECT l.id AS Id, l.list_number AS ListNumber
FROM exam_session_lists l
WHERE l.session_id = $sessionId
  AND (SELECT COUNT(*) FROM examinations x WHERE x.session_list_id = l.id) < $max
ORDER BY l.list_number
LIMIT 1;", new { sessionId, max }, transaction);
                if (list == null)
                {
                    var number = connection.ExecuteScalar<long>("SELECT COALESCE(MAX(list_number), 0) + 1 FROM exam_session_lists WHERE session_id = $sessionId;", new { sessionId }, transaction);
                    list = new ListRow { Id = Guid.NewGuid().ToString(), ListNumber = number };
                    connection.Execute("INSERT INTO exam_session_lists (id, session_id, list_number) VALUES ($id, $sessionId, $number);",
                        new { id = list.Id, sessionId, number }, transaction);
                }

                var position = connection.ExecuteScalar<long>("SELECT COALESCE(MAX(list_position), 0) + 1 FROM examinations WHERE session_list_id = $listId;", new { listId = list.Id }, transaction);
                var attempt = connection.ExecuteScalar<long>(@"
SELECT COALESCE(MAX(attempt_number), 0) + 1 FROM examinations WHERE enrolment_id = $enrolmentId AND exam_type = $examType;",
                    new { enrolmentId, examType }, transaction);
                var examinationId = Guid.NewGuid().ToString();
                connection.Execute(@"
INSERT INTO examinations (
    id, enrolment_id, category_id, exam_type, exam_on, centre_name, attempt_number, result, comments,
    recorded_by_user_id, created_at, session_list_id, list_position
) VALUES (
    $id, $enrolmentId, $categoryId, $examType, $examOn, $centre, $attempt, 'pending', NULL,
    $userId, $savedAt, $listId, $position
);", new
                {
                    id = examinationId,
                    enrolmentId,
                    categoryId = enrolment.CategoryId,
                    examType,
                    examOn = session.ExamOn,
                    centre = session.CentreName,
                    attempt,
                    userId = userId.ToString(),
                    savedAt,
                    listId = list.Id,
                    position
                }, transaction);
                connection.Execute(@"
UPDATE enrolments SET status = 'exam_ready', updated_at = $savedAt
WHERE id = $enrolmentId AND status IN ('draft', 'active', 'training_complete', 'suspended');", new { enrolmentId, savedAt }, transaction);
                RefreshStatus(connection, transaction, sessionId, today, savedAt);
                transaction.Commit();
                return examinationId;
            }
        }

        public void Withdraw(string examinationId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var sessionId = connection.ExecuteScalar<string>(@"
SELECT l.session_id FROM examinations x JOIN exam_session_lists l ON l.id = x.session_list_id WHERE x.id = $examinationId;",
                    new { examinationId }, transaction) ?? "";
                var removed = connection.Execute(
                    "DELETE FROM examinations WHERE id = $examinationId AND result = 'pending' AND session_list_id IS NOT NULL;", new { examinationId }, transaction);
                if (removed == 0)
                {
                    throw new InvalidOperationException("session.notPending");
                }

                RefreshStatus(connection, transaction, sessionId, savedAt.Length >= 10 ? savedAt.Substring(0, 10) : savedAt, savedAt);
                transaction.Commit();
            }
        }

        public ExamEnrolmentSettings Settings()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return new ExamEnrolmentSettings
                {
                    MaxPerList = MaxPerList(connection, null),
                    RequirePaid = connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'exam.require_paid';") == "1",
                    DefaultCentre = connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'exam.default_centre';") ?? "",
                    // Only an explicit "0" turns the card's history off: a school that never touched it keeps it filled.
                    TrainingCardFromApp = connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'forms.training_card_from_app';") != "0"
                };
            }
        }

        public void SaveSettings(ExamEnrolmentSettings settings)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                foreach (var pair in new[]
                {
                    new { key = "exam.max_per_list", value = settings.MaxPerList.ToString(CultureInfo.InvariantCulture) },
                    new { key = "exam.require_paid", value = settings.RequirePaid ? "1" : "0" },
                    new { key = "exam.default_centre", value = settings.DefaultCentre ?? "" },
                    new { key = "forms.training_card_from_app", value = settings.TrainingCardFromApp ? "1" : "0" }
                })
                {
                    connection.Execute(@"
INSERT INTO school_settings (key, value) VALUES ($key, $value)
ON CONFLICT(key) DO UPDATE SET value = excluded.value;", pair, transaction);
                }

                transaction.Commit();
            }
        }

        /// <summary>
        /// Completed once the exam day has come and no candidate waits for a result; before that, draft or deposited
        /// (a list without deposit date is still being prepared).
        /// </summary>
        private static void RefreshStatus(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string sessionId, string day, string savedAt)
        {
            if (sessionId.Length == 0)
            {
                return;
            }

            connection.Execute(@"
UPDATE exam_sessions
SET status = CASE
        WHEN exam_on <= $day AND NOT EXISTS (SELECT 1 FROM examinations x JOIN exam_session_lists l ON l.id = x.session_list_id
                                             WHERE l.session_id = $sessionId AND x.result = 'pending') THEN 'completed'
        WHEN deposit_on IS NULL THEN 'draft'
        ELSE 'deposited' END,
    updated_at = $savedAt
WHERE id = $sessionId;", new { sessionId, day, savedAt }, transaction);
        }

        public void RecordResult(string examinationId, string result, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var exam = connection.QuerySingleOrDefault<ExamRow>(@"
SELECT x.enrolment_id AS EnrolmentId, x.exam_type AS ExamType, x.exam_on AS ExamOn, l.session_id AS SessionId
FROM examinations x LEFT JOIN exam_session_lists l ON l.id = x.session_list_id
WHERE x.id = $examinationId;", new { examinationId }, transaction);
                if (exam == null)
                {
                    throw new InvalidOperationException("exam.missing");
                }

                var day = savedAt.Length >= 10 ? savedAt.Substring(0, 10) : savedAt;
                if (result != ExamResults.Pending && string.CompareOrdinal(exam.ExamOn, day) > 0)
                {
                    throw new InvalidOperationException("exam.resultTooEarly");
                }

                connection.Execute("UPDATE examinations SET result = $result WHERE id = $examinationId;", new { examinationId, result }, transaction);
                if (result == ExamResults.Passed)
                {
                    SqliteExamStore.AdvanceAfterPass(connection, transaction, exam.EnrolmentId, exam.ExamType, savedAt);
                }

                if (!string.IsNullOrEmpty(exam.SessionId))
                {
                    RefreshStatus(connection, transaction, exam.SessionId, day, savedAt);
                }

                transaction.Commit();
            }
        }

        private static int MaxPerList(System.Data.IDbConnection connection, System.Data.IDbTransaction? transaction)
        {
            var text = connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'exam.max_per_list';", null, transaction);
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var max) && max > 0 ? max : ExamEnrolmentSettings.DefaultMaxPerList;
        }

        private static string? Blank(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private sealed class SummaryRow
        {
            public string Id { get; set; } = "";

            public string CategoryId { get; set; } = "";

            public string CategoryCode { get; set; } = "";

            public string CentreName { get; set; } = "";

            public string ExamOn { get; set; } = "";

            public string DepositOn { get; set; } = "";

            public string Status { get; set; } = "";

            public long CandidateCount { get; set; }
        }

        private sealed class SessionRow
        {
            public string Id { get; set; } = "";

            public string CategoryId { get; set; } = "";

            public string CentreName { get; set; } = "";

            public string ExamOn { get; set; } = "";

            public string Status { get; set; } = "";
        }

        private sealed class EnrolmentRow
        {
            public string CategoryId { get; set; } = "";

            public string Phase { get; set; } = "";
        }

        private sealed class ListRow
        {
            public string Id { get; set; } = "";

            public long ListNumber { get; set; }

            public string VehicleId { get; set; } = "";

            public string InstructorId { get; set; } = "";
        }

        private sealed class EntryRow
        {
            public string ExaminationId { get; set; } = "";

            public string EnrolmentId { get; set; } = "";

            public long Position { get; set; }

            public string DelegationFileNumber { get; set; } = "";

            public string FamilyName { get; set; } = "";

            public string GivenName { get; set; } = "";

            public string ArabicFamilyName { get; set; } = "";

            public string ArabicGivenName { get; set; } = "";

            public string BirthDate { get; set; } = "";

            public string Sex { get; set; } = "";

            public string CategoryCode { get; set; } = "";

            public string ExamType { get; set; } = "";

            public string Result { get; set; } = "";

            public string LastExamOn { get; set; } = "";

            public string CandidateId { get; set; } = "";
        }

        private sealed class ExamRow
        {
            public string EnrolmentId { get; set; } = "";

            public string ExamType { get; set; } = "";

            public string ExamOn { get; set; } = "";

            public string SessionId { get; set; } = "";
        }
    }
}
