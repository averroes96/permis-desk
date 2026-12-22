using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AutoEcole.Application;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AutoEcole.Documents
{
    /// <summary>
    /// The school's own documents in the Signalisation style: the payment receipt (two copies to cut apart)
    /// and the account statement (running balance). Internal documents, not tax or administrative ones.
    /// Labels come from the document's language, which may differ from the interface.
    /// </summary>
    public static class SchoolDocumentsPdf
    {
        private const string Blue = "#0B4EA2";
        private const string Ink = "#111827";
        private const string Muted = "#4B5563";
        private const string Line = "#D1D5DB";
        private const string Soft = "#EEF1F5";
        private const string Red = "#C8102E";
        private const string Green = "#15803D";

        /// <summary>Separator between parts of a line (the screens use a middle dot, which QuestPDF draws against the next word with Overpass).</summary>
        private const string Sep = " – ";

        public static void WriteReceipt(ReceiptForm form, string fontPath, string pdfPath)
        {
            QuestPdfDocuments.Prepare(fontPath);
            EnsureFolder(pdfPath);
            var text = TextCatalog.Load(form.Language == "ar" ? "ar" : "fr");
            var arabic = text.Language == "ar";
            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(12, Unit.Millimetre);
                    page.DefaultTextStyle(style => Body(style, arabic).FontSize(10).FontColor(Ink));
                    var body = arabic ? page.Content().ContentFromRightToLeft() : page.Content();
                    body.Column(column =>
                    {
                        column.Item().Height(130, Unit.Millimetre).Element(copy => ReceiptCopy(copy, form, text, arabic, text.Get("pdf.receipt.copySchool")));
                        column.Item().PaddingVertical(4, Unit.Millimetre).Row(row =>
                        {
                            row.RelativeItem().AlignMiddle().LineHorizontal(0.8f).LineColor(Muted).LineDashPattern(new[] { 4f, 3f });
                            row.AutoItem().PaddingHorizontal(6).Text(text.Get("pdf.receipt.cut")).FontSize(8).FontColor(Muted);
                            row.RelativeItem().AlignMiddle().LineHorizontal(0.8f).LineColor(Muted).LineDashPattern(new[] { 4f, 3f });
                        });
                        column.Item().Height(130, Unit.Millimetre).Element(copy => ReceiptCopy(copy, form, text, arabic, text.Get("pdf.receipt.copyCandidate")));
                    });
                });
            }).GeneratePdf(pdfPath);
        }

        public static void WriteStatement(StatementForm form, string fontPath, string pdfPath)
        {
            QuestPdfDocuments.Prepare(fontPath);
            EnsureFolder(pdfPath);
            var text = TextCatalog.Load(form.Language == "ar" ? "ar" : "fr");
            var arabic = text.Language == "ar";
            var currency = text.Get("pdf.currency");
            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.MarginVertical(14, Unit.Millimetre);
                    page.MarginHorizontal(14, Unit.Millimetre);
                    page.DefaultTextStyle(style => Body(style, arabic).FontSize(9.5f).FontColor(Ink));
                    var header = arabic ? page.Header().ContentFromRightToLeft() : page.Header();
                    header.PaddingBottom(4, Unit.Millimetre).Column(top =>
                    {
                        top.Item().Row(row =>
                        {
                            row.RelativeItem().Element(cell => SchoolBlock(cell, form.School, text, arabic));
                            row.AutoItem().AlignRight().Column(title =>
                            {
                                title.Item().AlignRight().Text(text.Get("pdf.statement.title")).FontFamily(QuestPdfDocuments.HeadingFaces(arabic)).FontSize(17).Bold();
                                title.Item().AlignRight().Element(cell => LabelValue(cell, text.Get("pdf.statement.printed"), form.PrintedAt, arabic, 8.5f));
                            });
                        });
                        top.Item().PaddingTop(3, Unit.Millimetre).LineHorizontal(2).LineColor(Blue);
                    });

                    var content = arabic ? page.Content().ContentFromRightToLeft() : page.Content();
                    content.Column(column =>
                    {
                        column.Spacing(4, Unit.Millimetre);
                        column.Item().Row(row =>
                        {
                            row.Spacing(3, Unit.Millimetre);
                            row.RelativeItem(1.3f).Element(cell => InfoBox(cell, text.Get("pdf.statement.candidate"), form.Name, form.ArabicName, arabic));
                            row.RelativeItem().Element(cell => InfoBox(cell, text.Get("pdf.statement.codes"), form.CandidateCode + Sep + form.EnrolmentCode, "", arabic));
                            row.RelativeItem().Element(cell => InfoBox(cell, text.Get("pdf.statement.training"),
                                string.Format(text.Get("pdf.statement.trainingValue"), form.CategoryCode, form.RegisteredOn), "", arabic));
                        });

                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(62);
                                columns.ConstantColumn(58);
                                columns.RelativeColumn();
                                columns.ConstantColumn(68);
                                columns.ConstantColumn(68);
                                columns.ConstantColumn(72);
                            });
                            table.Header(head =>
                            {
                                var captions = new[] { "pdf.col.date", "pdf.col.number", "pdf.col.label", "pdf.col.debit", "pdf.col.credit", "pdf.col.balance" };
                                for (var index = 0; index < captions.Length; index++)
                                {
                                    var cell = head.Cell().Background(Ink).PaddingVertical(5).PaddingHorizontal(5);
                                    (index >= 3 ? cell.AlignRight() : cell).Text(text.Get(captions[index])).FontSize(8.5f).Bold().FontColor(Colors.White);
                                }
                            });
                            foreach (var line in form.Lines)
                            {
                                var grey = line.IsReversed || line.Kind == LedgerKinds.Reversal;
                                Body(table).Text(line.Date).FontColor(grey ? Muted : Ink);
                                Body(table).Text(line.Code).FontSize(8.5f).FontColor(Muted);
                                Body(table).Column(cell =>
                                {
                                    var label = cell.Item().Text(EntryLabel(line, text)).Bold().FontColor(grey ? Muted : Ink);
                                    if (line.IsReversed)
                                    {
                                        label.Strikethrough();
                                    }

                                    var note = EntryNote(line, text);
                                    if (note.Length > 0)
                                    {
                                        cell.Item().Text(note).FontSize(8).FontColor(Muted);
                                    }
                                });
                                Body(table).AlignRight().Text(line.DebitMinor > 0 ? LedgerRules.FormatDinars(line.DebitMinor) : "");
                                Body(table).AlignRight().Text(line.CreditMinor > 0 ? LedgerRules.FormatDinars(line.CreditMinor) : "").FontColor(Green);
                                Body(table).AlignRight().Text(LedgerRules.FormatDinars(line.BalanceMinor)).Bold();
                            }

                            table.Cell().ColumnSpan(3).BorderTop(1.5f).BorderColor(Ink).PaddingVertical(5).PaddingHorizontal(5).Text(text.Get("pdf.statement.totals")).Bold();
                            Total(table).Text(LedgerRules.FormatDinars(form.DebitTotalMinor)).Bold();
                            Total(table).Text(LedgerRules.FormatDinars(form.CreditTotalMinor)).Bold().FontColor(Green);
                            Total(table).Text(LedgerRules.FormatDinars(form.BalanceMinor)).Bold();
                        });

                        column.Item().Row(row =>
                        {
                            row.Spacing(3, Unit.Millimetre);
                            row.RelativeItem().Element(cell => Figure(cell, text.Get("pdf.statement.charged"), LedgerRules.FormatDinars(form.ChargedMinor) + " " + currency, Ink, Ink));
                            row.RelativeItem().Element(cell => Figure(cell, text.Get("pdf.statement.discounts"), LedgerRules.FormatDinars(form.DiscountMinor) + " " + currency, Ink, Ink));
                            row.RelativeItem().Element(cell => Figure(cell, text.Get("pdf.statement.paid"), LedgerRules.FormatDinars(form.PaidMinor) + " " + currency, Ink, Green));
                            row.RelativeItem().Element(cell => Figure(cell, text.Get("pdf.statement.balance"), LedgerRules.FormatDinars(form.BalanceMinor) + " " + currency,
                                form.BalanceMinor > 0 ? Red : Ink, form.BalanceMinor > 0 ? Red : Ink));
                        });

                        column.Item().Text(text.Get("pdf.statement.note")).FontSize(8).FontColor(Muted);

                        column.Item().PaddingTop(2, Unit.Millimetre).Row(row =>
                        {
                            row.Spacing(8, Unit.Millimetre);
                            row.RelativeItem().Element(cell => Signature(cell, text.Get("pdf.signSchool"), text.Get("pdf.statement.editedBy"), form.EditedBy, arabic));
                            row.RelativeItem().Element(cell => Signature(cell, text.Get("pdf.statement.signCandidate"), "", "", arabic));
                        });
                    });

                    var footer = arabic ? page.Footer().ContentFromRightToLeft() : page.Footer();
                    footer.PaddingTop(3, Unit.Millimetre).Row(row =>
                    {
                        row.RelativeItem().Text(text.Get("pdf.statement.internal")).FontSize(7.5f).FontColor(Muted);
                        row.AutoItem().Text(span =>
                        {
                            span.DefaultTextStyle(style => style.FontSize(7.5f).FontColor(Muted));
                            span.Span("AutoEcoleManager" + Sep + form.PrintedAt + Sep + text.Get("pdf.page") + " ");
                            span.CurrentPageNumber();
                            span.Span("/");
                            span.TotalPages();
                        });
                    });
                });
            }).GeneratePdf(pdfPath);
        }

        /// <summary>
        /// The other school documents (registration and candidate sheets, attendance, schedules, exam preparation, cash
        /// journal) in the same style: the school and the title, the facts in boxes, the rows as a ruled table,
        /// signature boxes when the document has some, and the page number in the footer.
        /// </summary>
        public static void WriteSheet(PrintableDocument document, string fontPath, string pdfPath)
        {
            QuestPdfDocuments.Prepare(fontPath);
            EnsureFolder(pdfPath);
            var text = TextCatalog.Load(document.Language == "ar" ? "ar" : "fr");
            var arabic = text.Language == "ar";
            var fields = document.Fields.Where(field => !string.IsNullOrWhiteSpace(field.Value)).ToList();
            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.MarginVertical(14, Unit.Millimetre);
                    page.MarginHorizontal(14, Unit.Millimetre);
                    page.DefaultTextStyle(style => Body(style, arabic).FontSize(9.5f).FontColor(Ink));
                    var header = arabic ? page.Header().ContentFromRightToLeft() : page.Header();
                    header.PaddingBottom(4, Unit.Millimetre).Column(top =>
                    {
                        top.Item().Row(row =>
                        {
                            row.RelativeItem().Element(cell => SchoolBlock(cell, document.School, text, arabic));
                            row.AutoItem().AlignRight().Column(title =>
                            {
                                title.Item().AlignRight().Text(text.Get(document.TitleKey)).FontFamily(QuestPdfDocuments.HeadingFaces(arabic)).FontSize(17).Bold();
                                if (document.Number.Length > 0)
                                {
                                    title.Item().AlignRight().Element(cell => LabelValue(cell, text.Get("doc.number"), document.Number, arabic, 8.5f));
                                }

                                if (document.PrintedAt.Length > 0)
                                {
                                    title.Item().AlignRight().Element(cell => LabelValue(cell, text.Get("pdf.statement.printed"), document.PrintedAt, arabic, 8.5f));
                                }
                            });
                        });
                        top.Item().PaddingTop(3, Unit.Millimetre).LineHorizontal(2).LineColor(Blue);
                    });

                    var content = arabic ? page.Content().ContentFromRightToLeft() : page.Content();
                    content.Column(column =>
                    {
                        column.Spacing(4, Unit.Millimetre);
                        for (var start = 0; start < fields.Count; start += 3)
                        {
                            var chunk = fields.Skip(start).Take(3).ToList();
                            column.Item().Row(row =>
                            {
                                row.Spacing(3, Unit.Millimetre);
                                foreach (var field in chunk)
                                {
                                    row.RelativeItem().Element(cell => InfoBox(cell, field.Caption.Length > 0 ? field.Caption : text.Get(field.CaptionKey), field.Value, "", arabic));
                                }

                                for (var missing = chunk.Count; missing < 3; missing++)
                                {
                                    row.RelativeItem();
                                }
                            });
                        }

                        if (document.ColumnKeys.Count > 0)
                        {
                            column.Item().Element(cell => SheetTable(cell, document, text, arabic));
                        }

                        if (document.AmountMinor.HasValue || document.BalanceMinor.HasValue)
                        {
                            column.Item().Row(row =>
                            {
                                row.Spacing(3, Unit.Millimetre);
                                if (document.AmountMinor.HasValue)
                                {
                                    row.RelativeItem().Element(cell => Figure(cell, text.Get("doc.amount"), LedgerRules.FormatDinars(document.AmountMinor.Value) + " " + text.Get("pdf.currency"), Ink, Ink));
                                }

                                if (document.BalanceMinor.HasValue)
                                {
                                    var owed = document.BalanceMinor.Value > 0;
                                    row.RelativeItem().Element(cell => Figure(cell, text.Get("doc.balance"), LedgerRules.FormatDinars(document.BalanceMinor.Value) + " " + text.Get("pdf.currency"), owed ? Red : Ink, owed ? Red : Ink));
                                }
                            });
                        }

                        if (document.SignatureKeys.Count > 0)
                        {
                            column.Item().PaddingTop(4, Unit.Millimetre).Row(row =>
                            {
                                row.Spacing(8, Unit.Millimetre);
                                foreach (var key in document.SignatureKeys)
                                {
                                    row.RelativeItem().Element(cell => Signature(cell, text.Get(key), "", "", arabic, 18));
                                }
                            });
                        }
                    });

                    var footer = arabic ? page.Footer().ContentFromRightToLeft() : page.Footer();
                    footer.PaddingTop(3, Unit.Millimetre).Row(row =>
                    {
                        row.RelativeItem().Text(text.Get("pdf.statement.internal")).FontSize(7.5f).FontColor(Muted);
                        row.AutoItem().Text(span =>
                        {
                            span.DefaultTextStyle(style => style.FontSize(7.5f).FontColor(Muted));
                            span.Span("AutoEcoleManager" + (document.PrintedAt.Length > 0 ? Sep + document.PrintedAt : "") + Sep + text.Get("pdf.page") + " ");
                            span.CurrentPageNumber();
                            span.Span("/");
                            span.TotalPages();
                        });
                    });
                });
            }).GeneratePdf(pdfPath);
        }

        /// <summary>The rows under a dark header; amounts to the right, a tall empty cell where a signature goes.</summary>
        private static void SheetTable(IContainer container, PrintableDocument document, TextCatalog text, bool arabic)
        {
            var keys = document.ColumnKeys;
            var signature = keys.IndexOf("doc.signature");
            container.Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    foreach (var key in keys)
                    {
                        columns.RelativeColumn(ColumnWeight(key));
                    }
                });
                table.Header(head =>
                {
                    for (var index = 0; index < keys.Count; index++)
                    {
                        var cell = head.Cell().Background(Ink).PaddingVertical(5).PaddingHorizontal(5);
                        (IsAmount(keys[index]) ? (arabic ? cell.AlignLeft() : cell.AlignRight()) : cell).Text(text.Get(keys[index])).FontSize(8.5f).Bold().FontColor(Colors.White);
                    }
                });
                foreach (var row in document.Rows)
                {
                    for (var index = 0; index < keys.Count; index++)
                    {
                        var value = index < row.Length ? row[index] ?? "" : "";
                        var cell = Body(table);
                        if (index == signature)
                        {
                            cell.MinHeight(9, Unit.Millimetre);
                            continue;
                        }

                        if (IsAmount(keys[index]))
                        {
                            // Figures stay left to right; on an Arabic page the column's outer edge is the left one.
                            (arabic ? cell.ContentFromLeftToRight().AlignLeft() : cell.AlignRight()).Text(value).Bold().FontColor(value.StartsWith("-", StringComparison.Ordinal) ? Red : value.StartsWith("+", StringComparison.Ordinal) ? Green : Muted);
                        }
                        else
                        {
                            Latin(cell, value, arabic).Text(value);
                        }
                    }
                }

                if (document.Rows.Count == 0)
                {
                    table.Cell().ColumnSpan((uint)keys.Count).PaddingVertical(8).PaddingHorizontal(5).Text(text.Get("pdf.sheet.empty")).FontColor(Muted);
                }
            });
        }

        private static float ColumnWeight(string key)
        {
            switch (key)
            {
                case "doc.candidate":
                case "doc.document":
                case "doc.kind":
                    return 2.4f;
                case "doc.signature":
                    return 1.8f;
                case "doc.amount":
                case "doc.instructor":
                case "doc.centre":
                case "doc.vehicle":
                    return 1.5f;
                case "doc.attempt":
                    return 0.7f;
                case "doc.date":
                    return 1.35f;
                case "doc.time":
                case "doc.reference":
                case "doc.method":
                case "doc.type":
                case "doc.status":
                    return 1.2f;
                default:
                    return 1f;
            }
        }

        private static bool IsAmount(string key)
        {
            return key == "doc.amount";
        }

        public static void WriteProgress(ProgressForm form, string fontPath, string pdfPath)
        {
            QuestPdfDocuments.Prepare(fontPath);
            EnsureFolder(pdfPath);
            var text = TextCatalog.Load(form.Language == "ar" ? "ar" : "fr");
            var arabic = text.Language == "ar";
            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.MarginVertical(13, Unit.Millimetre);
                    page.MarginHorizontal(14, Unit.Millimetre);
                    page.DefaultTextStyle(style => Body(style, arabic).FontSize(9.5f).FontColor(Ink));
                    var header = arabic ? page.Header().ContentFromRightToLeft() : page.Header();
                    header.PaddingBottom(4, Unit.Millimetre).Column(top =>
                    {
                        top.Item().Row(row =>
                        {
                            row.RelativeItem().Element(cell => SchoolBlock(cell, form.School, text, arabic));
                            row.AutoItem().AlignRight().Column(title =>
                            {
                                title.Item().AlignRight().Text(text.Get("pdf.progress.title")).FontFamily(QuestPdfDocuments.HeadingFaces(arabic)).FontSize(17).Bold();
                                title.Item().AlignRight().Element(cell => LabelValue(cell, text.Get("pdf.progress.asOf"), form.AsOf, arabic, 8.5f));
                            });
                        });
                        top.Item().PaddingTop(3, Unit.Millimetre).LineHorizontal(2).LineColor(Blue);
                    });

                    var content = arabic ? page.Content().ContentFromRightToLeft() : page.Content();
                    content.Column(column =>
                    {
                        column.Spacing(3, Unit.Millimetre);
                        column.Item().Element(cell => ProgressIdentity(cell, form, text, arabic));
                        column.Item().Element(cell => ProgressJourney(cell, form, text, arabic));
                        column.Item().Element(cell => ProgressNext(cell, form, text, arabic));
                        column.Item().Row(row =>
                        {
                            row.Spacing(4, Unit.Millimetre);
                            row.RelativeItem().Column(hours =>
                            {
                                hours.Spacing(3, Unit.Millimetre);
                                hours.Item().Element(cell => Hours(cell, text.Get("pdf.progress.theory"), form.TheoryMinutes, form.TheoryRequired, "", text, arabic));
                                hours.Item().Element(cell => Hours(cell, text.Get("pdf.progress.practical"), form.PracticalMinutes, form.PracticalRequired,
                                    form.PlannedLessons > 0 ? string.Format(text.Get("pdf.progress.planned"), form.PlannedLessons) : "", text, arabic));
                            });
                            row.RelativeItem().Element(cell => ProgressDocuments(cell, form, text, arabic));
                        });

                        var exams = form.Journey.History.Where(exam => exam.Result != ExamResults.Cancelled).ToList();
                        if (exams.Count > 0)
                        {
                            column.Item().Column(section =>
                            {
                                section.Item().PaddingBottom(1.5f, Unit.Millimetre).Text(text.Get("pdf.progress.exams")).FontSize(8.5f).Bold().FontColor(Muted);
                                section.Item().Table(table =>
                                {
                                    table.ColumnsDefinition(columns =>
                                    {
                                        columns.ConstantColumn(70);
                                        columns.RelativeColumn();
                                        columns.RelativeColumn();
                                        columns.ConstantColumn(90);
                                    });
                                    table.Header(head =>
                                    {
                                        foreach (var caption in new[] { "pdf.col.date", "pdf.progress.col.exam", "pdf.progress.col.centre", "pdf.progress.col.result" })
                                        {
                                            head.Cell().Background(Ink).PaddingVertical(4).PaddingHorizontal(5).Text(text.Get(caption)).FontSize(8.5f).Bold().FontColor(Colors.White);
                                        }
                                    });
                                    foreach (var exam in exams)
                                    {
                                        Body(table).Text(FleetRules.ToDisplayDate(exam.ExamOn));
                                        Body(table).Text(text.Get("exam.type." + exam.ExamType)).Bold();
                                        Latin(Body(table), exam.CentreName, arabic).Text(exam.CentreName.Length > 0 ? exam.CentreName : "—");
                                        var colour = exam.Result == ExamResults.Passed ? Blue : exam.Result == ExamResults.Failed ? Red : Muted;
                                        Body(table).Text(text.Get("exam.result." + exam.Result)).Bold().FontColor(colour);
                                    }
                                });
                            });
                        }

                        column.Item().Column(section =>
                        {
                            section.Item().PaddingBottom(1.5f, Unit.Millimetre).Text(text.Get("pdf.progress.lessons")).FontSize(8.5f).Bold().FontColor(Muted);
                            if (form.Lessons.Count == 0)
                            {
                                section.Item().Text(text.Get("pdf.progress.noLessons")).FontColor(Muted);
                                return;
                            }

                            section.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(72);
                                    columns.ConstantColumn(58);
                                    columns.ConstantColumn(48);
                                    columns.ConstantColumn(80);
                                    columns.RelativeColumn();
                                });
                                table.Header(head =>
                                {
                                    foreach (var caption in new[] { "pdf.col.date", "pdf.progress.col.type", "pdf.progress.col.duration", "pdf.progress.col.instructor", "pdf.progress.col.remark" })
                                    {
                                        head.Cell().Background(Ink).PaddingVertical(4).PaddingHorizontal(5).Text(text.Get(caption)).FontSize(8.5f).Bold().FontColor(Colors.White);
                                    }
                                });
                                foreach (var lesson in form.Lessons)
                                {
                                    var counted = lesson.CountedMinutes > 0;
                                    Body(table).Text(lesson.Date).FontColor(counted ? Ink : Muted);
                                    Body(table).Text(text.Get("lesson.type." + lesson.LessonType));
                                    Body(table).Text(counted ? Duration(lesson.CountedMinutes, text) : "—").Bold();
                                    Latin(Body(table), lesson.Instructor, arabic).Text(lesson.Instructor);
                                    var remark = lesson.Status == LessonStatuses.Completed
                                        ? lesson.Comments
                                        : text.Get("lesson.status." + lesson.Status) + (lesson.Comments.Length > 0 ? Sep + lesson.Comments : "") + Sep + text.Get("pdf.progress.notCounted");
                                    Latin(Body(table), remark, arabic).Text(remark).FontSize(8.5f).FontColor(lesson.Status == LessonStatuses.Completed ? Ink : Muted);
                                }
                            });
                        });

                        // Kept whole: with many lessons the signatures move to the next page together.
                        column.Item().ShowEntire().PaddingTop(1, Unit.Millimetre).Row(row =>
                        {
                            row.Spacing(6, Unit.Millimetre);
                            row.RelativeItem().Element(cell => Signature(cell, text.Get("pdf.progress.signInstructor"), "{0}", form.Instructor, arabic, 10));
                            row.RelativeItem().Element(cell => Signature(cell, text.Get("pdf.progress.stamp"), "", "", arabic, 10));
                            row.RelativeItem().Element(cell => Signature(cell, text.Get("pdf.progress.signCandidate"), "", "", arabic, 10));
                        });
                    });

                    var footer = arabic ? page.Footer().ContentFromRightToLeft() : page.Footer();
                    footer.PaddingTop(3, Unit.Millimetre).Row(row =>
                    {
                        row.RelativeItem().Text(text.Get("pdf.progress.internal")).FontSize(7.5f).FontColor(Muted);
                        row.AutoItem().Text(span =>
                        {
                            span.DefaultTextStyle(style => style.FontSize(7.5f).FontColor(Muted));
                            span.Span("AutoEcoleManager" + Sep + (form.PrintedAt.Length > 0 ? form.PrintedAt : form.AsOf) + Sep + text.Get("pdf.page") + " ");
                            span.CurrentPageNumber();
                            span.Span("/");
                            span.TotalPages();
                        });
                    });
                });
            }).GeneratePdf(pdfPath);
        }

        private static void ProgressIdentity(IContainer container, ProgressForm form, TextCatalog text, bool arabic)
        {
            container.Row(row =>
            {
                row.Spacing(4, Unit.Millimetre);
                row.ConstantItem(22, Unit.Millimetre).Height(25, Unit.Millimetre).Border(1).BorderColor(Line).CornerRadius(4).AlignCenter().AlignMiddle().Element(photo =>
                {
                    if (form.PhotoPath.Length > 0 && Path.IsPathRooted(form.PhotoPath) && File.Exists(form.PhotoPath))
                    {
                        photo.Image(form.PhotoPath).FitArea();
                    }
                    else
                    {
                        photo.Text(text.Get("pdf.progress.photo")).FontSize(8).FontColor(Muted);
                    }
                });
                row.RelativeItem().Column(info =>
                {
                    info.Spacing(1.5f, Unit.Millimetre);
                    info.Item().Row(line =>
                    {
                        line.Spacing(3, Unit.Millimetre);
                        line.RelativeItem().Element(cell => InfoBox(cell, text.Get("pdf.statement.candidate"), form.Name, form.ArabicName, arabic));
                        var born = form.BirthDate + (form.BirthPlace.Length > 0 ? Sep + form.BirthPlace : "");
                        line.RelativeItem().Element(cell => InfoBox(cell, text.Get("pdf.progress.born"), born, "", arabic));
                    });
                    info.Item().Row(line =>
                    {
                        line.Spacing(3, Unit.Millimetre);
                        line.RelativeItem().Element(cell => InfoBox(cell, text.Get("pdf.statement.codes"), form.CandidateCode + Sep + form.EnrolmentCode, "", arabic));
                        line.RelativeItem().Element(cell => InfoBox(cell, text.Get("pdf.progress.delegation"),
                            form.DelegationFileNumber.Length > 0 ? form.DelegationFileNumber : "—", "", arabic));
                    });
                });
                row.ConstantItem(22, Unit.Millimetre).Background(Blue).CornerRadius(5).Padding(2, Unit.Millimetre).AlignMiddle().Column(plate =>
                {
                    plate.Item().AlignCenter().Text(form.CategoryCode).FontSize(26).Bold().FontColor(Colors.White);
                    plate.Item().AlignCenter().Text(text.Get("pdf.progress.category")).FontSize(7).Bold().FontColor(Colors.White);
                });
            });
        }

        /// <summary>Registration → Code → Manoeuvres → Circulation → Licence, with the date each step was reached.</summary>
        private static void ProgressJourney(IContainer container, ProgressForm form, TextCatalog text, bool arabic)
        {
            var steps = form.Journey.Steps;
            container.Column(section =>
            {
                section.Item().PaddingBottom(2, Unit.Millimetre).Text(text.Get("pdf.progress.journey")).FontSize(8.5f).Bold().FontColor(Muted);
                section.Item().Row(row =>
                {
                    for (var index = 0; index < steps.Count; index++)
                    {
                        var step = steps[index];
                        var before = index > 0 && steps[index - 1].State == StepStates.Done && step.State != StepStates.Upcoming;
                        var after = index < steps.Count - 1 && step.State == StepStates.Done && steps[index + 1].State != StepStates.Upcoming;
                        var label = step.Key == JourneySteps.Registration
                            ? text.Get("journey.step.registration")
                            : step.Key == JourneySteps.Licensed ? text.Get("journey.step.licensed") : index + " · " + text.Get("exam.type." + step.Key);
                        var sub = step.State == StepStates.Done
                            ? (step.Date.Length > 0 ? FleetRules.ToDisplayDate(step.Date) : text.Get("journey.passed"))
                            : step.State == StepStates.Current ? string.Format(text.Get("journey.inProgress"), step.Attempts) : text.Get("journey.upcoming");
                        var first = index == 0;
                        var last = index == steps.Count - 1;
                        row.RelativeItem().Column(cell =>
                        {
                            cell.Item().Height(9, Unit.Millimetre).Row(track =>
                            {
                                track.RelativeItem().AlignMiddle().Element(line => Connector(line, !first, before));
                                track.ConstantItem(8, Unit.Millimetre).Element(dot => StepDot(dot, step.State, index == steps.Count - 1));
                                track.RelativeItem().AlignMiddle().Element(line => Connector(line, !last, after));
                            });
                            cell.Item().PaddingTop(1.5f, Unit.Millimetre).AlignCenter().Text(label.Replace(" · ", Sep)).FontSize(8.5f).Bold();
                            cell.Item().AlignCenter().Text(sub.Replace(" · ", Sep)).FontSize(8).FontColor(step.State == StepStates.Current ? Blue : Muted);
                        });
                    }
                });
            });
        }

        private static void Connector(IContainer container, bool shown, bool done)
        {
            if (!shown)
            {
                return;
            }

            if (done)
            {
                container.LineHorizontal(3).LineColor(Blue);
            }
            else
            {
                container.LineHorizontal(1.5f).LineColor(Muted).LineDashPattern(new[] { 3f, 2.5f });
            }
        }

        private static void StepDot(IContainer container, string state, bool licence)
        {
            var dot = container.AlignCenter().AlignMiddle().Width(state == StepStates.Current ? 8 : 7, Unit.Millimetre).Height(state == StepStates.Current ? 8 : 7, Unit.Millimetre);
            if (state == StepStates.Done)
            {
                dot.CornerRadius(10, Unit.Millimetre).Background(Blue);
            }
            else if (state == StepStates.Current)
            {
                dot.CornerRadius(1.5f, Unit.Millimetre).Background(Blue).Border(2).BorderColor(Ink);
            }
            else
            {
                dot.CornerRadius(10, Unit.Millimetre).Border(1.5f).BorderColor(licence ? Blue : Muted).Background(Colors.White);
            }
        }

        private static void ProgressNext(IContainer container, ProgressForm form, TextCatalog text, bool arabic)
        {
            var journey = form.Journey;
            container.Background(Soft).CornerRadius(5).Padding(2.5f, Unit.Millimetre).Column(box =>
            {
                if (journey.IsLicensed)
                {
                    var on = journey.Steps[journey.Steps.Count - 1].Date;
                    box.Item().Text(on.Length > 0 ? string.Format(text.Get("pdf.progress.licensedOn"), FleetRules.ToDisplayDate(on)) : text.Get("phase.licensed")).FontSize(11).Bold().FontColor(Blue);
                    return;
                }

                var exam = text.Get("exam.type." + journey.Phase);
                box.Item().Text(string.Format(text.Get("pdf.progress.next"), arabic ? exam : exam.ToLowerInvariant())).FontSize(11).Bold();
                var pending = journey.PendingExam;
                if (pending != null)
                {
                    var registered = new List<Piece> { new Piece(text.Get("pdf.progress.registered")), new Piece(FleetRules.ToDisplayDate(pending.ExamOn), true, false) };
                    if (pending.CentreName.Length > 0)
                    {
                        registered.Add(new Piece("–"));
                        registered.Add(new Piece(pending.CentreName, false, false));
                    }

                    Inline(box.Item(), registered, arabic, 9.5f);
                    return;
                }

                var blocking = form.Blocking;
                if (blocking.Count == 0)
                {
                    box.Item().Text(text.Get("pdf.progress.ready")).FontColor(Green).Bold();
                    return;
                }

                box.Item().Text(text.Get("pdf.progress.missing")).FontColor(Muted);
                foreach (var document in blocking)
                {
                    var label = arabic && document.LabelAr.Length > 0 ? document.LabelAr : document.LabelFr;
                    box.Item().Text("– " + label + " (" + text.Get("candidate.status." + document.Status).ToLowerInvariant() + ")").FontColor(Red);
                }
            });
        }

        /// <summary>Hours done against the programme minimum; one square per hour when there is a minimum.</summary>
        private static void Hours(IContainer container, string caption, int minutes, int required, string extra, TextCatalog text, bool arabic)
        {
            container.Border(2).BorderColor(Ink).CornerRadius(5).Padding(2.5f, Unit.Millimetre).Column(card =>
            {
                card.Item().Text(caption).FontSize(7.5f).Bold().FontColor(Muted);
                var done = minutes / 60;
                var needed = required / 60;
                card.Item().Text(span =>
                {
                    span.Span(Duration(minutes, text)).FontSize(16).Bold();
                    if (needed > 0)
                    {
                        span.Span(" / " + string.Format(text.Get("pdf.hours"), needed)).FontColor(Muted);
                    }
                });
                if (needed > 0)
                {
                    card.Item().PaddingTop(1.5f, Unit.Millimetre).Inlined(cells =>
                    {
                        cells.Spacing(1.6f);
                        var shown = Math.Min(needed, 40);
                        for (var hour = 0; hour < shown; hour++)
                        {
                            var cell = cells.Item().Width(6).Height(6);
                            if (hour < done)
                            {
                                cell.Background(Blue);
                            }
                            else
                            {
                                cell.Border(0.8f).BorderColor(Muted);
                            }
                        }
                    });
                }

                var rest = needed > done
                    ? string.Format(text.Get("pdf.progress.rest"), needed - done)
                    : needed > 0 ? text.Get("pdf.progress.reached") : text.Get("pdf.progress.noMinimum");
                card.Item().PaddingTop(1.5f, Unit.Millimetre).Text(rest + (extra.Length > 0 ? Sep + extra : "")).FontSize(8).FontColor(Muted);
            });
        }

        private static void ProgressDocuments(IContainer container, ProgressForm form, TextCatalog text, bool arabic)
        {
            var mandatory = form.Documents.Where(document => document.Mandatory).ToList();
            var validated = mandatory.Count(document => document.Status == DocumentStatuses.Validated);
            container.Border(1).BorderColor(Line).CornerRadius(5).Padding(3, Unit.Millimetre).Column(card =>
            {
                card.Spacing(1.2f, Unit.Millimetre);
                card.Item().Text(string.Format(text.Get("pdf.progress.documents"), validated, mandatory.Count)).FontSize(7.5f).Bold().FontColor(Muted);
                foreach (var document in form.Documents)
                {
                    var label = arabic && document.LabelAr.Length > 0 ? document.LabelAr : document.LabelFr;
                    card.Item().Row(row =>
                    {
                        row.ConstantItem(4, Unit.Millimetre).AlignMiddle().Element(mark => DocumentMark(mark, document.Status));
                        row.RelativeItem().PaddingHorizontal(1.5f, Unit.Millimetre).Text(label + (document.Mandatory ? "" : " *")).FontSize(8.5f);
                        row.AutoItem().Text(text.Get("candidate.status." + document.Status)).FontSize(8).Bold().FontColor(StatusColour(document.Status));
                    });
                }

                if (form.Documents.Any(document => !document.Mandatory))
                {
                    card.Item().Text("* " + text.Get("pdf.progress.optional")).FontSize(7.5f).FontColor(Muted);
                }
            });
        }

        /// <summary>Sign-like marks: blue disc validated, amber square to check, red ring missing or refused.</summary>
        private static void DocumentMark(IContainer container, string status)
        {
            var mark = container.Width(3, Unit.Millimetre).Height(3, Unit.Millimetre);
            switch (status)
            {
                case DocumentStatuses.Validated:
                    mark.CornerRadius(2, Unit.Millimetre).Background(Blue);
                    break;
                case DocumentStatuses.Submitted:
                case DocumentStatuses.UnderReview:
                    mark.CornerRadius(0.5f, Unit.Millimetre).Border(1.2f).BorderColor("#B45309");
                    break;
                default:
                    mark.CornerRadius(2, Unit.Millimetre).Border(1.2f).BorderColor(Red);
                    break;
            }
        }

        private static string StatusColour(string status)
        {
            switch (status)
            {
                case DocumentStatuses.Validated:
                    return Blue;
                case DocumentStatuses.Submitted:
                case DocumentStatuses.UnderReview:
                    return "#B45309";
                default:
                    return Red;
            }
        }

        private static string Duration(int minutes, TextCatalog text)
        {
            var hours = minutes / 60;
            var rest = minutes % 60;
            return rest == 0 ? string.Format(text.Get("pdf.hours"), hours) : string.Format(text.Get("pdf.hoursMinutes"), hours, rest.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
        }

        private static void ReceiptCopy(IContainer container, ReceiptForm form, TextCatalog text, bool arabic, string copyLabel)
        {
            var currency = text.Get("pdf.currency");
            var place = form.School.Commune.Length > 0 ? form.School.Commune : form.School.Wilaya;
            container.Border(1).BorderColor(Line).CornerRadius(6).Padding(5, Unit.Millimetre).Column(column =>
            {
                column.Spacing(2.2f, Unit.Millimetre);
                column.Item().Row(row =>
                {
                    row.RelativeItem().Element(cell => SchoolBlock(cell, form.School, text, arabic));
                    row.AutoItem().AlignTop().Border(1.5f).BorderColor(Blue).CornerRadius(3).PaddingVertical(2).PaddingHorizontal(6)
                        .Text(copyLabel).FontSize(8).Bold().FontColor(Blue);
                });

                column.Item().BorderLeft(arabic ? 0 : 4).BorderRight(arabic ? 4 : 0).BorderColor(Blue).PaddingHorizontal(3, Unit.Millimetre).Column(title =>
                {
                    title.Item().Text(text.Get(form.IsRefund ? "pdf.receipt.titleRefund" : "pdf.receipt.title"))
                        .FontFamily(QuestPdfDocuments.HeadingFaces(arabic)).FontSize(15).Bold();
                    title.Item().Text(string.Format(text.Get("pdf.receipt.numberLine"), form.Number, place, form.Date)).FontSize(9).FontColor(Muted);
                });

                column.Item().Column(payer =>
                {
                    var shown = arabic && form.ArabicName.Length > 0 ? form.ArabicName : form.Name;
                    var other = arabic ? form.Name : form.ArabicName;
                    var codes = string.Format(text.Get("pdf.receipt.enrolment"), form.CandidateCode, form.EnrolmentCode, form.CategoryCode);
                    if (arabic)
                    {
                        // Mixed Arabic and Latin lines are laid out piece by piece: QuestPDF wraps them too early otherwise.
                        var names = new List<Piece> { new Piece(text.Get(form.IsRefund ? "pdf.receipt.paidTo" : "pdf.receipt.receivedFrom")), new Piece(shown, true, false) };
                        if (other.Length > 0)
                        {
                            names.Add(new Piece("(" + other + ")"));
                        }

                        Inline(payer.Item(), names, arabic, 10);
                        Inline(payer.Item(), Pieces(text.Get("pdf.receipt.enrolment"), form.CandidateCode, form.EnrolmentCode, form.CategoryCode), arabic, 10);
                        return;
                    }

                    payer.Item().Text(span =>
                    {
                        span.Span(text.Get(form.IsRefund ? "pdf.receipt.paidTo" : "pdf.receipt.receivedFrom") + " ");
                        span.Span(shown).Bold();
                        if (other.Length > 0)
                        {
                            span.Span(" (" + other + ")").FontColor(Muted);
                        }
                    });
                    payer.Item().Text(codes).FontColor(Muted);
                });

                column.Item().Row(row =>
                {
                    row.Spacing(4, Unit.Millimetre);
                    row.ConstantItem(58, Unit.Millimetre).Border(2).BorderColor(Ink).CornerRadius(6).Padding(3, Unit.Millimetre).Column(box =>
                    {
                        box.Item().Text(text.Get(form.IsRefund ? "pdf.receipt.amountRefunded" : "pdf.receipt.amount")).FontSize(8).Bold().FontColor(Muted);
                        box.Item().Text(LedgerRules.FormatDinars(form.AmountMinor) + " " + currency).FontSize(19).Bold();
                    });
                    row.RelativeItem().AlignMiddle().Column(words =>
                    {
                        words.Item().Text(span =>
                        {
                            span.Span(text.Get("pdf.receipt.words") + " ").FontColor(Muted);
                            span.Span(form.AmountWords + ".").Bold();
                        });
                        words.Item().PaddingTop(1.5f, Unit.Millimetre).Text(span =>
                        {
                            span.Span(text.Get("pdf.receipt.method") + " ").FontColor(Muted);
                            span.Span(form.Method.Length > 0 ? form.Method : "—").Bold();
                            span.Span(Sep + text.Get("pdf.receipt.object") + " ").FontColor(Muted);
                            span.Span(ReceiptObject(form, text)).Bold();
                        });
                    });
                });

                column.Item().Background(Soft).CornerRadius(4).Padding(2.5f, Unit.Millimetre).Row(row =>
                {
                    Position(row, text.Get("pdf.receipt.due"), LedgerRules.FormatDinars(form.DueMinor) + " " + currency, Ink);
                    Position(row, text.Get("pdf.receipt.paidBefore"), LedgerRules.FormatDinars(form.PaidBeforeMinor) + " " + currency, Ink);
                    Position(row, text.Get(form.IsRefund ? "pdf.receipt.thisRefund" : "pdf.receipt.thisPayment"), LedgerRules.FormatDinars(form.AmountMinor) + " " + currency, Blue);
                    Position(row, text.Get("pdf.receipt.balance"),
                        form.BalanceAfterMinor > 0 ? LedgerRules.FormatDinars(form.BalanceAfterMinor) + " " + currency : text.Get("pdf.receipt.settled"),
                        form.BalanceAfterMinor > 0 ? Red : Green);
                });

                column.Item().Row(row =>
                {
                    row.Spacing(8, Unit.Millimetre);
                    row.RelativeItem().Element(cell => Signature(cell, text.Get("pdf.signSchool"), text.Get("pdf.receipt.issuedBy"), form.IssuedBy, arabic));
                    row.RelativeItem().Element(cell => Signature(cell, text.Get("pdf.receipt.signCandidate"), "", "", arabic));
                });

                column.Item().Text(text.Get("pdf.receipt.internal")).FontSize(7.5f).FontColor(Muted);
            });
        }

        private static string ReceiptObject(ReceiptForm form, TextCatalog text)
        {
            if (form.Notes.Length > 0)
            {
                return form.Notes;
            }

            var training = string.Format(text.Get("pdf.receipt.training"), form.CategoryCode);
            if (form.IsRefund)
            {
                return training;
            }

            return training + " (" + text.Get(form.BalanceAfterMinor > 0 ? "pdf.receipt.deposit" : "pdf.receipt.final") + ")";
        }

        /// <summary>Body face; in Arabic a tighter line height, since Naskh's own is close to twice the font size.</summary>
        private static TextStyle Body(TextStyle style, bool arabic)
        {
            var styled = style.FontFamily(QuestPdfDocuments.BodyFaces(arabic));
            return arabic ? styled.LineHeight(1.3f) : styled;
        }

        /// <summary>
        /// Text without any Arabic letter, on an Arabic page, goes in a left-to-right box aligned to the right,
        /// so "12, rue de l'Indépendance" is not reordered by the right-to-left paragraph.
        /// </summary>
        private static IContainer Latin(IContainer container, string value, bool arabic)
        {
            return arabic && !value.Any(character => character >= '\u0600' && character <= '\u06FF')
                ? container.ContentFromLeftToRight().AlignRight()
                : container;
        }

        /// <summary>
        /// "Label value" where the value is digits or Latin (a phone, a date and time): side by side as separate pieces,
        /// so a right-to-left page neither reorders the digit groups nor wraps the line early.
        /// </summary>
        private static void LabelValue(IContainer container, string label, string value, bool arabic, float size)
        {
            container.Row(row =>
            {
                row.AutoItem().PaddingRight(arabic ? 0 : 3).PaddingLeft(arabic ? 3 : 0).Text(label).FontSize(size).FontColor(Muted);
                row.AutoItem().ContentFromLeftToRight().Text(value).FontSize(size).FontColor(Muted);
            });
        }

        /// <summary>One piece of an inline row: some text, bold or muted.</summary>
        private sealed class Piece
        {
            public Piece(string text, bool bold = false, bool muted = true)
            {
                Text = text;
                Bold = bold;
                Muted = muted;
            }

            public string Text { get; }

            public bool Bold { get; }

            public bool Muted { get; }
        }

        /// <summary>"Candidat {0} – inscription {1}" → pieces of label text and values, the values not muted.</summary>
        private static List<Piece> Pieces(string format, params string[] values)
        {
            var pieces = new List<Piece>();
            var rest = format;
            for (var index = 0; index < values.Length; index++)
            {
                var token = "{" + index + "}";
                var at = rest.IndexOf(token, StringComparison.Ordinal);
                if (at < 0)
                {
                    continue;
                }

                var before = rest.Substring(0, at).Trim();
                if (before.Length > 0)
                {
                    pieces.Add(new Piece(before));
                }

                pieces.Add(new Piece(values[index], false, false));
                rest = rest.Substring(at + token.Length);
            }

            if (rest.Trim().Length > 0)
            {
                pieces.Add(new Piece(rest.Trim()));
            }

            return pieces;
        }

        /// <summary>A line made of separate pieces, each Latin piece in its own left-to-right box. Short lines only: it does not wrap.</summary>
        private static void Inline(IContainer container, IReadOnlyList<Piece> pieces, bool arabic, float size)
        {
            container.Row(row =>
            {
                row.Spacing(3);
                foreach (var piece in pieces)
                {
                    var text = Latin(row.AutoItem(), piece.Text, arabic).Text(piece.Text).FontSize(size).FontColor(piece.Muted ? Muted : Ink);
                    if (piece.Bold)
                    {
                        text.Bold();
                    }
                }
            });
        }

        private static void SchoolBlock(IContainer container, SchoolHeading school, TextCatalog text, bool arabic)
        {
            container.Column(block =>
            {
                Latin(block.Item(), school.Name, arabic).Text(school.Name).FontFamily(QuestPdfDocuments.HeadingFaces(arabic)).FontSize(14).Bold().FontColor(Blue);
                var address = string.Join(Sep, new[] { school.AddressLine, school.Commune }.Where(part => !string.IsNullOrWhiteSpace(part)));
                if (address.Length > 0)
                {
                    Latin(block.Item(), address, arabic).Text(address).FontSize(8.5f).FontColor(Muted);
                }

                if (!string.IsNullOrWhiteSpace(school.Phone))
                {
                    block.Item().Element(cell => LabelValue(cell, text.Get("pdf.phone"), school.Phone, arabic, 8.5f));
                }

                if (!string.IsNullOrWhiteSpace(school.ApprovalNumber))
                {
                    block.Item().Element(cell => LabelValue(cell, text.Get("pdf.approval"), school.ApprovalNumber, arabic, 8.5f));
                }
            });
        }

        private static void InfoBox(IContainer container, string caption, string value, string second, bool arabic)
        {
            container.Border(1).BorderColor(Line).CornerRadius(4).Padding(2.5f, Unit.Millimetre).Column(box =>
            {
                box.Item().Text(caption).FontSize(7.5f).Bold().FontColor(Muted);
                Latin(box.Item(), value, arabic).Text(value).Bold();
                if (second.Length > 0)
                {
                    Latin(box.Item(), second, arabic).Text(second).FontColor(Muted);
                }
            });
        }

        private static void Figure(IContainer container, string caption, string value, string frame, string colour)
        {
            container.Border(2).BorderColor(frame).CornerRadius(5).Padding(2.5f, Unit.Millimetre).Column(box =>
            {
                box.Item().Text(caption).FontSize(7.5f).Bold().FontColor(Muted);
                box.Item().Text(value).FontSize(12).Bold().FontColor(colour);
            });
        }

        private static void Position(RowDescriptor row, string caption, string value, string colour)
        {
            row.RelativeItem().Column(cell =>
            {
                cell.Item().Text(caption).FontSize(7.5f).Bold().FontColor(Muted);
                cell.Item().Text(value).FontSize(10.5f).Bold().FontColor(colour);
            });
        }

        /// <summary>A signature box; under it "Reçu par : {0}" when the name is known.</summary>
        private static void Signature(IContainer container, string caption, string underFormat, string name, bool arabic, float height = 13)
        {
            container.Column(box =>
            {
                box.Item().Text(caption).FontSize(8.5f).Bold();
                box.Item().PaddingTop(1.5f, Unit.Millimetre).Height(height, Unit.Millimetre).Border(0.8f).BorderColor(Line).CornerRadius(4);
                if (name.Length == 0)
                {
                    return;
                }

                var under = box.Item().PaddingTop(1, Unit.Millimetre);
                if (arabic)
                {
                    Inline(under, Pieces(underFormat, name), true, 8);
                }
                else
                {
                    under.Text(string.Format(underFormat, name)).FontSize(8).FontColor(Muted);
                }
            });
        }

        private static IContainer Body(TableDescriptor table)
        {
            return table.Cell().BorderBottom(0.6f).BorderColor(Line).PaddingVertical(4).PaddingHorizontal(5);
        }

        private static IContainer Total(TableDescriptor table)
        {
            return table.Cell().BorderTop(1.5f).BorderColor(Ink).PaddingVertical(5).PaddingHorizontal(5).AlignRight();
        }

        private static string EntryLabel(StatementLine line, TextCatalog text)
        {
            switch (line.Kind)
            {
                case StatementRules.ProgrammeLine:
                    return text.Get(line.StandardMinor > 0 ? "pdf.statement.programmeCustom" : "pdf.statement.programme");
                case LedgerKinds.Charge:
                    return text.Get("ledger.charge." + (ChargeCodes.Known(line.ChargeCode) ? line.ChargeCode : "other"));
                case LedgerKinds.Reversal:
                    return string.Format(text.Get("pdf.statement.reversalOf"), line.ReversesCode);
                case LedgerKinds.Payment:
                case LedgerKinds.Refund:
                    var kind = text.Get("ledger.kind." + line.Kind);
                    return line.Method.Length > 0 ? kind + Sep + line.Method : kind;
                default:
                    return text.Get("ledger.kind." + line.Kind);
            }
        }

        private static string EntryNote(StatementLine line, TextCatalog text)
        {
            if (line.Kind == StatementRules.ProgrammeLine)
            {
                return line.StandardMinor > 0
                    ? string.Format(text.Get("pdf.statement.standardPrice"), LedgerRules.FormatDinars(line.StandardMinor) + " " + text.Get("pdf.currency"))
                    : "";
            }

            var parts = new List<string>();
            if (line.IsReversed)
            {
                parts.Add(string.Format(text.Get("pdf.statement.reversedBy"), line.ReversedByCode));
            }

            if (line.ReceiptNumber.Length > 0)
            {
                parts.Add(string.Format(text.Get("pdf.statement.receipt"), line.ReceiptNumber));
            }

            if (line.ExternalReference.Length > 0)
            {
                parts.Add(string.Format(text.Get("pdf.statement.reference"), line.ExternalReference));
            }

            if (line.Notes.Length > 0)
            {
                parts.Add(line.Kind == LedgerKinds.Reversal ? string.Format(text.Get("pdf.statement.reason"), line.Notes) : line.Notes);
            }

            return string.Join(Sep, parts);
        }

        private static void EnsureFolder(string pdfPath)
        {
            var directory = Path.GetDirectoryName(pdfPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }
    }
}
