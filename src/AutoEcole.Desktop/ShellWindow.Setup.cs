using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AutoEcole.Application;
using Microsoft.Win32;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// The first screens, as on their mockups: the setup wizard with the programme as its fifth step, sign-in (and the
    /// password chosen at a first sign-in), the licence activation and the idle lock. Full window, without the sidebar.
    /// </summary>
    public partial class ShellWindow
    {
        private const int StepCount = 5;
        private static readonly string[] StepKeys = { "language", "school", "account", "backup", "programme" };

        private const string LicenceActivatedBanner = "activated";
        private string _licenceBanner = "";
        private readonly List<DocumentRow> _documentRows = new List<DocumentRow>();
        private string? _logoSource;
        private int _step;
        private ProgrammeMode _programmeMode;
        private string _editingCategoryId = "";
        private bool _showingPassword;

        // ---- Texts, on every Apply ----

        private void ApplySetupTexts()
        {
            SetupFrame.Visibility = WizardPanel.Visibility == Visibility.Visible || ProgrammePanel.Visibility == Visibility.Visible
                ? Visibility.Visible
                : Visibility.Collapsed;

            // Setup
            SetupAsideNote.Text = _catalog.Get("setup.asideNote");
            PaintLanguages(SetupFrenchButton, SetupArabicButton, true);
            LanguageNote.Text = _catalog.Get("setup.languageNote");
            SchoolNameLabel.Text = Caps("wizard.school.name");
            ApprovalLabel.Text = Caps("setup.school.approval");
            ApprovalHint.Text = _catalog.Get("setup.school.approvalHint");
            AddressLabel.Text = Caps("wizard.school.address");
            WilayaLabel.Text = Caps("wizard.school.wilaya");
            CommuneLabel.Text = Caps("wizard.school.commune");
            PhoneLabel.Text = Caps("wizard.school.phone");
            EmailLabel.Text = Caps("wizard.school.email");
            LogoLabel.Text = Caps("wizard.school.logo");
            LogoBrowseButton.Content = _catalog.Get("setup.school.chooseLogo");
            SchoolPreviewCaption.Text = Caps("setup.school.preview");
            AdminNote.Text = _catalog.Get("setup.account.note");
            DisplayNameLabel.Text = Caps("wizard.admin.displayName");
            DisplayNameHint.Text = _catalog.Get("setup.account.displayNameHint");
            UsernameLabel.Text = Caps("wizard.admin.username");
            UsernameHint.Text = _catalog.Get("setup.account.usernameHint");
            PasswordLabel.Text = Caps("wizard.admin.password");
            ConfirmLabel.Text = Caps("wizard.admin.confirm");
            AdminRuleLengthText.Text = _catalog.Get("setup.rule.length");
            AdminRuleMatchText.Text = _catalog.Get("setup.rule.match");
            BackupLabel.Text = Caps("setup.backup.folder");
            BackupBrowseButton.Content = _catalog.Get("setup.browse");
            BackupWhenCaption.Text = Caps("setup.backup.whenCaption");
            BackupWhen.Text = _catalog.Get("setup.backup.when");
            BackupKeptCaption.Text = Caps("setup.backup.keptCaption");
            BackupKept.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("setup.backup.kept"),
                _store.Get("backup.daily_retention") ?? "7", _store.Get("backup.weekly_retention") ?? "4");
            BackupFailCaption.Text = Caps("setup.backup.failCaption");
            BackupFail.Text = _catalog.Get("setup.backup.fail");
            BackupAdvice.Text = _catalog.Get("setup.backup.advice");
            BackButton.Content = (_catalog.Language == "ar" ? "→ " : "← ") + _catalog.Get("wizard.back");
            NextButton.Content = _catalog.Get("setup.next");
            TheoryHoursLabel.Text = Caps("setup.programme.theoryHours");
            PracticalHoursLabel.Text = Caps("setup.programme.practicalHours");
            LessonMinutesLabel.Text = Caps("setup.programme.lessonMinutes");
            TheoryPriceLabel.Text = Caps("settings.programme.theoryPrice");
            PracticalPriceLabel.Text = Caps("settings.programme.practicalPrice");
            TotalPriceLabel.Text = Caps("settings.programme.totalPrice");
            PriceNote.Text = _catalog.Get("setup.programme.priceNote");
            DocumentsLabel.Text = Caps("setup.programme.documents");
            DocumentHeader.Text = Caps("setup.programme.document");
            MandatoryHeader.Text = Caps("programme.mandatory");
            ProgrammeProposalText.Text = Caps("setup.programme.proposal");
            ProgrammeBackButton.Content = (_catalog.Language == "ar" ? "→ " : "← ") + _catalog.Get("wizard.back");
            ProgrammeSaveButton.Content = _programmeMode == ProgrammeMode.Wizard ? _catalog.Get("setup.finish") : _catalog.Get("setup.programme.save");
            if (WizardPanel.Visibility == Visibility.Visible)
            {
                ShowStep();
            }
            else if (ProgrammePanel.Visibility == Visibility.Visible)
            {
                ShowProgrammeHeader();
                RelabelDocuments();
            }

            // Sign-in
            PaintLanguages(LoginFrenchButton, LoginArabicButton, false);
            FillLoginSchool();
            LoginTitle.Text = _catalog.Get("login.title");
            LoginIntro.Text = _catalog.Get("login.intro");
            LoginUsernameLabel.Text = Caps("login.username");
            LoginPasswordLabel.Text = Caps("login.password");
            LoginButton.Content = Caps("login.submit");
            LoginForgot.Text = _catalog.Get("login.forgot");
            LoginFooter.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("login.lockNote"), _store.IdleMinutes());
            var showTip = _catalog.Get(_showingPassword ? "login.hidePassword" : "login.showPassword");
            ShowPasswordButton.ToolTip = showTip;
            AutomationProperties.SetName(ShowPasswordButton, showTip);
            ChoosePasswordTitle.Text = _catalog.Get("password.choose.title");
            ChoosePasswordHint.Text = _catalog.Get("password.choose.hint");
            ChoosePasswordLabel.Text = Caps("password.choose.new");
            ChooseConfirmLabel.Text = Caps("password.choose.confirm");
            ChoosePasswordButton.Content = Caps("password.choose.submit");
            ChooseRuleLengthText.Text = _catalog.Get("setup.rule.length");
            ChooseRuleDifferentText.Text = _catalog.Get("password.rule.different");
            ChooseRuleMatchText.Text = _catalog.Get("setup.rule.match");
            FillChooseIdentity();

            // Licence
            PaintLanguages(LicenceFrenchButton, LicenceArabicButton, true);
            LicenceHeaderLine.Text = string.Join("  ·  ", new[] { _store.Get("school.name") ?? "", _session == null ? "" : string.Format(CultureInfo.InvariantCulture, _catalog.Get("licence.signedIn"), _session.DisplayName) }
                .Where(part => part.Length > 0));
            LicenceTitle.Text = _catalog.Get("licence.title");
            LicenceExplain.Text = _catalog.Get("licence.explain");
            FingerprintLabel.Text = _catalog.Get("licence.step1");
            FingerprintHint.Text = _catalog.Get("licence.step1Hint");
            FingerprintBox.Text = _fingerprint;
            CopyFingerprintButton.Content = _catalog.Get("licence.copy");
            SaveFingerprintButton.Content = _catalog.Get("licence.saveFile");
            LicenceImportTitle.Text = _catalog.Get("licence.step2");
            LicenceImportHint.Text = _catalog.Get("licence.step2Hint");
            LicenceImportButton.Content = _catalog.Get("licence.choose");
            LicenceOrText.Text = Caps("licence.or");
            LicencePasteTitle.Text = _catalog.Get("licence.pasteTitle");
            LicencePasteHint.Text = _catalog.Get("licence.pasteHint");
            LicencePasteButton.Content = _catalog.Get("licence.paste");
            LicenceActivateButton.Content = Caps("licence.activate");
            LicenceContinueButton.Content = Caps("licence.continue");
            LicenceTrialButton.Content = _catalog.Get("trial.keep");
            LicenceBackupTitle.Text = _catalog.Get("licence.backup.title");
            LicenceBackupText.Text = _catalog.Get("licence.backup.text");
            LicenceBackupButton.Content = _catalog.Get("licence.backup.button");
            LicenceBackupOpenButton.Content = _catalog.Get("licence.backup.open");
            LicenceFooter.Text = _catalog.Get("licence.footer") + (LicenceKey.IsDevelopment ? " " + _catalog.Get("licence.developmentBuild") : "");
            // The banner says what it said, in the language now chosen.
            if (LicencePanel.Visibility == Visibility.Visible && _licenceBanner.Length > 0)
            {
                if (_licenceBanner == LicenceActivatedBanner)
                {
                    ShowLicenceActivated(_licenseeName);
                }
                else
                {
                    ShowLicenceStatus(_licenceBanner);
                }
            }

            // Lock
            LockTitle.Text = _catalog.Get("lock.title");
            LockExplain.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("lock.explain"), _store.IdleMinutes());
            LockPasswordLabel.Text = Caps("lock.password");
            UnlockButton.Content = Caps("lock.unlock");
            FillLockIdentity();
        }

        /// <summary>A caption in capitals, as on the mockups; Arabic has no capitals and stays as written.</summary>
        private string Caps(string key)
        {
            var text = _catalog.Get(key);
            return _catalog.Language == "ar" ? text : text.ToUpper(CultureInfo.GetCultureInfo("fr-FR"));
        }

        /// <summary>The French and Arabic switch; on a blue panel the chosen one is white, on the light side it is dark.</summary>
        private void PaintLanguages(Button french, Button arabic, bool onBlue)
        {
            french.Content = "Français";
            arabic.Content = "العربية";
            foreach (var (button, chosen) in new[] { (french, _catalog.Language == "fr"), (arabic, _catalog.Language == "ar") })
            {
                if (onBlue)
                {
                    button.Background = chosen ? Brushes.White : Brushes.Transparent;
                    button.Foreground = chosen ? Themed("Brush.Primary") : Brushes.White;
                    button.BorderBrush = Brushes.White;
                }
                else
                {
                    button.Background = chosen ? Themed("Brush.Ink") : Brushes.White;
                    button.Foreground = chosen ? Brushes.White : Themed("Brush.Ink");
                    button.BorderBrush = chosen ? Themed("Brush.Ink") : new SolidColorBrush(Color.FromRgb(0xD1, 0xD5, 0xDB));
                }
            }
        }

        // ---- The steps ----

        private void ShowStep()
        {
            LanguageStep.Visibility = _step == 0 ? Visibility.Visible : Visibility.Collapsed;
            SchoolStep.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
            AdminStep.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
            BackupStep.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;
            BackButton.Visibility = _step == 0 ? Visibility.Hidden : Visibility.Visible;
            SetupFrame.Visibility = Visibility.Visible;
            FrenchButton.BorderBrush = _catalog.Language == "fr" ? Themed("Brush.Primary") : new SolidColorBrush(Color.FromRgb(0xE5, 0xE7, 0xEB));
            ArabicButton.BorderBrush = _catalog.Language == "ar" ? Themed("Brush.Primary") : new SolidColorBrush(Color.FromRgb(0xE5, 0xE7, 0xEB));
            FrenchButton.Background = _catalog.Language == "fr" ? Themed("Brush.PrimarySoft") : Themed("Brush.Card");
            ArabicButton.Background = _catalog.Language == "ar" ? Themed("Brush.PrimarySoft") : Themed("Brush.Card");
            SetupHeader(_step, true);
            UpdateSchoolPreview();
            UpdateAdminRules();
            UpdateBackupStatus();
        }

        /// <summary>The counter, title and line of a step, and the column of steps (none when a programme is only confirmed).</summary>
        private void SetupHeader(int step, bool wizard)
        {
            var key = "setup.step." + StepKeys[step];
            SetupBrandSub.Text = _catalog.Get(wizard ? "setup.brandSub" : "setup.confirmSub");
            SetupCounter.Text = wizard ? Caps("setup.counter").Replace("{0}", (step + 1).ToString(CultureInfo.InvariantCulture)).Replace("{1}", StepCount.ToString(CultureInfo.InvariantCulture)) : "";
            WizardTitle.Text = _catalog.Get(key + ".title");
            SetupIntro.Text = _catalog.Get(wizard ? key + ".intro" : "setup.confirm.intro");
            SetupSteps.Children.Clear();
            if (!wizard)
            {
                return;
            }

            for (var index = 0; index < StepCount; index++)
            {
                SetupSteps.Children.Add(StepRow(index, step));
            }
        }

        /// <summary>One step of the column: its round sign (a tick once done), the line to the next, its name and hint.</summary>
        private UIElement StepRow(int index, int current)
        {
            var done = index < current;
            var here = index == current;
            var row = new DockPanel();
            var side = new DockPanel { Width = 38, Margin = new Thickness(0, 0, 14, 0) };
            var sign = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(19),
                BorderThickness = new Thickness(3),
                BorderBrush = here || done ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x7F, 0xA3, 0xD3)),
                Background = here || done ? Brushes.White : Brushes.Transparent,
                Child = new TextBlock
                {
                    Text = done ? "✓" : (index + 1).ToString(CultureInfo.InvariantCulture),
                    FontSize = 16,
                    FontWeight = FontWeights.Black,
                    Foreground = here || done ? Themed("Brush.Primary") : new SolidColorBrush(Color.FromRgb(0xDC, 0xE7, 0xF5)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            if (done)
            {
                // A finished step can be opened again.
                sign.Cursor = Cursors.Hand;
                sign.ToolTip = _catalog.Get("setup.step." + StepKeys[index] + ".label");
                var target = index;
                sign.MouseLeftButtonUp += (sender, args) => GoToStep(target);
            }

            if (here)
            {
                sign.Effect = null;
                sign.Margin = new Thickness(0);
            }

            DockPanel.SetDock(sign, Dock.Top);
            side.Children.Add(sign);
            if (index < StepCount - 1)
            {
                side.Children.Add(new Border
                {
                    Width = 3,
                    MinHeight = 18,
                    Margin = new Thickness(0, 4, 0, 4),
                    Background = done ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x4D, 0x7C, 0xC0))
                });
            }

            DockPanel.SetDock(side, Dock.Left);
            row.Children.Add(side);
            var words = new StackPanel { Margin = new Thickness(0, 7, 0, 18) };
            words.Children.Add(new TextBlock
            {
                Text = _catalog.Get("setup.step." + StepKeys[index] + ".label"),
                FontSize = 15,
                FontWeight = here ? FontWeights.Black : FontWeights.Bold,
                Foreground = here || done ? Brushes.White : new SolidColorBrush(Color.FromRgb(0xB9, 0xCD, 0xEA)),
                TextWrapping = TextWrapping.Wrap
            });
            words.Children.Add(new TextBlock
            {
                Text = _catalog.Get("setup.step." + StepKeys[index] + ".hint"),
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0xE7, 0xF5)),
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            row.Children.Add(words);
            return row;
        }

        private void GoToStep(int step)
        {
            SetWizardError("");
            if (ProgrammePanel.Visibility == Visibility.Visible && _programmeMode == ProgrammeMode.Wizard)
            {
                ProgrammePanel.Visibility = Visibility.Collapsed;
                WizardPanel.Visibility = Visibility.Visible;
            }

            _step = step;
            ShowStep();
        }

        private void FrenchButton_Click(object sender, RoutedEventArgs e)
        {
            ChooseLanguage("fr");
        }

        private void ArabicButton_Click(object sender, RoutedEventArgs e)
        {
            ChooseLanguage("ar");
        }

        private void ChooseLanguage(string language)
        {
            _catalog.Use(language);
            SetWizardError("");
            _step = 1;
            Apply();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (_step > 0)
            {
                _step--;
                SetWizardError("");
                ShowStep();
            }
        }

        /// <summary>Each step is checked before the next one opens, so a mistake is shown where it was made.</summary>
        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            SetWizardError("");
            if (_step >= FirstRunValidator.SchoolStep)
            {
                var request = BuildRequest();
                var errors = FirstRunValidator.StepErrors(request, _step, _store.UsernameExists(request.Username.Trim()));
                if (errors.Count > 0)
                {
                    SetWizardError(_step == FirstRunValidator.SchoolStep
                        ? string.Format(CultureInfo.InvariantCulture, _catalog.Get("setup.error.missing"), string.Join(", ", errors.Select(key => _catalog.Get(key))))
                        : string.Join(" ", errors.Distinct().Select(key => _catalog.Get(key))));
                    return;
                }
            }

            if (_step < 3)
            {
                _step++;
                ShowStep();
                return;
            }

            if (!AccountIsValid())
            {
                return;
            }

            ShowProgramme(ProgrammeMode.Wizard);
        }

        private void SetWizardError(string text)
        {
            WizardError.Text = text;
            WizardErrorBox.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool AccountIsValid()
        {
            var request = BuildRequest();
            var errors = FirstRunValidator.Validate(request, _store.UsernameExists(request.Username.Trim()));
            if (errors.Count > 0)
            {
                SetWizardError(_catalog.Get(errors[0]));
                return false;
            }

            return true;
        }

        private FirstRunRequest BuildRequest()
        {
            return new FirstRunRequest
            {
                Language = _catalog.Language,
                SchoolName = SchoolNameBox.Text,
                ApprovalNumber = ApprovalBox.Text,
                AddressLine = AddressBox.Text,
                Wilaya = WilayaBox.Text,
                Commune = CommuneBox.Text,
                Phone = PhoneBox.Text,
                Email = EmailBox.Text,
                Username = UsernameBox.Text,
                DisplayName = DisplayNameBox.Text,
                Password = PasswordBox.Password,
                ConfirmPassword = ConfirmBox.Password,
                BackupFolder = BackupBox.Text
            };
        }

        // ---- The school ----

        private void SchoolBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateSchoolPreview();
        }

        /// <summary>The header every printed document will carry, as it is typed.</summary>
        private void UpdateSchoolPreview()
        {
            var name = SchoolNameBox.Text.Trim();
            SchoolPreviewName.Text = name.Length > 0 ? name : _catalog.Get("setup.school.previewName");
            var address = string.Join(" – ", new[] { AddressBox.Text.Trim(), CommuneBox.Text.Trim() }.Where(part => part.Length > 0));
            SchoolPreviewLine.Text = string.Join("  ·  ", new[]
            {
                address,
                PhoneBox.Text.Trim().Length > 0 ? _catalog.Get("pdf.phone") + " " + PhoneBox.Text.Trim() : "",
                ApprovalBox.Text.Trim().Length > 0 ? _catalog.Get("pdf.approval") + " " + ApprovalBox.Text.Trim() : ""
            }.Where(part => part.Length > 0));
        }

        private string CopyLogo()
        {
            if (string.IsNullOrWhiteSpace(_logoSource) || !File.Exists(_logoSource))
            {
                return "";
            }

            var directory = System.IO.Path.Combine(_paths.Root, "Documents", "School");
            Directory.CreateDirectory(directory);
            var target = System.IO.Path.Combine(directory, "logo" + System.IO.Path.GetExtension(_logoSource));
            File.Copy(_logoSource, target, true);
            return System.IO.Path.Combine("Documents", "School", System.IO.Path.GetFileName(target));
        }

        private void LogoBrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "PNG, JPEG|*.png;*.jpg;*.jpeg"
            };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            _logoSource = dialog.FileName;
            LogoBox.Text = System.IO.Path.GetFileName(dialog.FileName);
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(dialog.FileName);
                image.EndInit();
                LogoPreview.Source = image;
                SchoolPreviewLogo.Source = image;
            }
            catch (Exception exception) when (exception is IOException || exception is NotSupportedException || exception is UriFormatException)
            {
                LogoPreview.Source = null;
                SchoolPreviewLogo.Source = null;
            }
        }

        // ---- The account ----

        private void AdminPassword_Changed(object sender, RoutedEventArgs e)
        {
            UpdateAdminRules();
        }

        private void UpdateAdminRules()
        {
            Tick(AdminRuleLength, PasswordBox.Password.Length >= UserRules.MinimumPassword);
            Tick(AdminRuleMatch, PasswordBox.Password.Length > 0 && PasswordBox.Password == ConfirmBox.Password);
        }

        /// <summary>A rule's round sign: green with a tick once met, grey before.</summary>
        private void Tick(Border dot, bool met)
        {
            dot.Background = met ? Themed("Brush.Success") : new SolidColorBrush(Color.FromRgb(0xD1, 0xD5, 0xDB));
            dot.Child = met
                ? new Viewbox
                {
                    Margin = new Thickness(3),
                    Child = new Canvas
                    {
                        Width = 24,
                        Height = 24,
                        Children =
                        {
                            new System.Windows.Shapes.Path
                            {
                                Data = Geometry.Parse("M5,12.5 L10,17.5 L19,7"),
                                Stroke = Brushes.White,
                                StrokeThickness = 3.4,
                                StrokeStartLineCap = PenLineCap.Round,
                                StrokeEndLineCap = PenLineCap.Round,
                                StrokeLineJoin = PenLineJoin.Round
                            }
                        }
                    }
                }
                : null;
        }

        // ---- The backup ----

        private void BackupBrowseButton_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    BackupBox.Text = dialog.SelectedPath;
                }
            }
        }

        private void BackupBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateBackupStatus();
        }

        /// <summary>Whether the folder can take the backups: its drive, its free space, and a word when it is the computer's own disk.</summary>
        private void UpdateBackupStatus()
        {
            var folder = BackupBox.Text.Trim();
            if (folder.Length == 0)
            {
                Tick(BackupStatusDot, false);
                BackupStatus.Text = _catalog.Get("setup.backup.none");
                return;
            }

            try
            {
                if (!System.IO.Path.IsPathRooted(folder))
                {
                    throw new ArgumentException(folder);
                }

                var drive = new DriveInfo(System.IO.Path.GetPathRoot(folder) ?? folder);
                if (!drive.IsReady)
                {
                    throw new IOException(folder);
                }

                var gigabytes = drive.AvailableFreeSpace / 1000000000L;
                var label = drive.DriveType == DriveType.Removable
                    ? string.Format(CultureInfo.InvariantCulture, _catalog.Get("setup.backup.usb"), drive.VolumeLabel.Length > 0 ? drive.VolumeLabel : drive.Name)
                    : string.Format(CultureInfo.InvariantCulture, _catalog.Get("setup.backup.disk"), drive.Name);
                var system = string.Equals(System.IO.Path.GetPathRoot(Environment.SystemDirectory), drive.Name, StringComparison.OrdinalIgnoreCase);
                Tick(BackupStatusDot, true);
                BackupStatus.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("setup.backup.ok"), label, gigabytes)
                    + (system ? " " + _catalog.Get("setup.backup.systemDisk") : "");
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException)
            {
                Tick(BackupStatusDot, false);
                BackupStatusDot.Background = Themed("Brush.Danger");
                BackupStatus.Text = _catalog.Get("validation.backupFolder");
            }
        }

        // ---- The programme: the fifth step, or alone when a proposed programme is still to confirm ----

        private void ShowProgramme(ProgrammeMode mode)
        {
            _programmeMode = mode;
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Visible;
            SetDesk(false, "");
            SetProgrammeError("");
            var programmes = _programmes.CurrentProgrammes();
            var selected = programmes.FirstOrDefault(programme => programme.IsProposed) ?? programmes.First();
            ProgrammeBackButton.Visibility = mode == ProgrammeMode.Wizard ? Visibility.Visible : Visibility.Hidden;
            FillProgramme(selected);
            _timer.Start();
            Apply();
        }

        private void ShowProgrammeHeader()
        {
            SetupHeader(4, _programmeMode == ProgrammeMode.Wizard);
        }

        private void FillProgramme(ProgrammeView programme)
        {
            _editingCategoryId = programme.CategoryId;
            ProgrammeCategoryCode.Text = programme.CategoryCode;
            ProgrammeCategoryName.Text = _catalog.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr;
            ProgrammeProposal.Visibility = programme.IsProposed ? Visibility.Visible : Visibility.Collapsed;
            TheoryHoursBox.Text = (programme.TheoryMinutes / 60).ToString(CultureInfo.InvariantCulture);
            PracticalHoursBox.Text = (programme.PracticalMinutes / 60).ToString(CultureInfo.InvariantCulture);
            LessonMinutesBox.Text = programme.LessonMinutes.ToString(CultureInfo.InvariantCulture);
            TheoryPriceBox.Text = TypedPrice(programme.TheoryPriceMinor);
            PracticalPriceBox.Text = TypedPrice(programme.PracticalPriceMinor);
            _documentRows.Clear();
            foreach (var document in programme.Documents)
            {
                _documentRows.Add(new DocumentRow
                {
                    Line = document,
                    Mandatory = new CheckBox { IsChecked = document.Mandatory, VerticalAlignment = VerticalAlignment.Center }
                });
            }

            RelabelDocuments();
            UpdateTotalPrice();
        }

        /// <summary>The checklist in the language of the screen: a name, a note for the parental authorization, a box.</summary>
        private void RelabelDocuments()
        {
            DocumentList.Children.Clear();
            for (var index = 0; index < _documentRows.Count; index++)
            {
                var row = _documentRows[index];
                var line = new Grid();
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
                var name = new StackPanel { Margin = new Thickness(12, 9, 12, 9) };
                name.Children.Add(new TextBlock { Text = _catalog.Language == "ar" ? row.Line.LabelAr : row.Line.LabelFr, FontSize = 14, TextWrapping = TextWrapping.Wrap });
                if (row.Line.Code == CandidateRules.ParentalAuthorization)
                {
                    name.Children.Add(new TextBlock { Text = _catalog.Get("settings.programme.parentalNote"), FontSize = 12, Foreground = Themed("Brush.Muted"), TextWrapping = TextWrapping.Wrap });
                }

                line.Children.Add(name);
                if (row.Mandatory.Parent is Panel previous)
                {
                    previous.Children.Remove(row.Mandatory);
                }

                row.Mandatory.Margin = new Thickness(12, 0, 12, 0);
                AutomationProperties.SetName(row.Mandatory, _catalog.Get("programme.mandatory") + " : " + (_catalog.Language == "ar" ? row.Line.LabelAr : row.Line.LabelFr));
                Grid.SetColumn(row.Mandatory, 1);
                line.Children.Add(row.Mandatory);
                DocumentList.Children.Add(new Border
                {
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xE5, 0xE7, 0xEB)),
                    BorderThickness = new Thickness(0, index == 0 ? 0 : 1, 0, 0),
                    Child = line
                });
            }
        }

        private void PriceBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateTotalPrice();
        }

        private void UpdateTotalPrice()
        {
            var theory = ParsePrice(TheoryPriceBox.Text);
            var practical = ParsePrice(PracticalPriceBox.Text);
            TotalPriceText.Text = theory == null || practical == null
                ? "—"
                : LedgerRules.FormatDinars(theory.Value + practical.Value) + " " + _catalog.Get("ledger.currency");
        }

        private void ProgrammeBackButton_Click(object sender, RoutedEventArgs e)
        {
            if (_programmeMode == ProgrammeMode.Wizard)
            {
                GoToStep(3);
                return;
            }

            ShowHome();
        }

        private void ProgrammeSaveButton_Click(object sender, RoutedEventArgs e)
        {
            SetProgrammeError("");
            var save = ReadProgramme();
            var preview = ProgrammeRules.Validate(save);
            if (preview.Count > 0)
            {
                SetProgrammeError(_catalog.Get(preview[0]));
                return;
            }

            var savedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            Guid? userId = _session == null ? (Guid?)null : _session.UserId;
            if (_programmeMode == ProgrammeMode.Wizard)
            {
                if (!AccountIsValid())
                {
                    SetProgrammeError(WizardError.Text);
                    return;
                }

                if (!_store.Any())
                {
                    var request = BuildRequest();
                    request.LogoRelativePath = CopyLogo();
                    _store.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
                    _store.Set("ui.language", _catalog.Language);
                }

                userId = _signIn.SignIn(UsernameBox.Text, PasswordBox.Password)?.UserId;
            }

            var errors = _programmeEditor.Save(_editingCategoryId, save, userId, savedAt);
            if (errors.Count > 0)
            {
                SetProgrammeError(_catalog.Get(errors[0]));
                return;
            }

            if (_programmeMode == ProgrammeMode.Wizard)
            {
                LoginUsernameBox.Text = UsernameBox.Text.Trim();
                ShowLogin();
                return;
            }

            ShowHome();
        }

        private void SetProgrammeError(string text)
        {
            ProgrammeError.Text = text;
            ProgrammeErrorBox.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private ProgrammeSave ReadProgramme()
        {
            return new ProgrammeSave
            {
                TheoryMinutes = HoursToMinutes(TheoryHoursBox.Text),
                PracticalMinutes = HoursToMinutes(PracticalHoursBox.Text),
                LessonMinutes = WholeNumber(LessonMinutesBox.Text),
                TheoryPriceMinor = ParsePrice(TheoryPriceBox.Text) ?? -1,
                PracticalPriceMinor = ParsePrice(PracticalPriceBox.Text) ?? -1,
                Documents = _documentRows.Select(row => new DocumentLine
                {
                    TypeId = row.Line.TypeId,
                    Code = row.Line.Code,
                    LabelFr = row.Line.LabelFr,
                    LabelAr = row.Line.LabelAr,
                    Mandatory = row.Mandatory.IsChecked == true
                }).ToList()
            };
        }

        /// <summary>A typed price in centimes: empty or 0 is no price; null when it cannot be read.</summary>
        private static long? ParsePrice(string text)
        {
            var trimmed = (text ?? "").Trim().Replace(" ", "").Replace(" ", "");
            if (trimmed.Length == 0 || trimmed.Trim('0', ',', '.').Length == 0)
            {
                return 0;
            }

            return LedgerRules.ParseDinars(trimmed);
        }

        /// <summary>"10 000" in the box, or empty for no price.</summary>
        private static string TypedPrice(long minor)
        {
            if (minor <= 0)
            {
                return "";
            }

            var text = LedgerRules.FormatDinars(minor).Replace(" ", " ");
            return text.EndsWith(",00", StringComparison.Ordinal) ? text.Substring(0, text.Length - 3) : text;
        }

        private static int HoursToMinutes(string text)
        {
            var hours = WholeNumber(text);
            return hours < 1 ? 0 : hours * 60;
        }

        private static int WholeNumber(string text)
        {
            return int.TryParse((text ?? "").Trim(), out var value) && value > 0 ? value : 0;
        }

        // ---- Sign-in ----

        /// <summary>The school's plate: "AUTO-ÉCOLE" above its own name, its approval and commune under it.</summary>
        private void FillLoginSchool()
        {
            var name = (_store.Get("school.name") ?? "").Trim();
            var own = name;
            foreach (var prefix in new[] { "auto-école", "auto école", "auto-ecole", "auto ecole", "مدرسة تعليم السياقة", "مدرسة السياقة" })
            {
                if (own.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    own = own.Substring(prefix.Length).Trim();
                    break;
                }
            }

            var stripped = own.Length > 0 && own.Length < name.Length;
            LoginSchoolKind.Text = stripped ? Caps("login.schoolKind") : "";
            LoginSchoolKind.Visibility = stripped ? Visibility.Visible : Visibility.Collapsed;
            LoginSchoolName.Text = _catalog.Language == "ar" ? (stripped ? own : name) : (stripped ? own : name).ToUpper(CultureInfo.GetCultureInfo("fr-FR"));
            var approval = (_store.Get("school.approval_number") ?? "").Trim();
            LoginSchoolLine.Text = string.Join("  ·  ", new[]
            {
                approval.Length > 0 ? _catalog.Get("pdf.approval") + " " + approval : "",
                (_store.Get("school.commune") ?? "").Trim()
            }.Where(part => part.Length > 0));
            LoginTagline.Text = _catalog.Get("login.tagline");
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            var versionText = version == null ? "" : version.Major + "." + version.Minor;
            LoginLicensee.Text = _licenseeName.Length > 0
                ? string.Format(CultureInfo.InvariantCulture, _catalog.Get("login.licensee"), _licenseeName, versionText)
                : string.Format(CultureInfo.InvariantCulture, _catalog.Get("login.version"), versionText);
        }

        private void ShowPasswordButton_Click(object sender, RoutedEventArgs e)
        {
            SetPasswordShown(!_showingPassword);
        }

        /// <summary>Shows the typed password in clear, or hides it again; the two boxes keep the same text.</summary>
        private void SetPasswordShown(bool shown)
        {
            if (shown == _showingPassword)
            {
                return;
            }

            if (shown)
            {
                LoginPasswordShown.Text = LoginPasswordBox.Password;
            }
            else
            {
                LoginPasswordBox.Password = LoginPasswordShown.Text;
                LoginPasswordShown.Text = "";
            }

            _showingPassword = shown;
            LoginPasswordShown.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            LoginPasswordBox.Visibility = shown ? Visibility.Collapsed : Visibility.Visible;
            ShowPasswordButton.Tag = FindResource(shown ? "Icon.EyeOff" : "Icon.Eye");
            var tip = _catalog.Get(shown ? "login.hidePassword" : "login.showPassword");
            ShowPasswordButton.ToolTip = tip;
            AutomationProperties.SetName(ShowPasswordButton, tip);
        }

        /// <summary>The password typed at sign-in, from whichever box shows it.</summary>
        private string LoginPassword => _showingPassword ? LoginPasswordShown.Text : LoginPasswordBox.Password;

        private void SetLoginError(string text)
        {
            LoginError.Text = text;
            LoginErrorBox.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void FillChooseIdentity()
        {
            if (_session == null)
            {
                return;
            }

            ChooseInitials.Text = Initials(_session.DisplayName);
            var first = _session.DisplayName.Trim().Split(' ').FirstOrDefault() ?? "";
            ChooseWelcome.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("password.choose.welcome"), first);
            ChooseRole.Text = _catalog.Get("role." + _session.RoleCode) + "  ·  " + _catalog.Get("password.choose.first");
        }

        private void ChoosePassword_Changed(object sender, RoutedEventArgs e)
        {
            UpdateChooseRules();
        }

        private void UpdateChooseRules()
        {
            var password = ChoosePasswordBox.Password;
            Tick(ChooseRuleLength, password.Length >= UserRules.MinimumPassword);
            Tick(ChooseRuleDifferent, password.Length > 0 && password != LoginPassword);
            Tick(ChooseRuleMatch, password.Length > 0 && password == ChooseConfirmBox.Password);
        }

        private void SetChooseError(string text)
        {
            ChoosePasswordError.Text = text;
            ChoosePasswordErrorBox.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ---- Licence ----

        /// <summary>The banner above the two steps: amber when there is no licence yet, red when a file was refused.</summary>
        private void ShowLicenceStatus(string errorKey)
        {
            var key = string.IsNullOrEmpty(errorKey) ? "licence.missing" : errorKey;
            _licenceBanner = key;
            ShowLicenceBackup(true);
            // Amber for what is only waiting to be done (no licence yet, a trial still running); red for what was refused or has ended.
            var missing = key == "licence.missing" || key == "licence.pasteEmpty" || key == "licence.trialActive";
            var colour = Themed(missing ? "Brush.Warning" : "Brush.Danger");
            LicenceStatusBox.BorderBrush = colour;
            LicenceStatusTriangle.Stroke = colour;
            LicenceStatusTriangle.Visibility = Visibility.Visible;
            LicenceStatusMark.Visibility = Visibility.Visible;
            LicenceStatusCircle.Visibility = Visibility.Collapsed;
            LicenceStatusCheck.Visibility = Visibility.Collapsed;
            LicenceStatusTitle.Text = key == "licence.trialActive"
                ? string.Format(CultureInfo.InvariantCulture, _catalog.Get("trial.title"), TrialDaysText())
                : _catalog.Get(key);
            // While the trial runs the way back into the application stays open, whatever happens on this screen.
            LicenceTrialButton.Visibility = _trialStatus != null ? Visibility.Visible : Visibility.Collapsed;
            LicenceError.Text = _catalog.Get(key == "licence.missing" ? "licence.next.missing"
                : key == "licence.trialEnded" ? "licence.next.trialEnded"
                : key == "licence.trialActive" ? "licence.next.trialActive"
                : key == "licence.wrongMachine" ? "licence.next.machine"
                : key == "licence.fingerprintUnavailable" ? "licence.next.fingerprint"
                : key == "licence.pasteEmpty" ? "licence.next.pasteEmpty"
                : key == "licence.pasteUnreadable" ? "licence.next.pasteUnreadable"
                : key == "licence.pasteInvalid" ? "licence.next.pasteInvalid"
                : "licence.next.invalid");
            LicenceContinueButton.Visibility = Visibility.Collapsed;
            LicenceSteps.Visibility = Visibility.Visible;
        }

        /// <summary>The licence is in: green, who it is for, and the button to go on.</summary>
        private void ShowLicenceActivated(LicenceDecision decision)
        {
            ShowLicenceActivated(decision.LicenseeName);
        }

        private void ShowLicenceActivated(string licensee)
        {
            _licenceBanner = LicenceActivatedBanner;
            ShowLicenceBackup(false);
            var green = Themed("Brush.Success");
            LicenceStatusBox.BorderBrush = green;
            LicenceStatusTriangle.Visibility = Visibility.Collapsed;
            LicenceStatusMark.Visibility = Visibility.Collapsed;
            LicenceStatusCircle.Visibility = Visibility.Visible;
            LicenceStatusCheck.Visibility = Visibility.Visible;
            LicenceStatusTitle.Text = _catalog.Get("licence.activated");
            LicenceError.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("licence.activatedText"), licensee);
            LicenceContinueButton.Visibility = Visibility.Visible;
            LicenceTrialButton.Visibility = Visibility.Collapsed;
            LicenceSteps.Visibility = Visibility.Collapsed;
        }

        /// <summary>Puts what is on the clipboard in the box, ready to be activated.</summary>
        private void LicencePasteButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    LicenceTextBox.Text = Clipboard.GetText();
                    LicenceTextBox.CaretIndex = LicenceTextBox.Text.Length;
                    LicenceTextBox.Focus();
                    return;
                }
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                // The clipboard is held by another program: Ctrl+V in the box still works.
            }

            ShowLicenceStatus("licence.pasteEmpty");
        }

        private void LicenceActivateButton_Click(object sender, RoutedEventArgs e)
        {
            ActivateLicence(LicenceTextBox.Text, true);
        }

        private void LicenceContinueButton_Click(object sender, RoutedEventArgs e)
        {
            ShowAfterLicence();
        }

        private void CopyFingerprintButton_Click(object sender, RoutedEventArgs e)
        {
            if (_fingerprint.Length == 0)
            {
                return;
            }

            try
            {
                Clipboard.SetText(_fingerprint);
                CopyFingerprintButton.Content = _catalog.Get("licence.copied");
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                // The clipboard is held by another program: the identifier stays selectable in its box.
            }
        }

        /// <summary>The identifier as a small text file, to carry to the supplier on a USB key.</summary>
        private void SaveFingerprintButton_Click(object sender, RoutedEventArgs e)
        {
            if (_fingerprint.Length == 0)
            {
                return;
            }

            var dialog = new SaveFileDialog
            {
                FileName = "identifiant-ordinateur.txt",
                Filter = "Texte|*.txt"
            };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            try
            {
                File.WriteAllText(dialog.FileName, (_store.Get("school.name") ?? "") + Environment.NewLine + _fingerprint + Environment.NewLine);
                ShowToastText(_catalog.Get("licence.saved"));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                ShowToastText(exception.Message);
            }
        }

        // ---- Lock ----

        private void FillLockIdentity()
        {
            if (_session == null)
            {
                return;
            }

            LockInitials.Text = Initials(_session.DisplayName);
            LockName.Text = _session.DisplayName;
            LockRole.Text = string.Join("  ·  ", new[] { _catalog.Get("role." + _session.RoleCode), _store.Get("school.name") ?? "" }.Where(part => part.Length > 0));
        }

        private static string Initials(string name)
        {
            var parts = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Concat(parts.Take(2).Select(part => char.ToUpperInvariant(part[0])));
        }

        /// <summary>Enter signs in, saves the chosen password or unlocks, on whichever of those screens is open.</summary>
        private bool HandleEnter()
        {
            if (LockPanel.Visibility == Visibility.Visible)
            {
                UnlockButton_Click(UnlockButton, new RoutedEventArgs());
                return true;
            }

            if (LoginPanel.Visibility != Visibility.Visible)
            {
                return false;
            }

            if (ChoosePasswordForm.Visibility == Visibility.Visible)
            {
                ChoosePasswordButton_Click(ChoosePasswordButton, new RoutedEventArgs());
            }
            else
            {
                LoginButton_Click(LoginButton, new RoutedEventArgs());
            }

            return true;
        }

        private enum ProgrammeMode
        {
            Wizard,
            Confirm
        }

        private sealed class DocumentRow
        {
            public DocumentLine Line { get; set; } = new DocumentLine();

            public CheckBox Mandatory { get; set; } = null!;
        }
    }
}
