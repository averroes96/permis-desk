using AutoEcole.Application;
using AutoEcole.Documents;
using Xunit;

namespace AutoEcole.Documents.Tests;

public class ArabicReceiptPdfTests
{
    [Fact]
    public void An_Arabic_receipt_pdf_embeds_the_Noto_font()
    {
        var catalog = TextCatalog.Load("ar");
        var document = new PrintableDocument
        {
            Kind = DocumentKinds.Receipt,
            TitleKey = "doc.receipt",
            Number = "REC-1",
            Language = "ar",
            RightToLeft = true,
            School = new SchoolHeading
            {
                Name = "École El Amel",
                AddressLine = "12 rue des Frères",
                Commune = "Oran",
                Wilaya = "وهران",
                Phone = "041000000"
            },
            AmountMinor = 50000,
            BalanceMinor = 100000
        };
        document.Fields.Add(new PrintField { CaptionKey = "doc.candidate", Value = "Amine Benali" });
        document.Fields.Add(new PrintField { CaptionKey = "doc.arabicName", Value = "أمين بن علي" });
        var path = Path.Combine(Path.GetTempPath(), "autoecole-receipt-" + Guid.NewGuid().ToString("N") + ".pdf");
        var font = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "spikes", "m0-windows7", "fonts", "NotoNaskhArabic-Regular.ttf"));

        QuestPdfDocuments.Write(document, catalog.Get, font, path);

        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 5);
        Assert.Equal((byte)'%', bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'D', bytes[2]);
        Assert.Equal((byte)'F', bytes[3]);
        Assert.Contains("Noto", System.Text.Encoding.ASCII.GetString(bytes));
    }
}
