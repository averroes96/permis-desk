using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using AutoEcole.Licensing;
using Microsoft.Win32;

namespace AutoEcole.Desktop
{
    public partial class ShellWindow : Window
    {
        private readonly DataPaths _paths;
        private readonly SqliteSchoolStore _store;
        private readonly SignInService _signIn;
        private readonly TextCatalog _catalog;
        private readonly IdleLock _idle;
        private readonly DispatcherTimer _timer;
        private readonly ILicenceVerifier _verifier;
        private readonly LicenceActivationService _activation;
        private UserSession? _session;
        private string? _logoSource;
        private string _fingerprint = "";
        private string _licenseeName = "";
        private int _step;

        public ShellWindow(DataPaths paths, TextCatalog catalog)
        {
            _paths = paths;
            _store = new SqliteSchoolStore(paths.DatabaseFile);
            _signIn = new SignInService(_store);
            _verifier = new RsaLicenceVerifier(DevelopmentLicenceKey.Load());
            _activation = new LicenceActivationService(_verifier, new SqliteLicenceStore(paths.DatabaseFile));
            _catalog = catalog;
            _idle = new IdleLock(new SystemClock());
            InitializeComponent();
            ApplyFont();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _timer.Tick += Timer_Tick;
            if (_store.IsFirstRun())
            {
                ShowWizard();
            }
            else
            {
                var savedLanguage = _store.Get("ui.language");
                _catalog.Use(string.IsNullOrEmpty(savedLanguage) ? "fr" : savedLanguage!);
                ShowLogin();
            }
        }

        private void ApplyFont()
        {
            var fontPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts", "NotoNaskhArabic-Regular.ttf");
            var directory = Path.GetDirectoryName(fontPath);
            if (string.IsNullOrEmpty(directory) || !File.Exists(fontPath))
            {
                return;
            }

            if (!directory.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            {
                directory += Path.DirectorySeparatorChar;
            }

            FontFamily = new FontFamily(new Uri(directory, UriKind.Absolute), "./#Noto Naskh Arabic");
        }

        private void ShowWizard()
        {
            _step = 0;
            WizardPanel.Visibility = Visibility.Visible;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            Apply();
            ShowStep();
        }

        private void ShowLogin()
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Visible;
            LoginError.Text = "";
            Apply();
        }

        private void ShowHome()
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Visible;
            _timer.Start();
            Apply();
        }

        private void ShowActivation(string errorKey)
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Visible;
            LicenceError.Text = string.IsNullOrEmpty(errorKey) ? "" : _catalog.Get(errorKey);
            _timer.Start();
            Apply();
        }

        private void Apply()
        {
            FlowDirection = _catalog.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            FrenchButton.Content = _catalog.Get("language.fr");
            ArabicButton.Content = _catalog.Get("language.ar");
            SchoolNameLabel.Text = _catalog.Get("wizard.school.name");
            AddressLabel.Text = _catalog.Get("wizard.school.address");
            WilayaLabel.Text = _catalog.Get("wizard.school.wilaya");
            CommuneLabel.Text = _catalog.Get("wizard.school.commune");
            PhoneLabel.Text = _catalog.Get("wizard.school.phone");
            EmailLabel.Text = _catalog.Get("wizard.school.email");
            LogoLabel.Text = _catalog.Get("wizard.school.logo");
            LogoBrowseButton.Content = _catalog.Get("wizard.browse");
            UsernameLabel.Text = _catalog.Get("wizard.admin.username");
            DisplayNameLabel.Text = _catalog.Get("wizard.admin.displayName");
            PasswordLabel.Text = _catalog.Get("wizard.admin.password");
            ConfirmLabel.Text = _catalog.Get("wizard.admin.confirm");
            BackupLabel.Text = _catalog.Get("wizard.backup.folder");
            BackupBrowseButton.Content = _catalog.Get("wizard.browse");
            BackButton.Content = _catalog.Get("wizard.back");
            LoginTitle.Text = _catalog.Get("login.title");
            LoginUsernameLabel.Text = _catalog.Get("login.username");
            LoginPasswordLabel.Text = _catalog.Get("login.password");
            LoginButton.Content = _catalog.Get("login.submit");
            ReadyText.Text = _catalog.Get("shell.ready");
            LanguageLabel.Text = _catalog.Get("shell.switchLanguage");
            UseFrenchButton.Content = _catalog.Get("language.fr");
            UseArabicButton.Content = _catalog.Get("language.ar");
            LicenceTitle.Text = _catalog.Get("licence.title");
            LicenceExplain.Text = _catalog.Get("licence.explain");
            FingerprintLabel.Text = _catalog.Get("licence.fingerprint");
            FingerprintBox.Text = _fingerprint;
            LicenceImportButton.Content = _catalog.Get("licence.import");
            LicenceLanguageLabel.Text = _catalog.Get("shell.switchLanguage");
            LicenceFrenchButton.Content = _catalog.Get("language.fr");
            LicenceArabicButton.Content = _catalog.Get("language.ar");
            LicenseeText.Text = string.IsNullOrEmpty(_licenseeName) ? "" : _catalog.Get("shell.licensee") + " " + _licenseeName;
            LockTitle.Text = _catalog.Get("lock.title");
            LockPasswordLabel.Text = _catalog.Get("lock.password");
            UnlockButton.Content = _catalog.Get("lock.unlock");
            SchoolTitle.Text = _store.Get("school.name") ?? "";
            SignedInText.Text = _session == null ? "" : _catalog.Get("shell.signedIn") + " " + _session.DisplayName;
            if (WizardPanel.Visibility == Visibility.Visible)
            {
                ShowStep();
            }
        }

        private void ShowStep()
        {
            LanguageStep.Visibility = _step == 0 ? Visibility.Visible : Visibility.Collapsed;
            SchoolStep.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
            AdminStep.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
            BackupStep.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;
            BackButton.Visibility = _step == 0 ? Visibility.Collapsed : Visibility.Visible;
            var titleKey = _step == 0 ? "wizard.step.language" : _step == 1 ? "wizard.step.school" : _step == 2 ? "wizard.step.admin" : "wizard.step.backup";
            WizardTitle.Text = _catalog.Get(titleKey);
            NextButton.Content = _step == 3 ? _catalog.Get("wizard.finish") : _catalog.Get("wizard.next");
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
            WizardError.Text = "";
            _step = 1;
            Apply();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (_step > 0)
            {
                _step--;
                WizardError.Text = "";
                ShowStep();
            }
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            WizardError.Text = "";
            if (_step < 3)
            {
                _step++;
                ShowStep();
                return;
            }

            var request = BuildRequest();
            var errors = FirstRunValidator.Validate(request, _store.UsernameExists(request.Username.Trim()));
            if (errors.Count > 0)
            {
                WizardError.Text = _catalog.Get(errors[0]);
                return;
            }

            request.LogoRelativePath = CopyLogo();
            _store.SaveFirstRun(request, PasswordHasher.Hash(request.Password));
            _store.Set("ui.language", _catalog.Language);
            ShowLogin();
        }

        private FirstRunRequest BuildRequest()
        {
            return new FirstRunRequest
            {
                Language = _catalog.Language,
                SchoolName = SchoolNameBox.Text,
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

        private string CopyLogo()
        {
            if (string.IsNullOrWhiteSpace(_logoSource) || !File.Exists(_logoSource))
            {
                return "";
            }

            var directory = Path.Combine(_paths.Root, "Documents", "School");
            Directory.CreateDirectory(directory);
            var target = Path.Combine(directory, "logo" + Path.GetExtension(_logoSource));
            File.Copy(_logoSource, target, true);
            return Path.Combine("Documents", "School", Path.GetFileName(target));
        }

        private void LogoBrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "PNG, JPEG|*.png;*.jpg;*.jpeg"
            };
            if (dialog.ShowDialog(this) == true)
            {
                _logoSource = dialog.FileName;
                LogoBox.Text = dialog.FileName;
            }
        }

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

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            var session = _signIn.SignIn(LoginUsernameBox.Text, LoginPasswordBox.Password);
            if (session == null)
            {
                LoginError.Text = _catalog.Get("login.failed");
                return;
            }

            _session = session;
            _idle.Unlock();
            EnterApplication();
        }

        private void EnterApplication()
        {
            _fingerprint = WindowsMachineFingerprint.Read();
            if (string.IsNullOrEmpty(_fingerprint))
            {
                ShowActivation("licence.fingerprintUnavailable");
                return;
            }

            if (!File.Exists(_paths.LicenceFile))
            {
                ShowActivation("licence.missing");
                return;
            }

            var decision = _verifier.Inspect(File.ReadAllText(_paths.LicenceFile), _fingerprint);
            if (!decision.IsValid)
            {
                ShowActivation(FailureKey(decision.Failure));
                return;
            }

            Remember(decision);
            _licenseeName = decision.LicenseeName;
            ShowHome();
        }

        private void Remember(LicenceDecision decision)
        {
            if (_session == null)
            {
                return;
            }

            if (AlreadyRecorded(decision))
            {
                return;
            }

            _activation.Import(File.ReadAllText(_paths.LicenceFile), _fingerprint, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
        }

        private bool AlreadyRecorded(LicenceDecision decision)
        {
            return new SqliteLicenceStore(_paths.DatabaseFile).ActiveLicenceId() == decision.LicenceId;
        }

        private void LicenceImportButton_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null || string.IsNullOrEmpty(_fingerprint))
            {
                LicenceError.Text = _catalog.Get("licence.fingerprintUnavailable");
                return;
            }

            var dialog = new OpenFileDialog
            {
                Filter = "*.aem|*.aem"
            };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var text = File.ReadAllText(dialog.FileName);
            var decision = _activation.Import(text, _fingerprint, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            if (!decision.IsValid)
            {
                LicenceError.Text = _catalog.Get(FailureKey(decision.Failure));
                return;
            }

            var directory = Path.GetDirectoryName(_paths.LicenceFile);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_paths.LicenceFile, text);
            _licenseeName = decision.LicenseeName;
            ShowHome();
        }

        private static string FailureKey(LicenceFailure failure)
        {
            if (failure == LicenceFailure.WrongMachine)
            {
                return "licence.wrongMachine";
            }

            if (failure == LicenceFailure.UnsupportedFormat)
            {
                return "licence.unsupported";
            }

            return "licence.invalid";
        }

        private void UseFrenchButton_Click(object sender, RoutedEventArgs e)
        {
            SwitchLanguage("fr");
        }

        private void UseArabicButton_Click(object sender, RoutedEventArgs e)
        {
            SwitchLanguage("ar");
        }

        private void SwitchLanguage(string language)
        {
            _catalog.Use(language);
            _store.Set("ui.language", language);
            Apply();
        }

        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            _idle.RecordActivity();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            _idle.RecordActivity();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            _idle.Tick(_store.IdleMinutes());
            if (_idle.IsLocked)
            {
                LockPanel.Visibility = Visibility.Visible;
            }
        }

        private void UnlockButton_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null || _signIn.SignIn(_session.Username, LockPasswordBox.Password) == null)
            {
                LockError.Text = _catalog.Get("lock.failed");
                return;
            }

            LockPasswordBox.Password = "";
            LockError.Text = "";
            LockPanel.Visibility = Visibility.Collapsed;
            _idle.Unlock();
        }
    }
}
