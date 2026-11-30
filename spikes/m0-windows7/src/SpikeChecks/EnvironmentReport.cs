using System;
using System.Runtime.InteropServices;
using System.Text;

namespace AutoEcole.Spike.M0
{
    public static class EnvironmentReport
    {
        public static string Describe()
        {
            var report = new StringBuilder();
            report.AppendLine("OSDescription=" + RuntimeInformation.OSDescription);
            report.AppendLine("OSArchitecture=" + RuntimeInformation.OSArchitecture);
            report.AppendLine("ProcessArchitecture=" + RuntimeInformation.ProcessArchitecture);
            report.AppendLine("FrameworkDescription=" + RuntimeInformation.FrameworkDescription);
            report.AppendLine("OSVersion=" + Environment.OSVersion);
            report.AppendLine("Is64BitOperatingSystem=" + Environment.Is64BitOperatingSystem);
            report.AppendLine("Is64BitProcess=" + Environment.Is64BitProcess);
            return report.ToString();
        }
    }
}
