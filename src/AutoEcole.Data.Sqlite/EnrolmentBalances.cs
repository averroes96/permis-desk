using AutoEcole.Application;
using Dapper;

namespace AutoEcole.Data.Sqlite
{
    /// <summary>Reads the enrolment_balances view (migration 10): every balance in the application comes from it.</summary>
    internal static class EnrolmentBalances
    {
        /// <summary>The balance of one enrolment, for a correlated sub-query on an enrolment aliased <c>e</c>.</summary>
        public const string BalanceOfE = "COALESCE((SELECT b.balance_minor FROM enrolment_balances b WHERE b.enrolment_id = e.id), 0)";

        public static LedgerStatement Read(System.Data.IDbConnection connection, System.Data.IDbTransaction? transaction, string enrolmentId)
        {
            return connection.QuerySingleOrDefault<LedgerStatement>(@"
SELECT programme_minor AS ProgrammeMinor, standard_minor AS StandardMinor, is_custom AS IsCustom,
       extra_minor AS ExtraMinor, discount_minor AS DiscountMinor, paid_minor AS PaidMinor, balance_minor AS BalanceMinor
FROM enrolment_balances
WHERE enrolment_id = $enrolmentId;", new { enrolmentId }, transaction) ?? new LedgerStatement();
        }
    }
}
