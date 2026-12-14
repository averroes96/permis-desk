using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// A session used to turn "completed" as soon as no candidate on it waited for a result, even before its exam day,
    /// which closed it to new candidates. Completed now means the day has come and every result is in: sessions marked
    /// completed with an exam day still ahead go back to draft or deposited. Data only; no column changes.
    /// </summary>
    [Migration(6, "Reopen exam sessions marked completed before their exam day")]
    public sealed class ReopenFutureSessions : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
UPDATE exam_sessions
SET status = CASE WHEN deposit_on IS NULL THEN 'draft' ELSE 'deposited' END
WHERE status = 'completed' AND exam_on > date('now', 'localtime');
UPDATE school_settings SET value = '6' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql("UPDATE school_settings SET value = '5' WHERE key = 'app.schema_version';");
        }
    }
}
