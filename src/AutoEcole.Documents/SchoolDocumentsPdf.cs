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
    /// Labels come from the document's language, which may differ from the interface (a receipt keeps its first language).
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
        private static void Signature(IContainer container, string caption, string underFormat, string name, bool arabic)
        {
            container.Column(box =>
            {
                box.Item().Text(caption).FontSize(8.5f).Bold();
                box.Item().PaddingTop(1.5f, Unit.Millimetre).Height(13, Unit.Millimetre).Border(0.8f).BorderColor(Line).CornerRadius(4);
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
