using AutoEcole.Application;
using AutoEcole.Documents;
using Xunit;

namespace AutoEcole.Documents.Tests;

public class SchoolDocumentsPdfTests
{
    private static readonly SchoolHeading School = new SchoolHeading
    {
        Name = "Auto-école El Amel",
        AddressLine = "12, rue de l'Indépendance",
        Commune = "Chlef",
        Wilaya = "Chlef",
        Phone = "027 00 00 00"
    };

    /// <summary>The app's fonts folder: Noto Naskh Arabic next to the bundled Overpass and Noto Kufi Arabic.</summary>
    private static string Fonts()
    {
        var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var folder = Path.Combine(Path.GetTempPath(), "autoecole-test-fonts");
        Directory.CreateDirectory(folder);
        File.Copy(Path.Combine(repository, "spikes", "m0-windows7", "fonts", "NotoNaskhArabic-Regular.ttf"), Path.Combine(folder, "NotoNaskhArabic-Regular.ttf"), true);
        foreach (var file in Directory.GetFiles(Path.Combine(repository, "src", "AutoEcole.Desktop", "fonts"), "*.ttf"))
        {
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), true);
        }

        return Path.Combine(folder, "NotoNaskhArabic-Regular.ttf");
    }

    private static string Output(string name)
    {
        var folder = Environment.GetEnvironmentVariable("AUTOECOLE_PDF_OUT");
        return Path.Combine(string.IsNullOrEmpty(folder) ? Path.GetTempPath() : folder, name + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".pdf");
    }

    private static int Pages(string path)
    {
        var text = System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(path));
        Assert.StartsWith("%PDF", text);
        return System.Text.RegularExpressions.Regex.Matches(text, @"/Type\s*/Page[^s]").Count;
    }

    private static ReceiptForm Receipt(string language)
    {
        return new ReceiptForm
        {
            Language = language,
            Number = "REC-412",
            School = School,
            Date = "14/12/2026",
            Name = "Benali Amine",
            ArabicName = "بن علي أمين",
            CandidateCode = "AE-2026-000123",
            EnrolmentCode = "EN-2026-000098",
            CategoryCode = "B",
            AmountMinor = 1000000,
            AmountWords = AmountWords.For(1000000, language),
            Method = language == "ar" ? "نقدا" : "Espèces",
            DueMinor = 4500000,
            PaidBeforeMinor = 2300000,
            BalanceAfterMinor = 1200000,
            IssuedBy = "Ada M."
        };
    }

    private static StatementForm Statement(string language)
    {
        var form = new StatementForm
        {
            Language = language,
            School = School,
            Name = "Benali Amine",
            ArabicName = "بن علي أمين",
            CandidateCode = "AE-2026-000123",
            EnrolmentCode = "EN-2026-000098",
            CategoryCode = "B",
            RegisteredOn = "12/10/2026",
            PrintedAt = "14/12/2026 10:32",
            EditedBy = "Ada M."
        };
        var rows = new List<LedgerRow>
        {
            new LedgerRow { PublicCode = "TR-298", Kind = LedgerKinds.Charge, ChargeCode = "registration_fee", AmountMinor = 500000, Effect = "increase_balance", OccurredOn = "2026-10-12", Reversed = true, ReversedByCode = "TR-302" },
            new LedgerRow { PublicCode = "TR-299", Kind = LedgerKinds.Charge, ChargeCode = "training_package", AmountMinor = 4500000, Effect = "increase_balance", OccurredOn = "2026-10-12" },
            new LedgerRow { PublicCode = "TR-300", Kind = LedgerKinds.Payment, AmountMinor = 500000, Effect = "decrease_balance", OccurredOn = "2026-10-12", MethodLabelFr = "Espèces", MethodLabelAr = "نقدا", ReceiptNumber = "REC-300" },
            new LedgerRow { PublicCode = "TR-301", Kind = LedgerKinds.Discount, AmountMinor = 500000, Effect = "decrease_balance", OccurredOn = "2026-10-12" },
            new LedgerRow { PublicCode = "TR-302", Kind = LedgerKinds.Reversal, AmountMinor = 500000, Effect = "decrease_balance", OccurredOn = "2026-10-12", ReversesCode = "TR-298", Notes = "saisie en double" },
            new LedgerRow { PublicCode = "TR-377", Kind = LedgerKinds.Payment, AmountMinor = 1000000, Effect = "decrease_balance", OccurredOn = "2026-11-20", MethodLabelFr = "Virement", MethodLabelAr = "تحويل", ReceiptNumber = "REC-377", ExternalReference = "0017745" }
        };
        // The programme price comes first; the hand-made "training_package" charge is already in it and is left out.
        StatementRules.Fill(form, rows, language, 4500000, "2026-10-12");
        return form;
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("ar")]
    public void A_receipt_prints_both_copies_on_one_page(string language)
    {
        var path = Output("recu-" + language);
        SchoolDocumentsPdf.WriteReceipt(Receipt(language), Fonts(), path);
        Assert.Equal(1, Pages(path));
    }

    [Fact]
    public void A_name_with_a_character_no_font_has_still_prints()
    {
        var receipt = Receipt("fr");
        receipt.Name = "Benali Amine 😀";
        var path = Output("recu-emoji");
        SchoolDocumentsPdf.WriteReceipt(receipt, Fonts(), path);
        Assert.Equal(1, Pages(path));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("ar")]
    public void An_attendance_sheet_leaves_a_tall_box_to_sign_on_each_line(string language)
    {
        var text = TextCatalog.Load(language);
        var document = new PrintableDocument
        {
            Kind = DocumentKinds.Attendance,
            TitleKey = "doc.attendance",
            Language = language,
            RightToLeft = language == "ar",
            School = School,
            PrintedAt = "17/12/2026 07:45"
        };
        document.Fields.Add(new PrintField { CaptionKey = "doc.date", Value = "17/12/2026" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.lessons", Value = "3" });
        document.ColumnKeys.AddRange(new[] { "doc.time", "doc.candidate", "doc.instructor", "doc.vehicle", "doc.type", "doc.signature" });
        document.Rows.Add(new[] { "08:00–09:00", language == "ar" ? "بن علي أمين" : "Benali Amine", "Saidi Nadir", "12345-120-16", text.Get("lesson.type.practical"), "" });
        document.Rows.Add(new[] { "09:00–10:00", "Hamidi Lina", "Saidi Nadir", "12345-120-16", text.Get("lesson.type.practical"), "" });
        document.Rows.Add(new[] { "14:00–15:00", "Bouzid Karim", "Kaci Imane", "—", text.Get("lesson.type.theory"), "" });

        var path = Output("presence-" + language);
        QuestPdfDocuments.Write(document, Fonts(), path);
        Assert.Equal(1, Pages(path));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("ar")]
    public void A_registration_sheet_prints_its_facts_and_two_signature_boxes_on_one_page(string language)
    {
        var arabic = language == "ar";
        var document = new PrintableDocument
        {
            Kind = DocumentKinds.Registration,
            TitleKey = "doc.registration",
            Language = language,
            RightToLeft = arabic,
            School = School,
            PrintedAt = "16/12/2026 10:30"
        };
        document.Fields.Add(new PrintField { CaptionKey = "doc.candidate", Value = arabic ? "بن علي أمين" : "Benali Amine" });
        document.Fields.Add(new PrintField { CaptionKey = arabic ? "doc.latinName" : "doc.arabicName", Value = arabic ? "Benali Amine" : "بن علي أمين" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.enrolment", Value = "AE-0091 – EN-0098" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.category", Value = "B" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.birth", Value = "02/01/2000 – Chlef" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.phone", Value = "0555 00 00 00" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.address", Value = "12, rue de l'Indépendance, Chlef" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.registered", Value = "14/12/2026" });
        document.SignatureKeys.Add("doc.signCandidate");
        document.SignatureKeys.Add("pdf.signSchool");

        var path = Output("inscription-" + language);
        QuestPdfDocuments.Write(document, Fonts(), path);
        Assert.Equal(1, Pages(path));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("ar")]
    public void A_sheet_of_rows_prints_as_a_table_in_its_own_language(string language)
    {
        var text = TextCatalog.Load(language);
        var document = new PrintableDocument
        {
            Kind = DocumentKinds.CashJournal,
            TitleKey = "doc.cashJournal",
            Language = language,
            RightToLeft = language == "ar",
            School = School
        };
        document.PrintedAt = "16/12/2026 18:05";
        document.Fields.Add(new PrintField { CaptionKey = "doc.period", Value = "16/12/2026" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.taken", Value = "43 000,00 DA" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.method", Caption = language == "ar" ? "نقدا" : "Espèces", Value = "33 000,00 DA" });
        document.ColumnKeys.AddRange(new[] { "doc.reference", "doc.date", "doc.candidate", "doc.kind", "doc.method", "doc.amount" });
        for (var index = 0; index < 60; index++)
        {
            document.Rows.Add(new[] { "TR-" + (400 + index), "16/12/2026", (language == "ar" ? "بن علي أمين" : "Benali Amine") + " – EN-0098", text.Get("ledger.kind.payment"), language == "ar" ? "نقدا" : "Espèces", index % 7 == 3 ? "-5 000,00" : "+8 000,00" });
        }

        var path = Output("journal-" + language);
        QuestPdfDocuments.Write(document, Fonts(), path);
        Assert.True(Pages(path) >= 2);
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("ar")]
    public void A_statement_prints_with_its_running_balance(string language)
    {
        var form = Statement(language);
        Assert.Equal(new long[] { 4500000, 5000000, 4500000, 4000000, 3500000, 2500000 }, form.Lines.Select(line => line.BalanceMinor));
        Assert.Equal(StatementRules.ProgrammeLine, form.Lines[0].Kind);
        Assert.Equal(4500000, form.ChargedMinor);
        Assert.Equal(500000, form.DiscountMinor);
        Assert.Equal(1500000, form.PaidMinor);

        var path = Output("releve-" + language);
        SchoolDocumentsPdf.WriteStatement(form, Fonts(), path);
        Assert.Equal(1, Pages(path));
    }

    private static ProgressForm Progress(string language)
    {
        var form = new ProgressForm { Language = language, School = School, AsOf = "14/12/2026", PrintedAt = "14/12/2026 10:32" };
        var enrolment = new EnrolmentRecord
        {
            Id = "e1", PublicCode = "EN-2026-000098", CategoryCode = "B", Phase = Phases.Manoeuvres, RegisteredOn = "2026-10-12", DelegationFileNumber = "15204/26",
            Documents = new List<EnrolmentDocument>
            {
                new EnrolmentDocument { LabelFr = "Certificat de résidence", LabelAr = "شهادة الإقامة", Mandatory = true, Status = DocumentStatuses.Validated },
                new EnrolmentDocument { LabelFr = "Copie de la carte nationale", LabelAr = "نسخة من بطاقة التعريف الوطني", Mandatory = true, Status = DocumentStatuses.Validated },
                new EnrolmentDocument { LabelFr = "Certificat médical", LabelAr = "شهادة طبية", Mandatory = true, Status = DocumentStatuses.UnderReview },
                new EnrolmentDocument { LabelFr = "Photos d'identité", LabelAr = "صور شمسية", Mandatory = true, Status = DocumentStatuses.Missing },
                new EnrolmentDocument { LabelFr = "Autorisation parentale", LabelAr = "تصريح أبوي", Mandatory = false, Status = DocumentStatuses.Missing }
            }
        };
        var file = new CandidateFile { PublicCode = "AE-2026-000123", FamilyName = "Benali", GivenName = "Amine", ArabicFamilyName = "بن علي", ArabicGivenName = "أمين", BirthDate = "2004-01-02", BirthPlace = "Oran" };
        LessonRecord Lesson(string day, string type, string status, int minutes, string comments) => new LessonRecord
        {
            EnrolmentId = "e1", StartsAt = day + "T10:00", LessonType = type, Status = status, DurationMinutes = minutes,
            CountsTowardHours = status == LessonStatuses.Completed, InstructorGivenName = "Karim", InstructorFamilyName = "Mansouri", Comments = comments
        };
        var lessons = new[]
        {
            Lesson("2026-12-02", LessonTypes.Theory, LessonStatuses.Completed, 120, "Signalisation, série 11 : 31/40."),
            Lesson("2026-12-04", LessonTypes.Practical, LessonStatuses.Completed, 60, "Démarrage en côte maîtrisé."),
            Lesson("2026-12-07", LessonTypes.Practical, LessonStatuses.CandidateAbsent, 60, ""),
            Lesson("2026-12-11", LessonTypes.Practical, LessonStatuses.Completed, 90, "Créneaux : bonne observation, insertions à travailler."),
            Lesson("2026-12-17", LessonTypes.Practical, LessonStatuses.Scheduled, 60, "")
        };
        var exams = new[]
        {
            new ExamRecord { ExamType = ExamTypes.Code, ExamOn = "2026-11-04", CentreName = "Chlef", Result = ExamResults.Failed, AttemptNumber = 1 },
            new ExamRecord { ExamType = ExamTypes.Code, ExamOn = "2026-11-25", CentreName = "Chlef", Result = ExamResults.Passed, AttemptNumber = 2 }
        };
        ProgressRules.Fill(form, file, enrolment, new TrainingProgress { TheoryMinutes = 1440, TheoryRequired = 1800, PracticalMinutes = 540, PracticalRequired = 1800 }, lessons, exams, "2026-12-14");
        return form;
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("ar")]
    public void A_progress_sheet_shows_the_phase_hours_documents_and_lessons_on_one_page(string language)
    {
        var form = Progress(language);
        Assert.Equal(Phases.Manoeuvres, form.Journey.Phase);
        Assert.Equal(2, form.Blocking.Count);
        Assert.Equal(1, form.PlannedLessons);
        Assert.Equal(4, form.Lessons.Count);
        Assert.Equal(0, form.Lessons[1].CountedMinutes);
        Assert.Equal("K. Mansouri", form.Instructor);

        var path = Output("progression-" + language);
        SchoolDocumentsPdf.WriteProgress(form, Fonts(), path);
        Assert.Equal(1, Pages(path));
    }
}
