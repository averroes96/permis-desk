using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using AutoEcole.Licensing;

namespace AutoEcole.LicenceIssuer
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var options = ReadOptions(args);
            if (options.ContainsKey("generate-keypair"))
            {
                var directory = Path.GetFullPath(options["generate-keypair"]);
                var repository = RepositoryAbove(directory);
                if (repository != null)
                {
                    // A private key in a working copy ends up committed sooner or later.
                    Console.Error.WriteLine("Refused: " + directory + " is inside the repository " + repository + ".");
                    Console.Error.WriteLine("Generate the key pair outside any repository, for example on a USB key kept by the vendor.");
                    return 3;
                }

                // "licence" (the default) signs licences; "update" signs releases. Two keys: one leaking does not give the other.
                var keyName = options.ContainsKey("key-name") ? options["key-name"] : "licence";
                if (keyName != "licence" && keyName != "update")
                {
                    Console.Error.WriteLine("Refused: --key-name is licence or update.");
                    return 2;
                }

                var privatePath = Path.Combine(directory, keyName + "-private.json");
                var publicPath = Path.Combine(directory, keyName + "-public.json");
                if (File.Exists(privatePath) || File.Exists(publicPath))
                {
                    Console.Error.WriteLine("Refused: a key pair already exists in " + directory + ". Replacing it would make everything it signed unusable.");
                    return 3;
                }

                Directory.CreateDirectory(directory);
                using (var rsa = RSA.Create(2048))
                {
                    var key = rsa.ExportParameters(true);
                    File.WriteAllText(privatePath, RsaKeyFile.Write(key, includePrivate: true));
                    File.WriteAllText(publicPath, RsaKeyFile.Write(key, includePrivate: false));
                }

                Console.WriteLine("Private key (keep it secret, keep a backup): " + privatePath);
                Console.WriteLine("Public key (copy it to src/AutoEcole.Desktop/Licensing/" + keyName + "-public.json): " + publicPath);
                return 0;
            }

            if (options.ContainsKey("sign-checksums"))
            {
                return SignChecksums(options);
            }

            if (!options.ContainsKey("private-key") || !options.ContainsKey("fingerprint") || !options.ContainsKey("licensee"))
            {
                Console.Error.WriteLine("Usage: AutoEcole.LicenceIssuer --private-key <file> --fingerprint <id> --licensee <name> [--output <file.aem>] [--licence-id <id>] [--issued-at <timestamp>]");
                Console.Error.WriteLine("       Without --output the licence text is printed, to copy and paste into the application (macOS: ... | pbcopy).");
                Console.Error.WriteLine("       AutoEcole.LicenceIssuer --generate-keypair <directory> [--key-name licence|update]");
                Console.Error.WriteLine("       AutoEcole.LicenceIssuer --sign-checksums <SHA256SUMS.txt> --private-key <update-private.json> [--public-key <update-public.json>]");
                return 2;
            }

            if (Path.GetFileName(options["private-key"]).StartsWith("dev-", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("Warning: development key. This licence is accepted by Debug builds only, never by a Release build.");
            }

            var privateKey = RsaKeyFile.Read(File.ReadAllText(options["private-key"]), includePrivate: true);
            var licenceId = options.ContainsKey("licence-id") ? options["licence-id"] : Guid.NewGuid().ToString();
            var issuedAt = options.ContainsKey("issued-at") ? options["issued-at"] : DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
            var text = LicencePayload.Issue(privateKey, licenceId, options["licensee"], issuedAt, options["fingerprint"]);
            if (!options.ContainsKey("output"))
            {
                // Only the licence on the standard output, so that it can be piped to the clipboard.
                Console.Out.Write(text);
                return 0;
            }

            var output = options["output"];
            var folder = Path.GetDirectoryName(output);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllText(output, text);
            Console.WriteLine(output);
            return 0;
        }

        /// <summary>
        /// Signs a release's SHA256SUMS.txt with the update key and writes SHA256SUMS.txt.sig beside it. With --public-key, refuses a
        /// private key that is not the other half of the key the application checks (the licence key by mistake, say).
        /// </summary>
        private static int SignChecksums(Dictionary<string, string> options)
        {
            if (!options.ContainsKey("private-key"))
            {
                Console.Error.WriteLine("Usage: AutoEcole.LicenceIssuer --sign-checksums <SHA256SUMS.txt> --private-key <update-private.json> [--public-key <update-public.json>]");
                return 2;
            }

            var checksumsPath = options["sign-checksums"];
            var privateKey = RsaKeyFile.Read(File.ReadAllText(options["private-key"]), includePrivate: true);
            if (options.ContainsKey("public-key"))
            {
                var publicKey = RsaKeyFile.Read(File.ReadAllText(options["public-key"]), includePrivate: false);
                if (!ReleaseSignature.SamePair(privateKey, publicKey))
                {
                    Console.Error.WriteLine("Refused: " + options["private-key"] + " is not the private half of " + options["public-key"] + ".");
                    return 3;
                }
            }

            var bytes = File.ReadAllBytes(checksumsPath);
            var signature = ReleaseSignature.Sign(bytes, privateKey);
            var signaturePath = checksumsPath + ".sig";
            File.WriteAllText(signaturePath, signature);
            Console.WriteLine(signaturePath);
            return 0;
        }

        /// <summary>The working copy that contains <paramref name="directory"/> (a folder with .git above it), or null.</summary>
        private static string? RepositoryAbove(string directory)
        {
            for (var folder = new DirectoryInfo(directory); folder != null; folder = folder.Parent)
            {
                if (Directory.Exists(Path.Combine(folder.FullName, ".git")) || File.Exists(Path.Combine(folder.FullName, ".git")))
                {
                    return folder.FullName;
                }
            }

            return null;
        }

        private static Dictionary<string, string> ReadOptions(string[] args)
        {
            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var index = 0; index < args.Length; index++)
            {
                var token = args[index];
                if (!token.StartsWith("--", StringComparison.Ordinal) || token.Length < 3)
                {
                    continue;
                }

                var name = token.Substring(2);
                if (index + 1 >= args.Length)
                {
                    throw new InvalidOperationException("Missing value for --" + name);
                }

                options[name] = args[++index];
            }

            return options;
        }
    }
}
