using System;
using System.IO;
using AutoEcole.Application;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AutoEcole.Documents
{
    public static class QuestPdfDocuments
    {
        public const string FontFamilyName = "Noto Naskh Arabic";

        private static readonly object Gate = new object();
        private static bool _fontRegistered;

        public static void Write(PrintableDocument document, Func<string, string> text, string fontPath, string pdfPath)
        {
            if (!File.Exists(fontPath))
            {
                throw new FileNotFoundException("The Arabic font is missing.", fontPath);
            }

            var directory = Path.GetDirectoryName(pdfPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Prepare(fontPath);
            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(18, Unit.Millimetre);
                    page.DefaultTextStyle(style => style.FontFamily(FontFamilyName).FontSize(12));
                    page.Content().Element(body =>
                    {
                        var columnHost = document.RightToLeft ? body.ContentFromRightToLeft() : body;
                        columnHost.Column(column =>
                        {
                            column.Spacing(8);
                            if (!string.IsNullOrEmpty(document.School.LogoPath) && File.Exists(document.School.LogoPath))
                            {
                                column.Item().MaxHeight(48).Image(document.School.LogoPath);
                            }

                            column.Item().Text(document.School.Name).FontSize(18);
                            column.Item().Text(document.School.AddressLine + "  " + document.School.Commune + "  " + document.School.Wilaya);
                            column.Item().Text(text("doc.phone") + "  " + document.School.Phone);
                            column.Item().PaddingTop(8).Text(text(document.TitleKey)).FontSize(16);
                            if (!string.IsNullOrEmpty(document.Number))
                            {
                                column.Item().Text(text("doc.number") + "  " + document.Number);
                            }

                            foreach (var field in document.Fields)
                            {
                                column.Item().Text(text(field.CaptionKey) + "  " + field.Value);
                            }

                            if (document.AmountMinor.HasValue)
                            {
                                column.Item().Text(text("doc.amount") + "  " + LedgerRules.FormatDinars(document.AmountMinor.Value) + " DA");
                            }

                            if (document.BalanceMinor.HasValue)
                            {
                                column.Item().Text(text("doc.balance") + "  " + LedgerRules.FormatDinars(document.BalanceMinor.Value) + " DA");
                            }

                            if (document.Rows.Count > 0)
                            {
                                column.Item().PaddingTop(8).Text(string.Join("   ", Captions(document.ColumnKeys, text)));
                                foreach (var row in document.Rows)
                                {
                                    column.Item().Text(string.Join("   ", row));
                                }
                            }

                            column.Item().PaddingTop(16).Text(text("doc.internal")).FontSize(10);
                        });
                    });
                });
            }).GeneratePdf(pdfPath);
        }

        /// <summary>Licence and the bundled Arabic font, registered once per process.</summary>
        internal static void Prepare(string fontPath)
        {
            if (!File.Exists(fontPath))
            {
                throw new FileNotFoundException("The Arabic font is missing.", fontPath);
            }

            QuestPDF.Settings.License = LicenseType.Community;
            lock (Gate)
            {
                if (!_fontRegistered)
                {
                    QuestPDF.Drawing.FontManager.RegisterFontFromFile(fontPath);
                    _fontRegistered = true;
                }
            }
        }

        private static string[] Captions(System.Collections.Generic.List<string> keys, Func<string, string> text)
        {
            var values = new string[keys.Count];
            for (var index = 0; index < keys.Count; index++)
            {
                values[index] = text(keys[index]);
            }

            return values;
        }
    }
}
