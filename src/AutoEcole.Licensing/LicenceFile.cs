using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AutoEcole.Application;

namespace AutoEcole.Licensing
{
    public static class LicencePayload
    {
        public const int SupportedFormat = 1;
        public const string ProductId = "autoecole-manager";

        public static byte[] Canonical(int format, string productId, string licenceId, string licenseeName, string issuedAt, string fingerprint)
        {
            Require(productId);
            Require(licenceId);
            Require(licenseeName);
            Require(issuedAt);
            Require(fingerprint);
            var json = "{\"fingerprint\":" + Quote(fingerprint)
                + ",\"format\":" + format.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ",\"issuedAt\":" + Quote(issuedAt)
                + ",\"licenceId\":" + Quote(licenceId)
                + ",\"licenseeName\":" + Quote(licenseeName)
                + ",\"productId\":" + Quote(productId) + "}";
            return Encoding.UTF8.GetBytes(json);
        }

        public static string Issue(RSAParameters privateKey, string licenceId, string licenseeName, string issuedAt, string fingerprint)
        {
            var payload = Canonical(SupportedFormat, ProductId, licenceId, licenseeName, issuedAt, fingerprint);
            return Format(payload, LicenceCrypto.Sign(payload, privateKey));
        }

        public static string Format(byte[] payload, byte[] signature)
        {
            return "AEM-LICENCE-1\n" + Convert.ToBase64String(payload) + "\n" + Convert.ToBase64String(signature) + "\n";
        }

        private static void Require(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("A licence field is empty.");
            }
        }

        private static string Quote(string value)
        {
            var builder = new StringBuilder(value.Length + 2);
            builder.Append('"');
            foreach (var character in value)
            {
                switch (character)
                {
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (character < 0x20)
                        {
                            builder.Append("\\u");
                            builder.Append(((int)character).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(character);
                        }

                        break;
                }
            }

            builder.Append('"');
            return builder.ToString();
        }
    }

    public static class LicenceCrypto
    {
        public static byte[] Sign(byte[] payload, RSAParameters privateKey)
        {
            using (var rsa = RSA.Create())
            {
                rsa.ImportParameters(privateKey);
                return rsa.SignData(payload, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
        }

        public static bool SignatureMatches(byte[] payload, byte[] signature, RSAParameters publicKey)
        {
            using (var rsa = RSA.Create())
            {
                rsa.ImportParameters(publicKey);
                return rsa.VerifyData(payload, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
        }
    }

    public sealed class RsaLicenceVerifier : ILicenceVerifier
    {
        private readonly RSAParameters _publicKey;

        public RsaLicenceVerifier(RSAParameters publicKey)
        {
            _publicKey = publicKey;
        }

        public LicenceDecision Inspect(string licenceText, string machineFingerprint)
        {
            if (string.IsNullOrWhiteSpace(licenceText) || licenceText.Length > 65536)
            {
                return LicenceDecision.Reject(LicenceFailure.Unreadable);
            }

            var lines = licenceText.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var parts = new System.Collections.Generic.List<string>();
            foreach (var line in lines)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    parts.Add(line.Trim());
                }
            }

            if (parts.Count != 3 || parts[0] != "AEM-LICENCE-1")
            {
                return LicenceDecision.Reject(LicenceFailure.Unreadable);
            }

            byte[] payload;
            byte[] signature;
            try
            {
                payload = Convert.FromBase64String(parts[1]);
                signature = Convert.FromBase64String(parts[2]);
            }
            catch (FormatException)
            {
                return LicenceDecision.Reject(LicenceFailure.Unreadable);
            }

            if (!LicenceCrypto.SignatureMatches(payload, signature, _publicKey))
            {
                return LicenceDecision.Reject(LicenceFailure.BadSignature);
            }

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(Encoding.UTF8.GetString(payload));
            }
            catch (JsonException)
            {
                return LicenceDecision.Reject(LicenceFailure.Incomplete);
            }

            using (document)
            {
                var root = document.RootElement;
                if (!root.TryGetProperty("format", out var formatElement) || formatElement.ValueKind != JsonValueKind.Number || !formatElement.TryGetInt32(out var format))
                {
                    return LicenceDecision.Reject(LicenceFailure.Incomplete);
                }

                if (format != LicencePayload.SupportedFormat)
                {
                    return LicenceDecision.Reject(LicenceFailure.UnsupportedFormat);
                }

                if (!TryText(root, "productId", out var productId) || !TryText(root, "licenceId", out var licenceId) || !TryText(root, "licenseeName", out var licenseeName) || !TryText(root, "fingerprint", out var fingerprint))
                {
                    return LicenceDecision.Reject(LicenceFailure.Incomplete);
                }

                if (productId != LicencePayload.ProductId)
                {
                    return LicenceDecision.Reject(LicenceFailure.WrongProduct);
                }

                if (!string.Equals(fingerprint, machineFingerprint, StringComparison.Ordinal))
                {
                    return LicenceDecision.Reject(LicenceFailure.WrongMachine);
                }

                return LicenceDecision.Accept(licenceId, licenseeName, Sha256(payload), fingerprint);
            }
        }

        private static bool TryText(JsonElement root, string name, out string value)
        {
            value = "";
            if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            value = element.GetString() ?? "";
            return !string.IsNullOrWhiteSpace(value);
        }

        private static string Sha256(byte[] payload)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(payload);
                var builder = new StringBuilder(hash.Length * 2);
                foreach (var part in hash)
                {
                    builder.Append(part.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }
    }
}
