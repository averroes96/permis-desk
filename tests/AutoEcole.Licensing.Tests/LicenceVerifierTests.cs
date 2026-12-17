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
