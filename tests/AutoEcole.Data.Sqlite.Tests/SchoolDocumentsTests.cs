using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class SchoolDocumentsTests
{
    [Fact]
    public void A_receipt_shows_the_account_as_it_stood_at_that_payment_even_when_reprinted_later()
    {
        var office = Fixture(out var ledger, out var userId, out var enrolmentId, out var cash);
        Post(ledger, userId, enrolmentId, LedgerKinds.Charge, 4500000, "2026-10-12T09:00:00", chargeCode: "training_package");
        Post(ledger, userId, enrolmentId, LedgerKinds.Discount, 500000, "2026-10-12T09:01:00");
        Post(ledger, userId, enrolmentId, LedgerKinds.Payment, 500000, "2026-10-12T09:02:00", cash);
        var second = Post(ledger, userId, enrolmentId, LedgerKinds.Payment, 1000000, "2026-11-20T10:00:00", cash);

        var receipt = office.IssueReceipt(second, "fr", userId, "2026-11-20T10:05:00").Receipt!;
        // Due: the programme's 3 400 000 (the training package charge is in it), less the 500 000 discount.
        Assert.Equal(2900000, receipt.DueMinor);
        Assert.Equal(500000, receipt.PaidBeforeMinor);
        Assert.Equal(1400000, receipt.BalanceAfterMinor);
        Assert.Equal("dix mille dinars algériens", receipt.AmountWords);
        Assert.Equal("Amina Bensalem", receipt.IssuedBy);
        Assert.Equal("B", receipt.CategoryCode);
        Assert.StartsWith("AE-", receipt.CandidateCode);
        Assert.False(string.IsNullOrEmpty(receipt.Number));

        // A later payment and the cancellation of the first one do not change the reprint.
        var third = Post(ledger, userId, enrolmentId, LedgerKinds.Payment, 800000, "2026-12-12T10:00:00", cash);
        var reprint = office.IssueReceipt(second, "ar", userId, "2026-12-14T10:00:00").Receipt!;
        Assert.Equal(receipt.Number, reprint.Number);
        Assert.Equal("ar", reprint.Language);
        Assert.Equal(1400000, reprint.BalanceAfterMinor);
        Assert.Equal(600000, office.IssueReceipt(third, "ar", userId, "2026-12-14T10:01:00").Receipt!.BalanceAfterMinor);
    }

    [Fact]
    public void A_statement_runs_the_balance_and_links_cancelled_entries()
    {
        var office = Fixture(out var ledger, out var userId, out var enrolmentId, out var cash);
        var fee = Post(ledger, userId, enrolmentId, LedgerKinds.Charge, 500000, "2026-10-12T09:00:00", chargeCode: "registration_fee");
        Post(ledger, userId, enrolmentId, LedgerKinds.Charge, 4500000, "2026-10-12T09:01:00", chargeCode: "training_package");
        var payment = Post(ledger, userId, enrolmentId, LedgerKinds.Payment, 500000, "2026-10-12T09:02:00", cash);
        office.IssueReceipt(payment, "fr", userId, "2026-10-12T09:03:00");
        Assert.Empty(ledger.Reverse(fee, "12/10/2026", "saisie en double", userId, "2026-10-12T09:04:00").Errors);

        var form = office.Statement(enrolmentId, "fr", "Amina Bensalem", "14/12/2026 10:32").Statement!;

        // The programme's price first; the training package charge is in it and is not listed.
        Assert.Equal(4, form.Lines.Count);
        Assert.Equal(StatementRules.ProgrammeLine, form.Lines[0].Kind);
        Assert.Equal(new long[] { 3400000, 3900000, 3400000, 2900000 }, form.Lines.Select(line => line.BalanceMinor));
        Assert.True(form.Lines[1].IsReversed);
        Assert.Equal(form.Lines[3].Code, form.Lines[1].ReversedByCode);
        Assert.Equal(form.Lines[1].Code, form.Lines[3].ReversesCode);
        Assert.Equal("saisie en double", form.Lines[3].Notes);
        Assert.StartsWith("REC", form.Lines[2].ReceiptNumber);
        Assert.Equal(3400000, form.ChargedMinor);
        Assert.Equal(500000, form.PaidMinor);
        Assert.Equal(2900000, form.BalanceMinor);
        Assert.Equal(3900000, form.DebitTotalMinor);
        Assert.Equal(1000000, form.CreditTotalMinor);
        Assert.Equal("Amina Bensalem", form.EditedBy);
    }

    [Fact]
    public void A_progress_sheet_reads_the_enrolment_from_the_database()
    {
        var office = Fixture(out _, out _, out var enrolmentId, out _);

        var form = office.Progress(enrolmentId, "ar", "2026-12-14", "14/12/2026 10:32").Progress!;

        Assert.Equal("ar", form.Language);
        Assert.Equal("14/12/2026", form.AsOf);
        Assert.Equal(Phases.Code, form.Journey.Phase);
        Assert.StartsWith("AE-", form.CandidateCode);
        Assert.Equal("B", form.CategoryCode);
        Assert.NotEmpty(form.Documents);
        Assert.Equal(form.Documents.Count(document => document.Mandatory), form.Blocking.Count);
        Assert.Empty(form.Lessons);
    }

    private static OfficeEditor Fixture(out LedgerEditor ledger, out Guid userId, out string enrolmentId, out string cash)
    {
        var database = TestSchool.Create(out userId);
        var candidates = new SqliteCandidateStore(database);
        enrolmentId = ExamStoreTests.Enrol(candidates, userId);
        ledger = new LedgerEditor(new SqliteLedgerStore(database));
        cash = ledger.Methods().Single(method => method.Code == "cash").Id;
        var store = new SqliteOfficeStore(database);
        return new OfficeEditor(store, store);
    }

    private static string Post(LedgerEditor ledger, Guid userId, string enrolmentId, string kind, long amountMinor, string savedAt, string methodId = "", string chargeCode = "")
    {
        var day = savedAt.Substring(8, 2) + "/" + savedAt.Substring(5, 2) + "/" + savedAt.Substring(0, 4);
        var saved = ledger.Post(new LedgerDraft
        {
            EnrolmentId = enrolmentId,
            Kind = kind,
            ChargeCode = chargeCode,
            AmountMinor = amountMinor,
            OccurredOn = day,
            PaymentMethodId = methodId
        }, userId, savedAt);
        Assert.Empty(saved.Errors);
        return saved.Id;
    }
}
