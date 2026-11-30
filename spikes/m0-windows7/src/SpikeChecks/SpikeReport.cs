using System.Text;

namespace AutoEcole.Spike.M0
{
    public static class SpikeReport
    {
        public static string Create(string fontPath, string databasePath, string pdfPath)
        {
            var sqlite = SqliteProbe.Run(databasePath);
            var pdf = PdfProbe.Run(fontPath, pdfPath);
            var report = new StringBuilder();
            report.Append(EnvironmentReport.Describe());
            report.AppendLine("sqlite.passed=" + sqlite.Passed);
            report.AppendLine("sqlite.detail=" + sqlite.Detail);
            report.AppendLine("questpdf.passed=" + pdf.Passed);
            report.AppendLine("questpdf.detail=" + pdf.Detail);
            report.AppendLine("wpf.passed=manual");
            report.AppendLine("installer.passed=manual");
            report.AppendLine("net48install.passed=manual");
            return report.ToString();
        }
    }
}
