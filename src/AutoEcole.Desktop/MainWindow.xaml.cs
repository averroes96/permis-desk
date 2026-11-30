using System.Windows;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    public partial class MainWindow : Window
    {
        public MainWindow(StartupReport report)
        {
            InitializeComponent();
            StatusText.Text = report.Succeeded ? "Ready" : "Migration failed";
            DetailText.Text = report.Succeeded
                ? report.DatabaseFile
                : report.Detail + "\n" + report.DatabaseFile;
        }
    }
}
