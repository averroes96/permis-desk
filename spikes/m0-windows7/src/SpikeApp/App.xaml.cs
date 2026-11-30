using System;
using System.IO;
using System.Windows;

namespace AutoEcole.Spike.M0
{
    public partial class App : Application
    {
        private void Application_Startup(object sender, StartupEventArgs e)
        {
            var window = new MainWindow();
            if (HasArgument(e.Args, "--run-checks"))
            {
                var reportPath = window.RunChecks();
                Console.WriteLine(reportPath);
                Shutdown(0);
                return;
            }

            window.Show();
        }

        private static bool HasArgument(string[] args, string name)
        {
            for (var index = 0; index < args.Length; index++)
            {
                if (string.Equals(args[index], name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
