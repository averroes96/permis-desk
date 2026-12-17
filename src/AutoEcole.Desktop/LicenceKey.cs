using System.IO;
using System.Reflection;
using AutoEcole.Licensing;

namespace AutoEcole.Desktop
{
    public static class DevelopmentLicenceKey
    {
        public static System.Security.Cryptography.RSAParameters Load()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AutoEcole.Desktop.dev-licence-public.json"))
            {
                if (stream == null)
                {
                    throw new FileNotFoundException("The development licence public key is missing from the build.");
                }

                using (var reader = new StreamReader(stream))
                {
                    return RsaKeyFile.Read(reader.ReadToEnd(), includePrivate: false);
                }
            }
        }
    }
}
