using System;
using System.Linq;
using System.Security.Cryptography;
using AutoEcole.Application;

namespace AutoEcole.Licensing
{
    /// <summary>
    /// The signature of a release's checksums (SHA256SUMS.txt), made on the vendor's own computer with the update key, a key
    /// pair of its own (never the licence key). The application runs an update only when this signature and the file's checksum
    /// both hold, so a release nobody signed, or a file changed on the way, is never run as administrator.
    /// </summary>
    public static class ReleaseSignature
    {
        /// <summary>Base64 RSA-SHA256 (PKCS#1 v1.5) signature of the checksum file's exact bytes.</summary>
        public static string Sign(byte[] checksums, RSAParameters privateKey)
        {
            return Convert.ToBase64String(LicenceCrypto.Sign(checksums, privateKey));
        }

        /// <summary>True when <paramref name="signature"/> (base64, whitespace ignored) signs these exact bytes.</summary>
        public static bool Verify(byte[] checksums, string signature, RSAParameters publicKey)
        {
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(new string((signature ?? "").Where(character => !char.IsWhiteSpace(character)).ToArray()));
            }
            catch (FormatException)
            {
                return false;
            }

            if (bytes.Length == 0)
            {
                return false;
            }

            try
            {
                return LicenceCrypto.SignatureMatches(checksums, bytes, publicKey);
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        /// <summary>The two halves belong together: the private key signs what the public key checks.</summary>
        public static bool SamePair(RSAParameters privateKey, RSAParameters publicKey)
        {
            return privateKey.Modulus != null && publicKey.Modulus != null && privateKey.Modulus.SequenceEqual(publicKey.Modulus);
        }
    }

    public sealed class RsaReleaseVerifier : IReleaseVerifier
    {
        private readonly RSAParameters _publicKey;

        public RsaReleaseVerifier(RSAParameters publicKey)
        {
            _publicKey = publicKey;
        }

        public bool Verify(byte[] checksums, string signature)
        {
            return ReleaseSignature.Verify(checksums, signature, _publicKey);
        }
    }
}
