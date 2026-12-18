using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// What an enrolment owes, in one place: the price of its programme (theory and practical parts, as published in the
    /// version it enrolled on), plus the other charges, less discounts and what was paid. Charges for the programme's own
    /// parts (theory_training, practical_training, training_package) are left out, as the programme price already counts
    /// them; a reversal is counted with the line it cancels. Every balance on screen and on paper reads this view.
    /// </summary>
    [Migration(10, "Balances from the programme price")]
    public sealed class ProgrammeBalances : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
CREATE VIEW enrolment_balances AS
SELECT enrolment_id, programme_minor, extra_minor, discount_minor, paid_minor,
       programme_minor + extra_minor - discount_minor - paid_minor AS balance_minor
FROM (
    SELECT e.id AS enrolment_id,
           p.theory_price_minor + p.practical_price_minor AS programme_minor,
           COALESCE(SUM(CASE WHEN COALESCE(o.kind, t.kind) = 'charge'
                              AND COALESCE(o.charge_code, t.charge_code, '') NOT IN ('theory_training', 'practical_training', 'training_package')
                             THEN CASE WHEN t.effect = 'increase_balance' THEN t.amount_minor ELSE -t.amount_minor END ELSE 0 END), 0) AS extra_minor,
           COALESCE(SUM(CASE WHEN COALESCE(o.kind, t.kind) = 'discount'
                             THEN CASE WHEN t.effect = 'decrease_balance' THEN t.amount_minor ELSE -t.amount_minor END ELSE 0 END), 0) AS discount_minor,
           COALESCE(SUM(CASE WHEN COALESCE(o.kind, t.kind) IN ('payment', 'refund')
                             THEN CASE WHEN t.effect = 'decrease_balance' THEN t.amount_minor ELSE -t.amount_minor END ELSE 0 END), 0) AS paid_minor
    FROM enrolments e
    JOIN training_programmes p ON p.id = e.programme_id
    LEFT JOIN financial_transactions t ON t.enrolment_id = e.id
    LEFT JOIN financial_transactions o ON o.id = t.reverses_transaction_id
    GROUP BY e.id
);
UPDATE school_settings SET value = '10' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
DROP VIEW enrolment_balances;
UPDATE school_settings SET value = '9' WHERE key = 'app.schema_version';
");
        }
    }
}
