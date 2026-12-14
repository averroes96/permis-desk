using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// Algerian exam model: three exams in order (code, manoeuvres, circulation), a phase per enrolment,
    /// the delegation file number, the candidate's sex (Model 01 counts men and women), and exam sessions
    /// whose candidate lists mirror the official Model 01 (one list per vehicle, a capped number of rows).
    /// Columns are only added and tables only created, so no SQLite table rebuild is needed.
    /// </summary>
    [Migration(4, "Exam phases, delegation file and exam sessions")]
    public sealed class ExamPhasesAndSessions : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
ALTER TABLE candidates ADD COLUMN sex TEXT NULL;

ALTER TABLE enrolments ADD COLUMN phase TEXT NOT NULL DEFAULT 'code';
ALTER TABLE enrolments ADD COLUMN delegation_file_number TEXT NULL;
ALTER TABLE enrolments ADD COLUMN delegation_filed_on TEXT NULL;

CREATE TABLE exam_sessions (
    id TEXT NOT NULL PRIMARY KEY,
    category_id TEXT NOT NULL,
    centre_name TEXT NOT NULL,
    deposit_on TEXT NULL,
    exam_on TEXT NOT NULL,
    inspector_name TEXT NULL,
    status TEXT NOT NULL,
    notes TEXT NULL,
    created_by_user_id TEXT NOT NULL,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    FOREIGN KEY (category_id) REFERENCES licence_categories(id),
    FOREIGN KEY (created_by_user_id) REFERENCES users(id)
);
CREATE INDEX ix_exam_sessions_exam_on ON exam_sessions(exam_on);

CREATE TABLE exam_session_lists (
    id TEXT NOT NULL PRIMARY KEY,
    session_id TEXT NOT NULL,
    list_number INTEGER NOT NULL,
    vehicle_id TEXT NULL,
    instructor_id TEXT NULL,
    UNIQUE (session_id, list_number),
    FOREIGN KEY (session_id) REFERENCES exam_sessions(id),
    FOREIGN KEY (vehicle_id) REFERENCES vehicles(id),
    FOREIGN KEY (instructor_id) REFERENCES instructors(id)
);

ALTER TABLE examinations ADD COLUMN session_list_id TEXT NULL REFERENCES exam_session_lists(id);
ALTER TABLE examinations ADD COLUMN list_position INTEGER NULL;
CREATE INDEX ix_examinations_session_list ON examinations(session_list_id, list_position);

-- Hours now gate an exam only when the requirement names them. Programmes the school already
-- confirmed keep the hours they had, by copying the programme totals into the requirement.
UPDATE programme_exam_requirements
SET theory_minutes_required = (SELECT p.theory_minutes_required FROM training_programmes p WHERE p.id = programme_id)
WHERE exam_type = 'theory' AND theory_minutes_required IS NULL
  AND (SELECT p.defaults_source FROM training_programmes p WHERE p.id = programme_id) = 'school';
UPDATE programme_exam_requirements
SET practical_minutes_required = (SELECT p.practical_minutes_required FROM training_programmes p WHERE p.id = programme_id)
WHERE exam_type = 'practical' AND practical_minutes_required IS NULL
  AND (SELECT p.defaults_source FROM training_programmes p WHERE p.id = programme_id) = 'school';

UPDATE programme_exam_requirements SET exam_type = 'code' WHERE exam_type = 'theory';
UPDATE programme_exam_requirements SET exam_type = 'circulation' WHERE exam_type = 'practical';
INSERT INTO programme_exam_requirements (programme_id, exam_type, is_mandatory, theory_minutes_required, practical_minutes_required)
SELECT p.id, 'manoeuvres', 1, NULL, NULL FROM training_programmes p
WHERE NOT EXISTS (SELECT 1 FROM programme_exam_requirements r WHERE r.programme_id = p.id AND r.exam_type = 'manoeuvres');

UPDATE examinations SET exam_type = 'code' WHERE exam_type = 'theory';
UPDATE examinations SET exam_type = 'circulation' WHERE exam_type = 'practical';

-- Phase from what each enrolment already passed. A failure never moves a phase.
UPDATE enrolments SET phase = 'licensed'
WHERE EXISTS (SELECT 1 FROM examinations x WHERE x.enrolment_id = enrolments.id AND x.exam_type = 'circulation' AND x.result = 'passed');
UPDATE enrolments SET phase = 'manoeuvres'
WHERE phase = 'code'
  AND EXISTS (SELECT 1 FROM examinations x WHERE x.enrolment_id = enrolments.id AND x.exam_type = 'code' AND x.result = 'passed');

INSERT OR IGNORE INTO school_settings (key, value) VALUES ('exam.max_per_list', '15');
UPDATE school_settings SET value = '4' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
UPDATE school_settings SET value = '3' WHERE key = 'app.schema_version';
DELETE FROM school_settings WHERE key = 'exam.max_per_list';
UPDATE examinations SET exam_type = 'theory' WHERE exam_type = 'code';
UPDATE examinations SET exam_type = 'practical' WHERE exam_type IN ('manoeuvres', 'circulation');
DELETE FROM programme_exam_requirements WHERE exam_type = 'manoeuvres';
UPDATE programme_exam_requirements SET exam_type = 'theory' WHERE exam_type = 'code';
UPDATE programme_exam_requirements SET exam_type = 'practical' WHERE exam_type = 'circulation';
DROP INDEX ix_examinations_session_list;
ALTER TABLE examinations DROP COLUMN list_position;
ALTER TABLE examinations DROP COLUMN session_list_id;
DROP TABLE exam_session_lists;
DROP INDEX ix_exam_sessions_exam_on;
DROP TABLE exam_sessions;
ALTER TABLE enrolments DROP COLUMN delegation_filed_on;
ALTER TABLE enrolments DROP COLUMN delegation_file_number;
ALTER TABLE enrolments DROP COLUMN phase;
ALTER TABLE candidates DROP COLUMN sex;
");
        }
    }
}
