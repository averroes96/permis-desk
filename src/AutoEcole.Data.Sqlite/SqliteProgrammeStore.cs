using System;
using System.Collections.Generic;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteProgrammeStore : IProgrammeStore
    {
        private readonly string _databaseFile;

        public SqliteProgrammeStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public bool HasProposed()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.ExecuteScalar<long>("SELECT COUNT(*) FROM training_programmes WHERE is_current = 1 AND defaults_source = 'proposed';") > 0;
            }
        }

        public IReadOnlyList<ProgrammeView> CurrentProgrammes()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var programmes = connection.Query<ProgrammeView>(@"
SELECT p.id AS ProgrammeId, p.category_id AS CategoryId, c.code AS CategoryCode,
       c.name_fr AS CategoryNameFr, c.name_ar AS CategoryNameAr, p.defaults_source AS DefaultsSource,
       p.theory_minutes_required AS TheoryMinutes, p.practical_minutes_required AS PracticalMinutes,
       p.default_lesson_minutes AS LessonMinutes,
       p.theory_price_minor AS TheoryPriceMinor, p.practical_price_minor AS PracticalPriceMinor
FROM training_programmes p
JOIN licence_categories c ON c.id = p.category_id
WHERE p.is_current = 1
ORDER BY c.sort_order, c.code;").ToList();
                foreach (var programme in programmes)
                {
                    programme.Documents = connection.Query<DocumentRow>(@"
SELECT d.id AS TypeId, d.code AS Code, d.label_fr AS LabelFr, d.label_ar AS LabelAr, r.is_mandatory AS Mandatory
FROM programme_document_requirements r
JOIN document_types d ON d.id = r.document_type_id
WHERE r.programme_id = $programmeId
ORDER BY d.code;", new { programmeId = programme.ProgrammeId }).Select(row => new DocumentLine
                    {
                        TypeId = row.TypeId,
                        Code = row.Code,
                        LabelFr = row.LabelFr,
                        LabelAr = row.LabelAr,
                        Mandatory = row.Mandatory != 0
                    }).ToList();
                }

                return programmes;
            }
        }

        public bool CategoryCodeExists(string code)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.ExecuteScalar<long>(
                    "SELECT COUNT(*) FROM licence_categories WHERE code = $code COLLATE NOCASE;",
                    new { code }) > 0;
            }
        }

        public void SaveCurrent(string categoryId, ProgrammeSave save, Guid? userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var current = connection.QuerySingle<CurrentRow>(@"
SELECT id AS Id, defaults_source AS DefaultsSource
FROM training_programmes
WHERE category_id = $categoryId AND is_current = 1;", new { categoryId }, transaction);
                var documents = MaterializeDocuments(connection, transaction, save.Documents);
                var programmeId = current.Id;
                if (current.DefaultsSource == "proposed")
                {
                    connection.Execute(@"
UPDATE training_programmes
SET theory_minutes_required = $theory, practical_minutes_required = $practical,
    default_lesson_minutes = $lesson, defaults_source = 'school',
    theory_price_minor = $theoryPrice, practical_price_minor = $practicalPrice
WHERE id = $id;", new
                    {
                        id = programmeId,
                        theory = save.TheoryMinutes,
                        practical = save.PracticalMinutes,
                        lesson = save.LessonMinutes,
                        theoryPrice = save.TheoryPriceMinor,
                        practicalPrice = save.PracticalPriceMinor
                    }, transaction);
                    EnsureExams(connection, transaction, programmeId);
                }
                else
                {
                    var day = savedAt.Length >= 10 ? savedAt.Substring(0, 10) : savedAt;
                    connection.Execute(@"
UPDATE training_programmes
SET is_current = 0, effective_to = $day
WHERE id = $id;", new { id = current.Id, day }, transaction);
                    programmeId = Guid.NewGuid().ToString();
                    connection.Execute(@"
INSERT INTO training_programmes (
    id, category_id, version_label, effective_from, effective_to,
    theory_minutes_required, practical_minutes_required, default_lesson_minutes,
    is_current, defaults_source, notes, theory_price_minor, practical_price_minor
) VALUES (
    $id, $categoryId, $version, $day, NULL, $theory, $practical, $lesson, 1, 'school', NULL, $theoryPrice, $practicalPrice
);", new
                    {
                        id = programmeId,
                        categoryId,
                        version = day,
                        day,
                        theory = save.TheoryMinutes,
                        practical = save.PracticalMinutes,
                        lesson = save.LessonMinutes,
                        theoryPrice = save.TheoryPriceMinor,
                        practicalPrice = save.PracticalPriceMinor
                    }, transaction);
                    connection.Execute(@"
INSERT INTO programme_exam_requirements (programme_id, exam_type, is_mandatory, theory_minutes_required, practical_minutes_required)
SELECT $programmeId, exam_type, is_mandatory, theory_minutes_required, practical_minutes_required
FROM programme_exam_requirements
WHERE programme_id = $previousId;", new { programmeId, previousId = current.Id }, transaction);
                    EnsureExams(connection, transaction, programmeId);
                }

                ReplaceDocuments(connection, transaction, programmeId, documents);
                WriteAudit(connection, transaction, userId, savedAt, programmeId, save);
                transaction.Commit();
            }
        }

        public void AddCategory(NewCategory category, ProgrammeSave save, Guid? userId, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var sort = connection.ExecuteScalar<long>("SELECT COALESCE(MAX(sort_order), 0) FROM licence_categories;", transaction: transaction) + 1;
                var categoryId = Guid.NewGuid().ToString();
                var programmeId = Guid.NewGuid().ToString();
                var day = savedAt.Length >= 10 ? savedAt.Substring(0, 10) : savedAt;
                connection.Execute(@"
INSERT INTO licence_categories (id, code, name_fr, name_ar, is_active, sort_order)
VALUES ($id, $code, $nameFr, $nameAr, 1, $sort);", new
                {
                    id = categoryId,
                    code = category.Code,
                    nameFr = category.NameFr,
                    nameAr = category.NameAr,
                    sort
                }, transaction);
                connection.Execute(@"
INSERT INTO training_programmes (
    id, category_id, version_label, effective_from, effective_to,
    theory_minutes_required, practical_minutes_required, default_lesson_minutes,
    is_current, defaults_source, notes, theory_price_minor, practical_price_minor
) VALUES (
    $id, $categoryId, $version, $day, NULL, $theory, $practical, $lesson, 1, 'school', NULL, $theoryPrice, $practicalPrice
);", new
                {
                    id = programmeId,
                    categoryId,
                    version = day,
                    day,
                    theory = save.TheoryMinutes,
                    practical = save.PracticalMinutes,
                    lesson = save.LessonMinutes,
                    theoryPrice = save.TheoryPriceMinor,
                    practicalPrice = save.PracticalPriceMinor
                }, transaction);
                var documents = MaterializeDocuments(connection, transaction, save.Documents);
                ReplaceDocuments(connection, transaction, programmeId, documents);
                EnsureExams(connection, transaction, programmeId);
                WriteAudit(connection, transaction, userId, savedAt, programmeId, save);
                transaction.Commit();
            }
        }

        private static List<DocumentLine> MaterializeDocuments(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, IEnumerable<DocumentLine> documents)
        {
            var ready = new List<DocumentLine>();
            foreach (var document in documents)
            {
                if (string.IsNullOrWhiteSpace(document.TypeId))
                {
                    var id = Guid.NewGuid().ToString();
                    var code = "custom-" + id.Substring(0, 8);
                    connection.Execute(@"
INSERT INTO document_types (id, code, label_fr, label_ar, has_expiry, is_active)
VALUES ($id, $code, $labelFr, $labelAr, 0, 1);", new
                    {
                        id,
                        code,
                        labelFr = document.LabelFr.Trim(),
                        labelAr = document.LabelAr.Trim()
                    }, transaction);
                    ready.Add(new DocumentLine
                    {
                        TypeId = id,
                        Code = code,
                        LabelFr = document.LabelFr.Trim(),
                        LabelAr = document.LabelAr.Trim(),
                        Mandatory = document.Mandatory
                    });
                }
                else
                {
                    connection.Execute(@"
UPDATE document_types
SET label_fr = $labelFr, label_ar = $labelAr
WHERE id = $id;", new { id = document.TypeId, labelFr = document.LabelFr.Trim(), labelAr = document.LabelAr.Trim() }, transaction);
                    ready.Add(new DocumentLine
                    {
                        TypeId = document.TypeId,
                        Code = document.Code,
                        LabelFr = document.LabelFr.Trim(),
                        LabelAr = document.LabelAr.Trim(),
                        Mandatory = document.Mandatory
                    });
                }
            }

            return ready;
        }

        private static void ReplaceDocuments(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string programmeId, IEnumerable<DocumentLine> documents)
        {
            connection.Execute("DELETE FROM programme_document_requirements WHERE programme_id = $programmeId;", new { programmeId }, transaction);
            foreach (var document in documents)
            {
                connection.Execute(@"
INSERT INTO programme_document_requirements (programme_id, document_type_id, is_mandatory)
VALUES ($programmeId, $typeId, $mandatory);", new
                {
                    programmeId,
                    typeId = document.TypeId,
                    mandatory = document.Mandatory ? 1 : 0
                }, transaction);
            }
        }

        private static void EnsureExams(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string programmeId)
        {
            // New programme versions inherit the previous requirements; any exam still missing is added
            // without hour minimums (hours only gate an exam when the school sets them).
            foreach (var examType in ExamTypes.All)
            {
                connection.Execute(@"
INSERT INTO programme_exam_requirements (programme_id, exam_type, is_mandatory, theory_minutes_required, practical_minutes_required)
SELECT $programmeId, $examType, 1, NULL, NULL
WHERE NOT EXISTS (
    SELECT 1 FROM programme_exam_requirements WHERE programme_id = $programmeId AND exam_type = $examType
);", new { programmeId, examType }, transaction);
            }
        }

        private static void WriteAudit(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, Guid? userId, string savedAt, string programmeId, ProgrammeSave save)
        {
            connection.Execute(@"
INSERT INTO audit_events (id, occurred_at, user_id, operation, entity_type, entity_id, summary)
VALUES ($id, $savedAt, $userId, 'programme.publish', 'training_programme', $programmeId, $summary);", new
            {
                id = Guid.NewGuid().ToString(),
                savedAt,
                userId = userId.HasValue ? userId.Value.ToString() : null,
                programmeId,
                summary = "{\"theoryMinutes\":" + save.TheoryMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + ",\"practicalMinutes\":" + save.PracticalMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + ",\"theoryPriceMinor\":" + save.TheoryPriceMinor.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + ",\"practicalPriceMinor\":" + save.PracticalPriceMinor.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}"
            }, transaction);
        }

        private sealed class CurrentRow
        {
            public string Id { get; set; } = "";

            public string DefaultsSource { get; set; } = "";
        }

        private sealed class DocumentRow
        {
            public string TypeId { get; set; } = "";

            public string Code { get; set; } = "";

            public string LabelFr { get; set; } = "";

            public string LabelAr { get; set; } = "";

            public long Mandatory { get; set; }
        }
    }
}
