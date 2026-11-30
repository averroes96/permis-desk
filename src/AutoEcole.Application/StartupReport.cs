namespace AutoEcole.Application
{
    public sealed class StartupReport
    {
        private StartupReport(bool succeeded, string databaseFile, string logFile, string detail)
        {
            Succeeded = succeeded;
            DatabaseFile = databaseFile;
            LogFile = logFile;
            Detail = detail;
        }

        public bool Succeeded { get; }

        public string DatabaseFile { get; }

        public string LogFile { get; }

        public string Detail { get; }

        public static StartupReport Ok(string databaseFile, string logFile)
        {
            return new StartupReport(true, databaseFile, logFile, "Ready");
        }

        public static StartupReport Failed(string databaseFile, string logFile, string detail)
        {
            return new StartupReport(false, databaseFile, logFile, detail);
        }
    }
}
