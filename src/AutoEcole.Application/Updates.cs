using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AutoEcole.Application
{
    /// <summary>Checks the signature of a release's checksum file (see AutoEcole.Licensing.ReleaseSignature).</summary>
    public interface IReleaseVerifier
    {
        bool Verify(byte[] checksums, string signature);
    }

    /// <summary>Where releases are published (GitHub Releases). Both calls throw when the computer is offline.</summary>
    public interface IReleaseFeed
    {
        /// <summary>The JSON of the latest published release: drafts and pre-releases are never "latest".</summary>
        string LatestRelease();

        /// <summary>Writes the file at <paramref name="url"/> to <paramref name="path"/>.</summary>
        void Download(string url, string path);
    }

    public sealed class ReleaseAsset
    {
        public string Name { get; set; } = "";

        public string Url { get; set; } = "";

        public long Size { get; set; }
    }

    public sealed class ReleaseInfo
    {
        public string Tag { get; set; } = "";

        public Version Version { get; set; } = new Version(0, 0, 0);

        public bool IsDraft { get; set; }

        public bool IsPrerelease { get; set; }

        public List<ReleaseAsset> Assets { get; set; } = new List<ReleaseAsset>();
    }

    /// <summary>An update downloaded, its signature and checksum checked, waiting for the owner to install it.</summary>
    public sealed class ReadyUpdate
    {
        public ReadyUpdate(Version version, string setupPath, string sha256)
        {
            Version = version;
            SetupPath = setupPath;
            Sha256 = sha256;
        }

        public Version Version { get; }

        /// <summary>1.2.0</summary>
        public string VersionText => Version.ToString(3);

        public string SetupPath { get; }

        /// <summary>Lower-case hex, from the signed checksum file.</summary>
        public string Sha256 { get; }
    }

    public static class UpdateRules
    {
        public const string ChecksumsFile = "SHA256SUMS.txt";
        public const string SignatureFile = "SHA256SUMS.txt.sig";

        /// <summary>
        /// 1.2.0, v1.2.0, or 1.2.0+commit: a release. A version with a suffix (0.0.0-5b90704, a build of main or of a branch) is
        /// not one, and such a build never looks for updates.
        /// </summary>
        public static bool TryParseRelease(string text, out Version version)
        {
            version = new Version(0, 0, 0);
            var value = (text ?? "").Trim();
            var plus = value.IndexOf('+');
            if (plus >= 0)
            {
                value = value.Substring(0, plus);
            }

            if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(1);
            }

            var parts = value.Split('.');
            if (parts.Length != 3)
            {
                return false;
            }

            var numbers = new int[3];
            for (var index = 0; index < 3; index++)
            {
                if (parts[index].Length == 0 || parts[index].Length > 9 || !parts[index].All(character => character >= '0' && character <= '9'))
                {
                    return false;
                }

                numbers[index] = int.Parse(parts[index], CultureInfo.InvariantCulture);
            }

            version = new Version(numbers[0], numbers[1], numbers[2]);
            return true;
        }

        /// <summary>
        /// The version as shown to people: 1.2.0 for a release, 0.0.0-g5b90704 for a build of main. The commit after "+" that the
        /// build adds is left out: it says nothing to a school, and a build of main already names its commit.
        /// </summary>
        public static string DisplayVersion(string text)
        {
            var value = (text ?? "").Trim();
            var plus = value.IndexOf('+');
            if (plus >= 0)
            {
                value = value.Substring(0, plus);
            }

            return TryParseRelease(value, out var release) ? release.ToString(3) : value.Length > 0 ? value : "0.0.0";
        }

        /// <summary>The light setup the application downloads: no .NET or Visual C++ inside, a machine that updates has them.</summary>
        public static string PackageName(Version version, string arch)
        {
            return "AutoEcoleManager-Update-" + version.ToString(3) + "-" + arch + ".exe";
        }

        /// <summary>The release as GitHub's API gives it, or null when the JSON is not one.</summary>
        public static ReleaseInfo? ParseRelease(string json)
        {
            try
            {
                using (var document = JsonDocument.Parse(json ?? ""))
                {
                    var root = document.RootElement;
                    if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String)
                    {
                        return null;
                    }

                    if (!TryParseRelease(tag.GetString() ?? "", out var version))
                    {
                        return null;
                    }

                    var release = new ReleaseInfo
                    {
                        Tag = tag.GetString() ?? "",
                        Version = version,
                        IsDraft = Flag(root, "draft"),
                        IsPrerelease = Flag(root, "prerelease")
                    };
                    if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var asset in assets.EnumerateArray())
                        {
                            var name = Text(asset, "name");
                            var url = Text(asset, "browser_download_url");
                            if (name.Length == 0 || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            release.Assets.Add(new ReleaseAsset
                            {
                                Name = name,
                                Url = url,
                                Size = asset.TryGetProperty("size", out var size) && size.ValueKind == JsonValueKind.Number ? size.GetInt64() : 0
                            });
                        }
                    }

                    return release;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>"hash  name" lines (sha256sum and the release workflow write them so) → name: lower-case hash.</summary>
        public static Dictionary<string, string> ParseChecksums(string text)
        {
            var sums = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = raw.Trim().TrimStart('\uFEFF');
                var space = line.IndexOf(' ');
                if (space != 64)
                {
                    continue;
                }

                var hash = line.Substring(0, 64).ToLowerInvariant();
                var name = line.Substring(space).Trim().TrimStart('*');
                if (name.Length > 0 && hash.All(character => (character >= '0' && character <= '9') || (character >= 'a' && character <= 'f')))
                {
                    sums[name] = hash;
                }
            }

            return sums;
        }

        public static string Sha256(Stream stream)
        {
            using (var sha = SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(stream).Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
            }
        }

        private static bool Flag(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
        }

        private static string Text(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
        }
    }

    /// <summary>
    /// Finds a newer published release, downloads its light setup into a folder of its own and keeps it only when the vendor's
    /// signature of the checksums and the file's checksum both hold. Nothing is installed here: the owner decides when.
    /// Layout: <c>folder\1.2.0\</c> holds the setup, SHA256SUMS.txt and SHA256SUMS.txt.sig, so a download made yesterday is
    /// checked again from its own signed files before it is offered, even offline.
    /// </summary>
    public sealed class UpdateService
    {
        private readonly IReleaseFeed _feed;
        private readonly IReleaseVerifier _verifier;
        private readonly string _arch;
        private readonly string _folder;
        private readonly Version _current;

        public UpdateService(IReleaseFeed feed, IReleaseVerifier verifier, string currentVersion, string arch, string folder)
        {
            _feed = feed;
            _verifier = verifier;
            _arch = arch;
            _folder = folder;
            Enabled = UpdateRules.TryParseRelease(currentVersion, out _current);
        }

        /// <summary>False for a test build (0.0.0-commit): it is not on the release line and never updates itself.</summary>
        public bool Enabled { get; }

        public Version Current => _current;

        /// <summary>The newest download that is newer than this version and still checks out, or null.</summary>
        public ReadyUpdate? Ready()
        {
            if (!Enabled || !Directory.Exists(_folder))
            {
                return null;
            }

            foreach (var version in Downloaded().Where(version => version > _current).OrderByDescending(version => version))
            {
                var ready = Verified(version);
                if (ready != null)
                {
                    return ready;
                }
            }

            return null;
        }

        /// <summary>Removes the downloads of this version and older ones: they are installed, or overtaken.</summary>
        public void RemoveInstalled()
        {
            if (!Enabled || !Directory.Exists(_folder))
            {
                return;
            }

            foreach (var version in Downloaded().Where(version => version <= _current))
            {
                TryDelete(VersionFolder(version));
            }
        }

        /// <summary>
        /// Looks at the latest published release and downloads it when it is newer, signed, and its file matches. Returns what is
        /// ready to install (perhaps an earlier download), or null. Throws when the computer is offline.
        /// </summary>
        public ReadyUpdate? CheckAndDownload()
        {
            if (!Enabled)
            {
                return null;
            }

            var release = UpdateRules.ParseRelease(_feed.LatestRelease());
            if (release == null || release.IsDraft || release.IsPrerelease || release.Version <= _current)
            {
                return null;
            }

            var already = Verified(release.Version);
            if (already != null)
            {
                return already;
            }

            var packageName = UpdateRules.PackageName(release.Version, _arch);
            var package = release.Assets.FirstOrDefault(asset => asset.Name == packageName);
            var checksums = release.Assets.FirstOrDefault(asset => asset.Name == UpdateRules.ChecksumsFile);
            var signature = release.Assets.FirstOrDefault(asset => asset.Name == UpdateRules.SignatureFile);
            if (package == null || checksums == null || signature == null)
            {
                // Not signed yet (or not for this machine): such a release is never offered.
                return Ready();
            }

            var target = VersionFolder(release.Version);
            TryDelete(target);
            Directory.CreateDirectory(target);
            var kept = false;
            try
            {
                var checksumsPath = Path.Combine(target, UpdateRules.ChecksumsFile);
                var signaturePath = Path.Combine(target, UpdateRules.SignatureFile);
                _feed.Download(checksums.Url, checksumsPath);
                _feed.Download(signature.Url, signaturePath);
                var expected = SignedHash(checksumsPath, signaturePath, packageName);
                if (expected == null)
                {
                    return Ready();
                }

                var partial = Path.Combine(target, packageName + ".part");
                _feed.Download(package.Url, partial);
                string actual;
                using (var stream = File.OpenRead(partial))
                {
                    actual = UpdateRules.Sha256(stream);
                }

                if (actual != expected)
                {
                    return Ready();
                }

                File.Move(partial, Path.Combine(target, packageName));
                kept = true;
                return new ReadyUpdate(release.Version, Path.Combine(target, packageName), expected);
            }
            finally
            {
                if (!kept)
                {
                    TryDelete(target);
                }
            }
        }

        /// <summary>
        /// The setup, opened so nobody can change it, when its checksum still matches; null otherwise. Keep the stream open until the
        /// setup has started: the file checked is the file run.
        /// </summary>
        public FileStream? OpenVerified(ReadyUpdate update)
        {
            FileStream? stream = null;
            try
            {
                stream = new FileStream(update.SetupPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var hash = UpdateRules.Sha256(stream);
                if (hash == update.Sha256)
                {
                    return stream;
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            stream?.Dispose();
            return null;
        }

        private ReadyUpdate? Verified(Version version)
        {
            var target = VersionFolder(version);
            var packageName = UpdateRules.PackageName(version, _arch);
            var setup = Path.Combine(target, packageName);
            if (!File.Exists(setup))
            {
                return null;
            }

            var expected = SignedHash(Path.Combine(target, UpdateRules.ChecksumsFile), Path.Combine(target, UpdateRules.SignatureFile), packageName);
            if (expected == null)
            {
                return null;
            }

            var ready = new ReadyUpdate(version, setup, expected);
            using (var stream = OpenVerified(ready))
            {
                return stream == null ? null : ready;
            }
        }

        /// <summary>The package's checksum from the checksum file, when the vendor's signature of that file holds.</summary>
        private string? SignedHash(string checksumsPath, string signaturePath, string packageName)
        {
            if (!File.Exists(checksumsPath) || !File.Exists(signaturePath))
            {
                return null;
            }

            var bytes = File.ReadAllBytes(checksumsPath);
            if (!_verifier.Verify(bytes, File.ReadAllText(signaturePath)))
            {
                return null;
            }

            return UpdateRules.ParseChecksums(Encoding.UTF8.GetString(bytes)).TryGetValue(packageName, out var hash) ? hash : null;
        }

        private IEnumerable<Version> Downloaded()
        {
            foreach (var directory in Directory.GetDirectories(_folder))
            {
                if (UpdateRules.TryParseRelease(Path.GetFileName(directory), out var version) && Path.GetFileName(directory) == version.ToString(3))
                {
                    yield return version;
                }
            }
        }

        private string VersionFolder(Version version)
        {
            return Path.Combine(_folder, version.ToString(3));
        }

        private static void TryDelete(string directory)
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
