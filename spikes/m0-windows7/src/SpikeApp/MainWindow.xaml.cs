using System;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace AutoEcole.Spike.M0
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            var fontPath = FontPath();
            var fontDirectory = Path.GetDirectoryName(fontPath);
            if (!string.IsNullOrEmpty(fontDirectory) && File.Exists(fontPath))
            {
                if (!fontDirectory.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                {
                    fontDirectory += Path.DirectorySeparatorChar;
                }

                FontFamily = new FontFamily(new Uri(fontDirectory, UriKind.Absolute), "./#Noto Naskh Arabic");
            }
        }

        private void RunChecks_Click(object sender, RoutedEventArgs e)
        {
            var reportPath = RunChecks();
            ReportBox.Text = File.ReadAllText(reportPath);
        }

        public string RunChecks()
        {
            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            var report = SpikeReport.Create(
                FontPath(),
                Path.Combine(baseDirectory, "m0-spike.db"),
                Path.Combine(baseDirectory, "m0-arabic.pdf"));
            var reportPath = Path.Combine(baseDirectory, "m0-report.txt");
            File.WriteAllText(reportPath, report);
            return reportPath;
        }

        private static string FontPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts", "NotoNaskhArabic-Regular.ttf");
        }
    }
}
