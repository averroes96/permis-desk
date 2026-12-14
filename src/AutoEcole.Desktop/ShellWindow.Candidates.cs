using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;
using AutoEcole.Desktop.ViewModels;
using Microsoft.Win32;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// The candidate file panel. Its content is <see cref="CandidateFileViewModel"/>; the shell opens files, and does what
    /// a view model cannot: file pickers, copying scans and photos under Documents, opening a stored file.
    /// </summary>
    public partial class ShellWindow
    {
        private void OpenCandidatesButton_Click(object sender, RoutedEventArgs e)
        {
            ShowCandidates();
        }

        private void ShowCandidates()
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Collapsed;
            InstructorPanel.Visibility = Visibility.Collapsed;
            VehiclePanel.Visibility = Visibility.Collapsed;
            LessonPanel.Visibility = Visibility.Collapsed;
            ExamPanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            BackupPanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Visible;
            SetDesk(true, "candidates");
            _timer.Start();
            Apply();
        }

        /// <summary>The new-candidate form (from the board, the home screen).</summary>
        private void StartNewCandidate()
        {
            ShowCandidates();
            _openCandidateId = "";
            _candidateFile.StartNew();
        }

        /// <summary>Opens a candidate file. <paramref name="tab"/> picks the tab; otherwise the one already open stays.</summary>
        private void ShowCandidate(string candidateId, string? tab = null)
        {
            var now = DateTime.Now;
            var file = _candidateEditor.Open(candidateId, now.ToString("yyyy-MM-dd"), now.ToString("yyyy-MM-ddTHH:mm:ss"));
            _openCandidateId = file.Id;
            _candidateFile.Load(file, tab);
        }

        /// <summary>Re-reads the open file after an action in it (payment, result, document), keeping the tab.</summary>
        private void ReloadCandidate()
        {
            if (!string.IsNullOrEmpty(_openCandidateId))
            {
                ShowCandidate(_openCandidateId);
            }
        }

        /// <summary>Current licence categories, for a new candidate or a new enrolment.</summary>
        private IReadOnlyList<OptionViewModel> CategoryOptions()
        {
            return _programmes.CurrentProgrammes()
                .Select(programme => new OptionViewModel(programme.CategoryId, programme.CategoryCode + " · " + (_catalog.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr)))
                .ToList();
        }

        /// <summary>Picks a scan for a document and copies it under Documents/Candidates/{candidate}; null when cancelled.</summary>
        private AttachedScan? AttachScan(string candidateId, string documentId)
        {
            var dialog = new OpenFileDialog { Filter = "PDF, PNG, JPEG|*.pdf;*.png;*.jpg;*.jpeg" };
            if (dialog.ShowDialog(this) != true)
            {
                return null;
            }

            try
            {
                return new AttachedScan(CopyCandidateFile(dialog.FileName, candidateId, documentId), Sha256(dialog.FileName));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                ShowToastText(exception.Message);
                return null;
            }
        }

        /// <summary>Picks a photo and copies it as Documents/Candidates/{folder}/photo; null when cancelled.</summary>
        private string? PickPhoto(string folderId)
        {
            var dialog = new OpenFileDialog { Filter = "PNG, JPEG|*.png;*.jpg;*.jpeg" };
            if (dialog.ShowDialog(this) != true)
            {
                return null;
            }

            try
            {
                return CopyCandidateFile(dialog.FileName, folderId, "photo");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                ShowToastText(exception.Message);
                return null;
            }
        }

        private void OpenStoredFile(string relativePath)
        {
            var full = DataPath(relativePath);
            if (!File.Exists(full))
            {
                ShowToastText(_catalog.Get("dossier.fileMissing"));
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(full) { UseShellExecute = true });
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception || exception is FileNotFoundException)
            {
                ShowToastText(exception.Message);
            }
        }

        private string DataPath(string relativePath)
        {
            return Path.Combine(_paths.Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private string CopyCandidateFile(string source, string folderId, string name)
        {
            var directory = Path.Combine(_paths.Root, "Documents", "Candidates", folderId);
            Directory.CreateDirectory(directory);
            var targetName = name + Path.GetExtension(source);
            File.Copy(source, Path.Combine(directory, targetName), true);
            return Path.Combine("Documents", "Candidates", folderId, targetName);
        }

        private static string Sha256(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
