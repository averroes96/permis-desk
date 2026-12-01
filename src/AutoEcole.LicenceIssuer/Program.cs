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
                var directory = options["generate-keypair"];
                Directory.CreateDirectory(directory);
                using (var rsa = RSA.Create(2048))
                {
                    var key = rsa.ExportParameters(true);
                    File.WriteAllText(Path.Combine(directory, "dev-licence-private.json"), RsaKeyFile.Write(key, includePrivate: true));
                    File.WriteAllText(Path.Combine(directory, "dev-licence-public.json"), RsaKeyFile.Write(key, includePrivate: false));
                }

                Console.WriteLine(directory);
                return 0;
            }

            if (!options.ContainsKey("private-key") || !options.ContainsKey("fingerprint") || !options.ContainsKey("licensee") || !options.ContainsKey("output"))
            {
                Console.Error.WriteLine("Usage: AutoEcole.LicenceIssuer --private-key <file> --fingerprint <id> --licensee <name> --output <file.aem> [--licence-id <id>] [--issued-at <timestamp>]");
                Console.Error.WriteLine("       AutoEcole.LicenceIssuer --generate-keypair <directory>");
                return 2;
            }

            var privateKey = RsaKeyFile.Read(File.ReadAllText(options["private-key"]), includePrivate: true);
            var licenceId = options.ContainsKey("licence-id") ? options["licence-id"] : Guid.NewGuid().ToString();
            var issuedAt = options.ContainsKey("issued-at") ? options["issued-at"] : DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
            var text = LicencePayload.Issue(privateKey, licenceId, options["licensee"], issuedAt, options["fingerprint"]);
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
