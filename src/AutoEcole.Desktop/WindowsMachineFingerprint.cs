using System;
using System.IO;
using System.Runtime.InteropServices;
using AutoEcole.Licensing;
using Microsoft.Win32;

namespace AutoEcole.Desktop
{
    public static class WindowsMachineFingerprint
    {
        public static string Read()
        {
            var guid = ReadMachineGuid();
            var serial = ReadSystemVolumeSerial();
            if (string.IsNullOrWhiteSpace(guid) || serial == null)
            {
                return "";
            }

            return MachineFingerprint.Compose(guid, serial.Value);
        }

        private static string ReadMachineGuid()
        {
            var views = new[] { RegistryView.Registry64, RegistryView.Registry32 };
            foreach (var view in views)
            {
                try
                {
                    using (var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                    {
                        var value = key?.GetValue("MachineGuid") as string;
                        if (!string.IsNullOrWhiteSpace(value))
                        {
                            return value ?? "";
                        }
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (System.Security.SecurityException)
                {
                }
            }

            return "";
        }

        private static uint? ReadSystemVolumeSerial()
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory);
            if (string.IsNullOrEmpty(root))
            {
                return null;
            }

            if (!GetVolumeInformation(root, null, 0, out var serial, out _, out _, null, 0))
            {
                return null;
            }

            return serial;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetVolumeInformation(
            string rootPathName,
            string? volumeNameBuffer,
            int volumeNameSize,
            out uint volumeSerialNumber,
            out uint maximumComponentLength,
            out uint fileSystemFlags,
            string? fileSystemNameBuffer,
            int fileSystemNameSize);
    }
}
