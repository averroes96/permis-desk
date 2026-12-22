using System;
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

        /// <summary>On the first line, when the price was agreed with the candidate: the programme's own price, for the note.</summary>
        public long StandardMinor { get; set; }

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
        /// <summary>The kind of the statement's first line: the programme's price, owed from the enrolment.</summary>
        public const string ProgrammeLine = "programme";

        /// <param name="programmeMinor">The course price (theory and practical), owed from <paramref name="registeredOn"/>.</param>
        /// <param name="standardMinor">The programme's own price when a different one was agreed with the candidate, else 0.</param>
        public static void Fill(StatementForm form, IEnumerable<LedgerRow> rows, string language, long programmeMinor = 0, string registeredOn = "", long standardMinor = 0)
        {
            long balance = 0;
            if (programmeMinor > 0)
            {
                balance = programmeMinor;
                form.Lines.Add(new StatementLine
                {
                    Date = FleetRules.ToDisplayDate(registeredOn),
                    Kind = ProgrammeLine,
                    StandardMinor = standardMinor,
                    DebitMinor = programmeMinor,
                    BalanceMinor = balance
                });
            }

            // Charges for the programme's own parts (and their reversals) are already in its price.
            var ordered = rows.Where(row => !ChargeCodes.IsProgrammePart(row.Kind == LedgerKinds.Reversal ? row.ReversesChargeCode : row.ChargeCode)).ToList();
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
            form.ChargedMinor = programmeMinor + standing.Where(row => row.Kind == LedgerKinds.Charge).Sum(row => row.AmountMinor);
            form.DiscountMinor = standing.Where(row => row.Kind == LedgerKinds.Discount).Sum(row => row.AmountMinor);
            form.PaidMinor = standing.Where(row => row.Kind == LedgerKinds.Payment).Sum(row => row.AmountMinor)
                - standing.Where(row => row.Kind == LedgerKinds.Refund).Sum(row => row.AmountMinor);
        }
    }
}

namespace AutoEcole.Application
{
    public sealed class ProgressDocument
    {
        public string LabelFr { get; set; } = "";

        public string LabelAr { get; set; } = "";

        public bool Mandatory { get; set; }

        /// <summary>missing, submitted, under_review, validated, rejected, expired.</summary>
        public string Status { get; set; } = "";
    }

    public sealed class ProgressLesson
    {
        public string Date { get; set; } = "";

        public string LessonType { get; set; } = "";

        public string Status { get; set; } = "";

        /// <summary>Minutes that count towards the hours (0 for a cancelled or missed lesson).</summary>
        public int CountedMinutes { get; set; }

        public string Instructor { get; set; } = "";

        public string Comments { get; set; } = "";
    }

    /// <summary>The candidate's progress sheet: where they are on the path to the licence and what is still missing.</summary>
    public sealed class ProgressForm
    {
        public const int LessonRows = 8;

        public string Language { get; set; } = "fr";

        public SchoolHeading School { get; set; } = new SchoolHeading();

        /// <summary>Photo path relative to the data folder; the shell makes it absolute before printing.</summary>
        public string PhotoPath { get; set; } = "";

        public string Name { get; set; } = "";

        public string ArabicName { get; set; } = "";

        public string BirthDate { get; set; } = "";

        public string BirthPlace { get; set; } = "";

        public string CandidateCode { get; set; } = "";

        public string EnrolmentCode { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        /// <summary>dd/MM/yyyy the sheet is drawn up to.</summary>
        public string AsOf { get; set; } = "";

        public string PrintedAt { get; set; } = "";

        public CandidateJourney Journey { get; set; } = new CandidateJourney();

        public string DelegationFileNumber { get; set; } = "";

        public int TheoryMinutes { get; set; }

        public int TheoryRequired { get; set; }

        public int PracticalMinutes { get; set; }

        public int PracticalRequired { get; set; }

        /// <summary>Lessons still planned from today on.</summary>
        public int PlannedLessons { get; set; }

        public List<ProgressDocument> Documents { get; set; } = new List<ProgressDocument>();

        /// <summary>Mandatory documents not validated yet: they keep the candidate off the next exam list.</summary>
        public List<ProgressDocument> Blocking => Documents.Where(document => document.Mandatory && document.Status != DocumentStatuses.Validated).ToList();

        /// <summary>The most recent lessons, newest first (at most <see cref="LessonRows"/>).</summary>
        public List<ProgressLesson> Lessons { get; set; } = new List<ProgressLesson>();

        /// <summary>The instructor who gave the most practical lessons, for the signature.</summary>
        public string Instructor { get; set; } = "";
    }

    public static class ProgressRules
    {
        public static void Fill(ProgressForm form, CandidateFile file, EnrolmentRecord enrolment, TrainingProgress progress,
            IReadOnlyList<LessonRecord> lessons, IReadOnlyList<ExamRecord> attempts, string today)
        {
            form.Name = file.FamilyName + " " + file.GivenName;
            form.ArabicName = (file.ArabicFamilyName + " " + file.ArabicGivenName).Trim();
            form.BirthDate = FleetRules.ToDisplayDate(file.BirthDate);
            form.BirthPlace = file.BirthPlace;
            form.PhotoPath = file.PhotoRelativePath;
            form.CandidateCode = file.PublicCode;
            form.EnrolmentCode = enrolment.PublicCode;
            form.CategoryCode = enrolment.CategoryCode;
            form.DelegationFileNumber = enrolment.DelegationFileNumber;
            form.Journey = CandidateJourneyRules.Build(enrolment, attempts);
            form.TheoryMinutes = progress.TheoryMinutes;
            form.TheoryRequired = progress.TheoryRequired;
            form.PracticalMinutes = progress.PracticalMinutes;
            form.PracticalRequired = progress.PracticalRequired;
            form.PlannedLessons = lessons.Count(lesson => lesson.Status == LessonStatuses.Scheduled && string.CompareOrdinal(Day(lesson.StartsAt), today) >= 0);
            form.Documents = enrolment.Documents
                .OrderByDescending(document => document.Mandatory)
                .Select(document => new ProgressDocument { LabelFr = document.LabelFr, LabelAr = document.LabelAr, Mandatory = document.Mandatory, Status = document.Status })
                .ToList();
            var given = lessons.Where(lesson => string.CompareOrdinal(Day(lesson.StartsAt), today) <= 0 && lesson.Status != LessonStatuses.Scheduled).ToList();
            form.Lessons = given
                .OrderByDescending(lesson => lesson.StartsAt, StringComparer.Ordinal)
                .Take(ProgressForm.LessonRows)
                .Select(lesson => new ProgressLesson
                {
                    Date = FleetRules.ToDisplayDate(Day(lesson.StartsAt)),
                    LessonType = lesson.LessonType,
                    Status = lesson.Status,
                    CountedMinutes = lesson.CountsTowardHours ? lesson.DurationMinutes : 0,
                    Instructor = Initial(lesson.InstructorGivenName, lesson.InstructorFamilyName),
                    Comments = lesson.Comments
                })
                .ToList();
            form.Instructor = given
                .Where(lesson => lesson.LessonType == LessonTypes.Practical && lesson.Status == LessonStatuses.Completed)
                .GroupBy(lesson => Initial(lesson.InstructorGivenName, lesson.InstructorFamilyName))
                .OrderByDescending(group => group.Count())
                .Select(group => group.Key)
                .FirstOrDefault() ?? "";
        }

        private static string Initial(string given, string family)
        {
            return string.IsNullOrEmpty(given) ? family : given.Substring(0, 1) + ". " + family;
        }

        private static string Day(string value)
        {
            var text = value ?? "";
            return text.Length >= 10 ? text.Substring(0, 10) : text;
        }
    }
}
