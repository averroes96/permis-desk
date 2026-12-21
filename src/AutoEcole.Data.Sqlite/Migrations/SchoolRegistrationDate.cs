using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// The date printed on Annex 04 as "تاريخ التسجيل بالمدرسة" (registered at the school). Empty means
    /// "the day the candidate's file was created"; the manager can type another when the paper register says otherwise.
    /// The enrolment's own <c>registered_on</c> is left alone: balances, receipts and the board still use it.
    /// </summary>
    [Migration(12, "School registration date")]
    public sealed class SchoolRegistrationDate : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
ALTER TABLE enrolments ADD COLUMN school_registered_on TEXT NULL;
UPDATE school_settings SET value = '12' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
UPDATE school_settings SET value = '11' WHERE key = 'app.schema_version';
ALTER TABLE enrolments DROP COLUMN school_registered_on;
");
        }
    }
}
