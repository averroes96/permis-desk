using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// Each programme version has a price for its theory part and one for its practical part, in centimes. They are never
    /// charged by themselves: the Caisse and the candidate's file suggest them when a charge is added by hand. A version
    /// keeps the prices it was published with, so the history of prices is the history of versions.
    /// Every programme starts at 10 000 DA for the theory part and 24 000 DA for the practical part, which the school
    /// changes in Paramètres.
    /// </summary>
    [Migration(9, "Programme prices")]
    public sealed class ProgrammePrices : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
ALTER TABLE training_programmes ADD COLUMN theory_price_minor INTEGER NOT NULL DEFAULT 0;
ALTER TABLE training_programmes ADD COLUMN practical_price_minor INTEGER NOT NULL DEFAULT 0;
UPDATE training_programmes SET theory_price_minor = 1000000, practical_price_minor = 2400000;
UPDATE school_settings SET value = '9' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
ALTER TABLE training_programmes DROP COLUMN practical_price_minor;
ALTER TABLE training_programmes DROP COLUMN theory_price_minor;
UPDATE school_settings SET value = '8' WHERE key = 'app.schema_version';
");
        }
    }
}
