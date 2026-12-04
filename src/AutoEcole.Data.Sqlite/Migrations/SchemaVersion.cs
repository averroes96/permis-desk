using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    [Migration(3, "Record the schema version. School rows are left in place.")]
    public sealed class SchemaVersion : Migration
    {
        public override void Up()
        {
            Execute.Sql("INSERT INTO school_settings (key, value) VALUES ('app.schema_version', '3');");
        }

        public override void Down()
        {
            Execute.Sql("DELETE FROM school_settings WHERE key = 'app.schema_version';");
        }
    }
}
