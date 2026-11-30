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
            if (!report.Succeeded)
            {
                MessageBox.Show(report.Detail, "AutoEcoleManager");
                Shutdown(1);
                return;
            }

            var store = new SqliteSchoolStore(paths.DatabaseFile);
            var language = store.Get("ui.language");
            var window = new ShellWindow(paths, TextCatalog.Load(string.IsNullOrEmpty(language) ? "fr" : language!));
            window.Show();
        }
    }
}
