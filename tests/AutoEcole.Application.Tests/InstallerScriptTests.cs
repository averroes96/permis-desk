using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using Xunit;

namespace AutoEcole.Application.Tests;

public class InstallerScriptTests
{
    [Fact]
    public void No_code_line_starts_with_a_bracket_which_Inno_Setup_reads_as_a_section()
    {
        var lines = File.ReadAllLines(ScriptPath());
        var code = Array.FindIndex(lines, line => line.Trim() == "[Code]");
        Assert.True(code >= 0);
        for (var index = code + 1; index < lines.Length; index++)
        {
            var line = lines[index];
            Assert.False(line.Length > 0 && char.IsWhiteSpace(line[0]) && line.TrimStart().StartsWith("[", StringComparison.Ordinal),
                "Line " + (index + 1) + " of the installer script starts with '[': " + line.Trim());
        }
    }

    [Fact]
    public void An_update_removes_the_earlier_PDF_library_and_nothing_else()
    {
        var lines = File.ReadAllLines(ScriptPath());
        var start = Array.FindIndex(lines, line => line.Trim() == "[InstallDelete]");
        Assert.True(start >= 0);
        var removed = lines.Skip(start + 1).TakeWhile(line => !line.StartsWith("[", StringComparison.Ordinal))
            .Where(line => line.Trim().Length > 0 && !line.StartsWith(";", StringComparison.Ordinal)).ToArray();

        Assert.Equal(new[]
        {
            "Type: files; Name: \"{app}\\questpdf_*\"",
            "Type: files; Name: \"{app}\\runtimes\\win-x86\\native\\questpdf_*\"",
            "Type: files; Name: \"{app}\\runtimes\\win-x64\\native\\questpdf_*\"",
            "Type: files; Name: \"{app}\\runtimes\\win-arm64\\native\\questpdf_*\""
        }, removed);
    }

    [Fact]
    public void Installer_keeps_program_data_skips_an_installed_runtime_and_backs_up_before_upgrade()
    {
        var script = File.ReadAllText(ScriptPath());

        Assert.Contains("MinVersion=6.1sp1", script);
        Assert.Contains("AutoEcoleManager-Setup-x86", script);
        Assert.Contains("AutoEcoleManager-Setup-x64", script);
        Assert.Contains("ArchitecturesAllowed=x86 x64compatible", script);
        Assert.Contains("ArchitecturesAllowed=x64compatible", script);
        Assert.Contains("SetupLogging=yes", script);
        Assert.Contains("ExtraDiskSpaceRequired=314572800", script);
        // Windows 8 cannot install the .NET Framework the program needs: said plainly before trying, and code 5100 explained.
        Assert.Contains("else if Windows8(Version) then", script);
        Assert.Contains("ResultCode = 5100", script);
        Assert.Contains("skipifsilent", script);
        Assert.Contains("uninsneveruninstall", script);
        Assert.DoesNotContain("[UninstallDelete]", script);
        Assert.Contains("{commonappdata}\\AutoEcoleManager", script);
        Assert.Contains("AppMutex=AutoEcoleManager", script);
        Assert.Contains("pre-upgrade-", script);
        Assert.Contains("PrepareToInstall", script);
        Assert.Contains("العربية", script);
        Assert.Contains("Français", script);

        var silentKeep = script.IndexOf("if UninstallSilent then", System.StringComparison.Ordinal);
        var secondConfirm = script.IndexOf("confirmation définitive", System.StringComparison.Ordinal);
        var deleteData = script.IndexOf("DelTree(Dir, True, True, True);", System.StringComparison.Ordinal);
        Assert.True(silentKeep >= 0 && silentKeep < secondConfirm && secondConfirm < deleteData);
    }

    [Fact]
    public void The_first_versions_of_Windows_10_get_the_runtime_they_accept_and_the_others_get_4_8()
    {
        var script = File.ReadAllText(ScriptPath()).Replace("\r\n", "\n");
        var start = Between(script, "function InitializeSetup: Boolean;", "\nend;");

        // Microsoft's numbers: 394802 is the first release of .NET Framework 4.6.2, 528040 the first of 4.8, and build
        // 14393 the first Windows 10 that accepts 4.8.
        Assert.Contains("Result := (Version.Major = 10) and (Version.Build < 14393);", Between(script, "function FirstWindows10(", "\nend;"));
        // The light package carries no runtime, so it goes wherever the program runs.
        Assert.Contains("#ifdef UpdatePackage\n  Result := DotNetInstalled(394802);\n#else\n  Result := DotNetInstalled(528040) or (FirstWindows10(Version) and DotNetInstalled(394802));\n#endif",
            Between(script, "function DotNetIsReady(", "\nend;"));
        var installed = start.IndexOf("if DotNetIsReady(Version) then", StringComparison.Ordinal);
        var oldWindows = start.IndexOf("if FirstWindows10(Version) then\n    Result := InstallDotNet('4.6.2', '{#Net462Redist}', 394802, Version)", StringComparison.Ordinal);
        var others = start.IndexOf("else\n    Result := InstallDotNet('4.8', '{#NetRedist}', 528040, Version);", StringComparison.Ordinal);
        Assert.True(installed >= 0 && installed < oldWindows && oldWindows < others);
    }

    [Fact]
    public void The_full_setup_carries_both_runtimes_or_does_not_compile()
    {
        // With one missing, a setup without any runtime would come out, and nobody would know before a school that needs it.
        // These are the files the build downloads: a name changed there and not in the script would leave both out.
        var workflow = File.ReadAllText(Path.Combine(InstallerFolder(), "..", ".github", "workflows", "release.yml"));
        var files = Regex.Matches(workflow, @"'(ndp[^']+\.exe)'").Select(match => match.Groups[1].Value).ToArray();
        Assert.Equal(2, files.Length);

        Assert.Equal("both", RuntimesInside(files));
        Assert.Equal("refused", RuntimesInside(files[0]));
        Assert.Equal("refused", RuntimesInside(files[1]));
        Assert.Equal("none", RuntimesInside());
    }

    [Fact]
    public void A_restart_asked_by_the_runtime_is_offered_at_the_end()
    {
        // Until then the program cannot start: Inno Setup must not offer to launch it.
        var script = File.ReadAllText(ScriptPath());

        Assert.Contains("DotNetNeedsRestart := ResultCode <> 0;", Between(script, "function InstallDotNet(", "\nend;"));
        Assert.Contains("Result := DotNetNeedsRestart;", Between(script, "function NeedRestart: Boolean;", "\nend;"));
    }

    [Fact]
    public void The_setup_packs_the_folder_the_program_is_built_in()
    {
        var project = File.ReadAllText(Path.Combine(InstallerFolder(), "..", "src", "AutoEcole.Desktop", "AutoEcole.Desktop.csproj"));
        var target = Regex.Match(project, "<TargetFramework>(net[0-9]+)</TargetFramework>").Groups[1].Value;
        var script = File.ReadAllText(ScriptPath());

        Assert.Equal("net462", target);
        foreach (var platform in new[] { "win-x64", "win-x86" })
        {
            Assert.Contains("#define Payload \"..\\\\src\\\\AutoEcole.Desktop\\\\bin\\\\Release\\\\" + target + "\\\\" + platform + "\\\\*\"", script);
        }
    }

    [Fact]
    public void The_bundled_root_certificate_is_the_one_Microsoft_publishes_and_the_one_the_script_looks_for()
    {
        // The setup runs as administrator and adds this file to the computer's trusted roots: only this exact one will do.
        // Both fingerprints were read from the file Microsoft serves; the SHA-1 one is on its PKI page (microsoft.com/pkiops).
        using var certificate = new X509Certificate2(Path.Combine(InstallerFolder(), "certificates", "MicrosoftRootCertificateAuthority2011.cer"));
        var script = File.ReadAllText(ScriptPath());

        Assert.Equal("847DF6A78497943F27FC72EB93F9A637320A02B561D0A91B09E87A7807ED7C61", certificate.GetCertHashString(HashAlgorithmName.SHA256));
        Assert.Equal("8F43288AD272F3103B6FB1428485EA3014C0BCFE", certificate.Thumbprint);
        Assert.Contains("#define RootCert \"MicrosoftRootCertificateAuthority2011.cer\"", script);
        Assert.Contains("#define RootCertThumbprint \"" + certificate.Thumbprint + "\"", script);
    }

    [Fact]
    public void Windows_7_gets_the_missing_root_certificate_before_the_runtime_is_installed()
    {
        var script = File.ReadAllText(ScriptPath());
        var procedure = Between(script, "procedure TrustMicrosoftRoot2011(", "\nend;");

        Assert.Contains("(Version.Major <> 6) or (Version.Minor <> 1)", procedure);
        var alreadyTrusted = procedure.IndexOf("RegKeyExists", StringComparison.Ordinal);
        var added = procedure.IndexOf("-addstore", StringComparison.Ordinal);
        Assert.True(alreadyTrusted >= 0 && alreadyTrusted < added);
        // Only the certificate inside the setup: a file lying beside it could be anyone's.
        Assert.DoesNotContain("{src}", procedure);

        var install = Between(script, "function InstallDotNet(", "\nend;");
        var call = install.IndexOf("TrustMicrosoftRoot2011(Version);", StringComparison.Ordinal);
        var runtimeExec = install.IndexOf("'/q /norestart'", StringComparison.Ordinal);
        Assert.True(call >= 0 && call < runtimeExec);
    }

    [Fact]
    public void A_refused_signature_names_the_certificate_and_the_other_failures_do_not()
    {
        var script = File.ReadAllText(ScriptPath());
        const string otherFailures = "if (ResultCode <> 0) and (ResultCode <> 3010) and (ResultCode <> 1641) then";

        // 0x800B0109 and 0x800B010A, as the .NET setup returns them.
        var refused = Between(script, "if (ResultCode = -2146762487) or (ResultCode = -2146762486) then", otherFailures);
        Assert.Contains("certificat racine Microsoft 2011", refused);
        Assert.Contains("شهادة مايكروسوفت الجذرية 2011", refused);
        Assert.Contains("certutil -addstore -f Root {#RootCert}", refused);
        Assert.Contains("Exit;", refused);

        var others = Between(script, otherFailures, "DotNetNeedsRestart := ResultCode <> 0;");
        Assert.DoesNotContain("certificat", others);
        Assert.DoesNotContain("شهادة", others);
    }

    [Fact]
    public void No_directive_holds_a_name_in_braces_which_Inno_Setup_leaves_as_it_is()
    {
        // #ifexist "redist\\{#Name}" is false whatever the name holds, and nothing says so. A file meant for the setup was
        // left out that way from the first version on. Everywhere else in the script, {#Name} gives what the name holds.
        foreach (var line in File.ReadAllLines(ScriptPath()).Where(line => line.TrimStart().StartsWith("#", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain("{#", line);
        }
    }

    [Fact]
    public void Every_Arabic_text_of_the_code_is_marked_so_that_Windows_keeps_its_order()
    {
        var script = File.ReadAllText(ScriptPath());
        var code = script.Substring(script.IndexOf("\n[Code]", StringComparison.Ordinal));
        var function = Between(code, "function Arabic(const Line: String): String;", "\nend;");
        Assert.Contains("StringChangeEx(Result, ' ', #$202C' '#$202B, True);", function);
        Assert.Contains("Result := #$202B + Result + #$202C;", function);

        // A text, alone, with the version number, or with an error code too: U+200E keeps the code's minus sign on the left.
        var call = new Regex(@"Arabic\((?:'([^']*)'|Format\('([^']*)', \[Number\]\)|Format\('([^']*)'#\$200E'(%d[^']*)', \[Number, ResultCode\]\))\)");
        var texts = 0;
        foreach (var line in code.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)))
        {
            Assert.False(FirstArabicLetter(call.Replace(line, "")) >= 0, "This Arabic does not go through Arabic(): " + line.Trim());
            foreach (Match match in call.Matches(line))
            {
                texts++;
                // Each word is marked on its own, so two Latin words in a row would trade places.
                var text = string.Concat(match.Groups.Cast<Group>().Skip(1).Select(part => part.Value)).Replace("%d", "0").Replace("%s", "0");
                Assert.DoesNotMatch(@"[A-Za-z]\S* \S*[A-Za-z]", text);
            }
        }

        Assert.True(texts > 0);
    }

    [Fact]
    public void The_Arabic_of_the_pages_has_no_Latin_word_and_no_final_full_stop()
    {
        // Nothing can mark a text of [Messages]: Windows would put these at the wrong end of the line.
        var lines = File.ReadAllLines(ScriptPath());
        var start = Array.FindIndex(lines, line => line.Trim() == "[Messages]");
        Assert.True(start >= 0);
        var messages = lines.Skip(start + 1).TakeWhile(line => !line.StartsWith("[", StringComparison.Ordinal))
            .Where(line => FirstArabicLetter(line) >= 0).ToArray();

        Assert.NotEmpty(messages);
        foreach (var message in messages)
        {
            var arabic = message.Substring(FirstArabicLetter(message));
            Assert.DoesNotMatch("[A-Za-z]", arabic);
            // The Arabic question mark counts as a letter for the order of a line, unlike the full stop.
            Assert.True(arabic.EndsWith("؟", StringComparison.Ordinal) || FirstArabicLetter(arabic.Substring(arabic.Length - 1)) == 0,
                "This text does not end with an Arabic letter: " + message);
        }
    }

    /// <summary>What the script decides for the full setup when installer\redist holds these files.</summary>
    private static string RuntimesInside(params string[] files)
    {
        var applies = new Stack<bool>();
        var lines = Between(File.ReadAllText(ScriptPath()), "#define HasNetRedist 0", "[Setup]").Split('\n').Select(line => line.Trim());
        foreach (var line in lines)
        {
            if (line.StartsWith("#if", StringComparison.Ordinal))
            {
                applies.Push(line == "#ifndef UpdatePackage" || files.Any(file => line == "#ifexist \"redist\\\\" + file + "\""));
            }
            else if (line == "#else")
            {
                applies.Push(!applies.Pop());
            }
            else if (line == "#endif")
            {
                applies.Pop();
            }
            else if (applies.All(one => one) && line.StartsWith("#error", StringComparison.Ordinal))
            {
                return "refused";
            }
            else if (applies.All(one => one) && line == "#define HasNetRedist 1")
            {
                return "both";
            }
        }

        return "none";
    }

    /// <summary>The place of the first Arabic letter, or -1.</summary>
    private static int FirstArabicLetter(string text)
    {
        var match = Regex.Match(text, "[\u0621-\u064A]");
        return match.Success ? match.Index : -1;
    }

    private static string Between(string text, string start, string end)
    {
        var from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, "The installer script has no: " + start);
        var to = text.IndexOf(end, from, StringComparison.Ordinal);
        Assert.True(to >= 0, "The installer script has no '" + end.Trim() + "' after: " + start);
        return text.Substring(from, to - from);
    }

    private static string ScriptPath() => Path.Combine(InstallerFolder(), "AutoEcoleManager.iss");

    private static string InstallerFolder()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        return Path.Combine(root, "installer");
    }
}
