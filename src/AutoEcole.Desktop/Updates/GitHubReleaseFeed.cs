using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using AutoEcole.Application;
using AutoEcole.Licensing;

namespace AutoEcole.Desktop.Updates
{
    /// <summary>
    /// The releases of the public repository, read with no account: GitHub's API for the latest published release, then plain
    /// HTTPS downloads. Nothing about the school is sent; GitHub sees the computer's address, as for any web page.
    /// </summary>
    public sealed class GitHubReleaseFeed : IReleaseFeed
    {
        public const string Repository = "averroes96/permis-desk";

        private static readonly HttpClient Api = NewClient(TimeSpan.FromSeconds(30));
        private static readonly HttpClient Files = NewClient(TimeSpan.FromMinutes(30));

        public string LatestRelease()
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + Repository + "/releases/latest"))
            {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
                using (var response = Api.SendAsync(request).GetAwaiter().GetResult())
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                    {
                        // No release published yet.
                        return "{}";
                    }

                    response.EnsureSuccessStatusCode();
                    return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                }
            }
        }

        public void Download(string url, string path)
        {
            using (var response = Files.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
            {
                response.EnsureSuccessStatusCode();
                using (var input = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                using (var output = File.Create(path))
                {
                    input.CopyTo(output);
                }
            }
        }

        private static HttpClient NewClient(TimeSpan timeout)
        {
            // GitHub accepts TLS 1.2 and later only; .NET Framework on an old Windows may not offer it by default.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var client = new HttpClient { Timeout = timeout };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AutoEcoleManager", UpdateSetup.CurrentVersion().Replace('+', '.')));
            return client;
        }
    }

    /// <summary>This build's version and the update key embedded in it.</summary>
    public static class UpdateSetup
    {
        /// <summary>1.2.0 for a release, 0.0.0-5b90704 for a build of main (which never updates itself), 1.0.0 built by hand.</summary>
        public static string CurrentVersion()
        {
            var attribute = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return attribute?.InformationalVersion ?? "0.0.0";
        }

        /// <summary>The version shown in the sidebar and in Paramètres: 1.2.0, 0.0.0-g5b90704, or "1.0.0 (debug)" for a Debug build.</summary>
        public static string DisplayVersion()
        {
            var version = UpdateRules.DisplayVersion(CurrentVersion());
#if DEVELOPMENT_LICENCE_KEY
            return version + " (debug)";
#else
            return version;
#endif
        }

        /// <summary>The update service of a Release build, or null: a Debug build carries no update key and never updates.</summary>
        public static UpdateService? Create()
        {
#if DEVELOPMENT_LICENCE_KEY
            return null;
#else
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AutoEcole.Desktop.update-public.json"))
            {
                if (stream == null)
                {
                    return null;
                }

                using (var reader = new StreamReader(stream))
                {
                    var key = RsaKeyFile.Read(reader.ReadToEnd(), includePrivate: false);
                    var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoEcoleManager", "Updates");
                    var service = new UpdateService(new GitHubReleaseFeed(), new RsaReleaseVerifier(key), CurrentVersion(),
                        Environment.Is64BitProcess ? "x64" : "x86", folder);
                    return service.Enabled ? service : null;
                }
            }
#endif
        }
    }
}
