using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class CoursePriceTests
{
    private const long Programme = 3400000; // 10 000 + 24 000 DA

    [Fact]
    public void A_candidate_owes_the_programme_price_until_another_is_agreed()
    {
        var school = School();
        var price = school.Ledger.PriceOf(school.Enrolment);

        Assert.Equal(Programme, price.ProgrammeMinor);
        Assert.Equal(Programme, price.CurrentMinor);
        Assert.False(price.IsCustom);
        Assert.True(price.CanChange);
        Assert.Equal(0, price.FloorMinor);
        Assert.Empty(price.Changes);
        Assert.Equal(Programme, school.Ledger.Statement(school.Enrolment).BalanceMinor);
    }

    [Fact]
    public void The_price_can_change_again_and_again_but_never_down_to_what_was_paid()
    {
        var school = School();
        school.Pay(1000000);

        // Not more than what he already paid: refused, whatever the amount of the old price.
        Assert.Equal(new[] { "price.belowPaid" }, school.SetPrice(1000000));
        Assert.Equal(new[] { "price.belowPaid" }, school.SetPrice(900000));
        Assert.Equal(new[] { "price.invalid" }, school.SetPrice(0));
        Assert.Equal(new[] { "price.same" }, school.SetPrice(Programme));
        Assert.Equal(1000000, school.Ledger.PriceOf(school.Enrolment).FloorMinor);

        // Just above is fine: he then owes one centime.
        Assert.Empty(school.SetPrice(1000001));
        var statement = school.Ledger.Statement(school.Enrolment);
        Assert.Equal(1000001, statement.ProgrammeMinor);
        Assert.Equal(Programme, statement.StandardMinor);
        Assert.True(statement.IsCustom);
        Assert.Equal(1, statement.BalanceMinor);

        // Raised again, and lowered again, as the school and the candidate agree.
        Assert.Empty(school.SetPrice(4000000));
        Assert.Equal(3000000, school.Ledger.Statement(school.Enrolment).BalanceMinor);
        Assert.Empty(school.SetPrice(2500000));
        Assert.Equal(1500000, school.Ledger.Statement(school.Enrolment).BalanceMinor);
        Assert.Equal(new[] { "price.belowPaid" }, school.SetPrice(1000000));

        // What he owes is the price, plus extra charges, less discounts, less payments: all of it counts in the limit.
        school.Post(LedgerKinds.Charge, 200000, "extra_lesson");
        school.Post(LedgerKinds.Discount, 300000);
        var price = school.Ledger.PriceOf(school.Enrolment);
        Assert.Equal(1000000 + 300000 - 200000, price.FloorMinor);
        Assert.Equal(new[] { "price.belowPaid" }, school.SetPrice(1100000));
        Assert.Empty(school.SetPrice(1100001));
        Assert.Equal(1, school.Ledger.Statement(school.Enrolment).BalanceMinor);
    }

    [Fact]
    public void Every_change_is_kept_with_who_made_it_and_audited_and_none_can_be_edited()
    {
        var school = School();
        school.Pay(500000);
        Assert.Empty(school.SetPrice(3000000, "remise négociée"));
        Assert.Empty(school.SetPrice(null, "retour au prix du programme"));
        Assert.Empty(school.SetPrice(3600000));

        var changes = school.Ledger.PriceOf(school.Enrolment).Changes;
        Assert.Equal(3, changes.Count);
        Assert.Equal((Programme, 3000000L, true, "remise négociée"), (changes[0].FromMinor, changes[0].ToMinor, changes[0].IsCustom, changes[0].Note));
        Assert.Equal((3000000L, Programme, false), (changes[1].FromMinor, changes[1].ToMinor, changes[1].IsCustom));
        Assert.Equal((Programme, 3600000L, true), (changes[2].FromMinor, changes[2].ToMinor, changes[2].IsCustom));
        Assert.All(changes, change => Assert.Equal("Amina Bensalem", change.UserName));

        using var connection = SqliteSession.Open(school.Database);
        Assert.Equal(3, connection.ExecuteScalar<long>("SELECT COUNT(*) FROM audit_events WHERE operation = 'enrolment.price' AND entity_id = $id;", new { id = school.Enrolment }));
        Assert.Contains("\"to\":3000000", connection.ExecuteScalar<string>("SELECT summary FROM audit_events WHERE operation = 'enrolment.price' ORDER BY rowid LIMIT 1;"));
        Assert.Throws<SqliteException>(() => connection.Execute("UPDATE enrolment_prices SET price_minor = 1;"));
        Assert.Throws<SqliteException>(() => connection.Execute("DELETE FROM enrolment_prices;"));
    }

    [Fact]
    public void Putting_the_programme_price_back_follows_the_same_limit()
    {
        var school = School();
        Assert.Empty(school.SetPrice(5000000));
        school.Pay(3500000);

        // He has paid more than the programme costs: going back to it is refused.
        Assert.Equal(new[] { "price.belowPaid" }, school.SetPrice(null));
        Assert.True(school.Ledger.PriceOf(school.Enrolment).IsCustom);
        Assert.Equal(1500000, school.Ledger.Statement(school.Enrolment).BalanceMinor);

        var other = School();
        Assert.Empty(other.SetPrice(5000000));
        Assert.Empty(other.SetPrice(null));
        Assert.False(other.Ledger.PriceOf(other.Enrolment).IsCustom);
        Assert.Equal(Programme, other.Ledger.Statement(other.Enrolment).BalanceMinor);
    }

    [Fact]
    public void The_price_is_closed_once_the_course_is_finished()
    {
        var school = School();
        school.Pay(Programme);
        Assert.Empty(new ExamEditor(new SqliteExamStore(school.Database)).SetPhase(school.Enrolment, Phases.Licensed, school.User, "2026-12-10T09:00:00"));

        var price = school.Ledger.PriceOf(school.Enrolment);
        Assert.False(price.CanChange);
        Assert.Equal(new[] { "price.closed" }, school.SetPrice(4000000));
        Assert.Equal(Programme, school.Ledger.Statement(school.Enrolment).ProgrammeMinor);

        // The store refuses it too, whoever calls it.
        var store = new SqliteLedgerStore(school.Database);
        Assert.Equal("price.closed", Assert.Throws<InvalidOperationException>(() => store.SetPrice(school.Enrolment, 4000000, true, "", school.User, "2026-12-11T09:00:00")).Message);

        // An archived candidate is not a candidate in training either.
        var archived = School();
        var candidateId = new SqliteCandidateStore(archived.Database).Load(CandidateOf(archived)).Id;
        new CandidateEditor(new SqliteCandidateStore(archived.Database)).Archive(candidateId, archived.User, "2026-12-10T09:00:00");
        Assert.False(archived.Ledger.PriceOf(archived.Enrolment).CanChange);
    }

    [Fact]
    public void A_receipt_printed_again_keeps_the_price_that_applied_when_it_was_issued()
    {
        var school = School();
        var first = school.Pay(500000);
        var office = new OfficeEditor(new SqliteOfficeStore(school.Database), new SqliteOfficeStore(school.Database));
        var before = office.IssueReceipt(first, "fr", school.User, "2026-12-03T10:00:00").Receipt!;
        Assert.Equal(Programme, before.DueMinor);
        Assert.Equal(Programme - 500000, before.BalanceAfterMinor);

        // The price is changed afterwards, and a second payment is made at the new price.
        Assert.Empty(school.SetPrice(2800000, "", "2026-12-05T10:00:00"));
        var second = school.Pay(300000, "2026-12-06T10:00:00");

        var again = office.IssueReceipt(first, "fr", school.User, "2026-12-07T10:00:00").Receipt!;
        Assert.Equal(Programme, again.DueMinor);
        Assert.Equal(Programme - 500000, again.BalanceAfterMinor);
        var latest = office.IssueReceipt(second, "fr", school.User, "2026-12-06T10:05:00").Receipt!;
        Assert.Equal(2800000, latest.DueMinor);
        Assert.Equal(2800000 - 800000, latest.BalanceAfterMinor);
    }

    [Fact]
    public void The_statement_starts_with_the_agreed_price_and_names_the_programme_price()
    {
        var school = School();
        school.Pay(500000);
        Assert.Empty(school.SetPrice(3000000));
        var office = new OfficeEditor(new SqliteOfficeStore(school.Database), new SqliteOfficeStore(school.Database));

        var form = office.Statement(school.Enrolment, "fr", "Amina Bensalem", "14/12/2026 10:32").Statement!;
        Assert.Equal(StatementRules.ProgrammeLine, form.Lines[0].Kind);
        Assert.Equal(3000000, form.Lines[0].DebitMinor);
        Assert.Equal(Programme, form.Lines[0].StandardMinor);
        Assert.Equal(2500000, form.BalanceMinor);
        Assert.Equal(3000000, form.ChargedMinor);

        // Back at the programme price, nothing is said about another one.
        Assert.Empty(school.SetPrice(null));
        var plain = office.Statement(school.Enrolment, "fr", "", "").Statement!;
        Assert.Equal(0, plain.Lines[0].StandardMinor);
        Assert.Equal(Programme - 500000, plain.BalanceMinor);
    }

    [Fact]
    public void An_agreed_price_runs_through_the_board_the_home_screen_and_the_open_balances()
    {
        var school = School();
        Assert.Empty(school.SetPrice(2000000));
        Assert.Equal(2000000, new SqliteCandidateBoardStore(school.Database).Rows().Single(row => row.EnrolmentId == school.Enrolment).BalanceMinor);
        Assert.Equal(2000000, school.Ledger.OpenBalances().Single().BalanceMinor);
        Assert.Equal(2000000, new SqliteTodayStore(school.Database).Snapshot("2026-12-14").Balances.Single().BalanceMinor);
        Assert.Equal(2000000, new SqliteOfficeStore(school.Database).Counts("2026-12-14").OutstandingMinor);
    }

    private static string CandidateOf(Fixture school)
    {
        using var connection = SqliteSession.Open(school.Database);
        return connection.ExecuteScalar<string>("SELECT candidate_id FROM enrolments WHERE id = $id;", new { id = school.Enrolment })!;
    }

    private static Fixture School()
    {
        var database = TestSchool.Create(out var userId);
        var candidates = new SqliteCandidateStore(database);
        var enrolment = ExamStoreTests.Enrol(candidates, userId);
        return new Fixture(database, userId, enrolment);
    }

    private sealed class Fixture
    {
        public Fixture(string database, Guid user, string enrolment)
        {
            Database = database;
            User = user;
            Enrolment = enrolment;
            Ledger = new LedgerEditor(new SqliteLedgerStore(database));
        }

        public string Database { get; }

        public Guid User { get; }

        public string Enrolment { get; }

        public LedgerEditor Ledger { get; }

        public IReadOnlyList<string> SetPrice(long? price, string note = "", string savedAt = "2026-12-04T09:00:00")
        {
            return Ledger.SetPrice(Enrolment, price, note, User, savedAt);
        }

        public string Pay(long amount, string savedAt = "2026-12-03T12:00:00")
        {
            return Post(LedgerKinds.Payment, amount, "", savedAt);
        }

        public string Post(string kind, long amount, string chargeCode = "", string savedAt = "2026-12-03T12:00:00")
        {
            var cash = Ledger.Methods().Single(method => method.Code == "cash").Id;
            var saved = Ledger.Post(new LedgerDraft
            {
                EnrolmentId = Enrolment,
                Kind = kind,
                ChargeCode = chargeCode,
                AmountMinor = amount,
                OccurredOn = "03/12/2026",
                PaymentMethodId = kind == LedgerKinds.Payment ? cash : ""
            }, User, savedAt);
            Assert.Empty(saved.Errors);
            return saved.Id;
        }
    }
}
