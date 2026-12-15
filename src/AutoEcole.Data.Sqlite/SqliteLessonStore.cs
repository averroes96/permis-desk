using System;
using System.Collections.Generic;
using System.Linq;
using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteLessonStore : ILessonStore
    {
        private readonly string _databaseFile;

        public SqliteLessonStore(string databaseFile)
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

        public EnrolmentOption LoadEnrolment(string enrolmentId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.QuerySingle<EnrolmentOption>(@"
SELECT e.id AS Id, e.candidate_id AS CandidateId, e.category_id AS CategoryId, e.public_code AS PublicCode,
       c.family_name AS FamilyName, c.given_name AS GivenName,
       COALESCE(c.arabic_family_name, '') AS ArabicFamilyName, COALESCE(c.arabic_given_name, '') AS ArabicGivenName,
       cat.code AS CategoryCode, cat.name_fr AS CategoryNameFr, cat.name_ar AS CategoryNameAr,
       p.default_lesson_minutes AS LessonMinutes
FROM enrolments e
JOIN candidates c ON c.id = e.candidate_id
JOIN licence_categories cat ON cat.id = e.category_id
JOIN training_programmes p ON p.id = e.programme_id
WHERE e.id = $id;", new { id = enrolmentId });
            }
        }

        public IReadOnlyList<LessonRecord> Lessons(string fromInclusive, string toExclusive)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<LessonRow>(ListSql + " WHERE l.starts_at >= $fromInclusive AND l.starts_at < $toExclusive ORDER BY l.starts_at;", new { fromInclusive, toExclusive })
                    .Select(Finish)
                    .ToList();
            }
        }

        public IReadOnlyList<LessonRecord> LessonsFor(string enrolmentId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<LessonRow>(ListSql + " WHERE l.enrolment_id = $enrolmentId ORDER BY l.starts_at;", new { enrolmentId })
                    .Select(Finish)
                    .ToList();
            }
        }

        public LessonRecord Load(string id)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return Finish(connection.QuerySingle<LessonRow>(ListSql + " WHERE l.id = $id;", new { id }));
            }
        }

        public IReadOnlyList<PracticeDue> PracticeDue(string now, int limit)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<PracticeRow>(@"
SELECT e.id AS EnrolmentId, c.id AS CandidateId, c.family_name AS FamilyName, c.given_name AS GivenName, cat.code AS CategoryCode,
       COALESCE((SELECT SUM(duration_minutes) FROM lessons WHERE enrolment_id = e.id AND lesson_type = 'practical' AND counts_toward_hours = 1), 0) AS Practical,
       COALESCE(p.practical_minutes_required, 0) AS PracticalRequired,
       COALESCE((SELECT substr(MAX(starts_at), 1, 10) FROM lessons WHERE enrolment_id = e.id AND lesson_type = 'practical' AND status = 'completed'), '') AS LastPracticalOn
FROM enrolments e
JOIN candidates c ON c.id = e.candidate_id
JOIN licence_categories cat ON cat.id = e.category_id
JOIN training_programmes p ON p.id = e.programme_id
WHERE c.status = 'active'
  AND e.status IN ('draft', 'active', 'training_complete', 'exam_ready', 'suspended')
  AND e.phase IN ('manoeuvres', 'circulation')
  AND NOT EXISTS (SELECT 1 FROM lessons l WHERE l.enrolment_id = e.id AND l.lesson_type = 'practical' AND l.status = 'scheduled' AND l.starts_at >= $now)
ORDER BY LastPracticalOn, c.family_name, c.given_name;", new { now }).Select(row => new PracticeDue
                {
                    EnrolmentId = row.EnrolmentId,
                    CandidateId = row.CandidateId,
                    FamilyName = row.FamilyName,
                    GivenName = row.GivenName,
                    CategoryCode = row.CategoryCode,
                    PracticalMinutes = (int)row.Practical,
                    PracticalRequired = (int)row.PracticalRequired,
                    LastPracticalOn = row.LastPracticalOn
                }).Where(row => row.PracticalRequired == 0 || row.PracticalMinutes < row.PracticalRequired).Take(limit).ToList();
            }
        }

        public IReadOnlyList<UpcomingExam> Exams(string fromDay, string toDayExclusive)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                return connection.Query<UpcomingExam>(@"
SELECT c.id AS CandidateId, c.family_name AS FamilyName, c.given_name AS GivenName,
       COALESCE(c.arabic_family_name, '') AS ArabicFamilyName, COALESCE(c.arabic_given_name, '') AS ArabicGivenName,
       x.exam_type AS ExamType, x.exam_on AS ExamOn, COALESCE(x.centre_name, '') AS CentreName
FROM examinations x
JOIN enrolments e ON e.id = x.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
WHERE x.result = 'pending' AND x.exam_on >= $fromDay AND x.exam_on < $toDayExclusive
ORDER BY x.exam_on, x.exam_type, c.family_name, c.given_name;", new { fromDay, toDayExclusive }).ToList();
            }
        }

        public TrainingProgress Progress(string enrolmentId)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            {
                var row = connection.QuerySingle<ProgressRow>(@"
SELECT
    COALESCE((SELECT SUM(duration_minutes) FROM lessons WHERE enrolment_id = e.id AND lesson_type = 'theory' AND counts_toward_hours = 1), 0) AS Theory,
    COALESCE((SELECT SUM(duration_minutes) FROM lessons WHERE enrolment_id = e.id AND lesson_type = 'practical' AND counts_toward_hours = 1), 0) AS Practical,
    p.theory_minutes_required AS TheoryRequired,
    p.practical_minutes_required AS PracticalRequired
FROM enrolments e
JOIN training_programmes p ON p.id = e.programme_id
WHERE e.id = $id;", new { id = enrolmentId });
                return new TrainingProgress
                {
                    TheoryMinutes = (int)row.Theory,
                    PracticalMinutes = (int)row.Practical,
                    TheoryRequired = (int)row.TheoryRequired,
                    PracticalRequired = (int)row.PracticalRequired
                };
            }
        }

        public string Save(string id, LessonDraft draft, string startsAt, string endsAt, int durationMinutes, string updatedAt)
        {
            using (var connection = SqliteSession.Open(_databaseFile))
            using (var transaction = connection.BeginTransaction())
            {
                var candidateId = connection.ExecuteScalar<string>("SELECT candidate_id FROM enrolments WHERE id = $id;", new { id = draft.EnrolmentId }, transaction) ?? "";
                if (candidateId.Length == 0)
                {
                    throw new InvalidOperationException("lesson.enrolmentMissing");
                }

                var vehicleId = draft.LessonType == LessonTypes.Practical ? draft.VehicleId.Trim() : "";
                var copiedTransmission = "";
                if (draft.LessonType == LessonTypes.Practical)
                {
                    copiedTransmission = connection.ExecuteScalar<string>("SELECT transmission FROM vehicles WHERE id = $id;", new { id = vehicleId }, transaction) ?? "";
                    if (copiedTransmission.Length == 0)
                    {
                        throw new InvalidOperationException("lesson.vehicleRequired");
                    }
                }

                if (LessonStatuses.OccupiesSlot(draft.Status))
                {
                    var conflicts = Conflicts(connection, transaction, id ?? "", candidateId, draft.InstructorId, vehicleId, startsAt, endsAt);
                    if (conflicts.Count > 0)
                    {
                        throw new InvalidOperationException(string.Join("|", conflicts));
                    }
                }

                var savedId = (string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString() : id) ?? "";
                var fields = new
                {
                    id = savedId,
                    enrolmentId = draft.EnrolmentId,
                    instructorId = draft.InstructorId,
                    vehicleId = string.IsNullOrEmpty(vehicleId) ? null : vehicleId,
                    lessonType = draft.LessonType,
                    status = draft.Status,
                    startsAt,
                    endsAt,
                    durationMinutes,
                    counts = draft.Status == LessonStatuses.Completed ? 1 : 0,
                    transmission = string.IsNullOrEmpty(copiedTransmission) ? null : copiedTransmission,
                    comments = string.IsNullOrWhiteSpace(draft.Comments) ? null : draft.Comments.Trim(),
                    updatedAt
                };
                if (string.IsNullOrEmpty(id))
                {
                    connection.Execute(@"
INSERT INTO lessons (
    id, enrolment_id, instructor_id, vehicle_id, lesson_type, status, starts_at, ends_at,
    duration_minutes, counts_toward_hours, transmission, comments, updated_at
) VALUES (
    $id, $enrolmentId, $instructorId, $vehicleId, $lessonType, $status, $startsAt, $endsAt,
    $durationMinutes, $counts, $transmission, $comments, $updatedAt
);", fields, transaction);
                }
                else
                {
                    connection.Execute(@"
UPDATE lessons
SET enrolment_id = $enrolmentId, instructor_id = $instructorId, vehicle_id = $vehicleId, lesson_type = $lessonType,
    status = $status, starts_at = $startsAt, ends_at = $endsAt, duration_minutes = $durationMinutes,
    counts_toward_hours = $counts, transmission = $transmission, comments = $comments, updated_at = $updatedAt
WHERE id = $id;", fields, transaction);
                }

                transaction.Commit();
                return savedId;
            }
        }

        private static List<string> Conflicts(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string id, string candidateId, string instructorId, string vehicleId, string startsAt, string endsAt)
        {
            var conflicts = new List<string>();
            var scope = new { id, candidateId, instructorId, vehicleId, startsAt, endsAt };
            if (Count(connection, transaction, @"
SELECT COUNT(*) FROM lessons l
JOIN enrolments e ON e.id = l.enrolment_id
WHERE l.id <> $id AND e.candidate_id = $candidateId
  AND l.status IN ('scheduled', 'completed')
  AND l.starts_at < $endsAt AND $startsAt < l.ends_at;", scope) > 0)
            {
                conflicts.Add("lesson.overlapCandidate");
            }

            if (Count(connection, transaction, @"
SELECT COUNT(*) FROM lessons
WHERE id <> $id AND instructor_id = $instructorId
  AND status IN ('scheduled', 'completed')
  AND starts_at < $endsAt AND $startsAt < ends_at;", scope) > 0)
            {
                conflicts.Add("lesson.overlapInstructor");
            }

            if (!string.IsNullOrEmpty(vehicleId) && Count(connection, transaction, @"
SELECT COUNT(*) FROM lessons
WHERE id <> $id AND vehicle_id = $vehicleId
  AND status IN ('scheduled', 'completed')
  AND starts_at < $endsAt AND $startsAt < ends_at;", scope) > 0)
            {
                conflicts.Add("lesson.overlapVehicle");
            }

            return conflicts;
        }

        private static long Count(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, string sql, object scope)
        {
            return connection.ExecuteScalar<long>(sql, scope, transaction);
        }

        private const string ListSql = @"
SELECT l.id AS Id, l.enrolment_id AS EnrolmentId, e.candidate_id AS CandidateId, e.public_code AS PublicCode,
       c.family_name AS FamilyName, c.given_name AS GivenName,
       COALESCE(c.arabic_family_name, '') AS ArabicFamilyName, COALESCE(c.arabic_given_name, '') AS ArabicGivenName,
       e.category_id AS CategoryId, cat.code AS CategoryCode,
       l.instructor_id AS InstructorId, i.family_name AS InstructorFamilyName, i.given_name AS InstructorGivenName,
       COALESCE(l.vehicle_id, '') AS VehicleId, COALESCE(v.registration_number, '') AS RegistrationNumber,
       l.lesson_type AS LessonType, l.status AS Status, l.starts_at AS StartsAt, l.ends_at AS EndsAt,
       l.duration_minutes AS DurationMinutes, l.counts_toward_hours AS CountsTowardHours,
       COALESCE(l.transmission, '') AS Transmission, COALESCE(l.comments, '') AS Comments
FROM lessons l
JOIN enrolments e ON e.id = l.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
JOIN licence_categories cat ON cat.id = e.category_id
JOIN instructors i ON i.id = l.instructor_id
LEFT JOIN vehicles v ON v.id = l.vehicle_id";

        private static LessonRecord Finish(LessonRow row)
        {
            return new LessonRecord
            {
                Id = row.Id,
                EnrolmentId = row.EnrolmentId,
                CandidateId = row.CandidateId,
                PublicCode = row.PublicCode,
                FamilyName = row.FamilyName,
                GivenName = row.GivenName,
                ArabicFamilyName = row.ArabicFamilyName,
                ArabicGivenName = row.ArabicGivenName,
                CategoryId = row.CategoryId,
                CategoryCode = row.CategoryCode,
                InstructorId = row.InstructorId,
                InstructorFamilyName = row.InstructorFamilyName,
                InstructorGivenName = row.InstructorGivenName,
                VehicleId = row.VehicleId,
                RegistrationNumber = row.RegistrationNumber,
                LessonType = row.LessonType,
                Status = row.Status,
                StartsAt = row.StartsAt,
                EndsAt = row.EndsAt,
                DurationMinutes = (int)row.DurationMinutes,
                CountsTowardHours = row.CountsTowardHours == 1,
                Transmission = row.Transmission,
                Comments = row.Comments
            };
        }

        private sealed class LessonRow
        {
            public string Id { get; set; } = "";

            public string EnrolmentId { get; set; } = "";

            public string CandidateId { get; set; } = "";

            public string PublicCode { get; set; } = "";

            public string FamilyName { get; set; } = "";

            public string GivenName { get; set; } = "";

            public string ArabicFamilyName { get; set; } = "";

            public string ArabicGivenName { get; set; } = "";

            public string CategoryId { get; set; } = "";

            public string CategoryCode { get; set; } = "";

            public string InstructorId { get; set; } = "";

            public string InstructorFamilyName { get; set; } = "";

            public string InstructorGivenName { get; set; } = "";

            public string VehicleId { get; set; } = "";

            public string RegistrationNumber { get; set; } = "";

            public string LessonType { get; set; } = "";

            public string Status { get; set; } = "";

            public string StartsAt { get; set; } = "";

            public string EndsAt { get; set; } = "";

            public long DurationMinutes { get; set; }

            public long CountsTowardHours { get; set; }

            public string Transmission { get; set; } = "";

            public string Comments { get; set; } = "";
        }

        private sealed class PracticeRow
        {
            public string EnrolmentId { get; set; } = "";

            public string CandidateId { get; set; } = "";

            public string FamilyName { get; set; } = "";

            public string GivenName { get; set; } = "";

            public string CategoryCode { get; set; } = "";

            public long Practical { get; set; }

            public long PracticalRequired { get; set; }

            public string LastPracticalOn { get; set; } = "";
        }

        private sealed class ProgressRow
        {
            public long Theory { get; set; }

            public long Practical { get; set; }

            public long TheoryRequired { get; set; }

            public long PracticalRequired { get; set; }
        }
    }
}
