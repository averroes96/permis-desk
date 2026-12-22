using System.Reflection;
using System.Security.Cryptography;
using AutoEcole.Application;
using AutoEcole.Licensing;
using Xunit;

namespace AutoEcole.Licensing.Tests;

public class LicenceVerifierTests
{
    private const string Fingerprint = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee:00AB12CD";

    [Fact]
    public void A_signed_file_is_accepted_for_its_own_machine()
    {
        var text = LicencePayload.Issue(PrivateKey(), "lic-1", "École El Amel", "2026-11-30T23:00:00Z", Fingerprint);
        var decision = Verifier().Inspect(text, Fingerprint);

        Assert.True(decision.IsValid);
        Assert.Equal(LicenceFailure.None, decision.Failure);
        Assert.Equal("lic-1", decision.LicenceId);
        Assert.Equal("École El Amel", decision.LicenseeName);
        Assert.Equal(64, decision.PayloadSha256.Length);
    }

    [Fact]
    public void A_tampered_payload_is_rejected()
    {
        var text = LicencePayload.Issue(PrivateKey(), "lic-1", "École El Amel", "2026-11-30T23:00:00Z", Fingerprint);
        var lines = text.Split('\n');
        var payload = Convert.FromBase64String(lines[1]);
        payload[payload.Length - 1] ^= 0x01;
        lines[1] = Convert.ToBase64String(payload);

        var decision = Verifier().Inspect(string.Join("\n", lines), Fingerprint);

        Assert.False(decision.IsValid);
        Assert.Equal(LicenceFailure.BadSignature, decision.Failure);
    }

    [Fact]
    public void A_licence_signed_with_the_development_key_is_refused_by_a_build_with_another_key()
    {
        var text = LicencePayload.Issue(PrivateKey(), "lic-1", "École El Amel", "2026-11-30T23:00:00Z", Fingerprint);
        using var product = RSA.Create(2048);
        var decision = new RsaLicenceVerifier(product.ExportParameters(false)).Inspect(text, Fingerprint);

        Assert.False(decision.IsValid);
        Assert.Equal(LicenceFailure.BadSignature, decision.Failure);
    }

    [Fact]
    public void A_licence_pasted_from_a_messenger_or_an_email_is_accepted_however_its_lines_arrived()
    {
        var text = LicencePayload.Issue(PrivateKey(), "lic-1", "École El Amel", "2026-11-30T23:00:00Z", Fingerprint);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var joined = string.Concat(lines.Skip(1));

        var variants = new Dictionary<string, string>
        {
            ["as issued"] = text,
            ["windows line ends and a byte-order mark"] = "\uFEFF" + text.Replace("\n", "\r\n"),
            ["spaces around and between the lines"] = "  \n  " + string.Join("   ", lines) + "  \n\n",
            ["all on one line, separated by spaces"] = string.Join(" ", lines),
            ["header then the rest run together"] = lines[0] + "\n" + joined,
            ["cut every 64 characters, as e-mail does"] = lines[0] + "\n" + string.Join("\n", Chunks(joined, 64)),
            ["cut every 40 characters, with a blank line"] = lines[0] + "\n\n" + string.Join("\n", Chunks(joined, 40)) + "\n\n",
            ["in quotation marks"] = "\"" + text.Trim() + "\"",
            ["in a code block"] = "```\n" + text + "```",
            ["in typographic quotation marks"] = "\u201C" + string.Join(" ", lines) + "\u201D"
        };
        foreach (var (name, variant) in variants)
        {
            var decision = Verifier().Inspect(variant, Fingerprint);
            Assert.True(decision.IsValid, name);
            Assert.Equal("lic-1", decision.LicenceId);
            // Whatever the way it came, what is kept on disk is the licence as issued.
            Assert.Equal(text, decision.CanonicalText);
        }
    }

    [Fact]
    public void A_pasted_licence_that_is_cut_short_or_changed_is_still_refused()
    {
        var text = LicencePayload.Issue(PrivateKey(), "lic-1", "École El Amel", "2026-11-30T23:00:00Z", Fingerprint);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.False(Verifier().Inspect(string.Join("\n", lines.Take(2)), Fingerprint).IsValid);
        Assert.False(Verifier().Inspect(lines[0], Fingerprint).IsValid);
        Assert.False(Verifier().Inspect(string.Join("\n", lines.Skip(1)), Fingerprint).IsValid);
        Assert.False(Verifier().Inspect(text.Trim().Substring(0, text.Trim().Length - 20), Fingerprint).IsValid);
        Assert.False(Verifier().Inspect("n'importe quoi collé par erreur", Fingerprint).IsValid);
        Assert.False(Verifier().Inspect("", Fingerprint).IsValid);

        // One character of the payload changed, the lines then run together: the signature no longer fits.
        var changed = lines[1].ToCharArray();
        changed[10] = changed[10] == 'A' ? 'B' : 'A';
        var tampered = Verifier().Inspect(lines[0] + " " + new string(changed) + lines[2], Fingerprint);
        Assert.False(tampered.IsValid);
        Assert.Equal(LicenceFailure.BadSignature, tampered.Failure);
    }

    private static IEnumerable<string> Chunks(string text, int size)
    {
        for (var index = 0; index < text.Length; index += size)
        {
            yield return text.Substring(index, Math.Min(size, text.Length - index));
        }
    }

    [Fact]
    public void A_file_for_another_machine_is_rejected()
    {
        var text = LicencePayload.Issue(PrivateKey(), "lic-1", "École El Amel", "2026-11-30T23:00:00Z", Fingerprint);
        var decision = Verifier().Inspect(text, MachineFingerprint.Compose("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", 1));

        Assert.Equal(LicenceFailure.WrongMachine, decision.Failure);
    }

    [Fact]
    public void An_unknown_format_version_is_rejected()
    {
        var payload = LicencePayload.Canonical(2, LicencePayload.ProductId, "lic-1", "École El Amel", "2026-11-30T23:00:00Z", Fingerprint);
        var text = LicencePayload.Format(payload, LicenceCrypto.Sign(payload, PrivateKey()));

        var decision = Verifier().Inspect(text, Fingerprint);

        Assert.Equal(LicenceFailure.UnsupportedFormat, decision.Failure);
    }

    [Fact]
    public void The_verifier_has_no_network_client()
    {
        var references = typeof(RsaLicenceVerifier).Assembly.GetReferencedAssemblies().Select(assembly => assembly.Name ?? "");
        Assert.DoesNotContain(references, name => name.StartsWith("System.Net", StringComparison.Ordinal));

        var source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "AutoEcole.Licensing"));
        foreach (var file in Directory.GetFiles(source, "*.cs"))
        {
            var code = File.ReadAllText(file);
            Assert.DoesNotContain("HttpClient", code);
            Assert.DoesNotContain("WebRequest", code);
            Assert.DoesNotContain("TcpClient", code);
            Assert.DoesNotContain("Socket", code);
        }

        var parameters = typeof(ILicenceVerifier).GetMethod(nameof(ILicenceVerifier.Inspect))!.GetParameters();
        Assert.All(parameters, parameter => Assert.DoesNotContain("System.Net", parameter.ParameterType.FullName ?? ""));
    }

    private static RsaLicenceVerifier Verifier()
    {
        return new RsaLicenceVerifier(RsaKeyFile.Read(File.ReadAllText(Path.Combine(KeyDirectory(), "dev-licence-public.json")), includePrivate: false));
    }

    private static RSAParameters PrivateKey()
    {
        return RsaKeyFile.Read(File.ReadAllText(Path.Combine(KeyDirectory(), "dev-licence-private.json")), includePrivate: true);
    }

    private static string KeyDirectory()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "keys"));
    }
}
