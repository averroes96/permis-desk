using System;
using System.IO;

namespace AutoEcole.Application
{
    public sealed class DataPaths
    {
        public const string EnvironmentVariable = "AUTOECOLE_DATA_DIRECTORY";
        public const string WindowsDefaultRoot = @"C:\ProgramData\AutoEcoleManager";

        private DataPaths(string root)
        {
            Root = root;
        }

        public string Root { get; }

        public string DatabaseFile => Path.Combine(Root, "Database", "autoecole.db");

        public string LogDirectory => Path.Combine(Root, "Logs");

        public string LicenceFile => Path.Combine(Root, "Licence", "licence.aem");

        public static DataPaths FromRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                throw new ArgumentException("A data directory is required.", nameof(root));
            }

            return new DataPaths(Path.GetFullPath(root));
        }

        public static DataPaths Resolve()
        {
            var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return FromRoot(configured);
            }

            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                return FromRoot(WindowsDefaultRoot);
            }

            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return FromRoot(Path.Combine(local, "AutoEcoleManager"));
        }

        public void EnsureDirectories()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DatabaseFile) ?? Root);
            Directory.CreateDirectory(LogDirectory);
            Directory.CreateDirectory(Path.Combine(Root, "Documents", "Candidates"));
            Directory.CreateDirectory(Path.Combine(Root, "Documents", "Receipts"));
            Directory.CreateDirectory(Path.Combine(Root, "Documents", "Generated"));
            Directory.CreateDirectory(Path.Combine(Root, "Backups", "Automatic"));
            Directory.CreateDirectory(Path.Combine(Root, "Backups", "Manual"));
            Directory.CreateDirectory(Path.Combine(Root, "Licence"));
        }
    }
}
