using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;

namespace AutoEcole.Desktop
{
    public partial class App : System.Windows.Application
    {
        private const string SingleInstance = "AutoEcoleManager";

        private static Mutex? _instance;

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            var backupOnly = Has(e.Args, "--pre-upgrade-backup");
            var createdNew = false;
            _instance = new Mutex(true, SingleInstance, out createdNew);
            if (!createdNew)
            {
                if (backupOnly)
                {
                    Shutdown(2);
                    return;
                }

                MessageBox.Show("AutoEcoleManager est déjà ouvert." + Environment.NewLine + "AutoEcoleManager مفتوح بالفعل.");
                Shutdown(0);
                return;
            }

            var paths = DataPaths.Resolve();
            var report = FoundationStartup.Run(paths.Root, leaveLoggerOpen: !backupOnly);
            if (!report.Succeeded)
            {
                if (!backupOnly)
                {
                    MessageBox.Show(report.Detail, "AutoEcoleManager");
                }

                Shutdown(1);
                return;
            }

            if (backupOnly)
            {
                var code = 0;
                try
                {
                    if (File.Exists(paths.DatabaseFile))
                    {
                        var editor = new BackupEditor(new SqliteBackupStore(paths.DatabaseFile), paths);
                        var created = editor.Create(BackupKinds.PreUpgrade, "", DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
                        code = created.Errors.Count == 0 && File.Exists(created.Path) ? 0 : 1;
                    }
                }
                catch (Exception)
                {
                    code = 1;
                }

                Shutdown(code);
                return;
            }

            var store = new SqliteSchoolStore(paths.DatabaseFile);
            var language = store.Get("ui.language");
            var window = new ShellWindow(paths, TextCatalog.Load(string.IsNullOrEmpty(language) ? "fr" : language!));
            window.Show();
        }

        private static bool Has(string[] args, string name)
        {
            return args.Any(arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
