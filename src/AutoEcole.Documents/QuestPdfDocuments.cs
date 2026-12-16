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
        private static readonly System.Collections.Generic.HashSet<string> Registered = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void Write(PrintableDocument document, Func<string, string> text, string fontPath, string pdfPath)
        {
            if (!File.Exists(fontPath))
            {
                throw new FileNotFoundException("The Arabic font is missing.", fontPath);
            }

            if (document.Receipt != null)
            {
                SchoolDocumentsPdf.WriteReceipt(document.Receipt, fontPath, pdfPath);
                return;
            }

            if (document.Statement != null)
            {
                SchoolDocumentsPdf.WriteStatement(document.Statement, fontPath, pdfPath);
                return;
            }

            if (document.Progress != null)
            {
                SchoolDocumentsPdf.WriteProgress(document.Progress, fontPath, pdfPath);
                return;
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
                                column.Item().PaddingTop(8).Element(container => RowsTable(container, document, text));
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
            // A name with a character no bundled font has (an emoji…) prints a blank box instead of failing the whole document.
            QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
            lock (Gate)
            {
                // Once per folder: the app always uses its fonts folder; tests may use another.
                var directory = Path.GetDirectoryName(Path.GetFullPath(fontPath)) ?? "";
                if (Registered.Add(directory))
                {
                    QuestPDF.Drawing.FontManager.RegisterFontFromFile(fontPath);
                    // The interface faces, when they sit next to the Arabic font (the app's fonts folder).
                    HasOverpass |= RegisterAll(directory, "Overpass-*.ttf");
                    HasKufi |= RegisterAll(directory, "NotoKufiArabic-*.ttf");
                }
            }
        }

        internal static bool HasOverpass { get; private set; }

        internal static bool HasKufi { get; private set; }

        /// <summary>Body faces in fallback order: Latin first in French, Arabic first in Arabic.</summary>
        internal static string[] BodyFaces(bool arabic)
        {
            var faces = new System.Collections.Generic.List<string>();
            if (arabic)
            {
                faces.Add(FontFamilyName);
            }

            if (HasOverpass)
            {
                faces.Add("Overpass");
            }

            if (!arabic)
            {
                faces.Add(FontFamilyName);
            }

            return faces.ToArray();
        }

        /// <summary>Heading faces: Kufi for Arabic titles when bundled, as on screen.</summary>
        internal static string[] HeadingFaces(bool arabic)
        {
            if (arabic && HasKufi)
            {
                var faces = new System.Collections.Generic.List<string> { "Noto Kufi Arabic" };
                faces.AddRange(BodyFaces(true));
                return faces.ToArray();
            }

            return BodyFaces(arabic);
        }

        private static bool RegisterAll(string directory, string pattern)
        {
            if (directory.Length == 0 || !Directory.Exists(directory))
            {
                return false;
            }

            var files = Directory.GetFiles(directory, pattern);
            foreach (var file in files)
            {
                QuestPDF.Drawing.FontManager.RegisterFontFromFile(file);
            }

            return files.Length > 0;
        }

        /// <summary>The rows as a ruled table: a dark header, one line per row, text a size down so wide sheets fit.</summary>
        private static void RowsTable(IContainer container, PrintableDocument document, Func<string, string> text)
        {
            var count = Math.Max(document.ColumnKeys.Count, 1);
            container.DefaultTextStyle(style => style.FontSize(9)).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    for (var index = 0; index < count; index++)
                    {
                        columns.RelativeColumn();
                    }
                });
                table.Header(header =>
                {
                    foreach (var caption in Captions(document.ColumnKeys, text))
                    {
                        header.Cell().Background("#111827").PaddingVertical(4).PaddingHorizontal(4).Text(caption).FontColor("#FFFFFF").Bold();
                    }
                });
                foreach (var row in document.Rows)
                {
                    for (var index = 0; index < count; index++)
                    {
                        var value = index < row.Length ? row[index] ?? "" : "";
                        table.Cell().BorderBottom(0.5f).BorderColor("#D1D5DB").PaddingVertical(3).PaddingHorizontal(4).Text(value);
                    }
                }
            });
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
