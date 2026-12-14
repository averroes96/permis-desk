using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using AutoEcole.Documents;

namespace AutoEcole.Desktop
{
    /// <summary>The official forms (Model 01, Annex 04): written as PDF under Documents/Officiels and opened for printing.</summary>
    public partial class ShellWindow
    {
        private void PrintExamList(string sessionId)
        {
            var session = new ExamSessionEditor(new SqliteExamSessionStore(_paths.DatabaseFile)).Load(sessionId);
            if (session == null)
            {
                return;
            }

            var form = OfficialForms.ExamList(session, _office.School());
            WriteOfficialForm("modele01-" + session.ExamOn + "-" + session.CategoryCode, path => OfficialFormsPdf.WriteExamList(form, FontPath(), path));
        }

        private void PrintTrainingCard(string enrolmentId)
        {
            if (string.IsNullOrEmpty(_openCandidateId))
            {
                return;
            }

            var now = DateTime.Now;
            var file = _candidateEditor.Open(_openCandidateId, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            var enrolment = file.Enrolments.FirstOrDefault(item => item.Id == enrolmentId);
            if (enrolment == null)
            {
                return;
            }

            var form = OfficialForms.TrainingCard(_office.School(), file, enrolment, _lessons.LessonsFor(enrolmentId), _exams.Attempts(enrolmentId));
            WriteOfficialForm("annexe04-" + enrolment.PublicCode, path => OfficialFormsPdf.WriteTrainingCard(form, FontPath(), path));
        }

        private void WriteOfficialForm(string name, Action<string> write)
        {
            var safe = new string(name.Select(character => Path.GetInvalidFileNameChars().Contains(character) ? '-' : character).ToArray());
            var path = Path.Combine(_paths.Root, "Documents", "Officiels",
                safe + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".pdf");
            try
            {
                write(path);
            }
            catch (Exception exception)
            {
                // Missing font, locked file, layout error: report it instead of closing the app.
                ShowToastText(string.Format(CultureInfo.InvariantCulture, _catalog.Get("forms.failed"), exception.Message));
                return;
            }

            ShowToastText(string.Format(CultureInfo.InvariantCulture, _catalog.Get("forms.saved"), Path.GetFileName(path)));
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception || exception is FileNotFoundException)
            {
                // No PDF viewer installed: the file is saved and the toast names it.
            }
        }

        /// <summary>Receipt for a payment or refund of the open file: issued once, then reprinted with the same number.</summary>
        private void PrintReceipt(string transactionId)
        {
            if (_session == null)
            {
                return;
            }

            try
            {
                var document = _office.IssueReceipt(transactionId, _catalog.Language, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
                WritePdf(document);
                new PrintPreviewWindow(document, _catalog.Get) { Owner = this }.Show();
                ReloadCandidate();
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("doc.", StringComparison.Ordinal))
            {
                ShowToastText(_catalog.Get(exception.Message));
            }
        }

        private void PrintStatement(string enrolmentId)
        {
            try
            {
                var document = _office.Statement(enrolmentId, _catalog.Language);
                WritePdf(document);
                new PrintPreviewWindow(document, _catalog.Get) { Owner = this }.Show();
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("doc.", StringComparison.Ordinal))
            {
                ShowToastText(_catalog.Get(exception.Message));
            }
        }

        private static string FontPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts", "NotoNaskhArabic-Regular.ttf");
        }
    }
}
