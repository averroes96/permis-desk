using AutoEcole.Spike.M0;
using Xunit;

namespace AutoEcole.Spike.M0.Tests;

public class SpikeProbeTests
{
    [Fact]
    public void Sqlite_roundtrips_an_arabic_and_latin_name()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), "autoecole-m0-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            var result = SqliteProbe.Run(databasePath);

            Assert.True(result.Passed, result.Detail);
            Assert.True(File.Exists(databasePath));
        }
        finally
        {
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    [Fact]
    public void QuestPdf_writes_an_a4_pdf_that_embeds_the_arabic_font()
    {
        var directory = Path.Combine(Path.GetTempPath(), "autoecole-m0-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var fontPath = Path.Combine(AppContext.BaseDirectory, "NotoNaskhArabic-Regular.ttf");
            var pdfPath = Path.Combine(directory, "arabic.pdf");

            var result = PdfProbe.Run(fontPath, pdfPath);

            Assert.True(result.Passed, result.Detail);
            Assert.True(new FileInfo(pdfPath).Length > 1000);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Installer_script_requires_windows_7_sp1_and_shows_both_languages()
    {
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m0-setup.iss"));

        Assert.Contains("MinVersion=6.1sp1", script, StringComparison.Ordinal);
        Assert.Contains("Français :", script, StringComparison.Ordinal);
        Assert.Contains("العربية:", script, StringComparison.Ordinal);
        Assert.Contains("ndp48-x86-x64-allos-enu.exe", script, StringComparison.Ordinal);
        Assert.Contains("528040", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Environment_report_names_the_process_architecture()
    {
        var report = EnvironmentReport.Describe();

        Assert.Contains("ProcessArchitecture=", report, StringComparison.Ordinal);
        Assert.Contains("FrameworkDescription=", report, StringComparison.Ordinal);
    }
}
