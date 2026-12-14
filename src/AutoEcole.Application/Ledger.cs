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
        public static bool Known(string code)
        {
            return code == "registration_fee" || code == "training_package" || code == "extra_lesson" || code == "other";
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
    }

    public static class LedgerRules
    {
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
