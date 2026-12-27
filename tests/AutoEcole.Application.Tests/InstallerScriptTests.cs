using System;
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
        Assert.Contains("Release >= 528040", script);
        // Windows 8 and Windows 10 before 1607 cannot install .NET 4.8: said plainly before trying, and code 5100 explained.
        Assert.Contains("WindowsTooOldForNet48", script);
        Assert.Contains("Version.Build < 14393", script);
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

        var runtimeCheck = script.IndexOf("if Net48Installed then", System.StringComparison.Ordinal);
        var runtimeExec = script.IndexOf("'/q /norestart'", System.StringComparison.Ordinal);
        Assert.True(runtimeCheck >= 0 && runtimeCheck < runtimeExec);

        var silentKeep = script.IndexOf("if UninstallSilent then", System.StringComparison.Ordinal);
        var secondConfirm = script.IndexOf("confirmation définitive", System.StringComparison.Ordinal);
        var deleteData = script.IndexOf("DelTree(Dir, True, True, True);", System.StringComparison.Ordinal);
        Assert.True(silentKeep >= 0 && silentKeep < secondConfirm && secondConfirm < deleteData);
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

        var call = script.IndexOf("TrustMicrosoftRoot2011(Version);", StringComparison.Ordinal);
        var runtimeCheck = script.IndexOf("if Net48Installed then", StringComparison.Ordinal);
        var runtimeExec = script.IndexOf("'/q /norestart'", StringComparison.Ordinal);
        Assert.True(runtimeCheck < call && call < runtimeExec);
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
        Assert.Contains("Result := False;", refused);

        var others = Between(script, otherFailures, "Result := Net48Installed or");
        Assert.DoesNotContain("certificat", others);
        Assert.DoesNotContain("شهادة", others);
    }

    [Fact]
    public void The_Visual_C_runtime_is_looked_up_for_the_programs_own_architecture()
    {
        var script = File.ReadAllText(ScriptPath());

        // HKLM is already the registry view of the setup's architecture. A second look under WOW6432Node made the x64
        // setup take an x86 runtime for its own, and skip the x64 one.
        Assert.Contains("'SOFTWARE\\Microsoft\\VisualStudio\\14.0\\VC\\Runtimes\\{#Arch}'", script);
        Assert.DoesNotContain("WOW6432Node", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Every_Arabic_text_of_the_code_is_marked_so_that_Windows_keeps_its_order()
    {
        var script = File.ReadAllText(ScriptPath());
        var code = script.Substring(script.IndexOf("\n[Code]", StringComparison.Ordinal));
        var function = Between(code, "function Arabic(const Line: String): String;", "\nend;");
        Assert.Contains("StringChangeEx(Result, ' ', #$202C' '#$202B, True);", function);
        Assert.Contains("Result := #$202B + Result + #$202C;", function);

        // A text, or a text with an error code in it: U+200E before the code keeps its minus sign on the left.
        var call = new Regex(@"Arabic\('([^']*)'(?:#\$200E \+ IntToStr\(ResultCode\) \+ '([^']*)')?\)");
        var texts = 0;
        foreach (var line in code.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)))
        {
            Assert.False(FirstArabicLetter(call.Replace(line, "")) >= 0, "This Arabic does not go through Arabic(): " + line.Trim());
            foreach (Match match in call.Matches(line))
            {
                texts++;
                // Each word is marked on its own, so two Latin words in a row would trade places.
                Assert.DoesNotMatch(@"[A-Za-z]\S* \S*[A-Za-z]", (match.Groups[1].Value + "0" + match.Groups[2].Value).Replace("%d", "0"));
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
            Assert.True(FirstArabicLetter(arabic.Substring(arabic.Length - 1)) == 0, "This text does not end with an Arabic letter: " + message);
        }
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
