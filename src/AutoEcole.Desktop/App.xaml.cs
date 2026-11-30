using System.Windows;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;

namespace AutoEcole.Desktop
{
    public partial class App : System.Windows.Application
    {
        private void Application_Startup(object sender, StartupEventArgs e)
        {
            var paths = DataPaths.Resolve();
            var report = FoundationStartup.Run(paths.Root, leaveLoggerOpen: true);
            new MainWindow(report).Show();
        }
    }
}
