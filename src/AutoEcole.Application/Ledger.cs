using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoEcole.Application
{
    public static class LedgerKinds
    {
        public const string Charge = "charge";
        public const string Discount = "discount";
        public const string Payment = "payment";
        public const string Refund = "refund";
        public const string Reversal = "reversal";

        public static bool Postable(string kind)
        {
            return kind == Charge || kind == Discount || kind == Payment || kind == Refund;
        }

        public static string Effect(string kind)
        {
            return kind == Charge || kind == Refund ? "increase_balance" : "decrease_balance";
        }

        public static string Opposite(string effect)
        {
            return effect == "increase_balance" ? "decrease_balance" : "increase_balance";
        }
    }

    public static class ChargeCodes
    {
        public const string TheoryTraining = "theory_training";
        public const string PracticalTraining = "practical_training";

        /// <summary>In the order a charge's type is offered: the programme's two parts first.</summary>
        public static readonly string[] All = { TheoryTraining, PracticalTraining, "extra_lesson", "registration_fee", "training_package", "other" };

        public static bool Known(string code)
        {
            return All.Contains(code);
        }
    }

    public sealed class PaymentMethodOption
    {
        public string Id { get; set; } = "";

        public string Code { get; set; } = "";

        public string LabelFr { get; set; } = "";

        public string LabelAr { get; set; } = "";
    }

    public sealed class LedgerDraft
    {
        public string EnrolmentId { get; set; } = "";

        public string Kind { get; set; } = LedgerKinds.Charge;

        public string ChargeCode { get; set; } = "";

        public long AmountMinor { get; set; }

        public string OccurredOn { get; set; } = "";

        public string PaymentMethodId { get; set; } = "";

        public string ExternalReference { get; set; } = "";

        public string Notes { get; set; } = "";
    }

    public sealed class LedgerRow
    {
        public string Id { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string EnrolmentId { get; set; } = "";

        public string Kind { get; set; } = "";

        public string ChargeCode { get; set; } = "";

        public long AmountMinor { get; set; }

        public string Effect { get; set; } = "";

        public string CurrencyCode { get; set; } = "";

        public string OccurredOn { get; set; } = "";

        public string PaymentMethodId { get; set; } = "";

        public string MethodLabelFr { get; set; } = "";

        public string MethodLabelAr { get; set; } = "";

        public string ExternalReference { get; set; } = "";

        public string Notes { get; set; } = "";

        public bool Reversed { get; set; }

        /// <summary>Public code of the reversal that cancelled this entry, or empty.</summary>
        public string ReversedByCode { get; set; } = "";

        /// <summary>For a reversal: public code of the entry it cancels.</summary>
        public string ReversesCode { get; set; } = "";

        /// <summary>Receipt number issued for this payment or refund, or empty.</summary>
        public string ReceiptNumber { get; set; } = "";

        // Who the line is for: filled by the school-wide journal (and by Entries, for one enrolment).
        public string CandidateId { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string EnrolmentCode { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        /// <summary>For a reversal: the kind and payment method of the entry it cancels.</summary>
        public string ReversesKind { get; set; } = "";

        public string ReversesMethodLabelFr { get; set; } = "";

        public string ReversesMethodLabelAr { get; set; } = "";

        /// <summary>When the line was recorded (yyyy-MM-ddTHH:mm:ss), to order a day's lines.</summary>
        public string CreatedAt { get; set; } = "";
    }

    /// <summary>The money of a period, as the Caisse shows it.</summary>
    public sealed class CashSummary
    {
        /// <summary>Money taken in: payments, less refunds; a reversed one and its reversal cancel out.</summary>
        public long TakenMinor { get; set; }

        /// <summary>Payments still standing (not reversed).</summary>
        public int Payments { get; set; }

        public int Refunds { get; set; }

        /// <summary>Payments or refunds cancelled by a reversal.</summary>
        public int Reversed { get; set; }

        /// <summary>Money taken in by method label, in the order first seen.</summary>
        public List<KeyValuePair<string, long>> ByMethod { get; set; } = new List<KeyValuePair<string, long>>();
    }

    /// <summary>What an enrolment owes: charges less discounts, what was paid, and the difference.</summary>
    public sealed class AccountTotals
    {
        public long DueMinor { get; set; }

        public long PaidMinor { get; set; }

        public long BalanceMinor { get; set; }
    }

    public sealed class LedgerStatement
    {
        public long BalanceMinor { get; set; }
    }

    public sealed class LedgerSaveResult
    {
        public string Id { get; set; } = "";

        public List<string> Errors { get; set; } = new List<string>();
    }

    public interface ILedgerStore
    {
        IReadOnlyList<EnrolmentOption> OpenEnrolments();

        IReadOnlyList<PaymentMethodOption> Methods();

        IReadOnlyList<LedgerRow> Entries(string enrolmentId);

        LedgerStatement Statement(string enrolmentId);

        string Post(LedgerDraft draft, string occurredOn, Guid userId, string savedAt);

        string Reverse(string transactionId, string occurredOn, string notes, Guid userId, string savedAt);

        /// <summary>Every line of every enrolment dated from..to (yyyy-MM-dd, inclusive), newest first.</summary>
        IReadOnlyList<LedgerRow> Journal(string from, string to);

        /// <summary>Open enrolments that still owe money, with how long.</summary>
        IReadOnlyList<OpenBalance> OpenBalances();

        /// <summary>The prices of the current programme of the enrolment's category.</summary>
        ProgrammePrices Prices(string enrolmentId);
    }

    /// <summary>What the school charges for a programme's two parts, in centimes (0: no price set).</summary>
    public sealed class ProgrammePrices
    {
        public long TheoryMinor { get; set; }

        public long PracticalMinor { get; set; }

        /// <summary>The price to suggest for a charge of this type; 0 when there is none.</summary>
        public long For(string chargeCode)
        {
            return chargeCode == ChargeCodes.TheoryTraining ? TheoryMinor
                : chargeCode == ChargeCodes.PracticalTraining ? PracticalMinor
                : chargeCode == "training_package" ? TheoryMinor + PracticalMinor
                : 0;
        }
    }

    public static class LedgerRules
    {
        /// <summary>
        /// The money a line moves in the cash box: + for a payment, - for a refund, and the opposite for their reversal.
        /// Null for a line that only changes what is owed (charge, discount, their reversal).
        /// </summary>
        public static long? CashIn(LedgerRow row)
        {
            switch (row.Kind)
            {
                case LedgerKinds.Payment:
                    return row.AmountMinor;
                case LedgerKinds.Refund:
                    return -row.AmountMinor;
                case LedgerKinds.Reversal:
                    return row.ReversesKind == LedgerKinds.Payment ? -row.AmountMinor
                        : row.ReversesKind == LedgerKinds.Refund ? row.AmountMinor
                        : (long?)null;
                default:
                    return null;
            }
        }

        /// <summary>The payment method of a cash line; a reversal takes the one of the line it cancels.</summary>
        public static string MethodOf(LedgerRow row, bool arabic)
        {
            if (row.Kind == LedgerKinds.Reversal)
            {
                return arabic ? row.ReversesMethodLabelAr : row.ReversesMethodLabelFr;
            }

            return arabic ? row.MethodLabelAr : row.MethodLabelFr;
        }

        public static CashSummary Summarize(IEnumerable<LedgerRow> rows, bool arabic)
        {
            var summary = new CashSummary();
            var byMethod = new List<KeyValuePair<string, long>>();
            foreach (var row in rows)
            {
                var cash = CashIn(row);
                if (cash == null)
                {
                    continue;
                }

                summary.TakenMinor += cash.Value;
                if (row.Kind == LedgerKinds.Payment && !row.Reversed)
                {
                    summary.Payments++;
                }
                else if (row.Kind == LedgerKinds.Refund && !row.Reversed)
                {
                    summary.Refunds++;
                }
                else if (row.Reversed)
                {
                    summary.Reversed++;
                }

                var method = MethodOf(row, arabic);
                var index = byMethod.FindIndex(pair => pair.Key == method);
                if (index < 0)
                {
                    byMethod.Add(new KeyValuePair<string, long>(method, cash.Value));
                }
                else
                {
                    byMethod[index] = new KeyValuePair<string, long>(method, byMethod[index].Value + cash.Value);
                }
            }

            summary.ByMethod = byMethod;
            return summary;
        }

        /// <summary>Due (charges less discounts), paid (payments less refunds) and balance of one enrolment's lines.</summary>
        public static AccountTotals Totals(IEnumerable<LedgerRow> rows)
        {
            var totals = new AccountTotals();
            foreach (var row in rows)
            {
                var signed = row.Effect == "increase_balance" ? row.AmountMinor : -row.AmountMinor;
                totals.BalanceMinor += signed;
                var cash = CashIn(row);
                if (cash != null)
                {
                    totals.PaidMinor += cash.Value;
                }
            }

            totals.DueMinor = totals.BalanceMinor + totals.PaidMinor;
            return totals;
        }

        public static IReadOnlyList<string> Validate(LedgerDraft draft)
        {
            var errors = new List<string>();
            if (draft.Kind == "salary" || draft.Kind == "instructor_payment" || draft.Kind == "expense" || !LedgerKinds.Postable(draft.Kind))
            {
                errors.Add("ledger.kind");
            }

            if (string.IsNullOrWhiteSpace(draft.EnrolmentId))
            {
                errors.Add("ledger.required");
            }

            if (draft.AmountMinor <= 0)
            {
                errors.Add("ledger.amountInvalid");
            }

            if (string.IsNullOrWhiteSpace(draft.OccurredOn) || !FleetRules.OptionalDate(draft.OccurredOn))
            {
                errors.Add("ledger.date");
            }

            if (draft.Kind == LedgerKinds.Charge && !ChargeCodes.Known(draft.ChargeCode))
            {
                errors.Add("ledger.chargeCode");
            }

            if ((draft.Kind == LedgerKinds.Payment || draft.Kind == LedgerKinds.Refund) && string.IsNullOrWhiteSpace(draft.PaymentMethodId))
            {
                errors.Add("ledger.methodRequired");
            }

            return errors.Distinct().ToList();
        }

        public static long? ParseDinars(string text)
        {
            var value = (text ?? "").Trim().Replace(" ", "").Replace("\u00A0", "");
            if (value.Length == 0 || value.IndexOf('-') >= 0)
            {
                return null;
            }

            var separator = value.Contains(',') ? ',' : value.Contains('.') ? '.' : '\0';
            if (separator == ',' && value.Contains('.') || separator == '.' && value.Contains(','))
            {
                return null;
            }

            var whole = separator == '\0' ? value : value.Substring(0, value.IndexOf(separator));
            var fraction = separator == '\0' ? "" : value.Substring(value.IndexOf(separator) + 1);
            if (whole.Length == 0 || whole.Any(digit => digit < '0' || digit > '9') || fraction.Length > 2 || fraction.Any(digit => digit < '0' || digit > '9'))
            {
                return null;
            }

            if (!long.TryParse(whole, NumberStyles.None, CultureInfo.InvariantCulture, out var dinars))
            {
                return null;
            }

            var cents = fraction.Length == 0 ? 0 : int.Parse(fraction.PadRight(2, '0'), CultureInfo.InvariantCulture);
            var minor = (dinars * 100) + cents;
            return minor > 0 ? minor : (long?)null;
        }

        public static string FormatDinars(long minor)
        {
            var negative = minor < 0;
            var abs = Math.Abs(minor);
            var digits = (abs / 100).ToString(CultureInfo.InvariantCulture);
            var grouped = "";
            for (var index = 0; index < digits.Length; index++)
            {
                if (index > 0 && (digits.Length - index) % 3 == 0)
                {
                    grouped += "\u00A0";
                }

                grouped += digits[index];
            }

            return (negative ? "-" : "") + grouped + "," + (abs % 100).ToString("00", CultureInfo.InvariantCulture);
        }
    }

    public sealed class LedgerEditor
    {
        private readonly ILedgerStore _store;

        public LedgerEditor(ILedgerStore store)
        {
            _store = store;
        }

        public IReadOnlyList<EnrolmentOption> OpenEnrolments()
        {
            return _store.OpenEnrolments();
        }

        public IReadOnlyList<PaymentMethodOption> Methods()
        {
            return _store.Methods();
        }

        public IReadOnlyList<LedgerRow> Entries(string enrolmentId)
        {
            return _store.Entries(enrolmentId);
        }

        public LedgerStatement Statement(string enrolmentId)
        {
            return _store.Statement(enrolmentId);
        }

        /// <summary>The school-wide journal of from..to, both days included, newest first.</summary>
        public IReadOnlyList<LedgerRow> Journal(DateTime from, DateTime to)
        {
            return _store.Journal(from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        public IReadOnlyList<OpenBalance> OpenBalances()
        {
            return _store.OpenBalances();
        }

        public ProgrammePrices Prices(string enrolmentId)
        {
            return string.IsNullOrEmpty(enrolmentId) ? new ProgrammePrices() : _store.Prices(enrolmentId);
        }

        public LedgerSaveResult Post(LedgerDraft draft, Guid userId, string savedAt)
        {
            var result = new LedgerSaveResult();
            result.Errors.AddRange(LedgerRules.Validate(draft));
            if (result.Errors.Count > 0)
            {
                return result;
            }

            try
            {
                result.Id = _store.Post(draft, FleetRules.ToIsoDate(draft.OccurredOn), userId, savedAt);
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("ledger.", StringComparison.Ordinal))
            {
                result.Errors.AddRange(exception.Message.Split('|'));
            }

            return result;
        }

        public LedgerSaveResult Reverse(string transactionId, string occurredOn, string notes, Guid userId, string savedAt)
        {
            var result = new LedgerSaveResult();
            if (string.IsNullOrWhiteSpace(occurredOn) || !FleetRules.OptionalDate(occurredOn))
            {
                result.Errors.Add("ledger.date");
                return result;
            }

            try
            {
                result.Id = _store.Reverse(transactionId, FleetRules.ToIsoDate(occurredOn), notes ?? "", userId, savedAt);
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("ledger.", StringComparison.Ordinal))
            {
                result.Errors.AddRange(exception.Message.Split('|'));
            }

            return result;
        }
    }
}
