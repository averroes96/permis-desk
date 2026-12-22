using System.IO;
using System.Reflection;
using AutoEcole.Application;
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

        /// <summary>
        /// Days of the free trial. A development build can shorten it with the environment variable AUTOECOLE_TRIAL_DAYS (0: already
        /// over) to see the licence screen that follows; a Release build ignores the variable, so it cannot be used to extend a trial.
        /// </summary>
        public static int TrialDays()
        {
#if DEVELOPMENT_LICENCE_KEY
            var text = System.Environment.GetEnvironmentVariable("AUTOECOLE_TRIAL_DAYS");
            if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var days) && days >= 0 && days <= TrialService.Days)
            {
                return days;
            }
#endif
            return TrialService.Days;
        }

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
