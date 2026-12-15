using System.Collections.Generic;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteCandidateBoardStore : ICandidateBoardStore
    {
        private const string SelectSql = @"
SELECT e.id AS EnrolmentId, c.id AS CandidateId, c.public_code AS PublicCode,
       c.family_name AS FamilyName, c.given_name AS GivenName,
       COALESCE(c.arabic_family_name, '') AS ArabicFamilyName, COALESCE(c.arabic_given_name, '') AS ArabicGivenName,
       c.phone AS Phone, COALESCE(c.sex, '') AS Sex, c.status AS CandidateStatus,
       e.category_id AS CategoryId, cat.code AS CategoryCode,
       COALESCE(e.delegation_file_number, '') AS DelegationFileNumber, e.registered_on AS RegisteredOn, e.phase AS Phase,
       COALESCE(last.exam_on, '') AS LastExamOn, COALESCE(last.exam_type, '') AS LastExamType, COALESCE(last.result, '') AS LastExamResult,
       (SELECT COUNT(*) FROM candidate_documents d
        JOIN programme_document_requirements r ON r.programme_id = e.programme_id AND r.document_type_id = d.document_type_id
        WHERE d.enrolment_id = e.id AND r.is_mandatory = 1 AND d.status <> 'validated') AS MissingDocuments,
       COALESCE((SELECT SUM(CASE WHEN t.effect = 'increase_balance' THEN t.amount_minor ELSE -t.amount_minor END)
                 FROM financial_transactions t WHERE t.enrolment_id = e.id), 0) AS BalanceMinor,
       COALESCE(pending.id, '') AS PendingExaminationId, COALESCE(pending.exam_on, '') AS PendingExamOn,
       COALESCE((SELECT MIN(x.exam_on) FROM examinations x
                 WHERE x.enrolment_id = e.id AND x.exam_type = 'circulation' AND x.result = 'passed'), '') AS LicensedOn
FROM enrolments e
JOIN candidates c ON c.id = e.candidate_id
JOIN licence_categories cat ON cat.id = e.category_id
LEFT JOIN examinations last ON last.id = (
    SELECT x.id FROM examinations x
    WHERE x.enrolment_id = e.id AND x.result IN ('passed', 'failed', 'absent')
    ORDER BY x.exam_on DESC, x.created_at DESC LIMIT 1)
LEFT JOIN examinations pending ON pending.id = (
    SELECT x.id FROM examinations x
    WHERE x.enrolment_id = e.id AND x.result = 'pending' AND x.session_list_id IS NOT NULL
    ORDER BY x.exam_on LIMIT 1)
";

        private readonly string _databaseFile;

        public SqliteCandidateBoardStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public IReadOnlyList<CandidateBoardRow> Rows()
        {
            return Read(@"
WHERE c.status = 'active'
  AND e.status IN ('draft', 'active', 'training_complete', 'exam_ready', 'suspended')
ORDER BY c.family_name, c.given_name, e.public_code;");
        }

        public IReadOnlyList<CandidateBoardRow> Former()
        {
            return Read(@"
WHERE c.status = 'archived' OR e.phase = 'licensed' OR e.status = 'passed'
ORDER BY c.family_name, c.given_name, e.public_code;");
        }

        private IReadOnlyList<CandidateBoardRow> Read(string where)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<Row>(SelectSql + where).Select(row => new CandidateBoardRow
                {
                    EnrolmentId = row.EnrolmentId,
                    CandidateId = row.CandidateId,
                    PublicCode = row.PublicCode,
                    FamilyName = row.FamilyName,
                    GivenName = row.GivenName,
                    ArabicFamilyName = row.ArabicFamilyName,
                    ArabicGivenName = row.ArabicGivenName,
                    Phone = row.Phone,
                    Sex = row.Sex,
                    CandidateStatus = row.CandidateStatus,
                    CategoryId = row.CategoryId,
                    CategoryCode = row.CategoryCode,
                    DelegationFileNumber = row.DelegationFileNumber,
                    RegisteredOn = row.RegisteredOn.Length >= 10 ? row.RegisteredOn.Substring(0, 10) : row.RegisteredOn,
                    Phase = row.Phase,
                    LastExamOn = row.LastExamOn,
                    LastExamType = row.LastExamType,
                    LastExamResult = row.LastExamResult,
                    MissingDocuments = (int)row.MissingDocuments,
                    BalanceMinor = row.BalanceMinor,
                    PendingExaminationId = row.PendingExaminationId,
                    PendingExamOn = row.PendingExamOn,
                    LicensedOn = row.LicensedOn
                }).ToList();
            }
        }

        private sealed class Row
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

            public string CandidateStatus { get; set; } = "";

            public string CategoryId { get; set; } = "";

            public string CategoryCode { get; set; } = "";

            public string DelegationFileNumber { get; set; } = "";

            public string RegisteredOn { get; set; } = "";

            public string Phase { get; set; } = "";

            public string LastExamOn { get; set; } = "";

            public string LastExamType { get; set; } = "";

            public string LastExamResult { get; set; } = "";

            public long MissingDocuments { get; set; }

            public long BalanceMinor { get; set; }

            public string PendingExaminationId { get; set; } = "";

            public string PendingExamOn { get; set; } = "";

            public string LicensedOn { get; set; } = "";
        }
    }
}
