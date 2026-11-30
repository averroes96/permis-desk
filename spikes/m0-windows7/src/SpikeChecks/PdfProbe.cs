using System;
using System.IO;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AutoEcole.Spike.M0
{
    public static class PdfProbe
    {
        public const string ArabicParagraph = "مدرسة تعليم السياقة — اختبار ويندوز 7";
        public const string FontFamilyName = "Noto Naskh Arabic";

        private static readonly object FontGate = new object();
        private static bool FontRegistered;

        public static CheckResult Run(string fontPath, string pdfPath)
        {
            try
            {
                if (!File.Exists(fontPath))
                {
                    return new CheckResult("questpdf", false, "Font file is missing: " + fontPath);
                }

                var directory = Path.GetDirectoryName(pdfPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                QuestPDF.Settings.License = LicenseType.Community;
                lock (FontGate)
                {
                    if (!FontRegistered)
                    {
                        FontManager.RegisterFontFromFile(fontPath);
                        FontRegistered = true;
                    }
                }

                Document.Create(container =>
                {
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(20, Unit.Millimetre);
                        page.DefaultTextStyle(style => style.FontFamily(FontFamilyName).FontSize(16));
                        page.Content()
                            .ContentFromRightToLeft()
                            .Column(column =>
                            {
                                column.Spacing(12);
                                column.Item().Text(ArabicParagraph);
                                column.Item().Text(text =>
                                {
                                    text.Span("المترشح: ");
                                    text.Span("Amine ");
                                    text.Span("بن علي");
                                });
                                column.Item().Text("المبلغ: 1500.00 DA");
                            });
                    });
                }).GeneratePdf(pdfPath);

                var bytes = File.ReadAllBytes(pdfPath);
                if (bytes.Length < 5 || bytes[0] != (byte)'%' || bytes[1] != (byte)'P' || bytes[2] != (byte)'D' || bytes[3] != (byte)'F')
                {
                    return new CheckResult("questpdf", false, "Output is not a PDF: " + pdfPath);
                }

                var contents = System.Text.Encoding.ASCII.GetString(bytes);
                if (contents.IndexOf("Noto", StringComparison.Ordinal) < 0)
                {
                    return new CheckResult("questpdf", false, "PDF was written but the Noto font name was not embedded: " + pdfPath);
                }

                return new CheckResult(
                    "questpdf",
                    true,
                    "Wrote a " + bytes.Length + " byte A4 PDF. Visual Arabic joining still has to be checked by opening the file. Path=" + pdfPath);
            }
            catch (Exception exception)
            {
                return new CheckResult("questpdf", false, exception.GetType().Name + ": " + exception.Message);
            }
        }
    }
}
