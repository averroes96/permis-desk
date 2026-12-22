using System;
using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class UpdateRulesTests
{
    [Theory]
    [InlineData("1.2.0", "1.2.0")]
    [InlineData("v1.2.0", "1.2.0")]
    [InlineData("1.2.0+5b90704a98f5b62833d7", "1.2.0")]
    [InlineData(" 10.0.12 ", "10.0.12")]
    public void Release_versions_are_read(string text, string expected)
    {
        Assert.True(UpdateRules.TryParseRelease(text, out var version));
        Assert.Equal(Version.Parse(expected), version);
    }

    [Theory]
    [InlineData("0.0.0-5b90704")]
    [InlineData("0.0.0-g0973797+0973797a1b2c")]
    [InlineData("0.0.0-5b90704+5b90704a98f5")]
    [InlineData("1.2")]
    [InlineData("1.2.0.1")]
    [InlineData("1.x.0")]
    [InlineData("")]
    [InlineData("main-build")]
    public void Test_builds_and_other_tags_are_not_releases(string text)
    {
        Assert.False(UpdateRules.TryParseRelease(text, out _));
    }

    [Theory]
    [InlineData("1.2.0", "1.2.0")]
    [InlineData("1.2.0+5b90704a98f5b62833d7", "1.2.0")]
    [InlineData("v0.1.1", "0.1.1")]
    [InlineData("0.0.0-g38c17ad+38c17ad1f2e3", "0.0.0-g38c17ad")]
    [InlineData("0.0.0-g38c17ad", "0.0.0-g38c17ad")]
    [InlineData("", "0.0.0")]
    [InlineData(null, "0.0.0")]
    public void The_version_shown_leaves_out_the_build_commit(string? text, string expected)
    {
        Assert.Equal(expected, UpdateRules.DisplayVersion(text!));
    }

    [Fact]
    public void Checksum_lines_are_read_from_the_release_file()
    {
        var a = new string('A', 64);
        var b = new string('0', 63) + "f";
        var sums = UpdateRules.ParseChecksums("\uFEFF" + a + "  AutoEcoleManager-Update-1.2.0-x64.exe\r\n" + b + " *AutoEcoleManager-Update-1.2.0-x86.exe\nnot a line\n" + new string('z', 64) + "  bad.exe\n");

        Assert.Equal(2, sums.Count);
        Assert.Equal(new string('a', 64), sums["AutoEcoleManager-Update-1.2.0-x64.exe"]);
        Assert.Equal(b, sums["AutoEcoleManager-Update-1.2.0-x86.exe"]);
    }

    [Fact]
    public void A_release_is_read_from_the_GitHub_answer_keeping_https_files_only()
    {
        var release = UpdateRules.ParseRelease(@"{""tag_name"":""v1.3.0"",""draft"":false,""prerelease"":false,""body"":""notes"",
            ""assets"":[{""name"":""SHA256SUMS.txt"",""browser_download_url"":""https://github.com/x/y/releases/download/v1.3.0/SHA256SUMS.txt"",""size"":200},
                        {""name"":""evil.exe"",""browser_download_url"":""http://example.com/evil.exe"",""size"":1}]}");

        Assert.NotNull(release);
        Assert.Equal(new Version(1, 3, 0), release!.Version);
        Assert.False(release.IsDraft);
        Assert.Equal("SHA256SUMS.txt", Assert.Single(release.Assets).Name);
        Assert.Equal("AutoEcoleManager-Update-1.3.0-x86.exe", UpdateRules.PackageName(release.Version, "x86"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"tag_name\":\"main-build\"}")]
    [InlineData("not json")]
    [InlineData("")]
    public void Anything_else_is_no_release(string json)
    {
        Assert.Null(UpdateRules.ParseRelease(json));
    }
}
