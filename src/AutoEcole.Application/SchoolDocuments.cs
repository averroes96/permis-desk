using System.Collections.Generic;
using System.Linq;

namespace AutoEcole.Application
{
    /// <summary>Everything the payment receipt prints (two copies on one A4: school and candidate).</summary>
    public sealed class ReceiptForm
    {
        /// <summary>"fr" or "ar": the language the receipt was first issued in, kept for reprints.</summary>
        public string Language { get; set; } = "fr";

        public bool IsRefund { get; set; }

        public string Number { get; set; } = "";

        public SchoolHeading School { get; set; } = new SchoolHeading();

        /// <summary>dd/MM/yyyy of the payment.</summary>
        public string Date { get; set; } = "";

        public string Name { get; set; } = "";

        public string ArabicName { get; set; } = "";

        public string CandidateCode { get; set; } = "";

        public string EnrolmentCode { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public long AmountMinor { get; set; }

        /// <summary>The amount in words, in the receipt's language.</summary>
        public string AmountWords { get; set; } = "";

        /// <summary>Payment method in the receipt's language.</summary>
        public string Method { get; set; } = "";

        /// <summary>Notes typed with the payment; empty means the default object (training of the category).</summary>
        public string Notes { get; set; } = "";

        public long DueMinor { get; set; }

        public long PaidBeforeMinor { get; set; }

        public long BalanceAfterMinor { get; set; }

        public string IssuedBy { get; set; } = "";
    }

    public sealed class StatementLine
    {
        public string Date { get; set; } = "";

        public string Code { get; set; } = "";

        public string Kind { get; set; } = "";

        public string ChargeCode { get; set; } = "";

        public string Method { get; set; } = "";

        public string ExternalReference { get; set; } = "";

        public string Notes { get; set; } = "";

        public string ReversedByCode { get; set; } = "";

        public string ReversesCode { get; set; } = "";

        public string ReceiptNumber { get; set; } = "";

        /// <summary>Raises what is owed (charges, refunds, reversals of payments); 0 when the entry is a credit.</summary>
        public long DebitMinor { get; set; }

        /// <summary>Lowers what is owed (payments, discounts, reversals of charges); 0 when the entry is a debit.</summary>
        public long CreditMinor { get; set; }

        /// <summary>What is owed after this line.</summary>
        public long BalanceMinor { get; set; }

        public bool IsReversed => ReversedByCode.Length > 0;
    }

    /// <summary>Account statement of one enrolment: every entry with a running balance.</summary>
    public sealed class StatementForm
    {
        public string Language { get; set; } = "fr";

        public SchoolHeading School { get; set; } = new SchoolHeading();

        public string Name { get; set; } = "";

        public string ArabicName { get; set; } = "";

        public string CandidateCode { get; set; } = "";

        public string EnrolmentCode { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string RegisteredOn { get; set; } = "";

        /// <summary>dd/MM/yyyy HH:mm the statement was printed.</summary>
        public string PrintedAt { get; set; } = "";

        public string EditedBy { get; set; } = "";

        public List<StatementLine> Lines { get; set; } = new List<StatementLine>();

        public long DebitTotalMinor => Lines.Sum(line => line.DebitMinor);

        public long CreditTotalMinor => Lines.Sum(line => line.CreditMinor);

        public long BalanceMinor => DebitTotalMinor - CreditTotalMinor;

        /// <summary>Charges still standing (not cancelled).</summary>
        public long ChargedMinor { get; set; }

        public long DiscountMinor { get; set; }

        /// <summary>Payments less refunds still standing.</summary>
        public long PaidMinor { get; set; }
    }

    public static class StatementRules
    {
        /// <summary>Lines in date order with their running balance, and the standing totals.</summary>
        public static void Fill(StatementForm form, IEnumerable<LedgerRow> rows, string language)
        {
            long balance = 0;
            var ordered = rows.ToList();
            foreach (var row in ordered)
            {
                var debit = row.Effect == "increase_balance";
                balance += debit ? row.AmountMinor : -row.AmountMinor;
                form.Lines.Add(new StatementLine
                {
                    Date = FleetRules.ToDisplayDate(row.OccurredOn),
                    Code = row.PublicCode,
                    Kind = row.Kind,
                    ChargeCode = row.ChargeCode,
                    Method = language == "ar" ? row.MethodLabelAr : row.MethodLabelFr,
                    ExternalReference = row.ExternalReference,
                    Notes = row.Notes,
                    ReversedByCode = row.ReversedByCode,
                    ReversesCode = row.ReversesCode,
                    ReceiptNumber = row.ReceiptNumber,
                    DebitMinor = debit ? row.AmountMinor : 0,
                    CreditMinor = debit ? 0 : row.AmountMinor,
                    BalanceMinor = balance
                });
            }

            var standing = ordered.Where(row => !row.Reversed && row.Kind != LedgerKinds.Reversal).ToList();
            form.ChargedMinor = standing.Where(row => row.Kind == LedgerKinds.Charge).Sum(row => row.AmountMinor);
            form.DiscountMinor = standing.Where(row => row.Kind == LedgerKinds.Discount).Sum(row => row.AmountMinor);
            form.PaidMinor = standing.Where(row => row.Kind == LedgerKinds.Payment).Sum(row => row.AmountMinor)
                - standing.Where(row => row.Kind == LedgerKinds.Refund).Sum(row => row.AmountMinor);
        }
    }
}
