using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// The candidate's place of birth, printed on the Annex 04 training card ("تاريخ و مكان الازدياد").
    /// Optional, so existing candidates keep working without it.
    /// </summary>
    [Migration(5, "Candidate birth place")]
    public sealed class CandidateBirthPlace : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
ALTER TABLE candidates ADD COLUMN birth_place TEXT NULL;
UPDATE school_settings SET value = '5' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
UPDATE school_settings SET value = '4' WHERE key = 'app.schema_version';
ALTER TABLE candidates DROP COLUMN birth_place;
");
        }
    }
}
