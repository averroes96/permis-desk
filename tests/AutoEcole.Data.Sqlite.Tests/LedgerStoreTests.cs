using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Dapper;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class LedgerStoreTests
{
    [Fact]
    public void Partial_payments_leave_the_remaining_balance()
    {
        var editor = Editor(out var userId, out var enrolmentId, out var database);
        var cash = editor.Methods().Single(method => method.Code == "cash").Id;
        Post(editor, enrolmentId, LedgerKinds.Charge, "registration_fee", 150000, "", userId);
        Post(editor, enrolmentId, LedgerKinds.Discount, "", 10000, "", userId);
        Post(editor, enrolmentId, LedgerKinds.Payment, "", 60000, cash, userId);
        Post(editor, enrolmentId, LedgerKinds.Payment, "", 40000, cash, userId);
        Post(editor, enrolmentId, LedgerKinds.Refund, "", 5000, cash, userId);

        // The programme price of 3 400 000 plus the registration fee, less the discount, payments and refund.
        Assert.Equal(3400000 + 45000, editor.Statement(enrolmentId).BalanceMinor);
        Assert.Equal(5, editor.Entries(enrolmentId).Count);
        Assert.All(editor.Entries(enrolmentId), row => Assert.Equal("DZD", row.CurrencyCode));
        Assert.StartsWith("TR-", editor.Entries(enrolmentId)[0].PublicCode);
    }

    [Fact]
    public void Reversing_a_payment_increases_the_balance_by_the_same_centimes_and_a_second_reversal_is_rejected()
    {
        var editor = Editor(out var userId, out var enrolmentId, out var database);
        var cash = editor.Methods().Single(method => method.Code == "cash").Id;
        Post(editor, enrolmentId, LedgerKinds.Charge, "training_package", 150000, "", userId);
        var payment = Post(editor, enrolmentId, LedgerKinds.Payment, "", 60000, cash, userId);
        var before = editor.Statement(enrolmentId).BalanceMinor;

        var reversal = editor.Reverse(payment.Id, "03/12/2026", "erreur de caisse", userId, "2026-12-03T12:00:00");
        Assert.Empty(reversal.Errors);
        Assert.Equal(before + 60000, editor.Statement(enrolmentId).BalanceMinor);

        var second = editor.Reverse(payment.Id, "03/12/2026", "", userId, "2026-12-03T12:05:00");
        Assert.Contains("ledger.alreadyReversed", second.Errors);
        Assert.Equal(before + 60000, editor.Statement(enrolmentId).BalanceMinor);
        using var connection = SqliteSession.Open(database);
        Assert.Equal(1, connection.ExecuteScalar<long>("SELECT COUNT(*) FROM audit_events WHERE operation = 'ledger.reverse';"));
    }

    [Fact]
    public void Sql_delete_and_update_of_a_ledger_row_fail()
    {
        var editor = Editor(out var userId, out var enrolmentId, out var database);
        var posted = Post(editor, enrolmentId, LedgerKinds.Charge, "other", 2500, "", userId);
        using var connection = SqliteSession.Open(database);
        var deleted = Assert.Throws<SqliteException>(() => connection.Execute("DELETE FROM financial_transactions WHERE id = $id;", new { id = posted.Id }));
        var updated = Assert.Throws<SqliteException>(() => connection.Execute("UPDATE financial_transactions SET amount_minor = 1 WHERE id = $id;", new { id = posted.Id }));
        Assert.Contains("cannot be deleted", deleted.Message);
        Assert.Contains("cannot be updated", updated.Message);
        Assert.Equal(2500, connection.ExecuteScalar<long>("SELECT amount_minor FROM financial_transactions WHERE id = $id;", new { id = posted.Id }));
    }

    [Fact]
    public void Reserved_kinds_are_rejected_and_amounts_stay_in_centimes()
    {
        var editor = Editor(out var userId, out var enrolmentId, out var database);
        foreach (var kind in new[] { "salary", "instructor_payment", "expense" })
        {
            var refused = editor.Post(new LedgerDraft
            {
                EnrolmentId = enrolmentId,
                Kind = kind,
                AmountMinor = 100,
                OccurredOn = "03/12/2026"
            }, userId, "2026-12-03T12:00:00");
            Assert.Contains("ledger.kind", refused.Errors);
        }

        using var connection = SqliteSession.Open(database);
        Assert.Equal(0, connection.ExecuteScalar<long>("SELECT COUNT(*) FROM financial_transactions;"));
        Assert.Equal(150050, LedgerRules.ParseDinars("1 500,50"));
        Assert.Equal(150000, LedgerRules.ParseDinars("1500"));
        Assert.Null(LedgerRules.ParseDinars("0"));
        Assert.Null(LedgerRules.ParseDinars("1,234"));
    }

    [Fact]
    public void The_journal_lists_every_line_of_the_period_with_its_candidate_and_the_cash_cancels_out_on_a_reversal()
    {
        var editor = Editor(out var userId, out var enrolmentId, out var database);
        var methods = editor.Methods();
        var cash = methods.Single(method => method.Code == "cash").Id;
        var transfer = methods.Single(method => method.Code == "bank_transfer").Id;
        Post(editor, enrolmentId, LedgerKinds.Charge, "training_package", 4500000, "", userId);
        Post(editor, enrolmentId, LedgerKinds.Discount, "", 300000, "", userId);
        var first = Post(editor, enrolmentId, LedgerKinds.Payment, "", 800000, cash, userId);
        Post(editor, enrolmentId, LedgerKinds.Payment, "", 1000000, transfer, userId);
        Post(editor, enrolmentId, LedgerKinds.Refund, "", 200000, cash, userId);
        Assert.Empty(editor.Reverse(first.Id, "03/12/2026", "erreur de montant", userId, "2026-12-03T13:00:00").Errors);
        var older = editor.Post(new LedgerDraft { EnrolmentId = enrolmentId, Kind = LedgerKinds.Payment, AmountMinor = 50000, OccurredOn = "01/12/2026", PaymentMethodId = cash }, userId, "2026-12-01T10:00:00");
        Assert.Empty(older.Errors);

        var day = editor.Journal(new DateTime(2026, 12, 3), new DateTime(2026, 12, 3));
        Assert.Equal(6, day.Count);
        Assert.Equal(LedgerKinds.Reversal, day[0].Kind);
        Assert.All(day, row => Assert.Equal("Benali", row.FamilyName));
        Assert.All(day, row => Assert.StartsWith("EN-", row.EnrolmentCode));
        Assert.All(day, row => Assert.Equal("B", row.CategoryCode));
        Assert.Equal(LedgerKinds.Payment, day[0].ReversesKind);
        Assert.Equal("Espèces", day[0].ReversesMethodLabelFr);
        Assert.Equal("erreur de montant", day[0].Notes);

        var summary = LedgerRules.Summarize(day, false);
        Assert.Equal(1000000 - 200000, summary.TakenMinor);
        Assert.Equal(1, summary.Payments);
        Assert.Equal(1, summary.Refunds);
        Assert.Equal(1, summary.Reversed);
        Assert.Equal(-200000, summary.ByMethod.Single(pair => pair.Key == "Espèces").Value);
        Assert.Equal(1000000, summary.ByMethod.Single(pair => pair.Key == "Virement").Value);

        var week = editor.Journal(new DateTime(2026, 11, 30), new DateTime(2026, 12, 6));
        Assert.Equal(7, week.Count);
        Assert.Equal("2026-12-01", week[week.Count - 1].OccurredOn);

        // The programme price (10 000 + 24 000 DA) is owed; the hand-made "training_package" charge is not counted again.
        var totals = editor.Statement(enrolmentId);
        Assert.Equal(3400000, totals.ProgrammeMinor);
        Assert.Equal(0, totals.ExtraMinor);
        Assert.Equal(3400000 - 300000, totals.DueMinor);
        Assert.Equal(1000000 - 200000 + 50000, totals.PaidMinor);
        Assert.Equal(3400000 - 300000 - 850000, totals.BalanceMinor);

        var balance = Assert.Single(editor.OpenBalances());
        Assert.Equal(totals.BalanceMinor, balance.BalanceMinor);
        Assert.Equal("2026-12-03", balance.OwedSince);
        Assert.StartsWith("EN-", balance.EnrolmentCode);
    }

    private static LedgerEditor Editor(out Guid userId, out string enrolmentId, out string database)
    {
        var paths = DataPaths.FromRoot(Path.Combine(Path.GetTempPath(), "autoecole-m9-" + Guid.NewGuid().ToString("N")));
        paths.EnsureDirectories();
        new SqliteMigrator(paths.DatabaseFile).MigrateUp();
        var accounts = new SqliteSchoolStore(paths.DatabaseFile);
        var request = new FirstRunRequest
        {
            Language = "fr",
            SchoolName = "École El Amel",
            AddressLine = "12 rue des Frères",
            Wilaya = "Oran",
            Commune = "Oran",
            Phone = "041000000",
            Username = "amina",
            DisplayName = "Amina Bensalem",
            Password = "route-1842",
            ConfirmPassword = "route-1842",
            BackupFolder = Path.Combine(Path.GetTempPath(), "autoecole-backup-" + Guid.NewGuid().ToString("N"))
        };
        accounts.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
        userId = new SignInService(accounts).SignIn(request.Username, request.Password)!.UserId;
        var candidates = new SqliteCandidateStore(paths.DatabaseFile);
        var candidateId = candidates.Register(new CandidateDraft
        {
            FamilyName = "Benali",
            GivenName = "Amine",
            ArabicFamilyName = "بن علي",
            ArabicGivenName = "أمين",
            BirthDate = "02/01/2000",
            Phone = "0555000000",
            AddressLine = "Rue 1",
            Commune = "Oran",
            CategoryId = ReferenceIds.CategoryB.ToString()
        }, userId, "2026-12-03T09:00:00");
        enrolmentId = candidates.Load(candidateId).Enrolments[0].Id;
        database = paths.DatabaseFile;
        return new LedgerEditor(new SqliteLedgerStore(database));
    }

    private static LedgerSaveResult Post(LedgerEditor editor, string enrolmentId, string kind, string chargeCode, long amount, string methodId, Guid userId)
    {
        var saved = editor.Post(new LedgerDraft
        {
            EnrolmentId = enrolmentId,
            Kind = kind,
            ChargeCode = chargeCode,
            AmountMinor = amount,
            OccurredOn = "03/12/2026",
            PaymentMethodId = methodId
        }, userId, "2026-12-03T12:00:00");
        Assert.Empty(saved.Errors);
        return saved;
    }
}
