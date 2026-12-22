using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AutoEcole.Application;
using AutoEcole.Licensing;
using Xunit;

namespace AutoEcole.Licensing.Tests;

/// <summary>The updater end to end, with real signatures and a fake GitHub that serves files from memory.</summary>
public class UpdateTests
{
    private static readonly RSAParameters VendorKey = RsaKeyFile.Read(File.ReadAllText(Path.Combine(KeyDirectory(), "dev-licence-private.json")), includePrivate: true);

    [Fact]
    public void A_signature_holds_for_the_exact_checksums_only()
    {
        var checksums = Encoding.UTF8.GetBytes(new string('a', 64) + "  AutoEcoleManager-Update-1.2.0-x64.exe\r\n");
        var signature = ReleaseSignature.Sign(checksums, VendorKey);

        Assert.True(ReleaseSignature.Verify(checksums, signature, VendorKey));
        Assert.True(ReleaseSignature.Verify(checksums, "\n" + signature.Insert(20, "\r\n") + "\n", VendorKey));

        var changed = (byte[])checksums.Clone();
        changed[0] = (byte)'b';
        Assert.False(ReleaseSignature.Verify(changed, signature, VendorKey));
        Assert.False(ReleaseSignature.Verify(checksums, "", VendorKey));
        Assert.False(ReleaseSignature.Verify(checksums, "not base64 !", VendorKey));
        Assert.False(ReleaseSignature.Verify(checksums, ReleaseSignature.Sign(checksums, OtherKey()), VendorKey));
    }

    [Fact]
    public void The_two_halves_of_a_key_pair_are_recognised()
    {
        var other = OtherKey();
        Assert.True(ReleaseSignature.SamePair(VendorKey, PublicHalf(VendorKey)));
        Assert.False(ReleaseSignature.SamePair(other, PublicHalf(VendorKey)));
    }

    [Fact]
    public void A_newer_signed_release_is_downloaded_checked_and_offered_again_after_a_restart()
    {
        var github = new FakeGitHub();
        github.Publish("v1.2.0", Setup("1.2.0"), VendorKey);
        var folder = NewFolder();

        var ready = Service(github, "1.0.0+abc", folder).CheckAndDownload();

        Assert.NotNull(ready);
        Assert.Equal("1.2.0", ready!.VersionText);
        Assert.Equal(Setup("1.2.0"), File.ReadAllBytes(ready.SetupPath));

        // The application restarted, offline: the download is checked again from its own signed files.
        github.Offline = true;
        var again = Service(github, "1.0.0", folder).Ready();
        Assert.NotNull(again);
        Assert.Equal(ready.SetupPath, again!.SetupPath);
        Assert.Throws<IOException>(() => Service(github, "1.0.0", folder).CheckAndDownload());

        // Downloaded once: the next check does not fetch it again.
        github.Offline = false;
        var downloads = github.Downloads;
        Assert.NotNull(Service(github, "1.0.0", folder).CheckAndDownload());
        Assert.Equal(downloads, github.Downloads);
    }

    [Fact]
    public void An_unsigned_release_or_one_signed_with_another_key_is_never_offered()
    {
        var unsigned = new FakeGitHub();
        unsigned.Publish("v1.2.0", Setup("1.2.0"), null);
        Assert.Null(Service(unsigned, "1.0.0", NewFolder()).CheckAndDownload());

        var impostor = new FakeGitHub();
        impostor.Publish("v1.2.0", Setup("1.2.0"), OtherKey());
        var folder = NewFolder();
        Assert.Null(Service(impostor, "1.0.0", folder).CheckAndDownload());
        Assert.Empty(Directory.GetFileSystemEntries(folder));
    }

    [Fact]
    public void A_setup_changed_after_signing_is_thrown_away()
    {
        var github = new FakeGitHub();
        github.Publish("v1.2.0", Setup("1.2.0"), VendorKey);
        github.Files[github.Url("AutoEcoleManager-Update-1.2.0-x64.exe")] = Encoding.UTF8.GetBytes("something else");
        var folder = NewFolder();

        Assert.Null(Service(github, "1.0.0", folder).CheckAndDownload());
        Assert.Empty(Directory.GetFileSystemEntries(folder));
    }

    [Fact]
    public void A_download_changed_on_disk_is_neither_offered_nor_run()
    {
        var github = new FakeGitHub();
        github.Publish("v1.2.0", Setup("1.2.0"), VendorKey);
        var folder = NewFolder();
        var service = Service(github, "1.0.0", folder);
        var ready = service.CheckAndDownload()!;

        using (var held = service.OpenVerified(ready))
        {
            Assert.NotNull(held);
        }

        File.WriteAllText(ready.SetupPath, "replaced by someone");
        Assert.Null(service.OpenVerified(ready));
        Assert.Null(service.Ready());
    }

    [Fact]
    public void The_same_or_an_older_release_drafts_and_pre_releases_are_not_updates()
    {
        var github = new FakeGitHub();
        github.Publish("v1.2.0", Setup("1.2.0"), VendorKey);
        Assert.Null(Service(github, "1.2.0", NewFolder()).CheckAndDownload());
        Assert.Null(Service(github, "1.3.0", NewFolder()).CheckAndDownload());

        github.Draft = true;
        Assert.Null(Service(github, "1.0.0", NewFolder()).CheckAndDownload());
        github.Draft = false;
        github.Prerelease = true;
        Assert.Null(Service(github, "1.0.0", NewFolder()).CheckAndDownload());
    }

    [Fact]
    public void A_test_build_never_looks_for_updates()
    {
        var github = new FakeGitHub();
        github.Publish("v1.2.0", Setup("1.2.0"), VendorKey);
        var service = Service(github, "0.0.0-5b90704+5b90704a98f5", NewFolder());

        Assert.False(service.Enabled);
        Assert.Null(service.CheckAndDownload());
        Assert.Equal(0, github.Downloads);
    }

    [Fact]
    public void Once_installed_the_old_downloads_are_removed()
    {
        var github = new FakeGitHub();
        github.Publish("v1.2.0", Setup("1.2.0"), VendorKey);
        var folder = NewFolder();
        Assert.NotNull(Service(github, "1.0.0", folder).CheckAndDownload());

        // Now running 1.2.0, the version just downloaded.
        var installed = Service(github, "1.2.0", folder);
        Assert.Null(installed.Ready());
        installed.RemoveInstalled();
        Assert.Empty(Directory.GetFileSystemEntries(folder));
    }

    [Fact]
    public void An_x86_machine_gets_the_x86_package()
    {
        var github = new FakeGitHub();
        github.Publish("v1.2.0", Setup("1.2.0"), VendorKey);
        var ready = new UpdateService(github, new RsaReleaseVerifier(PublicHalf(VendorKey)), "1.0.0", "x86", NewFolder()).CheckAndDownload();

        Assert.NotNull(ready);
        Assert.EndsWith("AutoEcoleManager-Update-1.2.0-x86.exe", ready!.SetupPath);
        Assert.Equal(Encoding.UTF8.GetBytes("setup 1.2.0 x86"), File.ReadAllBytes(ready.SetupPath));
    }

    private static UpdateService Service(FakeGitHub github, string current, string folder)
    {
        return new UpdateService(github, new RsaReleaseVerifier(PublicHalf(VendorKey)), current, "x64", folder);
    }

    private static byte[] Setup(string version)
    {
        return Encoding.UTF8.GetBytes("setup " + version + " x64");
    }

    private static RSAParameters OtherKey()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportParameters(true);
    }

    private static RSAParameters PublicHalf(RSAParameters key)
    {
        return new RSAParameters { Modulus = key.Modulus, Exponent = key.Exponent };
    }

    private static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "autoecole-updates-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string KeyDirectory()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "keys"));
    }

    /// <summary>A release on "GitHub": both update packages, the checksums, and (when a key is given) their signature.</summary>
    private sealed class FakeGitHub : IReleaseFeed
    {
        private string _tag = "";
        private readonly List<string> _assets = new();

        public Dictionary<string, byte[]> Files { get; } = new();

        public bool Offline { get; set; }

        public bool Draft { get; set; }

        public bool Prerelease { get; set; }

        public int Downloads { get; private set; }

        public string Url(string name) => "https://github.com/averroes96/permis-desk/releases/download/" + _tag + "/" + name;

        public void Publish(string tag, byte[] setup, RSAParameters? key)
        {
            _tag = tag;
            var version = tag.Substring(1);
            var x64 = "AutoEcoleManager-Update-" + version + "-x64.exe";
            var x86 = "AutoEcoleManager-Update-" + version + "-x86.exe";
            Add(x64, setup);
            Add(x86, Encoding.UTF8.GetBytes("setup " + version + " x86"));
            var sums = string.Concat(new[] { x64, x86 }.Select(name => Hash(Files[Url(name)]) + "  " + name + "\r\n"));
            var bytes = Encoding.UTF8.GetBytes(sums);
            Add(UpdateRules.ChecksumsFile, bytes);
            if (key.HasValue)
            {
                Add(UpdateRules.SignatureFile, Encoding.ASCII.GetBytes(ReleaseSignature.Sign(bytes, key.Value)));
            }
        }

        public string LatestRelease()
        {
            if (Offline)
            {
                throw new IOException("No connection.");
            }

            var assets = string.Join(",", _assets.Select(name =>
                "{\"name\":\"" + name + "\",\"browser_download_url\":\"" + Url(name) + "\",\"size\":" + Files[Url(name)].Length + "}"));
            return "{\"tag_name\":\"" + _tag + "\",\"draft\":" + (Draft ? "true" : "false") + ",\"prerelease\":" + (Prerelease ? "true" : "false")
                + ",\"assets\":[" + assets + "]}";
        }

        public void Download(string url, string path)
        {
            if (Offline)
            {
                throw new IOException("No connection.");
            }

            Downloads++;
            File.WriteAllBytes(path, Files[url]);
        }

        private void Add(string name, byte[] content)
        {
            _assets.Add(name);
            Files[Url(name)] = content;
        }

        private static string Hash(byte[] content)
        {
            using var stream = new MemoryStream(content);
            return UpdateRules.Sha256(stream);
        }
    }
}
