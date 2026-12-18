using System.IO;
using System.Reflection;
using AutoEcole.Licensing;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// The public key licences are checked against, embedded at build time: the product key in a Release build, the
    /// development key of tests\keys in a Debug build (see the project file and docs\licence-keys.md).
    /// </summary>
    public static class LicenceKey
    {
#if DEVELOPMENT_LICENCE_KEY
        /// <summary>True in a build that accepts licences signed with the development key, which anyone with the repository can issue.</summary>
        public const bool IsDevelopment = true;
#else
        public const bool IsDevelopment = false;
#endif

        public static System.Security.Cryptography.RSAParameters Load()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AutoEcole.Desktop.licence-public.json"))
            {
                if (stream == null)
                {
                    throw new FileNotFoundException("The licence public key is missing from the build.");
                }

                using (var reader = new StreamReader(stream))
                {
                    return RsaKeyFile.Read(reader.ReadToEnd(), includePrivate: false);
                }
            }
        }
    }
}
