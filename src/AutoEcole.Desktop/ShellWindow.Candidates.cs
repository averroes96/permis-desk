using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using AutoEcole.Application;
using Microsoft.Win32;

namespace AutoEcole.Desktop
{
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
            CandidateError.Text = "";
            _timer.Start();
            Apply();
            SearchCandidates();
        }

        private void CandidateBackButton_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void CandidateSearchButton_Click(object sender, RoutedEventArgs e)
        {
            SearchCandidates();
        }

        private void SearchCandidates()
        {
            CandidateResults.Children.Clear();
            var rows = _candidateEditor.Search(CandidateSearchBox.Text);
            CandidateEmpty.Text = rows.Count == 0 ? _catalog.Get("candidate.empty") : "";
            foreach (var row in rows)
            {
                var arabic = string.IsNullOrWhiteSpace(row.ArabicFamilyName) ? "" : "  ·  " + row.ArabicGivenName + " " + row.ArabicFamilyName;
                var button = new Button
                {
                    Style = RowStyle,
                    Content = CandidateRowContent(row.FamilyName + " " + row.GivenName, row.PublicCode + arabic),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = row.Id
                };
                button.Click += OpenCandidate_Click;
                CandidateResults.Children.Add(button);
            }
        }

        private StackPanel CandidateRowContent(string title, string subtitle)
        {
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            body.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 12,
                Foreground = Themed("Brush.Muted"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0)
            });
            return body;
        }

        private void OpenCandidate_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string candidateId)
            {
                ShowCandidate(candidateId);
            }
        }

        private void CandidateNewButton_Click(object sender, RoutedEventArgs e)
        {
            _openCandidateId = "";
            _photoRelativePath = "";
            CandidateForm.Visibility = Visibility.Visible;
            CandidateCode.Text = "";
            FamilyBox.Text = "";
            GivenBox.Text = "";
            ArabicFamilyBox.Text = "";
            ArabicGivenBox.Text = "";
            BirthBox.Text = "";
            BirthPlaceBox.Text = "";
            CandidatePhoneBox.Text = "";
            CandidateAddressBox.Text = "";
            CandidateCommuneBox.Text = "";
            CandidateNotesBox.Text = "";
            CandidatePhotoName.Text = "";
            CandidateWarning.Text = "";
            CandidateError.Text = "";
            CandidateArchiveButton.Visibility = Visibility.Collapsed;
            CandidateEnrolButton.Visibility = Visibility.Collapsed;
            EnrolmentList.Children.Clear();
            SelectSex("");
            _journey.Clear();
            FillCategoryList("");
        }

        private void ShowCandidate(string candidateId)
        {
            var file = _candidateEditor.Open(candidateId, DateTime.Now.ToString("yyyy-MM-dd"), DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            _openCandidateId = file.Id;
            _photoRelativePath = file.PhotoRelativePath;
            CandidateForm.Visibility = Visibility.Visible;
            CandidateCode.Text = file.PublicCode;
            FamilyBox.Text = file.FamilyName;
            GivenBox.Text = file.GivenName;
            ArabicFamilyBox.Text = file.ArabicFamilyName;
            ArabicGivenBox.Text = file.ArabicGivenName;
            BirthBox.Text = CandidateRules.ToDisplayDate(file.BirthDate);
            BirthPlaceBox.Text = file.BirthPlace;
            CandidatePhoneBox.Text = file.Phone;
            CandidateAddressBox.Text = file.AddressLine;
            CandidateCommuneBox.Text = file.Commune;
            CandidateNotesBox.Text = file.Notes;
            SelectSex(file.Sex);
            CandidatePhotoName.Text = file.PhotoRelativePath;
            CandidateWarning.Text = file.HasIncompleteMandatoryDocuments ? _catalog.Get("candidate.incomplete") : "";
            CandidateError.Text = "";
            CandidateArchiveButton.Visibility = Visibility.Visible;
            CandidateEnrolButton.Visibility = Visibility.Visible;
            FillCategoryList(file.Enrolments.Count == 0 ? "" : file.Enrolments[0].CategoryId);
            BuildEnrolments(file);
            _journey.Load(file);
        }

        private void SelectSex(string sex)
        {
            CandidateSexList.SelectedItem = sex == Sexes.Male ? CandidateSexMale : sex == Sexes.Female ? CandidateSexFemale : CandidateSexNone;
        }

        private string SelectedSex()
        {
            return CandidateSexList.SelectedItem is ComboBoxItem item && item.Tag is string tag ? tag : "";
        }

        private void FillCategoryList(string selectedCategoryId)
        {
            CandidateCategoryList.Items.Clear();
            foreach (var programme in _programmes.CurrentProgrammes())
            {
                var item = new ComboBoxItem
                {
                    Content = _catalog.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr,
                    Tag = programme.CategoryId
                };
                CandidateCategoryList.Items.Add(item);
                if (programme.CategoryId == selectedCategoryId)
                {
                    CandidateCategoryList.SelectedItem = item;
                }
            }

            if (CandidateCategoryList.SelectedItem == null && CandidateCategoryList.Items.Count > 0)
            {
                CandidateCategoryList.SelectedIndex = 0;
            }
        }

        private void BuildEnrolments(CandidateFile file)
        {
            _loadingCandidate = true;
            EnrolmentList.Children.Clear();
            foreach (var enrolment in file.Enrolments)
            {
                var block = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
                block.Children.Add(new TextBlock { Text = enrolment.PublicCode + "  ·  " + enrolment.CategoryCode, FontSize = 18 });
                foreach (var document in enrolment.Documents)
                {
                    var row = new Grid { Margin = new Thickness(0, 8, 0, 0) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
                    var label = (_catalog.Language == "ar" ? document.LabelAr : document.LabelFr) + (document.Mandatory ? "" : "");
                    var name = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
                    var status = new ComboBox { Margin = new Thickness(8, 0, 0, 0), Tag = document.Id };
                    foreach (var code in new[] { DocumentStatuses.Missing, DocumentStatuses.Submitted, DocumentStatuses.UnderReview, DocumentStatuses.Validated, DocumentStatuses.Rejected, DocumentStatuses.Expired })
                    {
                        var item = new ComboBoxItem { Content = _catalog.Get("candidate.status." + code), Tag = code };
                        status.Items.Add(item);
                        if (code == document.Status)
                        {
                            status.SelectedItem = item;
                        }
                    }

                    status.SelectionChanged += DocumentStatus_SelectionChanged;
                    var attach = new Button { Content = _catalog.Get("candidate.attach"), Margin = new Thickness(8, 0, 0, 0), Tag = document.Id };
                    attach.Click += AttachDocument_Click;
                    Grid.SetColumn(status, 1);
                    Grid.SetColumn(attach, 2);
                    row.Children.Add(name);
                    row.Children.Add(status);
                    row.Children.Add(attach);
                    var source = FindCopySource(file, enrolment.Id, document.Code);
                    if (source != null)
                    {
                        var copy = new Button
                        {
                            Content = _catalog.Get("candidate.copy"),
                            Margin = new Thickness(8, 0, 0, 0),
                            Tag = source.Id + "|" + enrolment.Id
                        };
                        copy.Click += CopyDocument_Click;
                        Grid.SetColumn(copy, 3);
                        row.Children.Add(copy);
                    }

                    block.Children.Add(row);
                }

                EnrolmentList.Children.Add(block);
            }

            _loadingCandidate = false;
        }

        private static EnrolmentDocument? FindCopySource(CandidateFile file, string enrolmentId, string code)
        {
            foreach (var enrolment in file.Enrolments)
            {
                if (enrolment.Id == enrolmentId)
                {
                    continue;
                }

                foreach (var document in enrolment.Documents)
                {
                    if (document.Code == code && !string.IsNullOrWhiteSpace(document.FileRelativePath))
                    {
                        return document;
                    }
                }
            }

            return null;
        }

        private void CandidateSaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null)
            {
                return;
            }

            CandidateError.Text = "";
            var draft = ReadCandidate();
            var savedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
            if (string.IsNullOrEmpty(_openCandidateId))
            {
                var errors = _candidateEditor.Register(draft, _session.UserId, savedAt, out var candidateId);
                if (errors.Count > 0)
                {
                    CandidateError.Text = _catalog.Get(errors[0]);
                    return;
                }

                ShowCandidate(candidateId);
                SearchCandidates();
                ShowToast("shell.saved");
                return;
            }

            var updateErrors = _candidateEditor.Update(_openCandidateId, draft, savedAt);
            if (updateErrors.Count > 0)
            {
                CandidateError.Text = _catalog.Get(updateErrors[0]);
                return;
            }

            ShowCandidate(_openCandidateId);
            SearchCandidates();
            ShowToast("shell.saved");
        }

        private CandidateDraft ReadCandidate()
        {
            var categoryId = "";
            if (CandidateCategoryList.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                categoryId = tag;
            }

            return new CandidateDraft
            {
                FamilyName = FamilyBox.Text,
                GivenName = GivenBox.Text,
                ArabicFamilyName = ArabicFamilyBox.Text,
                ArabicGivenName = ArabicGivenBox.Text,
                BirthDate = BirthBox.Text,
                BirthPlace = BirthPlaceBox.Text,
                Phone = CandidatePhoneBox.Text,
                AddressLine = CandidateAddressBox.Text,
                Commune = CandidateCommuneBox.Text,
                Notes = CandidateNotesBox.Text,
                Sex = SelectedSex(),
                CategoryId = categoryId,
                PhotoRelativePath = _photoRelativePath
            };
        }

        private void CandidatePhotoButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = "PNG, JPEG|*.png;*.jpg;*.jpeg" };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var folderId = string.IsNullOrEmpty(_openCandidateId) ? Guid.NewGuid().ToString() : _openCandidateId;
            _photoRelativePath = CopyCandidateFile(dialog.FileName, folderId, "photo");
            CandidatePhotoName.Text = _photoRelativePath;
        }

        private void CandidateArchiveButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_openCandidateId))
            {
                return;
            }

            _candidates.Archive(_openCandidateId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            _openCandidateId = "";
            CandidateForm.Visibility = Visibility.Collapsed;
            EnrolmentList.Children.Clear();
            _journey.Clear();
            SearchCandidates();
        }

        private void CandidateEnrolButton_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null || string.IsNullOrEmpty(_openCandidateId) || !(CandidateCategoryList.SelectedItem is ComboBoxItem item) || !(item.Tag is string categoryId))
            {
                return;
            }

            try
            {
                _candidates.Enrol(_openCandidateId, categoryId, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
                ShowCandidate(_openCandidateId);
            }
            catch (InvalidOperationException exception)
            {
                CandidateError.Text = _catalog.Get(exception.Message);
            }
        }

        private void DocumentStatus_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingCandidate || _session == null || !(sender is ComboBox box) || !(box.Tag is string documentId) || !(box.SelectedItem is ComboBoxItem item) || !(item.Tag is string status))
            {
                return;
            }

            _candidates.SetDocumentStatus(documentId, status, "", _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            var file = _candidateEditor.Open(_openCandidateId, DateTime.Now.ToString("yyyy-MM-dd"), DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            CandidateWarning.Text = file.HasIncompleteMandatoryDocuments ? _catalog.Get("candidate.incomplete") : "";
        }

        private void AttachDocument_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.Tag is string documentId) || string.IsNullOrEmpty(_openCandidateId))
            {
                return;
            }

            var dialog = new OpenFileDialog { Filter = "PDF, PNG, JPEG|*.pdf;*.png;*.jpg;*.jpeg" };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var relative = CopyCandidateFile(dialog.FileName, _openCandidateId, documentId);
            _candidates.AttachFile(documentId, relative, Sha256(dialog.FileName), DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            ShowCandidate(_openCandidateId);
        }

        private void CopyDocument_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.Tag is string pair))
            {
                return;
            }

            var parts = pair.Split('|');
            try
            {
                _candidates.CopyFile(parts[0], parts[1], DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
                ShowCandidate(_openCandidateId);
            }
            catch (InvalidOperationException exception)
            {
                CandidateError.Text = _catalog.Get(exception.Message);
            }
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
