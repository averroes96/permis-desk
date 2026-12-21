using FluentMigrator;

namespace AutoEcole.Data.Sqlite.Migrations
{
    /// <summary>
    /// A price for one candidate's course. An enrolment owes the price of its programme unless the school has agreed another
    /// one with the candidate; the agreed price can be changed again and again until the course is finished. Every change is
    /// a row of enrolment_prices that is never updated or deleted, like the ledger, so a receipt printed again later still
    /// shows the price that applied when it was issued. The latest row is the price the balance uses (the enrolment_balances
    /// view), and the view also exposes the programme's own price and whether the price is a custom one.
    /// </summary>
    [Migration(11, "Custom course prices")]
    public sealed class CoursePrices : Migration
    {
        public override void Up()
        {
            Execute.Sql(@"
CREATE TABLE enrolment_prices (
    id TEXT NOT NULL PRIMARY KEY,
    enrolment_id TEXT NOT NULL,
    price_minor INTEGER NOT NULL CHECK (price_minor > 0),
    previous_minor INTEGER NOT NULL,
    is_custom INTEGER NOT NULL,
    note TEXT NULL,
    set_by_user_id TEXT NOT NULL,
    created_at TEXT NOT NULL,
    FOREIGN KEY (enrolment_id) REFERENCES enrolments(id),
    FOREIGN KEY (set_by_user_id) REFERENCES users(id)
);
CREATE INDEX ix_enrolment_prices_enrolment ON enrolment_prices(enrolment_id, created_at);

CREATE TRIGGER enrolment_prices_no_delete
BEFORE DELETE ON enrolment_prices
BEGIN
    SELECT RAISE(ABORT, 'enrolment prices cannot be deleted');
END;

CREATE TRIGGER enrolment_prices_no_update
BEFORE UPDATE ON enrolment_prices
BEGIN
    SELECT RAISE(ABORT, 'enrolment prices cannot be updated');
END;

DROP VIEW enrolment_balances;
" + BalancesView(true) + @"
UPDATE school_settings SET value = '11' WHERE key = 'app.schema_version';
");
        }

        public override void Down()
        {
            Execute.Sql(@"
DROP VIEW enrolment_balances;
" + BalancesView(false) + @"
DROP TRIGGER enrolment_prices_no_update;
DROP TRIGGER enrolment_prices_no_delete;
DROP INDEX ix_enrolment_prices_enrolment;
DROP TABLE enrolment_prices;
UPDATE school_settings SET value = '10' WHERE key = 'app.schema_version';
");
        }

        /// <summary>The view of migration 10, or with the latest agreed price when <paramref name="withPrices"/>.</summary>
        private static string BalancesView(bool withPrices)
        {
            var standard = "p.theory_price_minor + p.practical_price_minor";
            var programme = withPrices
                ? "COALESCE((SELECT x.price_minor FROM enrolment_prices x WHERE x.enrolment_id = e.id ORDER BY x.created_at DESC, x.rowid DESC LIMIT 1), " + standard + ")"
                : standard;
            var custom = withPrices
                ? "COALESCE((SELECT x.is_custom FROM enrolment_prices x WHERE x.enrolment_id = e.id ORDER BY x.created_at DESC, x.rowid DESC LIMIT 1), 0)"
                : "0";
            return @"
CREATE VIEW enrolment_balances AS
SELECT enrolment_id, programme_minor, standard_minor, is_custom, extra_minor, discount_minor, paid_minor,
       programme_minor + extra_minor - discount_minor - paid_minor AS balance_minor
FROM (
    SELECT e.id AS enrolment_id,
           " + programme + @" AS programme_minor,
           " + standard + @" AS standard_minor,
           " + custom + @" AS is_custom,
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
";
        }
    }
}
