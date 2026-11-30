using System;
using System.IO;
using AutoEcole.Application;
using Serilog;

namespace AutoEcole.Data.Sqlite
{
    public static class FoundationStartup
    {
        public static StartupReport Run(string dataDirectory, bool leaveLoggerOpen)
        {
            var paths = DataPaths.FromRoot(dataDirectory);
            paths.EnsureDirectories();
            var logFile = Path.Combine(paths.LogDirectory, "autoecole.log");
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.File(logFile)
                .CreateLogger();

            try
            {
                new SqliteMigrator(paths.DatabaseFile).MigrateUp();
                Log.Information("Database ready at {DatabaseFile}", paths.DatabaseFile);
                return StartupReport.Ok(paths.DatabaseFile, logFile);
            }
            catch (Exception exception)
            {
                Log.Fatal(exception, "Database migration failed");
                return StartupReport.Failed(paths.DatabaseFile, logFile, exception.Message);
            }
            finally
            {
                if (!leaveLoggerOpen)
                {
                    Log.CloseAndFlush();
                }
            }
        }
    }
}
