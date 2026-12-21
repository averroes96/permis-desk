using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteCandidateStore : ICandidateStore
    {
        private readonly string _databaseFile;

        public SqliteCandidateStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public IReadOnlyList<CandidateSummary> Search(string term)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<CandidateSummary>(@"
SELECT id AS Id, public_code AS PublicCode, family_name AS FamilyName, given_name AS GivenName,
       COALESCE(arabic_family_name, '') AS ArabicFamilyName, COALESCE(arabic_given_name, '') AS ArabicGivenName,
       phone AS Phone, status AS Status
FROM candidates
WHERE status = 'active'
  AND (
        $term = ''
        OR public_code LIKE '%' || $term || '%' COLLATE NOCASE
        OR family_name LIKE '%' || $term || '%' COLLATE NOCASE
        OR given_name LIKE '%' || $term || '%' COLLATE NOCASE
        OR arabic_family_name LIKE '%' || $term || '%'
        OR arabic_given_name LIKE '%' || $term || '%'
        OR phone LIKE '%' || $term || '%'
        OR family_name || ' ' || given_name LIKE '%' || $term || '%' COLLATE NOCASE
      )
ORDER BY family_name, given_name
LIMIT 50;", new { term = (term ?? "").Trim() }).ToList();
            }
        }

        public CandidateFile Load(string candidateId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var file = connection.QuerySingle<CandidateFile>(@"
SELECT id AS Id, public_code AS PublicCode, family_name AS FamilyName, given_name AS GivenName,
       COALESCE(arabic_family_name, '') AS ArabicFamilyName, COALESCE(arabic_given_name, '') AS ArabicGivenName,
       date_of_birth AS BirthDate, phone AS Phone, address_line AS AddressLine, commune AS Commune,
       COALESCE(notes, '') AS Notes, COALESCE(photo_relative_path, '') AS PhotoRelativePath, status AS Status,
       COALESCE(sex, '') AS Sex, COALESCE(birth_place, '') AS BirthPlace, substr(created_at, 1, 10) AS CreatedOn
FROM candidates WHERE id = $candidateId;", new { candidateId });
                file.Enrolments = connection.Query<EnrolmentRecord>(@"
SELECT e.id AS Id, e.public_code AS PublicCode, e.category_id AS CategoryId, c.code AS CategoryCode,
       e.programme_id AS ProgrammeId, e.status AS Status, e.phase AS Phase,
       COALESCE(e.delegation_file_number, '') AS DelegationFileNumber, COALESCE(e.delegation_filed_on, '') AS DelegationFiledOn,
       substr(e.registered_on, 1, 10) AS RegisteredOn, COALESCE(e.school_registered_on, '') AS SchoolRegisteredOn
FROM enrolments e
JOIN licence_categories c ON c.id = e.category_id
WHERE e.candidate_id = $candidateId
ORDER BY e.registered_on, e.public_code;", new { candidateId }).ToList();
                foreach (var enrolment in file.Enrolments)
                {
                    enrolment.Documents = connection.Query<DocumentRow>(@"
SELECT d.id AS Id, d.document_type_id AS TypeId, t.code AS Code, t.label_fr AS LabelFr, t.label_ar AS LabelAr,
       r.is_mandatory AS Mandatory, d.status AS Status, COALESCE(d.expiry_on, '') AS ExpiryOn,
       COALESCE(d.file_relative_path, '') AS FileRelativePath,
       substr(COALESCE(d.submitted_on, ''), 1, 10) AS SubmittedOn, COALESCE(d.comments, '') AS Comments, t.has_expiry AS HasExpiry
FROM candidate_documents d
JOIN document_types t ON t.id = d.document_type_id
JOIN candidate_document_requirements r ON r.document_id = d.id
WHERE d.enrolment_id = $enrolmentId
ORDER BY t.code;", new { enrolmentId = enrolment.Id }).Select(row => new EnrolmentDocument
                    {
                        Id = row.Id,
                        TypeId = row.TypeId,
                        Code = row.Code,
                        LabelFr = row.LabelFr,
                        LabelAr = row.LabelAr,
                        Mandatory = row.Mandatory != 0,
                        Status = row.Status,
                        ExpiryOn = row.ExpiryOn,
                        FileRelativePath = row.FileRelativePath,
                        SubmittedOn = row.SubmittedOn,
                        Comments = row.Comments,
                        HasExpiry = row.HasExpiry != 0
                    }).ToList();
                }

                file.DepositedSessions = connection.Query<DepositedSession>(@"
SELECT DISTINCT s.exam_on AS ExamOn, s.deposit_on AS DepositOn
FROM examinations x
JOIN enrolments e ON e.id = x.enrolment_id
JOIN exam_session_lists l ON l.id = x.session_list_id
JOIN exam_sessions s ON s.id = l.session_id
WHERE e.candidate_id = $candidateId AND x.result = 'pending'
  AND s.deposit_on IS NOT NULL AND s.deposit_on <= date('now', 'localtime')
ORDER BY s.exam_on;", new { candidateId }).ToList();
                return file;
            }
        }

        public IReadOnlyList<CandidateHistoryEntry> History(string candidateId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<AuditRow>(@"
SELECT a.occurred_at AS OccurredAt, COALESCE(u.display_name, '') AS UserName, a.operation AS Operation, a.summary AS Summary
FROM audit_events a
LEFT JOIN users u ON u.id = a.user_id
WHERE a.entity_type = 'candidate' AND a.entity_id = $candidateId
ORDER BY a.occurred_at DESC, a.rowid DESC;", new { candidateId }).Select(ReadHistory).ToList();
            }
        }

        public IReadOnlyList<CandidateMatch> SameName(string familyName, string givenName)
        {
            var family = CandidateRules.NameKey(familyName);
            var given = CandidateRules.NameKey(givenName);
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                // NOCASE only folds ASCII; accents and spacing are compared in code.
                return connection.Query<CandidateMatch>(@"
SELECT c.id AS Id, c.public_code AS PublicCode, c.family_name AS FamilyName, c.given_name AS GivenName,
       c.date_of_birth AS BirthDate, c.status AS Status,
       COALESCE(cat.code, '') AS CategoryCode, COALESCE(e.phase, '') AS Phase
FROM candidates c
LEFT JOIN enrolments e ON e.id = (SELECT id FROM enrolments WHERE candidate_id = c.id ORDER BY registered_on DESC, public_code DESC LIMIT 1)
LEFT JOIN licence_categories cat ON cat.id = e.category_id
WHERE length(c.family_name) BETWEEN length($family) - 4 AND length($family) + 4
ORDER BY c.public_code;", new { family }).Where(match => CandidateRules.NameKey(match.FamilyName) == family && CandidateRules.NameKey(match.GivenName) == given).ToList();
            }
        }

        public string Register(CandidateDraft draft, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var candidateId = Guid.NewGuid().ToString();
                var code = NextCode(connection, transaction, "candidate");
                connection.Execute(@"
INSERT INTO candidates (
    id, public_code, family_name, given_name, arabic_family_name, arabic_given_name,
    date_of_birth, phone, address_line, commune, photo_relative_path, status, notes, sex, birth_place, created_at, updated_at
) VALUES (
    $id, $code, $family, $given, $arabicFamily, $arabicGiven,
    $birth, $phone, $address, $commune, $photo, 'active', $notes, $sex, $birthPlace, $savedAt, $savedAt
);", new
                {
                    id = candidateId,
                    code,
                    sex = BlankToNull(draft.Sex),
                    birthPlace = BlankToNull(draft.BirthPlace),
                    family = draft.FamilyName.Trim(),
                    given = draft.GivenName.Trim(),
                    arabicFamily = BlankToNull(draft.ArabicFamilyName),
                    arabicGiven = BlankToNull(draft.ArabicGivenName),
                    birth = CandidateRules.ToIsoDate(draft.BirthDate),
                    phone = draft.Phone.Trim(),
                    address = draft.AddressLine.Trim(),
                    commune = draft.Commune.Trim(),
                    photo = BlankToNull(draft.PhotoRelativePath),
                    notes = BlankToNull(draft.Notes),
                    savedAt
                }, transaction);
                var enrolmentId = OpenEnrolment(connection, transaction, candidateId, draft.CategoryId, savedAt);
                Audit(connection, transaction, userId, CandidateOperations.Create, candidateId, EnrolmentSummary(connection, transaction, enrolmentId), savedAt);
                transaction.Commit();
                return candidateId;
            }
        }

        public void Update(string candidateId, CandidateDraft draft, IReadOnlyList<CandidateChange> changes, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(@"
UPDATE candidates
SET family_name = $family, given_name = $given, arabic_family_name = $arabicFamily, arabic_given_name = $arabicGiven,
    date_of_birth = $birth, phone = $phone, address_line = $address, commune = $commune,
    photo_relative_path = $photo, notes = $notes, sex = $sex, birth_place = $birthPlace, updated_at = $savedAt
WHERE id = $id;", new
                {
                    id = candidateId,
                    sex = BlankToNull(draft.Sex),
                    birthPlace = BlankToNull(draft.BirthPlace),
                    family = draft.FamilyName.Trim(),
                    given = draft.GivenName.Trim(),
                    arabicFamily = BlankToNull(draft.ArabicFamilyName),
                    arabicGiven = BlankToNull(draft.ArabicGivenName),
                    birth = CandidateRules.ToIsoDate(draft.BirthDate),
                    phone = draft.Phone.Trim(),
                    address = draft.AddressLine.Trim(),
                    commune = draft.Commune.Trim(),
                    photo = BlankToNull(draft.PhotoRelativePath),
                    notes = BlankToNull(draft.Notes),
                    savedAt
                }, transaction);
                if (changes.Count > 0)
                {
                    var summary = JsonSerializer.Serialize(new
                    {
                        changes = changes.Select(change => new { field = change.Field, before = change.Before, after = change.After })
                    });
                    Audit(connection, transaction, userId, CandidateOperations.Update, candidateId, summary, savedAt);
                }

                transaction.Commit();
            }
        }

        public string Enrol(string candidateId, string categoryId, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var open = connection.ExecuteScalar<long>(@"
SELECT COUNT(*) FROM enrolments
WHERE candidate_id = $candidateId AND category_id = $categoryId
  AND status IN ('draft', 'active', 'training_complete', 'exam_ready', 'suspended');",
                    new { candidateId, categoryId }, transaction);
                if (open > 0)
                {
                    throw new InvalidOperationException("candidate.enrolmentOpen");
                }

                var enrolmentId = OpenEnrolment(connection, transaction, candidateId, categoryId, savedAt);
                Audit(connection, transaction, userId, CandidateOperations.Enrol, candidateId, EnrolmentSummary(connection, transaction, enrolmentId), savedAt);
                transaction.Commit();
                return enrolmentId;
            }
        }

        public void Restore(string candidateId, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute("UPDATE candidates SET status = 'active', archived_at = NULL, updated_at = $savedAt WHERE id = $candidateId;",
                    new { candidateId, savedAt }, transaction);
                Audit(connection, transaction, userId, CandidateOperations.Restore, candidateId, "{}", savedAt);
                transaction.Commit();
            }
        }

        public void Archive(string candidateId, Guid userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                connection.Execute(@"
UPDATE candidates
SET status = 'archived', archived_at = $savedAt, updated_at = $savedAt
WHERE id = $candidateId;", new { candidateId, savedAt }, transaction);
                Audit(connection, transaction, userId, CandidateOperations.Archive, candidateId, "{}", savedAt);
                transaction.Commit();
            }
        }

        public void SetDocumentStatus(string documentId, string status, string expiryOn, Guid userId, string savedAt, string? comments = null)
        {
            if (!DocumentStatuses.Known(status))
            {
                throw new ArgumentException("Unknown document status.", nameof(status));
            }

            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
UPDATE candidate_documents
SET status = $status,
    expiry_on = $expiry,
    submitted_on = CASE WHEN $status IN ('submitted', 'under_review') THEN COALESCE(submitted_on, $savedAt) ELSE submitted_on END,
    comments = CASE WHEN $keepComments = 1 THEN comments ELSE $comments END,
    verified_on = CASE WHEN $status IN ('validated', 'rejected') THEN $savedAt ELSE verified_on END,
    verified_by_user_id = CASE WHEN $status IN ('validated', 'rejected') THEN $userId ELSE verified_by_user_id END,
    updated_at = $savedAt
WHERE id = $documentId;", new
                {
                    documentId,
                    status,
                    expiry = BlankToNull(expiryOn),
                    savedAt,
                    userId = userId.ToString(),
                    keepComments = comments == null ? 1 : 0,
                    comments = comments == null ? null : BlankToNull(comments)
                });
            }
        }

        public void AttachFile(string documentId, string relativePath, string sha256, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
UPDATE candidate_documents
SET file_relative_path = $path, file_sha256 = $sha256,
    status = 'submitted', submitted_on = $savedAt, comments = NULL,
    updated_at = $savedAt
WHERE id = $documentId;", new { documentId, path = relativePath, sha256, savedAt });
            }
        }

        public void CopyFile(string sourceDocumentId, string targetEnrolmentId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var source = connection.QuerySingle<FileRow>(@"
SELECT document_type_id AS TypeId, file_relative_path AS Path, file_sha256 AS Sha256
FROM candidate_documents WHERE id = $sourceDocumentId;", new { sourceDocumentId }, transaction);
                if (string.IsNullOrWhiteSpace(source.Path))
                {
                    throw new InvalidOperationException("candidate.noFile");
                }

                var updated = connection.Execute(@"
UPDATE candidate_documents
SET file_relative_path = $path, file_sha256 = $sha256, status = 'submitted', submitted_on = $savedAt, updated_at = $savedAt
WHERE enrolment_id = $targetEnrolmentId AND document_type_id = $typeId;", new
                {
                    path = source.Path,
                    sha256 = source.Sha256,
                    savedAt,
                    targetEnrolmentId,
                    typeId = source.TypeId
                }, transaction);
                if (updated != 1)
                {
                    throw new InvalidOperationException("candidate.noFile");
                }

                transaction.Commit();
            }
        }

        public void SetDelegationFile(string enrolmentId, string fileNumber, string filedOn, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
UPDATE enrolments
SET delegation_file_number = $number, delegation_filed_on = $filedOn, updated_at = $savedAt
WHERE id = $enrolmentId;", new { enrolmentId, number = BlankToNull(fileNumber), filedOn = BlankToNull(filedOn), savedAt });
            }
        }

        public void SetSchoolRegistration(string enrolmentId, string registeredOn, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
UPDATE enrolments
SET school_registered_on = $registeredOn, updated_at = $savedAt
WHERE id = $enrolmentId;", new { enrolmentId, registeredOn = BlankToNull(registeredOn), savedAt });
            }
        }

        public int ExpireDue(string today, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Execute(@"
UPDATE candidate_documents
SET status = 'expired', updated_at = $savedAt
WHERE status = 'validated' AND expiry_on IS NOT NULL AND expiry_on < $today;", new { today, savedAt });
            }
        }

        private static string OpenEnrolment(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string candidateId, string categoryId, string savedAt)
        {
            var programmeId = connection.QuerySingle<string>(@"
SELECT id FROM training_programmes
WHERE category_id = $categoryId AND is_current = 1;", new { categoryId }, transaction);
            var enrolmentId = Guid.NewGuid().ToString();
            var day = savedAt.Length >= 10 ? savedAt.Substring(0, 10) : savedAt;
            connection.Execute(@"
INSERT INTO enrolments (
    id, public_code, candidate_id, category_id, programme_id, registered_on, status, created_at, updated_at
) VALUES (
    $id, $code, $candidateId, $categoryId, $programmeId, $day, 'active', $savedAt, $savedAt
);", new
            {
                id = enrolmentId,
                code = NextCode(connection, transaction, "enrolment"),
                candidateId,
                categoryId,
                programmeId,
                day,
                savedAt
            }, transaction);
            var documentTypes = connection.Query<string>(
                "SELECT document_type_id FROM programme_document_requirements WHERE programme_id = $programmeId;",
                new { programmeId }, transaction);
            foreach (var typeId in documentTypes)
            {
                connection.Execute(@"
INSERT INTO candidate_documents (id, enrolment_id, document_type_id, status, updated_at)
VALUES ($id, $enrolmentId, $typeId, 'missing', $savedAt);", new
                {
                    id = Guid.NewGuid().ToString(),
                    enrolmentId,
                    typeId,
                    savedAt
                }, transaction);
            }
            return enrolmentId;
        }

        private static void Audit(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, Guid userId, string operation, string candidateId, string summary, string savedAt)
        {
            connection.Execute(@"
INSERT INTO audit_events (id, occurred_at, user_id, operation, entity_type, entity_id, summary)
VALUES ($id, $savedAt, $userId, $operation, 'candidate', $candidateId, $summary);", new
            {
                id = Guid.NewGuid().ToString(),
                savedAt,
                userId = userId.ToString(),
                operation,
                candidateId,
                summary
            }, transaction);
        }

        /// <summary>{"enrolment":"EN-0099","category":"B"} for the history.</summary>
        private static string EnrolmentSummary(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string enrolmentId)
        {
            var row = connection.QuerySingle<EnrolmentCodeRow>(@"
SELECT e.public_code AS Code, c.code AS Category
FROM enrolments e JOIN licence_categories c ON c.id = e.category_id
WHERE e.id = $enrolmentId;", new { enrolmentId }, transaction);
            return JsonSerializer.Serialize(new { enrolment = row.Code, category = row.Category });
        }

        private static CandidateHistoryEntry ReadHistory(AuditRow row)
        {
            var entry = new CandidateHistoryEntry { OccurredAt = row.OccurredAt, UserName = row.UserName, Operation = row.Operation };
            try
            {
                using (var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(row.Summary) ? "{}" : row.Summary))
                {
                    var root = document.RootElement;
                    if (root.ValueKind != JsonValueKind.Object)
                    {
                        return entry;
                    }

                    if (root.TryGetProperty("enrolment", out var enrolment))
                    {
                        entry.EnrolmentCode = enrolment.GetString() ?? "";
                    }

                    if (root.TryGetProperty("category", out var category))
                    {
                        entry.CategoryCode = category.GetString() ?? "";
                    }

                    if (root.TryGetProperty("changes", out var changes) && changes.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var change in changes.EnumerateArray())
                        {
                            entry.Changes.Add(new CandidateChange
                            {
                                Field = Text(change, "field"),
                                Before = Text(change, "before"),
                                After = Text(change, "after")
                            });
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // A summary that is not JSON still shows as an entry, without details.
            }

            return entry;
        }

        private static string Text(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
        }

        private static string NextCode(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string key)
        {
            var row = connection.QuerySingle<SequenceRow>(
                "SELECT prefix AS Prefix, next_value AS NextValue FROM number_sequences WHERE key = $key;",
                new { key }, transaction);
            connection.Execute("UPDATE number_sequences SET next_value = next_value + 1 WHERE key = $key;", new { key }, transaction);
            return row.Prefix + "-" + row.NextValue.ToString(CultureInfo.InvariantCulture);
        }

        private static string? BlankToNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private sealed class SequenceRow
        {
            public string Prefix { get; set; } = "";

            public long NextValue { get; set; }
        }

        private sealed class DocumentRow
        {
            public string Id { get; set; } = "";

            public string TypeId { get; set; } = "";

            public string Code { get; set; } = "";

            public string LabelFr { get; set; } = "";

            public string LabelAr { get; set; } = "";

            public long Mandatory { get; set; }

            public string Status { get; set; } = "";

            public string ExpiryOn { get; set; } = "";

            public string FileRelativePath { get; set; } = "";

            public string SubmittedOn { get; set; } = "";

            public string Comments { get; set; } = "";

            public long HasExpiry { get; set; }
        }

        private sealed class AuditRow
        {
            public string OccurredAt { get; set; } = "";

            public string UserName { get; set; } = "";

            public string Operation { get; set; } = "";

            public string Summary { get; set; } = "";
        }

        private sealed class EnrolmentCodeRow
        {
            public string Code { get; set; } = "";

            public string Category { get; set; } = "";
        }

        private sealed class FileRow
        {
            public string TypeId { get; set; } = "";

            public string Path { get; set; } = "";

            public string Sha256 { get; set; } = "";
        }
    }
}
