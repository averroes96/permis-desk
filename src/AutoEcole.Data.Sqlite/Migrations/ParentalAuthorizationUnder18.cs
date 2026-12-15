using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// Whether each document of an enrolment is mandatory, in one place. A document is mandatory when its programme says
    /// so, and the parental authorization also while the candidate is under 18 (it stops blocking on their 18th birthday).
    /// Every query that counts missing documents reads candidate_document_requirements instead of the programme alone.
    /// </summary>
    [Migration(7, "Parental authorization mandatory under 18")]
    public sealed class ParentalAuthorizationUnder18 : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
CREATE VIEW candidate_document_requirements AS
SELECT d.id AS document_id,
       d.enrolment_id AS enrolment_id,
       CASE
           WHEN r.is_mandatory = 1 THEN 1
           WHEN t.code = 'parental_authorization' AND c.date_of_birth > date('now', 'localtime', '-18 years') THEN 1
           ELSE 0
       END AS is_mandatory
FROM candidate_documents d
JOIN enrolments e ON e.id = d.enrolment_id
JOIN candidates c ON c.id = e.candidate_id
JOIN document_types t ON t.id = d.document_type_id
JOIN programme_document_requirements r ON r.programme_id = e.programme_id AND r.document_type_id = d.document_type_id;
UPDATE school_settings SET value = '7' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
DROP VIEW candidate_document_requirements;
UPDATE school_settings SET value = '6' WHERE key = 'app.schema_version';
");
        }
    }
}
