using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteCodeStore : ICodeStore
    {
        private readonly string _databaseFile;

        public SqliteCodeStore(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public IReadOnlyList<CodeLearner> Learners()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                // The same open enrolments as the candidates board, in the Code phase.
                return connection.Query<CodeLearner>(@"
SELECT e.id AS EnrolmentId, c.id AS CandidateId, c.public_code AS PublicCode,
       c.family_name AS FamilyName, c.given_name AS GivenName, cat.code AS CategoryCode
FROM enrolments e
JOIN candidates c ON c.id = e.candidate_id
JOIN licence_categories cat ON cat.id = e.category_id
WHERE c.status = 'active'
  AND e.status IN ('draft', 'active', 'training_complete', 'exam_ready', 'suspended')
  AND e.phase = 'code'
ORDER BY c.family_name, c.given_name, e.public_code;").ToList();
            }
        }

        public IReadOnlyList<CodeResult> Results(IReadOnlyCollection<string> enrolmentIds)
        {
            if (enrolmentIds.Count == 0)
            {
                return Array.Empty<CodeResult>();
            }

            var parameters = new DynamicParameters();
            var names = enrolmentIds.Select((id, index) =>
            {
                parameters.Add("e" + index.ToString(CultureInfo.InvariantCulture), id);
                return "$e" + index.ToString(CultureInfo.InvariantCulture);
            }).ToList();
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<Row>(@"
SELECT id AS Id, enrolment_id AS EnrolmentId, taken_at AS TakenAt, kind AS Kind, theme AS Theme,
       score AS Score, total AS Total, mistakes AS Mistakes
FROM code_results
WHERE enrolment_id IN (" + string.Join(", ", names) + @")
ORDER BY taken_at;", parameters).Select(row => new CodeResult
                {
                    Id = row.Id,
                    EnrolmentId = row.EnrolmentId,
                    TakenAt = row.TakenAt,
                    Kind = row.Kind,
                    Theme = row.Theme,
                    Score = (int)row.Score,
                    Total = (int)row.Total,
                    Mistakes = row.Mistakes.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                }).ToList();
            }
        }

        public void Save(CodeResult result, string? recordedBy, string savedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                connection.Execute(@"
INSERT INTO code_results (id, enrolment_id, taken_at, kind, theme, score, total, mistakes, recorded_by_user_id, created_at)
VALUES ($id, $enrolmentId, $takenAt, $kind, $theme, $score, $total, $mistakes, $recordedBy, $savedAt);", new
                {
                    id = result.Id,
                    enrolmentId = result.EnrolmentId,
                    takenAt = result.TakenAt,
                    kind = result.Kind,
                    theme = result.Theme,
                    score = result.Score,
                    total = result.Total,
                    mistakes = string.Join(",", result.Mistakes),
                    recordedBy = string.IsNullOrEmpty(recordedBy) ? null : recordedBy,
                    savedAt
                });
            }
        }

        public CodeSettings Settings()
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return new CodeSettings
                {
                    PassMark = Number(connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'code.pass_mark';"), CodeSettings.DefaultPassMark, 1, 20),
                    SeriesLength = Number(connection.ExecuteScalar<string>("SELECT value FROM school_settings WHERE key = 'code.series_length';"), CodeSettings.DefaultSeriesLength, 5, 60)
                };
            }
        }

        private static int Number(string? text, int fallback, int min, int max)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max ? value : fallback;
        }

        private sealed class Row
        {
            public string Id { get; set; } = "";

            public string EnrolmentId { get; set; } = "";

            public string TakenAt { get; set; } = "";

            public string Kind { get; set; } = "";

            public string Theme { get; set; } = "";

            public long Score { get; set; }

            public long Total { get; set; }

            public string Mistakes { get; set; } = "";
        }
    }
}
