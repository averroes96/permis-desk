using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// The Code screen: each series or mock exam a candidate takes on the school's computer, its score and the questions
    /// it got wrong (their ids in the built-in bank, comma-separated). Readiness for the code exam is worked out from them.
    /// </summary>
    [Migration(13, "Code learning results")]
    public sealed class CodeLearning : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
CREATE TABLE code_results (
    id TEXT NOT NULL PRIMARY KEY,
    enrolment_id TEXT NOT NULL,
    taken_at TEXT NOT NULL,
    kind TEXT NOT NULL CHECK (kind IN ('mock', 'theme')),
    theme TEXT NOT NULL DEFAULT '',
    score INTEGER NOT NULL CHECK (score >= 0),
    total INTEGER NOT NULL CHECK (total > 0 AND score <= total),
    mistakes TEXT NOT NULL DEFAULT '',
    recorded_by_user_id TEXT NULL,
    created_at TEXT NOT NULL,
    FOREIGN KEY (enrolment_id) REFERENCES enrolments(id),
    FOREIGN KEY (recorded_by_user_id) REFERENCES users(id)
);

CREATE INDEX ix_code_results_enrolment ON code_results(enrolment_id, taken_at);

UPDATE school_settings SET value = '13' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
UPDATE school_settings SET value = '12' WHERE key = 'app.schema_version';
DROP TABLE code_results;
");
        }
    }
}
