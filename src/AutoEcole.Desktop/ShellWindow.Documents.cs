using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using AutoEcole.Application;
using AutoEcole.Documents;

namespace AutoEcole.Desktop
{
    /// <summary>Documents. The screen is <see cref="ViewModels.DocumentsViewModel"/>; the shell writes, prints and previews.</summary>
    public partial class ShellWindow
    {
        private readonly Dictionary<string, TextCatalog> _documentCatalogs = new Dictionary<string, TextCatalog>();

        private void OpenDocumentsButton_Click(object sender, RoutedEventArgs e)
        {
            ShowDocuments();
        }

        private void ShowDocuments()
        {
            if (Refused(Screens.Documents))
            {
                return;
            }

            HideWorkPanels();
            DocumentPanel.Visibility = Visibility.Visible;
            SetDesk(true, "documents");
            _timer.Start();
            Apply();
            _documents.Show();
        }

        private void HandleDocument(ViewModels.DocumentRequest request)
        {
            switch (request.Action)
            {
                case ViewModels.DocumentAction.Preview:
                    new PrintPreviewWindow(request.Document, TextFor(request.Document)) { Owner = this }.Show();
                    break;
                case ViewModels.DocumentAction.Pdf:
                    OpenSchoolDocument(request.Document);
                    break;
                default:
                    PrintSchoolDocument(request.Document);
                    break;
            }
        }

        /// <summary>Writes the PDF and sends it to the printer through the PDF viewer; without one that prints, opens it.</summary>
        private void PrintSchoolDocument(PrintableDocument document)
        {
            string path;
            try
            {
                path = WritePdf(document);
            }
            catch (Exception exception) when (!(exception is InvalidOperationException invalid && invalid.Message.StartsWith("doc.", StringComparison.Ordinal)))
            {
                ShowToastText(string.Format(CultureInfo.InvariantCulture, _catalog.Get("forms.failed"), exception.Message));
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(path) { Verb = "print", UseShellExecute = true });
            }
            catch (Exception exception) when (exception is Win32Exception || exception is FileNotFoundException || exception is InvalidOperationException)
            {
                OpenPdf(path);
            }
        }

        /// <summary>The captions of a document in its own language, which may not be the interface's.</summary>
        private Func<string, string> TextFor(PrintableDocument document)
        {
            var language = document.Language == "ar" ? "ar" : "fr";
            if (!_documentCatalogs.TryGetValue(language, out var catalog))
            {
                catalog = TextCatalog.Load(language);
                _documentCatalogs[language] = catalog;
            }

            return catalog.Get;
        }

        /// <summary>Writes the PDF under the data folder and returns its full path.</summary>
        private string WritePdf(PrintableDocument document)
        {
            var logo = document.School.LogoPath ?? "";
            if (logo.Length > 0 && !Path.IsPathRooted(logo))
            {
                logo = Path.Combine(_paths.Root, logo.Replace('/', Path.DirectorySeparatorChar));
            }

            document.School.LogoPath = File.Exists(logo) ? logo : "";
            if (document.Progress != null && document.Progress.PhotoPath.Length > 0 && !Path.IsPathRooted(document.Progress.PhotoPath))
            {
                document.Progress.PhotoPath = Path.Combine(_paths.Root, document.Progress.PhotoPath.Replace('/', Path.DirectorySeparatorChar));
            }
            var relative = string.IsNullOrEmpty(document.RelativePath)
                ? Path.Combine("Documents", "Generated", document.Kind + "-" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".pdf")
                : document.RelativePath;
            var full = Path.IsPathRooted(relative) ? relative : Path.Combine(_paths.Root, relative.Replace('/', Path.DirectorySeparatorChar));
            QuestPdfDocuments.Write(document, TextFor(document), Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts", "NotoNaskhArabic-Regular.ttf"), full);
            return full;
        }

        private void RefreshDashboard()
        {
            _today.Refresh();
        }
    }
}
