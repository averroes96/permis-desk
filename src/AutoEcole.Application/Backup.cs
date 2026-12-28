using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AutoEcole.Application
{
    public static class BackupKinds
    {
        public const string Daily = "automatic_daily";
        public const string Weekly = "automatic_weekly";
        public const string Monthly = "automatic_monthly";
        public const string Manual = "manual";
        public const string PreRestore = "pre_restore";
        public const string PreUpgrade = "pre_upgrade";

        public static bool IsAutomatic(string kind)
        {
            return kind == Daily || kind == Weekly || kind == Monthly;
        }
    }

    public sealed class BackupRow
    {
        public string Id { get; set; } = "";

        public string Kind { get; set; } = "";

        public string Path { get; set; } = "";

        public long SizeBytes { get; set; }

        public string Sha256 { get; set; } = "";

        public string CreatedAt { get; set; } = "";

        public string? VerifiedAt { get; set; }
    }

    public sealed class BackupResult
    {
        public string Path { get; set; } = "";

        public string Sha256 { get; set; } = "";

        public long SizeBytes { get; set; }

        public bool SameDisk { get; set; }

        public string SafetyPath { get; set; } = "";

        public List<string> Errors { get; } = new List<string>();
    }

    public sealed class BackupHealth
    {
        /// <summary>yyyy-MM-ddTHH:mm:ss of the newest backup on record, or empty.</summary>
        public string LastSuccessAt { get; set; } = "";

        /// <summary>When the last automatic or manual backup failed; empty when the last one worked.</summary>
        public string FailedAt { get; set; } = "";

        /// <summary>backup.failure.folder or backup.failure.other.</summary>
        public string FailureKey { get; set; } = "";

        public string Folder { get; set; } = "";

        public bool Failed => FailedAt.Length > 0;
    }

    /// <summary>How many backups of each kind are kept.</summary>
    public sealed class BackupRetention
    {
        public int Daily { get; set; }

        public int Weekly { get; set; }

        public int Monthly { get; set; }
    }

    public interface IBackupStore
    {
        void SnapshotDatabase(string destinationFile);

        void PrepareForReplace();

        string Setting(string key);

        void SetSetting(string key, string value);

        IReadOnlyList<BackupRow> Records();

        void Insert(BackupRow row);

        void Delete(string id);

        void WriteAudit(string userId, string entityId, string summary, string createdAt);
    }

    public static class BackupRules
    {
        public static string DiskKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return "";
            }

            var trimmed = path.Trim();
            if (trimmed.Length >= 2 && trimmed[1] == ':')
            {
                return char.ToUpperInvariant(trimmed[0]).ToString();
            }

            return Path.GetPathRoot(trimmed) ?? "";
        }

        public static bool OnlyOnSystemDisk(string dataRoot, IEnumerable<string> backupPaths)
        {
            var dataDisk = DiskKey(dataRoot);
            var paths = new List<string>();
            foreach (var path in backupPaths)
            {
                if (!string.IsNullOrWhiteSpace(path))
                {
                    paths.Add(path);
                }
            }

            if (paths.Count == 0)
            {
                return true;
            }

            foreach (var path in paths)
            {
                if (!string.Equals(DiskKey(path), dataDisk, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        public static IReadOnlyList<string> Due(DateTime localNow, IReadOnlyList<BackupRow> rows)
        {
            var due = new List<string>();
            var day = localNow.ToString("yyyy-MM-dd");
            var month = localNow.ToString("yyyy-MM");
            var weekStart = localNow.Date.AddDays(-7).ToString("yyyy-MM-dd");
            if (!rows.Any(row => row.Kind == BackupKinds.Daily && row.CreatedAt.StartsWith(day, StringComparison.Ordinal)))
            {
                due.Add(BackupKinds.Daily);
            }

            if (!rows.Any(row => row.Kind == BackupKinds.Weekly && string.CompareOrdinal(row.CreatedAt, weekStart) >= 0))
            {
                due.Add(BackupKinds.Weekly);
            }

            if (!rows.Any(row => row.Kind == BackupKinds.Monthly && row.CreatedAt.StartsWith(month, StringComparison.Ordinal)))
            {
                due.Add(BackupKinds.Monthly);
            }

            return due;
        }

        public static IReadOnlyList<BackupRow> Expired(IReadOnlyList<BackupRow> rows, string kind, int keep)
        {
            if (!BackupKinds.IsAutomatic(kind) || keep < 1)
            {
                return new BackupRow[0];
            }

            return rows
                .Where(row => row.Kind == kind)
                .OrderByDescending(row => row.CreatedAt, StringComparer.Ordinal)
                .Skip(keep)
                .ToList();
        }
    }

    public sealed class BackupException : Exception
    {
        public BackupException(string key)
            : base(key)
        {
            Key = key;
        }

        public string Key { get; }
    }

    public sealed class BackupEditor
    {
        private readonly IBackupStore _store;
        private readonly DataPaths _paths;

        public BackupEditor(IBackupStore store, DataPaths paths)
        {
            _store = store;
            _paths = paths;
        }

        public BackupResult Create(string kind, string password, string createdAt)
        {
            var staging = Path.Combine(Path.GetTempPath(), "autoecole-backup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                var databaseDirectory = Path.Combine(staging, "Database");
                Directory.CreateDirectory(databaseDirectory);
                _store.SnapshotDatabase(Path.Combine(databaseDirectory, "autoecole.db"));
                CopyTree(Path.Combine(_paths.Root, "Documents"), Path.Combine(staging, "Documents"));
                var licence = _paths.LicenceFile;
                if (File.Exists(licence))
                {
                    var licenceDirectory = Path.Combine(staging, "Licence");
                    Directory.CreateDirectory(licenceDirectory);
                    File.Copy(licence, Path.Combine(licenceDirectory, "licence.aem"), true);
                }

                WriteManifest(staging);
                var destination = Path.Combine(Destination(kind), FileName(kind, createdAt));
                Zip(staging, destination);
                if (!string.IsNullOrEmpty(password))
                {
                    var plain = File.ReadAllBytes(destination);
                    File.WriteAllBytes(destination, BackupCipher.Encrypt(plain, password));
                }

                var info = new FileInfo(destination);
                var row = new BackupRow
                {
                    Id = Guid.NewGuid().ToString(),
                    Kind = kind,
                    Path = destination,
                    SizeBytes = info.Length,
                    Sha256 = Sha256(destination),
                    CreatedAt = createdAt,
                    VerifiedAt = createdAt
                };
                _store.Insert(row);
                if (BackupKinds.IsAutomatic(kind))
                {
                    ApplyRetention(kind);
                }

                return Finish(destination, row.Sha256, row.SizeBytes);
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }
            }
        }

        /// <summary>
        /// The automatic backups that are due. A failure (the USB key unplugged, a full disk) is kept in the settings
        /// so the home screen and Paramètres can show it; the next backup that works clears it.
        /// </summary>
        public IReadOnlyList<BackupResult> RunScheduled(DateTime localNow)
        {
            var stamp = localNow.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
            var results = new List<BackupResult>();
            foreach (var kind in BackupRules.Due(localNow, _store.Records()))
            {
                var result = CreateSafely(kind, "", stamp);
                results.Add(result);
                if (result.Errors.Count > 0)
                {
                    break;
                }
            }

            return results;
        }

        /// <summary>Like <see cref="Create"/>, but a disk or folder problem comes back as an error and is remembered.</summary>
        public BackupResult CreateSafely(string kind, string password, string createdAt)
        {
            try
            {
                var result = Create(kind, password, createdAt);
                _store.SetSetting(FailedAtKey, "");
                _store.SetSetting(FailureKey, "");
                return result;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException || exception is ArgumentException)
            {
                var key = exception is IOException || exception is UnauthorizedAccessException ? "backup.failure.folder" : "backup.failure.other";
                _store.SetSetting(FailedAtKey, createdAt);
                _store.SetSetting(FailureKey, key);
                var failed = new BackupResult();
                failed.Errors.Add(key);
                return failed;
            }
        }

        /// <summary>The last backup that worked, and the failure since then if there is one.</summary>
        public BackupHealth Health()
        {
            var records = _store.Records();
            return new BackupHealth
            {
                LastSuccessAt = records.Select(row => row.CreatedAt).OrderByDescending(at => at, StringComparer.Ordinal).FirstOrDefault() ?? "",
                FailedAt = _store.Setting(FailedAtKey) ?? "",
                FailureKey = _store.Setting(FailureKey) ?? "",
                Folder = SettingFolder()
            };
        }

        public BackupRetention Retention()
        {
            return new BackupRetention
            {
                Daily = Keep(BackupKinds.Daily),
                Weekly = Keep(BackupKinds.Weekly),
                Monthly = Keep(BackupKinds.Monthly)
            };
        }

        public const string FailedAtKey = "backup.failed_at";

        public const string FailureKey = "backup.failure";

        public IReadOnlyList<BackupRow> List()
        {
            return _store.Records();
        }

        public bool WarnSameDisk()
        {
            var paths = new List<string>();
            if (File.Exists(_paths.DatabaseFile))
            {
                foreach (var row in _store.Records())
                {
                    paths.Add(row.Path);
                }
            }

            paths.Add(SettingFolder());
            return BackupRules.OnlyOnSystemDisk(_paths.Root, paths);
        }

        public void ChangeFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            _store.SetSetting("backup.folder", folder.Trim());
        }

        public BackupResult Restore(string archivePath, string password, string userId, string restoredAt)
        {
            var result = new BackupResult();
            if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
            {
                result.Errors.Add("backup.missing");
                return result;
            }

            var full = Path.GetFullPath(archivePath);
            if (File.Exists(_paths.DatabaseFile))
            {
                foreach (var row in _store.Records())
                {
                    if (string.Equals(row.Path, full, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(row.Sha256, Sha256(full), StringComparison.OrdinalIgnoreCase))
                    {
                        result.Errors.Add("backup.checksum");
                        return result;
                    }
                }
            }

            var safety = "";
            if (File.Exists(_paths.DatabaseFile))
            {
                var safetyResult = Create(BackupKinds.PreRestore, "", restoredAt);
                safety = safetyResult.Path;
                result.SafetyPath = safety;
            }

            var quarantine = Quarantine();
            var extracted = Path.Combine(Path.GetTempPath(), "autoecole-restore-" + Guid.NewGuid().ToString("N"));
            try
            {
                Extract(full, password, extracted);
                Verify(extracted);
                CopyIntoPlace(extracted);
                if (!string.IsNullOrEmpty(userId))
                {
                    _store.WriteAudit(userId, Path.GetFileName(full), "{\"path\":\"" + full.Replace("\\", "\\\\") + "\"}", restoredAt);
                }

                result.Path = full;
                return result;
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(safety) && File.Exists(safety))
                {
                    var safetyExtract = Path.Combine(Path.GetTempPath(), "autoecole-safety-" + Guid.NewGuid().ToString("N"));
                    try
                    {
                        Extract(safety, "", safetyExtract);
                        CopyIntoPlace(safetyExtract);
                    }
                    finally
                    {
                        if (Directory.Exists(safetyExtract))
                        {
                            Directory.Delete(safetyExtract, true);
                        }
                    }
                }

                result.Errors.Add(ex is BackupException backup ? backup.Key : "backup.incomplete");
                return result;
            }
            finally
            {
                if (Directory.Exists(extracted))
                {
                    Directory.Delete(extracted, true);
                }

                if (!string.IsNullOrEmpty(quarantine) && Directory.Exists(quarantine))
                {
                    Directory.Delete(quarantine, true);
                }
            }
        }

        private BackupResult Finish(string path, string sha, long size)
        {
            var paths = new List<string> { path, SettingFolder() };
            foreach (var row in _store.Records())
            {
                paths.Add(row.Path);
            }

            return new BackupResult
            {
                Path = path,
                Sha256 = sha,
                SizeBytes = size,
                SameDisk = BackupRules.OnlyOnSystemDisk(_paths.Root, paths)
            };
        }

        private void ApplyRetention(string kind)
        {
            var keep = Keep(kind);
            foreach (var row in BackupRules.Expired(_store.Records(), kind, keep))
            {
                if (File.Exists(row.Path))
                {
                    File.Delete(row.Path);
                }

                _store.Delete(row.Id);
            }
        }

        private int Keep(string kind)
        {
            var key = kind == BackupKinds.Weekly
                ? "backup.weekly_retention"
                : kind == BackupKinds.Monthly
                    ? "backup.monthly_retention"
                    : "backup.daily_retention";
            var raw = _store.Setting(key);
            if (int.TryParse(raw, out var value) && value > 0)
            {
                return value;
            }

            return kind == BackupKinds.Weekly ? 4 : kind == BackupKinds.Monthly ? 12 : 7;
        }

        private string SettingFolder()
        {
            var folder = "";
            if (File.Exists(_paths.DatabaseFile))
            {
                folder = _store.Setting("backup.folder") ?? "";
            }

            if (string.IsNullOrWhiteSpace(folder))
            {
                folder = Path.Combine(_paths.Root, "Backups");
            }

            return folder;
        }

        private string Destination(string kind)
        {
            var leaf = kind == BackupKinds.Manual ? "Manual" : "Automatic";
            var directory = Path.Combine(SettingFolder(), leaf);
            Directory.CreateDirectory(directory);
            return directory;
        }

        private static string FileName(string kind, string createdAt)
        {
            var stamp = createdAt.Replace(":", "").Replace("-", "");
            return "AEM-" + kind + "-" + stamp + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".aembak";
        }

        private string Quarantine()
        {
            if (!File.Exists(_paths.DatabaseFile))
            {
                return "";
            }

            _store.PrepareForReplace();
            var folder = Path.Combine(Path.GetTempPath(), "autoecole-quarantine-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var file = _paths.DatabaseFile + suffix;
                if (File.Exists(file))
                {
                    File.Move(file, Path.Combine(folder, Path.GetFileName(file)));
                }
            }

            return folder;
        }

        private void CopyIntoPlace(string extractedRoot)
        {
            _store.PrepareForReplace();
            var databaseDirectory = Path.GetDirectoryName(_paths.DatabaseFile) ?? _paths.Root;
            Directory.CreateDirectory(databaseDirectory);
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var file = _paths.DatabaseFile + suffix;
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }

            File.Copy(Path.Combine(extractedRoot, "Database", "autoecole.db"), _paths.DatabaseFile, true);
            var documents = Path.Combine(_paths.Root, "Documents");
            if (Directory.Exists(documents))
            {
                Directory.Delete(documents, true);
            }

            CopyTree(Path.Combine(extractedRoot, "Documents"), documents);
            var licence = Path.Combine(extractedRoot, "Licence", "licence.aem");
            if (File.Exists(licence))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_paths.LicenceFile) ?? _paths.Root);
                File.Copy(licence, _paths.LicenceFile, true);
            }
        }

        private static void WriteManifest(string root)
        {
            var files = new List<ManifestFile>();
            foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                var relative = Relative(root, file);
                if (relative == "manifest.json")
                {
                    continue;
                }

                files.Add(new ManifestFile { Path = relative, Sha256 = Sha256(file) });
            }

            var manifest = new Manifest { Format = 1, Files = files };
            var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            File.WriteAllText(Path.Combine(root, "manifest.json"), json, Encoding.UTF8);
        }

        private static void Verify(string root)
        {
            var manifestPath = Path.Combine(root, "manifest.json");
            if (!File.Exists(manifestPath))
            {
                throw new BackupException("backup.incomplete");
            }

            var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifestPath, Encoding.UTF8), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            if (manifest == null || manifest.Format != 1 || manifest.Files == null)
            {
                throw new BackupException("backup.incomplete");
            }

            var hasDatabase = false;
            foreach (var file in manifest.Files)
            {
                var target = Path.Combine(root, (file.Path ?? "").Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(target))
                {
                    throw new BackupException("backup.incomplete");
                }

                if (!string.Equals(Sha256(target), file.Sha256 ?? "", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BackupException("backup.checksum");
                }

                if (string.Equals(file.Path, "Database/autoecole.db", StringComparison.OrdinalIgnoreCase))
                {
                    hasDatabase = true;
                }
            }

            if (!hasDatabase)
            {
                throw new BackupException("backup.incomplete");
            }
        }

        private static void Zip(string root, string destination)
        {
            if (File.Exists(destination))
            {
                File.Delete(destination);
            }

            using (var stream = File.Create(destination))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    var entry = zip.CreateEntry(Relative(root, file), CompressionLevel.Optimal);
                    using (var input = File.OpenRead(file))
                    using (var output = entry.Open())
                    {
                        input.CopyTo(output);
                    }
                }
            }
        }

        private static void Extract(string archive, string password, string destination)
        {
            Directory.CreateDirectory(destination);
            var bytes = BackupCipher.Unwrap(File.ReadAllBytes(archive), password);
            var zipPath = Path.Combine(destination, "_archive.zip");
            File.WriteAllBytes(zipPath, bytes);
            using (var stream = File.OpenRead(zipPath))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var root = Path.GetFullPath(destination);
                foreach (var entry in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        continue;
                    }

                    var relative = entry.FullName.Replace('\\', '/');
                    if (relative.Contains(".."))
                    {
                        throw new BackupException("backup.incomplete");
                    }

                    var target = Path.GetFullPath(Path.Combine(destination, relative.Replace('/', Path.DirectorySeparatorChar)));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new BackupException("backup.incomplete");
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(target) ?? destination);
                    using (var input = entry.Open())
                    using (var output = File.Create(target))
                    {
                        input.CopyTo(output);
                    }
                }
            }

            File.Delete(zipPath);
        }

        private static void CopyTree(string source, string destination)
        {
            if (!Directory.Exists(source))
            {
                return;
            }

            Directory.CreateDirectory(destination);
            foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            {
                Directory.CreateDirectory(Path.Combine(destination, Relative(source, directory).Replace('/', Path.DirectorySeparatorChar)));
            }

            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(destination, Relative(source, file).Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target) ?? destination);
                File.Copy(file, target, true);
            }
        }

        private static string Relative(string root, string path)
        {
            var prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var relative = path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? path.Substring(prefix.Length) : path;
            return relative.Replace('\\', '/');
        }

        private static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            }
        }

        private sealed class Manifest
        {
            public int Format { get; set; }

            public List<ManifestFile> Files { get; set; } = new List<ManifestFile>();
        }

        private sealed class ManifestFile
        {
            public string Path { get; set; } = "";

            public string Sha256 { get; set; } = "";
        }
    }

    public static class BackupCipher
    {
        private static readonly byte[] Magic = { (byte)'A', (byte)'E', (byte)'M', (byte)'B' };

        public static byte[] Encrypt(byte[] plain, string password)
        {
            var salt = new byte[16];
            var iv = new byte[16];
            using (var random = RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
                random.GetBytes(iv);
            }

            byte[] cipher;
            using (var aes = Aes.Create())
            {
                aes.Key = Derive(password, salt);
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (var encryptor = aes.CreateEncryptor())
                {
                    cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
                }
            }

            var output = new byte[4 + 1 + 16 + 16 + cipher.Length];
            Buffer.BlockCopy(Magic, 0, output, 0, 4);
            output[4] = 1;
            Buffer.BlockCopy(salt, 0, output, 5, 16);
            Buffer.BlockCopy(iv, 0, output, 21, 16);
            Buffer.BlockCopy(cipher, 0, output, 37, cipher.Length);
            return output;
        }

        public static byte[] Unwrap(byte[] stored, string password)
        {
            if (stored.Length >= 2 && stored[0] == 0x50 && stored[1] == 0x4B)
            {
                return stored;
            }

            if (stored.Length < 37 || stored[0] != Magic[0] || stored[1] != Magic[1] || stored[2] != Magic[2] || stored[3] != Magic[3])
            {
                throw new BackupException("backup.incomplete");
            }

            if (string.IsNullOrEmpty(password))
            {
                throw new BackupException("backup.passwordWrong");
            }

            var salt = new byte[16];
            var iv = new byte[16];
            Buffer.BlockCopy(stored, 5, salt, 0, 16);
            Buffer.BlockCopy(stored, 21, iv, 0, 16);
            var cipher = new byte[stored.Length - 37];
            Buffer.BlockCopy(stored, 37, cipher, 0, cipher.Length);
            try
            {
                byte[] plain;
                using (var aes = Aes.Create())
                {
                    aes.Key = Derive(password, salt);
                    aes.IV = iv;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    using (var decryptor = aes.CreateDecryptor())
                    {
                        plain = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
                    }
                }

                if (plain.Length < 2 || plain[0] != 0x50 || plain[1] != 0x4B)
                {
                    throw new BackupException("backup.passwordWrong");
                }

                return plain;
            }
            catch (BackupException)
            {
                throw;
            }
            catch (CryptographicException)
            {
                throw new BackupException("backup.passwordWrong");
            }
        }

        private static byte[] Derive(string password, byte[] salt)
        {
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(password)))
            {
                var length = 32;
                var hashLength = hmac.HashSize / 8;
                var blocks = (int)Math.Ceiling(length / (double)hashLength);
                var output = new byte[blocks * hashLength];
                for (var block = 1; block <= blocks; block++)
                {
                    var mixed = Block(hmac, salt, 100000, block);
                    Buffer.BlockCopy(mixed, 0, output, (block - 1) * hashLength, mixed.Length);
                }

                return output;
            }
        }

        private static byte[] Block(HMACSHA256 hmac, byte[] salt, int iterations, int blockIndex)
        {
            var input = new byte[salt.Length + 4];
            Buffer.BlockCopy(salt, 0, input, 0, salt.Length);
            input[salt.Length] = (byte)(blockIndex >> 24);
            input[salt.Length + 1] = (byte)(blockIndex >> 16);
            input[salt.Length + 2] = (byte)(blockIndex >> 8);
            input[salt.Length + 3] = (byte)blockIndex;
            var current = hmac.ComputeHash(input);
            var result = (byte[])current.Clone();
            for (var iteration = 1; iteration < iterations; iteration++)
            {
                current = hmac.ComputeHash(current);
                for (var index = 0; index < result.Length; index++)
                {
                    result[index] ^= current[index];
                }
            }

            return result;
        }
    }
}
