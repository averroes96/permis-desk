using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutoEcole.Application
{
    public static class DocumentKinds
    {
        public const string Receipt = "receipt";
        public const string Statement = "statement";
        public const string Registration = "registration";
        public const string Information = "information";
        public const string Progress = "progress";
        public const string Attendance = "attendance";
        public const string InstructorSchedule = "instructorSchedule";
        public const string VehicleSchedule = "vehicleSchedule";
        public const string ExamPreparation = "examPreparation";

        /// <summary>The Caisse's journal of a period: every line, with the money taken in by method.</summary>
        public const string CashJournal = "cashJournal";

        public static readonly string[] CaptionKeys =
        {
            "doc.internal", "doc.receipt", "doc.statement", "doc.registration", "doc.information", "doc.progress",
            "doc.attendance", "doc.instructorSchedule", "doc.vehicleSchedule", "doc.examPreparation",
            "doc.number", "doc.candidate", "doc.arabicName", "doc.enrolment", "doc.amount", "doc.balance",
            "doc.date", "doc.method", "doc.phone", "doc.address", "doc.birth", "doc.commune", "doc.document",
            "doc.status", "doc.theory", "doc.practical", "doc.required", "doc.completed", "doc.time", "doc.type",
            "doc.instructor", "doc.vehicle", "doc.exam", "doc.centre", "doc.attempt", "doc.reference", "doc.kind",
            "doc.cashJournal", "doc.period", "doc.taken"
        };
    }

    public sealed class DashboardCounts
    {
        public int TotalCandidates { get; set; }

        public int ActiveCandidates { get; set; }

        public int IncompleteDocuments { get; set; }

        public int TodaysLessons { get; set; }

        public int UpcomingExams { get; set; }

        public int TrainingComplete { get; set; }

        public long MonthPaymentsMinor { get; set; }

        public long OutstandingMinor { get; set; }

        public int VehicleReminders { get; set; }

        public int Reminders => VehicleReminders + IncompleteDocuments;
    }

    public sealed class SchoolHeading
    {
        public string Name { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Wilaya { get; set; } = "";

        public string Commune { get; set; } = "";

        public string Phone { get; set; } = "";

        public string LogoPath { get; set; } = "";

        /// <summary>The ministry approval number; printed under the school name when set.</summary>
        public string ApprovalNumber { get; set; } = "";
    }

    public sealed class PrintField
    {
        public string CaptionKey { get; set; } = "";

        /// <summary>A caption that is data, not a text key (a payment method's name); used instead of the key when set.</summary>
        public string Caption { get; set; } = "";

        public string Value { get; set; } = "";
    }

    public sealed class PrintableDocument
    {
        public string Kind { get; set; } = "";

        public string TitleKey { get; set; } = "";

        public string Number { get; set; } = "";

        public string Language { get; set; } = "fr";

        public bool RightToLeft { get; set; }

        public string RelativePath { get; set; } = "";

        public SchoolHeading School { get; set; } = new SchoolHeading();

        public List<PrintField> Fields { get; set; } = new List<PrintField>();

        public List<string> ColumnKeys { get; set; } = new List<string>();

        public List<string[]> Rows { get; set; } = new List<string[]>();

        /// <summary>Signature boxes printed under the content, by caption key (the school's, the candidate's…).</summary>
        public List<string> SignatureKeys { get; set; } = new List<string>();

        /// <summary>dd/MM/yyyy HH:mm, shown in the header and the footer.</summary>
        public string PrintedAt { get; set; } = "";

        public long? AmountMinor { get; set; }

        public long? BalanceMinor { get; set; }

        /// <summary>Set for a receipt: the PDF uses its own layout (two copies, amount in words).</summary>
        public ReceiptForm? Receipt { get; set; }

        /// <summary>Set for an account statement: the PDF uses its own layout (running balance).</summary>
        public StatementForm? Statement { get; set; }

        /// <summary>Set for a progress sheet: the PDF uses its own layout (phases, hours, documents, lessons).</summary>
        public ProgressForm? Progress { get; set; }
    }

    public sealed class ReceiptFacts
    {
        public string TransactionId { get; set; } = "";

        public string Kind { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public long AmountMinor { get; set; }

        public string CurrencyCode { get; set; } = "";

        public string OccurredOn { get; set; } = "";

        public string MethodLabelFr { get; set; } = "";

        public string MethodLabelAr { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string EnrolmentCode { get; set; } = "";

        public string EnrolmentId { get; set; } = "";

        public long BalanceMinor { get; set; }

        public string CandidateCode { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string Notes { get; set; } = "";

        /// <summary>Display name of whoever issued the receipt first.</summary>
        public string IssuedBy { get; set; } = "";

        /// <summary>Net amount billed (charges less discounts) up to and including this entry.</summary>
        public long DueMinor { get; set; }

        /// <summary>Paid (payments less refunds) before this entry.</summary>
        public long PaidBeforeMinor { get; set; }

        /// <summary>What was still owed right after this entry.</summary>
        public long BalanceAfterMinor { get; set; }

        public string ExistingNumber { get; set; } = "";

        public string ExistingLanguage { get; set; } = "";

        public string ExistingPath { get; set; } = "";
    }

    public sealed class ExamPrepRow
    {
        public string ExamOn { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ExamType { get; set; } = "";

        public string CentreName { get; set; } = "";

        public int AttemptNumber { get; set; }
    }

    public interface IDashboardStore
    {
        DashboardCounts Counts(string today);
    }

    public interface IPrintStore
    {
        SchoolHeading School();

        ReceiptFacts Receipt(string transactionId);

        string AllocateReceipt(string transactionId, string language, Guid userId, string issuedAt);

        IReadOnlyList<LedgerRow> Entries(string enrolmentId);

        LedgerStatement Statement(string enrolmentId);

        CandidateFile CandidateByEnrolment(string enrolmentId);

        TrainingProgress Progress(string enrolmentId);

        /// <summary>Every lesson of one enrolment, oldest first.</summary>
        IReadOnlyList<LessonRecord> Lessons(string enrolmentId);

        /// <summary>Every exam of one enrolment.</summary>
        IReadOnlyList<ExamRecord> Attempts(string enrolmentId);

        IReadOnlyList<LessonRecord> LessonsOn(string day);

        IReadOnlyList<ExamPrepRow> UpcomingExams(string today);

        IReadOnlyList<LedgerRow> ReceiptChoices(string enrolmentId);
    }

    public sealed class OfficeEditor
    {
        private readonly IDashboardStore _dashboard;
        private readonly IPrintStore _print;

        public OfficeEditor(IDashboardStore dashboard, IPrintStore print)
        {
            _dashboard = dashboard;
            _print = print;
        }

        public DashboardCounts Dashboard(string today)
        {
            return _dashboard.Counts(today);
        }

        /// <summary>The school's name and address as printed on documents.</summary>
        public SchoolHeading School()
        {
            return _print.School();
        }

        public PrintableDocument IssueReceipt(string transactionId, string language, Guid userId, string issuedAt)
        {
            var facts = _print.Receipt(transactionId);
            if (facts.Kind != LedgerKinds.Payment && facts.Kind != LedgerKinds.Refund)
            {
                throw new InvalidOperationException("doc.notReceipt");
            }

            // The number is given once; each print is in the language asked for. The first print's file keeps the plain
            // name, a print in the other language sits beside it ("REC-12-ar.pdf").
            var number = facts.ExistingNumber;
            var usedLanguage = language == "ar" ? "ar" : "fr";
            var path = facts.ExistingPath;
            if (string.IsNullOrEmpty(number))
            {
                number = _print.AllocateReceipt(transactionId, usedLanguage, userId, issuedAt);
                path = "Documents/Receipts/" + number + ".pdf";
                facts = _print.Receipt(transactionId);
            }
            else if (!string.IsNullOrEmpty(facts.ExistingLanguage) && facts.ExistingLanguage != usedLanguage)
            {
                path = "Documents/Receipts/" + number + "-" + usedLanguage + ".pdf";
            }

            var document = ComposeReceipt(facts, usedLanguage);
            document.Number = number;
            document.RelativePath = path;
            if (document.Receipt != null)
            {
                document.Receipt.Number = number;
            }

            return document;
        }

        /// <summary>
        /// A receipt as it will print, for the preview: nothing is numbered. A payment that has a receipt shows its number
        /// and keeps the language it was first issued in; one that has none shows no number yet.
        /// </summary>
        public PrintableDocument PreviewReceipt(string transactionId, string language)
        {
            var facts = _print.Receipt(transactionId);
            if (facts.Kind != LedgerKinds.Payment && facts.Kind != LedgerKinds.Refund)
            {
                throw new InvalidOperationException("doc.notReceipt");
            }

            var document = ComposeReceipt(facts, language == "ar" ? "ar" : "fr");
            document.Number = facts.ExistingNumber;
            if (document.Receipt != null)
            {
                document.Receipt.Number = facts.ExistingNumber;
            }

            return document;
        }

        /// <summary>
        /// The Caisse's journal of from..to: one row per line, then the money taken in, in total and by method.
        /// Lines that only change what is owed (charges, discounts) are listed without counting in the cash.
        /// </summary>
        public PrintableDocument CashJournal(IReadOnlyList<LedgerRow> rows, DateTime from, DateTime to, string language)
        {
            var document = Shell(DocumentKinds.CashJournal, "doc.cashJournal", language);
            var arabic = document.Language == "ar";
            var text = TextCatalog.Load(document.Language);
            var period = from.Date == to.Date
                ? from.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : from.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " – " + to.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            document.Fields.Add(new PrintField { CaptionKey = "doc.period", Value = period });
            var summary = LedgerRules.Summarize(rows, arabic);
            document.Fields.Add(new PrintField { CaptionKey = "doc.taken", Value = LedgerRules.FormatDinars(summary.TakenMinor) + " DA" });
            foreach (var method in summary.ByMethod)
            {
                document.Fields.Add(new PrintField { CaptionKey = "doc.method", Caption = method.Key, Value = LedgerRules.FormatDinars(method.Value) + " DA" });
            }

            document.ColumnKeys.AddRange(new[] { "doc.reference", "doc.date", "doc.candidate", "doc.kind", "doc.method", "doc.amount" });
            foreach (var row in rows.OrderBy(item => item.OccurredOn, StringComparer.Ordinal).ThenBy(item => item.CreatedAt, StringComparer.Ordinal))
            {
                var name = arabic && row.ArabicFamilyName.Length > 0
                    ? row.ArabicFamilyName + " " + row.ArabicGivenName
                    : row.FamilyName + " " + row.GivenName;
                var kind = text.Get("ledger.kind." + row.Kind);
                if (row.Kind == LedgerKinds.Charge && ChargeCodes.Known(row.ChargeCode))
                {
                    kind += " – " + text.Get("ledger.charge." + row.ChargeCode);
                }
                else if (row.Kind == LedgerKinds.Reversal && row.ReversesCode.Length > 0)
                {
                    kind += " – " + row.ReversesCode;
                }

                if (row.Reversed)
                {
                    kind += " – " + text.Get("ledger.reversed");
                }

                var cash = LedgerRules.CashIn(row);
                var amount = cash.HasValue
                    ? (cash.Value > 0 ? "+" : "") + LedgerRules.FormatDinars(cash.Value)
                    : "(" + LedgerRules.FormatDinars(row.AmountMinor) + ")";
                document.Rows.Add(new[]
                {
                    row.PublicCode,
                    FleetRules.ToDisplayDate(row.OccurredOn),
                    (name + " – " + row.EnrolmentCode).Trim(' ', '–'),
                    kind,
                    cash.HasValue ? LedgerRules.MethodOf(row, arabic) : "",
                    amount
                });
            }

            return document;
        }

        /// <param name="editedBy">Who prints it, shown under the school signature.</param>
        /// <param name="printedAt">dd/MM/yyyy HH:mm, shown in the header and footer.</param>
        public PrintableDocument Statement(string enrolmentId, string language, string editedBy = "", string printedAt = "")
        {
            var rows = _print.Entries(enrolmentId);
            var balance = _print.Statement(enrolmentId).BalanceMinor;
            var document = Shell(DocumentKinds.Statement, "doc.statement", language);
            if (rows.Count > 0)
            {
                var facts = CandidateHeading(rows[0].EnrolmentId);
                document.Fields.Add(facts);
            }

            document.ColumnKeys.AddRange(new[] { "doc.reference", "doc.date", "doc.kind", "doc.amount" });
            foreach (var row in rows)
            {
                document.Rows.Add(new[] { row.PublicCode, FleetRules.ToDisplayDate(row.OccurredOn), row.Kind, LedgerRules.FormatDinars(row.AmountMinor) });
            }

            document.BalanceMinor = balance;
            var file = _print.CandidateByEnrolment(enrolmentId);
            var enrolment = Find(file, enrolmentId);
            var form = new StatementForm
            {
                Language = document.Language,
                School = document.School,
                Name = file.FamilyName + " " + file.GivenName,
                ArabicName = (file.ArabicFamilyName + " " + file.ArabicGivenName).Trim(),
                CandidateCode = file.PublicCode,
                EnrolmentCode = enrolment.PublicCode,
                CategoryCode = enrolment.CategoryCode,
                RegisteredOn = FleetRules.ToDisplayDate(enrolment.RegisteredOn),
                PrintedAt = printedAt,
                EditedBy = editedBy
            };
            var standing = _print.Statement(enrolmentId);
            StatementRules.Fill(form, rows, document.Language, standing.ProgrammeMinor, enrolment.RegisteredOn, standing.IsCustom ? standing.StandardMinor : 0);
            document.Statement = form;
            return document;
        }

        public PrintableDocument Registration(string enrolmentId, string language)
        {
            return PersonSheet(enrolmentId, language, DocumentKinds.Registration, "doc.registration", false);
        }

        public PrintableDocument Information(string enrolmentId, string language)
        {
            return PersonSheet(enrolmentId, language, DocumentKinds.Information, "doc.information", true);
        }

        /// <param name="today">yyyy-MM-dd the sheet is drawn up to.</param>
        /// <param name="printedAt">dd/MM/yyyy HH:mm, shown in the footer.</param>
        public PrintableDocument Progress(string enrolmentId, string language, string today = "", string printedAt = "")
        {
            var file = _print.CandidateByEnrolment(enrolmentId);
            var enrolment = Find(file, enrolmentId);
            var progress = _print.Progress(enrolmentId);
            var document = Shell(DocumentKinds.Progress, "doc.progress", language);
            document.Fields.Add(Person(file, enrolment.PublicCode));
            document.Fields.Add(new PrintField { CaptionKey = "doc.theory", Value = progress.TheoryMinutes + " / " + progress.TheoryRequired });
            document.Fields.Add(new PrintField { CaptionKey = "doc.practical", Value = progress.PracticalMinutes + " / " + progress.PracticalRequired });
            var day = today.Length > 0 ? today : DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var form = new ProgressForm
            {
                Language = document.Language,
                School = document.School,
                AsOf = FleetRules.ToDisplayDate(day),
                PrintedAt = printedAt
            };
            ProgressRules.Fill(form, file, enrolment, progress, _print.Lessons(enrolmentId), _print.Attempts(enrolmentId), day);
            document.Progress = form;
            return document;
        }

        public PrintableDocument Attendance(string day, string language)
        {
            return LessonSheet(day, language, DocumentKinds.Attendance, "doc.attendance", true);
        }

        public PrintableDocument InstructorSchedule(string day, string language)
        {
            return LessonSheet(day, language, DocumentKinds.InstructorSchedule, "doc.instructorSchedule", false);
        }

        public PrintableDocument VehicleSchedule(string day, string language)
        {
            return LessonSheet(day, language, DocumentKinds.VehicleSchedule, "doc.vehicleSchedule", false);
        }

        public PrintableDocument ExamPreparation(string today, string language)
        {
            var document = Shell(DocumentKinds.ExamPreparation, "doc.examPreparation", language);
            var text = TextCatalog.Load(document.Language);
            var arabic = document.Language == "ar";
            var exams = _print.UpcomingExams(today);
            document.Fields.Add(new PrintField { CaptionKey = "doc.asOf", Value = FleetRules.ToDisplayDate(today) });
            document.Fields.Add(new PrintField { CaptionKey = "doc.candidates", Value = exams.Count.ToString(CultureInfo.InvariantCulture) });
            document.ColumnKeys.AddRange(new[] { "doc.date", "doc.candidate", "doc.exam", "doc.centre", "doc.attempt" });
            foreach (var exam in exams)
            {
                document.Rows.Add(new[]
                {
                    FleetRules.ToDisplayDate(exam.ExamOn),
                    PersonName(exam.FamilyName, exam.GivenName, exam.ArabicFamilyName, exam.ArabicGivenName, arabic),
                    Translate(text, "exam.type." + exam.ExamType, exam.ExamType),
                    exam.CentreName,
                    exam.AttemptNumber.ToString(CultureInfo.InvariantCulture)
                });
            }

            return document;
        }

        private PrintableDocument ComposeReceipt(ReceiptFacts facts, string language)
        {
            var document = Shell(DocumentKinds.Receipt, "doc.receipt", language);
            document.Fields.Add(new PrintField { CaptionKey = "doc.candidate", Value = facts.GivenName + " " + facts.FamilyName });
            document.Fields.Add(new PrintField { CaptionKey = "doc.arabicName", Value = (facts.ArabicGivenName + " " + facts.ArabicFamilyName).Trim() });
            document.Fields.Add(new PrintField { CaptionKey = "doc.enrolment", Value = facts.EnrolmentCode });
            document.Fields.Add(new PrintField { CaptionKey = "doc.reference", Value = facts.PublicCode });
            document.Fields.Add(new PrintField { CaptionKey = "doc.date", Value = FleetRules.ToDisplayDate(facts.OccurredOn) });
            document.Fields.Add(new PrintField { CaptionKey = "doc.method", Value = language == "ar" ? facts.MethodLabelAr : facts.MethodLabelFr });
            document.AmountMinor = facts.AmountMinor;
            document.BalanceMinor = facts.BalanceMinor;
            document.Receipt = new ReceiptForm
            {
                Language = document.Language,
                IsRefund = facts.Kind == LedgerKinds.Refund,
                School = document.School,
                Date = FleetRules.ToDisplayDate(facts.OccurredOn),
                Name = facts.FamilyName + " " + facts.GivenName,
                ArabicName = (facts.ArabicFamilyName + " " + facts.ArabicGivenName).Trim(),
                CandidateCode = facts.CandidateCode,
                EnrolmentCode = facts.EnrolmentCode,
                CategoryCode = facts.CategoryCode,
                AmountMinor = facts.AmountMinor,
                AmountWords = AmountWords.For(facts.AmountMinor, document.Language),
                Method = document.Language == "ar" ? facts.MethodLabelAr : facts.MethodLabelFr,
                Notes = facts.Notes,
                DueMinor = facts.DueMinor,
                PaidBeforeMinor = facts.PaidBeforeMinor,
                BalanceAfterMinor = facts.BalanceAfterMinor,
                IssuedBy = facts.IssuedBy
            };
            return document;
        }

        private PrintableDocument PersonSheet(string enrolmentId, string language, string kind, string titleKey, bool includeDocuments)
        {
            var file = _print.CandidateByEnrolment(enrolmentId);
            var enrolment = Find(file, enrolmentId);
            var document = Shell(kind, titleKey, language);
            var text = TextCatalog.Load(document.Language);
            var arabic = document.Language == "ar";
            var latin = (file.FamilyName + " " + file.GivenName).Trim();
            var arabicName = (file.ArabicFamilyName + " " + file.ArabicGivenName).Trim();
            document.Fields.Add(new PrintField { CaptionKey = "doc.candidate", Value = arabic && arabicName.Length > 0 ? arabicName : latin });
            document.Fields.Add(new PrintField { CaptionKey = arabic ? "doc.latinName" : "doc.arabicName", Value = arabic ? latin : arabicName });
            document.Fields.Add(new PrintField { CaptionKey = "doc.enrolment", Value = file.PublicCode + " – " + enrolment.PublicCode });
            document.Fields.Add(new PrintField { CaptionKey = "doc.category", Value = enrolment.CategoryCode });
            document.Fields.Add(new PrintField { CaptionKey = "doc.birth", Value = string.Join(" – ", new[] { FleetRules.ToDisplayDate(file.BirthDate), file.BirthPlace }.Where(part => !string.IsNullOrWhiteSpace(part))) });
            document.Fields.Add(new PrintField { CaptionKey = "doc.phone", Value = file.Phone });
            document.Fields.Add(new PrintField { CaptionKey = "doc.address", Value = string.Join(", ", new[] { file.AddressLine, file.Commune }.Where(part => !string.IsNullOrWhiteSpace(part))) });
            document.Fields.Add(new PrintField { CaptionKey = "doc.registered", Value = FleetRules.ToDisplayDate(enrolment.RegisteredOn) });
            if (includeDocuments)
            {
                document.ColumnKeys.AddRange(new[] { "doc.document", "doc.status" });
                foreach (var item in enrolment.Documents)
                {
                    var label = arabic ? item.LabelAr : item.LabelFr;
                    document.Rows.Add(new[] { label + (item.Mandatory ? " *" : ""), Translate(text, "dossier.status." + item.Status, item.Status) });
                }
            }
            else
            {
                document.SignatureKeys.Add("doc.signCandidate");
                document.SignatureKeys.Add("pdf.signSchool");
            }

            return document;
        }

        private PrintableDocument LessonSheet(string day, string language, string kind, string titleKey, bool attendance)
        {
            var document = Shell(kind, titleKey, language);
            var text = TextCatalog.Load(document.Language);
            var arabic = document.Language == "ar";
            document.Fields.Add(new PrintField { CaptionKey = "doc.date", Value = FleetRules.ToDisplayDate(day) });
            var lessons = _print.LessonsOn(day).Where(lesson => lesson.Status != LessonStatuses.Cancelled).ToList();
            document.Fields.Add(new PrintField { CaptionKey = "doc.lessons", Value = lessons.Count.ToString(CultureInfo.InvariantCulture) });
            document.ColumnKeys.AddRange(new[] { "doc.time", "doc.candidate", "doc.instructor", "doc.vehicle", "doc.type" });
            if (attendance)
            {
                document.ColumnKeys.Add("doc.signature");
            }

            // Grouped by instructor or by vehicle for the schedules; by hour for the attendance sheet.
            var ordered = kind == DocumentKinds.InstructorSchedule
                ? lessons.OrderBy(lesson => lesson.InstructorFamilyName).ThenBy(lesson => lesson.StartsAt, StringComparer.Ordinal)
                : kind == DocumentKinds.VehicleSchedule
                    ? lessons.OrderBy(lesson => lesson.RegistrationNumber).ThenBy(lesson => lesson.StartsAt, StringComparer.Ordinal)
                    : lessons.OrderBy(lesson => lesson.StartsAt, StringComparer.Ordinal);
            foreach (var lesson in ordered)
            {
                var values = new List<string>
                {
                    LessonRules.Clock(lesson.StartsAt) + "–" + LessonRules.Clock(lesson.EndsAt),
                    PersonName(lesson.FamilyName, lesson.GivenName, lesson.ArabicFamilyName, lesson.ArabicGivenName, arabic),
                    (lesson.InstructorFamilyName + " " + lesson.InstructorGivenName).Trim(),
                    lesson.RegistrationNumber.Length > 0 ? lesson.RegistrationNumber : "—",
                    Translate(text, "lesson.type." + lesson.LessonType, lesson.LessonType)
                };
                if (attendance)
                {
                    values.Add("");
                }

                document.Rows.Add(values.ToArray());
            }

            return document;
        }

        /// <summary>The Arabic name on an Arabic document when the candidate has one, else the Latin one.</summary>
        private static string PersonName(string family, string given, string arabicFamily, string arabicGiven, bool arabic)
        {
            return arabic && !string.IsNullOrWhiteSpace(arabicFamily)
                ? (arabicFamily + " " + arabicGiven).Trim()
                : (family + " " + given).Trim();
        }

        /// <summary>A code (a status, a type) in the document's language; the code itself when there is no text for it.</summary>
        private static string Translate(TextCatalog text, string key, string fallback)
        {
            try
            {
                return text.Get(key);
            }
            catch (InvalidOperationException)
            {
                return fallback;
            }
        }

        private PrintField CandidateHeading(string enrolmentId)
        {
            var file = _print.CandidateByEnrolment(enrolmentId);
            return Person(file, Find(file, enrolmentId).PublicCode);
        }

        private static PrintField Person(CandidateFile file, string enrolmentCode)
        {
            return new PrintField { CaptionKey = "doc.candidate", Value = file.GivenName + " " + file.FamilyName + " – " + enrolmentCode };
        }

        private static EnrolmentRecord Find(CandidateFile file, string enrolmentId)
        {
            foreach (var enrolment in file.Enrolments)
            {
                if (enrolment.Id == enrolmentId)
                {
                    return enrolment;
                }
            }

            throw new InvalidOperationException("doc.enrolmentMissing");
        }

        private PrintableDocument Shell(string kind, string titleKey, string language)
        {
            var used = language == "ar" ? "ar" : "fr";
            return new PrintableDocument
            {
                Kind = kind,
                TitleKey = titleKey,
                Language = used,
                RightToLeft = used == "ar",
                School = _print.School(),
                PrintedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
            };
        }
    }
}
