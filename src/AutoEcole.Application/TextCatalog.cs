using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace AutoEcole.Application
{
    public sealed class TextCatalog
    {
        private readonly Dictionary<string, string> _entries;

        private TextCatalog(string language, Dictionary<string, string> entries)
        {
            Language = language;
            _entries = entries;
        }

        public string Language { get; private set; }

        public bool IsRightToLeft => Language == "ar";

        public IReadOnlyCollection<string> Keys => _entries.Keys.ToList();

        public static TextCatalog Load(string language)
        {
            return new TextCatalog(Normalize(language), Read(Normalize(language)));
        }

        public void Use(string language)
        {
            language = Normalize(language);
            var entries = Read(language);
            _entries.Clear();
            foreach (var pair in entries)
            {
                _entries.Add(pair.Key, pair.Value);
            }

            Language = language;
        }

        public string Get(string key)
        {
            if (!_entries.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException("Missing text: " + key);
            }

            return value;
        }

        public static void EnsureFrenchAndArabicMatch()
        {
            var french = Read("fr");
            var arabic = Read("ar");
            var frenchKeys = french.Keys.OrderBy(key => key, StringComparer.Ordinal).ToList();
            var arabicKeys = arabic.Keys.OrderBy(key => key, StringComparer.Ordinal).ToList();
            if (!frenchKeys.SequenceEqual(arabicKeys))
            {
                throw new InvalidOperationException("French and Arabic text keys differ.");
            }

            foreach (var key in frenchKeys)
            {
                if (string.IsNullOrWhiteSpace(french[key]) || string.IsNullOrWhiteSpace(arabic[key]))
                {
                    throw new InvalidOperationException("Empty text: " + key);
                }
            }
        }

        private static string Normalize(string language)
        {
            return language == "ar" ? "ar" : "fr";
        }

        private static Dictionary<string, string> Read(string language)
        {
            var name = "AutoEcole.Application.Localization." + language + ".json";
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("Missing resource " + name);
                }

                using (var reader = new StreamReader(stream))
                {
                    var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(reader.ReadToEnd());
                    if (entries == null)
                    {
                        throw new InvalidOperationException("Empty resource " + name);
                    }

                    return entries;
                }
            }
        }
    }
}
