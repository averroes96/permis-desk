using System;
using System.IO;
using AutoEcole.Application;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AutoEcole.Documents
{
    public static class QuestPdfDocuments
    {
        public const string FontFamilyName = "Noto Naskh Arabic";

        private static readonly object Gate = new object();
        private static readonly System.Collections.Generic.HashSet<string> Registered = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void Write(PrintableDocument document, string fontPath, string pdfPath)
        {
            if (!File.Exists(fontPath))
            {
                throw new FileNotFoundException("The Arabic font is missing.", fontPath);
            }

            if (document.Receipt != null)
            {
                SchoolDocumentsPdf.WriteReceipt(document.Receipt, fontPath, pdfPath);
                return;
            }

            if (document.Statement != null)
            {
                SchoolDocumentsPdf.WriteStatement(document.Statement, fontPath, pdfPath);
                return;
            }

            if (document.Progress != null)
            {
                SchoolDocumentsPdf.WriteProgress(document.Progress, fontPath, pdfPath);
                return;
            }

            // Every other document: the same school style, its captions in the document's own language.
            SchoolDocumentsPdf.WriteSheet(document, fontPath, pdfPath);
        }

        /// <summary>Licence and the bundled Arabic font, registered once per process.</summary>
        internal static void Prepare(string fontPath)
        {
            if (!File.Exists(fontPath))
            {
                throw new FileNotFoundException("The Arabic font is missing.", fontPath);
            }

            QuestPDF.Settings.License = LicenseType.Community;
            // Only the fonts shipped with the app: a document looks the same on every computer.
            QuestPDF.Settings.UseEnvironmentFonts = false;
            // A name with a character no bundled font has (an emoji…) prints a blank box instead of failing the whole document.
            QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;
            lock (Gate)
            {
                // Once per folder: the app always uses its fonts folder; tests may use another.
                var directory = Path.GetDirectoryName(Path.GetFullPath(fontPath)) ?? "";
                if (Registered.Add(directory))
                {
                    Register(fontPath);
                    // The interface faces, when they sit next to the Arabic font (the app's fonts folder).
                    HasOverpass |= RegisterAll(directory, "Overpass-*.ttf");
                    HasKufi |= RegisterAll(directory, "NotoKufiArabic-*.ttf");
                }
            }
        }

        internal static bool HasOverpass { get; private set; }

        internal static bool HasKufi { get; private set; }

        /// <summary>Body faces in fallback order: Latin first in French, Arabic first in Arabic.</summary>
        internal static string[] BodyFaces(bool arabic)
        {
            var faces = new System.Collections.Generic.List<string>();
            if (arabic)
            {
                faces.Add(FontFamilyName);
            }

            if (HasOverpass)
            {
                faces.Add("Overpass");
            }

            if (!arabic)
            {
                faces.Add(FontFamilyName);
            }

            return faces.ToArray();
        }

        /// <summary>Heading faces: Kufi for Arabic titles when bundled, as on screen.</summary>
        internal static string[] HeadingFaces(bool arabic)
        {
            if (arabic && HasKufi)
            {
                var faces = new System.Collections.Generic.List<string> { "Noto Kufi Arabic" };
                faces.AddRange(BodyFaces(true));
                return faces.ToArray();
            }

            return BodyFaces(arabic);
        }

        private static bool RegisterAll(string directory, string pattern)
        {
            if (directory.Length == 0 || !Directory.Exists(directory))
            {
                return false;
            }

            var files = Directory.GetFiles(directory, pattern);
            foreach (var file in files)
            {
                Register(file);
            }

            return files.Length > 0;
        }

        private static void Register(string file)
        {
            using (var stream = File.OpenRead(file))
            {
                QuestPDF.Drawing.FontManager.RegisterFont(stream);
            }
        }
    }
}
