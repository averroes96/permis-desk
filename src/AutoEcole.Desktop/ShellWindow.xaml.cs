using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
        private readonly TrialService _trial;
        private TrialStatus? _trialStatus;
        private string? _licenceProblem;
        private DateTime _nextTrialCheck = DateTime.MinValue;
        private readonly SignInService _signIn;
        private readonly TextCatalog _catalog;
        private readonly IdleLock _idle;
        private readonly DispatcherTimer _timer;
        private readonly ILicenceVerifier _verifier;
        private readonly LicenceActivationService _activation;
        private readonly SqliteProgrammeStore _programmes;
        private readonly ProgrammeEditor _programmeEditor;
        private readonly SqliteCandidateStore _candidates;
        private readonly CandidateEditor _candidateEditor;
        private readonly FleetEditor _fleet;
        private readonly LessonEditor _lessons;
        private readonly ExamEditor _exams;
        private readonly LedgerEditor _ledger;
        private readonly OfficeEditor _office;
        private readonly BackupEditor _backups;
        private readonly Localizer _localizer;
        private readonly ViewModels.CandidatesBoardViewModel _board;
        private readonly ViewModels.ExamSessionsViewModel _examSessions;
        private readonly ViewModels.CandidateJourneyViewModel _journey;
        private readonly ViewModels.CandidateFileViewModel _candidateFile;
        private readonly ViewModels.TodayViewModel _today;
        private readonly ViewModels.SettingsViewModel _settings;
        private readonly ViewModels.PlanningViewModel _planning;
        private readonly ViewModels.CaisseViewModel _caisse;
        private readonly ViewModels.DocumentsViewModel _documents;
        private readonly ViewModels.CodeHubViewModel _code;
        private UserSession? _session;
        private string _fingerprint = "";
        private string _licenseeName = "";
        private string _openCandidateId = "";
        private string _section = "";

        public ShellWindow(DataPaths paths, TextCatalog catalog)
        {
            _paths = paths;
            _store = new SqliteSchoolStore(paths.DatabaseFile);
            _signIn = new SignInService(_store);
            _verifier = new RsaLicenceVerifier(LicenceKey.Load());
            _activation = new LicenceActivationService(_verifier, new SqliteLicenceStore(paths.DatabaseFile));
            _trial = new TrialService(_store, LicenceKey.TrialDays());
            _programmes = new SqliteProgrammeStore(paths.DatabaseFile);
            _programmeEditor = new ProgrammeEditor(_programmes);
            _candidates = new SqliteCandidateStore(paths.DatabaseFile);
            _candidateEditor = new CandidateEditor(_candidates);
            var fleetStore = new SqliteFleetStore(paths.DatabaseFile);
            _fleet = new FleetEditor(fleetStore);
            _lessons = new LessonEditor(new SqliteLessonStore(paths.DatabaseFile), fleetStore);
            _exams = new ExamEditor(new SqliteExamStore(paths.DatabaseFile));
            _ledger = new LedgerEditor(new SqliteLedgerStore(paths.DatabaseFile));
            var office = new SqliteOfficeStore(paths.DatabaseFile);
            _office = new OfficeEditor(office, office);
            _backups = new BackupEditor(new SqliteBackupStore(paths.DatabaseFile), paths);
            _catalog = catalog;
            _localizer = new Localizer(catalog);
            var examStore = new SqliteExamStore(paths.DatabaseFile);
            _board = new ViewModels.CandidatesBoardViewModel(_localizer, new SqliteCandidateBoardStore(paths.DatabaseFile),
                new ExamSessionEditor(new SqliteExamSessionStore(paths.DatabaseFile)), new ExamEditor(examStore), _candidateEditor, () => _session?.UserId)
            {
                CategoryForNewSessions = () => _programmes.CurrentProgrammes().Select(programme => programme.CategoryId).FirstOrDefault() ?? ""
            };
            _examSessions = new ViewModels.ExamSessionsViewModel(_localizer,
                new ExamSessionEditor(new SqliteExamSessionStore(paths.DatabaseFile)), () => _session?.UserId)
            {
                CategoryForNewSessions = _board.CategoryForNewSessions
            };
            _examSessions.PrintListRequested += (sender, sessionId) => PrintExamList(sessionId);
            _examSessions.OpenCandidateRequested += (sender, candidateId) =>
            {
                ShowCandidates();
                ShowCandidate(candidateId);
            };
            _examSessions.AddCandidatesRequested += (sender, args) =>
            {
                _board.ShowReady();
                ShowCandidateBoard();
            };
            _journey = new ViewModels.CandidateJourneyViewModel(_localizer, _exams,
                new ExamSessionEditor(new SqliteExamSessionStore(paths.DatabaseFile)), _candidateEditor, _ledger, () => _session?.UserId);
            _journey.Notify += (sender, text) => ShowToastText(text);
            _journey.Changed += (sender, args) => ReloadCandidate();
            Func<string, bool> confirm = message => MessageBox.Show(this, message, _catalog.Get("candidate.open"), MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;
            var dossier = new ViewModels.CandidateDossierViewModel(_localizer, _candidateEditor, () => _session?.UserId, CategoryOptions, AttachScan, PickPhoto,
                relative => ViewModels.PhotoLoader.Load(Path.Combine(paths.Root, relative.Replace('/', Path.DirectorySeparatorChar))))
            {
                Confirm = confirm
            };
            dossier.Notify += (sender, text) => ShowToastText(text);
            dossier.Changed += (sender, args) => ReloadCandidate();
            dossier.Archived += (sender, args) =>
            {
                _openCandidateId = "";
                ShowCandidateBoard();
            };
            dossier.OpenFileRequested += (sender, relativePath) => OpenStoredFile(relativePath);
            _planning = new ViewModels.PlanningViewModel(_localizer, _lessons, _fleet, () => _programmes.CurrentProgrammes());
            _planning.OpenCandidateRequested += (sender, candidateId) =>
            {
                ShowCandidates();
                ShowCandidate(candidateId);
            };
            _caisse = new ViewModels.CaisseViewModel(_localizer, _ledger, () => _session?.UserId);
            _caisse.ReceiptRequested += (sender, transactionId) =>
            {
                PrintReceipt(transactionId);
                _caisse.Refresh();
            };
            _caisse.JournalPrintRequested += (sender, request) => PrintCashJournal(request);
            _caisse.OpenCandidateRequested += (sender, candidateId) =>
            {
                ShowCandidates();
                ShowCandidate(candidateId, ViewModels.CandidateFileViewModel.PaymentsTab);
            };
            _documents = new ViewModels.DocumentsViewModel(_localizer, _ledger, _office, () => _session?.UserId, () => _session?.DisplayName ?? "");
            _documents.DocumentReady += (sender, request) => HandleDocument(request);
            _documents.OpenExamsRequested += (sender, args) => ShowExamSessions();
            var newCandidate = new ViewModels.CandidateNewViewModel(_localizer, _candidateEditor, () => _session?.UserId, () => _programmes.CurrentProgrammes(), PickPhoto,
                relative => ViewModels.PhotoLoader.Load(Path.Combine(paths.Root, relative.Replace('/', Path.DirectorySeparatorChar))));
            newCandidate.Notify += (sender, text) => ShowToastText(text);
            newCandidate.Registered += (sender, candidateId) => ShowCandidate(candidateId, ViewModels.CandidateFileViewModel.FileTab);
            newCandidate.OpenCandidateRequested += (sender, candidateId) => ShowCandidate(candidateId);
            newCandidate.Cancelled += (sender, args) => ShowCandidateBoard();
            var edit = new ViewModels.CandidateEditViewModel(_localizer, _candidateEditor, () => _session?.UserId);
            edit.Notify += (sender, text) => ShowToastText(text);
            edit.Saved += (sender, args) => ReloadCandidate();
            _candidateFile = new ViewModels.CandidateFileViewModel(_localizer, _journey, dossier, newCandidate, edit, _exams, _ledger, _lessons, () => _session?.UserId,
                relative => Path.Combine(paths.Root, relative.Replace('/', Path.DirectorySeparatorChar)));
            _candidateFile.Notify += (sender, text) => ShowToastText(text);
            _candidateFile.Changed += (sender, args) => ReloadCandidate();
            _candidateFile.BackRequested += (sender, args) => ShowCandidateBoard();
            _candidateFile.PrintCardRequested += (sender, enrolmentId) => PrintTrainingCard(enrolmentId);
            _candidateFile.StatementRequested += (sender, enrolmentId) => PrintStatement(enrolmentId);
            _candidateFile.ProgressRequested += (sender, enrolmentId) => PrintProgress(enrolmentId);
            _candidateFile.ReceiptRequested += (sender, transactionId) => PrintReceipt(transactionId);
            _candidateFile.PlanLessonRequested += (sender, enrolmentId) =>
            {
                ShowLessons();
                _planning.PlanFor(enrolmentId);
            };
            _candidateFile.PayDialogRequested += (sender, args) =>
                new Views.PaymentWindow(_candidateFile) { Owner = this, FlowDirection = FlowDirection, FontFamily = FontFamily }.ShowDialog();
            _candidateFile.PriceDialogRequested += (sender, args) =>
                new Views.PriceWindow(_candidateFile) { Owner = this, FlowDirection = FlowDirection, FontFamily = FontFamily }.ShowDialog();
            _candidateFile.ReverseDialogRequested += (sender, args) =>
                new Views.ReverseWindow(_candidateFile) { Owner = this, FlowDirection = FlowDirection, FontFamily = FontFamily }.ShowDialog();
            _today = new ViewModels.TodayViewModel(_localizer, new TodayEditor(new SqliteTodayStore(paths.DatabaseFile)), _lessons,
                new SqliteCandidateBoardStore(paths.DatabaseFile), () => _session?.DisplayName ?? "");
            _today.NewCandidateRequested += (sender, args) => StartNewCandidate();
            _today.OpenLessonsRequested += (sender, args) =>
            {
                ShowLessons();
                _planning.PlanFor("");
            };
            _today.OpenLedgerRequested += (sender, args) => ShowLedger();
            _today.PayRequested += (sender, args) =>
            {
                ShowLedger();
                if (LedgerPanel.Visibility == Visibility.Visible)
                {
                    _caisse.PayCommand.Execute(null);
                }
            };
            _today.OpenSettingsRequested += (sender, section) => ShowSettings(section);
            var school = new ViewModels.SchoolSettingsViewModel(_localizer, new SchoolSettingsEditor(_store), () => _session?.UserId, PickLogo,
                relative => ViewModels.PhotoLoader.Load(Path.Combine(paths.Root, relative.Replace('/', Path.DirectorySeparatorChar))));
            school.Saved += (sender, args) => Apply();
            var backup = new ViewModels.BackupSettingsViewModel(_localizer, _backups, PickFolder,
                message => MessageBox.Show(this, message, _catalog.Get("backup.title"), MessageBoxButton.OKCancel, MessageBoxImage.Warning) == MessageBoxResult.OK,
                () => _session?.UserId);
            backup.Restored += (sender, args) => ShowHome();
            _updatesSection = new ViewModels.UpdatesSettingsViewModel(_localizer, UpdateStateNow, CheckUpdatesNow, InstallUpdate);
            _settings = new ViewModels.SettingsViewModel(_localizer, new ViewModels.SettingsSection[]
            {
                school,
                new ViewModels.UsersSettingsViewModel(_localizer, new UserAdminEditor(_store), () => _session?.UserId, () => _fleet.Instructors()),
                new ViewModels.ProgrammeSettingsViewModel(_localizer, _programmeEditor, () => _programmes.CurrentProgrammes(), () => _session?.UserId),
                new ViewModels.InstructorsSettingsViewModel(_localizer, _fleet, () => _programmes.CurrentProgrammes()),
                new ViewModels.VehiclesSettingsViewModel(_localizer, _fleet, () => _programmes.CurrentProgrammes(), _store),
                new ViewModels.ExamRulesSettingsViewModel(_localizer, new ExamSessionEditor(new SqliteExamSessionStore(paths.DatabaseFile))),
                backup,
                _updatesSection
            });
            foreach (var section in _settings.All)
            {
                section.Notify += (sender, text) => ShowToastText(text);
            }

            _settings.AlertsChanged += (sender, args) =>
            {
                if (NavSettingsBadge != null)
                {
                    UpdateSettingsBadge();
                }
            };
            _today.OpenSessionsRequested += (sender, args) => ShowExamSessions();
            _today.OpenCandidateRequested += (sender, request) =>
            {
                ShowCandidates();
                ShowCandidate(request.CandidateId, request.Tab);
            };
            _today.OpenBoardRequested += (sender, request) =>
            {
                _board.Select(request.Phase, request.Filter);
                ShowCandidateBoard();
            };
            _board.OpenCandidateRequested += (sender, request) =>
            {
                ShowCandidates();
                ShowCandidate(request.CandidateId, request.Tab);
            };
            _board.OpenSessionRequested += (sender, sessionId) =>
            {
                _examSessions.Show(sessionId);
                ShowExamSessions();
            };
            _board.NewCandidateRequested += (sender, args) => StartNewCandidate();
            _code = new ViewModels.CodeHubViewModel(_localizer, new CodeDesk(new SqliteCodeStore(paths.DatabaseFile), CodeBank.Load()), () => _session?.UserId);
            _code.ClassroomRequested += (sender, classroom) => OpenClassroom(classroom);
            _code.PracticeRequested += (sender, practice) => OpenPractice(practice);
            _code.Signs.ProjectRequested += (sender, args) => OpenSign(_code.Signs);
            _idle = new IdleLock(new SystemClock());
            InitializeComponent();
            CandidateBoard.DataContext = _board;
            ExamSessionsBoard.DataContext = _examSessions;
            CandidatePanel.DataContext = _candidateFile;
            TodayBoard.DataContext = _today;
            SettingsBoard.DataContext = _settings;
            PlanningBoard.DataContext = _planning;
            CaisseBoard.DataContext = _caisse;
            DocumentsBoard.DataContext = _documents;
            CodeBoard.DataContext = _code;
            ApplyFont();
            StartUpdates();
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

        /// <summary>
        /// Signalisation faces, bundled under fonts\: Overpass for French, Noto Kufi Arabic for Arabic. Each falls back to
        /// the other for the script it lacks (Arabic names on French screens, Latin codes on Arabic ones), then to Segoe UI.
        /// Without the folder the window keeps Segoe UI.
        /// </summary>
        private void ApplyFont()
        {
            FontFamily = new FontFamily("Segoe UI");
            var directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts");
            if (!File.Exists(Path.Combine(directory, "Overpass-Regular.ttf")) || !File.Exists(Path.Combine(directory, "NotoKufiArabic-Regular.ttf")))
            {
                return;
            }

            if (!directory.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            {
                directory += Path.DirectorySeparatorChar;
            }

            var faces = _catalog.IsRightToLeft
                ? "./#Noto Kufi Arabic, ./#Overpass, Segoe UI"
                : "./#Overpass, ./#Noto Kufi Arabic, Segoe UI";
            FontFamily = new FontFamily(new Uri(directory, UriKind.Absolute), faces);
        }

        private void OpenCandidateBoard_Click(object sender, RoutedEventArgs e)
        {
            ShowCandidateBoard();
        }

        private void ShowCandidateBoard()
        {
            if (Refused(Screens.Candidates))
            {
                return;
            }

            HideWorkPanels();
            SetDesk(true, "board");
            _timer.Start();
            Apply();
            _board.Refresh();
        }

        private void ShowExamSessions()
        {
            if (Refused(Screens.Exams))
            {
                return;
            }

            HideWorkPanels();
            SetDesk(true, "sessions");
            _timer.Start();
            Apply();
            _examSessions.Refresh();
        }

        private void NavDay_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void SetDesk(bool open, string section)
        {
            _section = open ? section : "";
            NavRail.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            NavColumn.Width = open ? new GridLength(232) : new GridLength(0);
            ContentFrame.Style = (Style)FindResource(open ? "ContentDesk" : "ContentCenter");
            TopBar.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
            var idle = (Style)FindResource("NavButton");
            var selected = (Style)FindResource("NavButtonSelected");
            NavDay.Style = section == "home" ? selected : idle;
            NavCandidates.Style = section == "candidates" || section == "board" ? selected : idle;
            CandidateBoard.Visibility = section == "board" ? Visibility.Visible : Visibility.Collapsed;
            NavLessons.Style = section == "lessons" ? selected : idle;
            NavExams.Style = section == "sessions" ? selected : idle;
            ExamSessionsBoard.Visibility = section == "sessions" ? Visibility.Visible : Visibility.Collapsed;
            NavCode.Style = section == "code" ? selected : idle;
            CodeBoard.Visibility = section == "code" ? Visibility.Visible : Visibility.Collapsed;
            NavLedger.Style = section == "ledger" ? selected : idle;
            NavDocuments.Style = section == "documents" ? selected : idle;
            NavSettings.Style = section == "settings" ? selected : idle;
            PlanningBoard.Visibility = section == "lessons" ? Visibility.Visible : Visibility.Collapsed;
            SettingsBoard.Visibility = section == "settings" ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowWizard()
        {
            _step = 0;
            WizardPanel.Visibility = Visibility.Visible;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            SetDesk(false, "");
            Apply();
            ShowStep();
        }

        private void ShowLogin()
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Visible;
            LoginForm.Visibility = Visibility.Visible;
            ChoosePasswordForm.Visibility = Visibility.Collapsed;
            SetPasswordShown(false);
            LoginPasswordBox.Password = "";
            SetLoginError("");
            SetDesk(false, "");
            Apply();
        }

        private void ShowHome()
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Visible;
            SetDesk(true, "home");
            _timer.Start();
            Apply();
            // A failure is kept by the backup editor and shown on the home screen and in Paramètres.
            _backups.RunScheduled(DateTime.Now);
            RefreshDashboard();
            _settings.RefreshAlerts();
            UpdateSettingsBadge();
        }

        private void ShowActivation(string errorKey)
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Visible;
            SetDesk(false, "");
            ShowLicenceStatus(errorKey);
            _timer.Start();
            Apply();
        }

        private void Apply()
        {
            FlowDirection = _catalog.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            ApplyFont();
            _localizer.Refresh();
            _board.Relabel();
            _examSessions.Relabel();
            _journey.Relabel();
            _candidateFile.Relabel();
            _today.Relabel();
            _settings.Relabel();
            _planning.Relabel();
            _caisse.Relabel();
            _documents.Relabel();
            _code.Relabel();
            UpdateSettingsBadge();
            UpdateTrialPlate();
            UpdateUpdatePlate();
            DateField.UiLanguage = _catalog.Language;
            DateField.TodayLabel = _catalog.Get("desk.heading");
            var french = _catalog.Language == "fr";
            NavFrenchButton.Background = Themed(french ? "Brush.Primary" : "Brush.SidebarHover");
            NavFrenchButton.Foreground = french ? Brushes.White : Themed("Brush.SidebarText");
            NavArabicButton.Background = Themed(french ? "Brush.SidebarHover" : "Brush.Primary");
            NavArabicButton.Foreground = french ? Themed("Brush.SidebarText") : Brushes.White;
            LanguageLabel.Text = _catalog.Get("shell.switchLanguage");
            UseFrenchButton.Content = _catalog.Get("language.fr");
            UseArabicButton.Content = _catalog.Get("language.ar");
            NavLanguageLabel.Text = _catalog.Get("shell.switchLanguage");
            NavFrenchButton.Content = _catalog.Get("language.fr");
            NavArabicButton.Content = _catalog.Get("language.ar");
            NavSchool.Text = _store.Get("school.name") ?? "";
            NavSchool.ToolTip = string.IsNullOrEmpty(_licenseeName) ? null : _catalog.Get("shell.licensee") + " " + _licenseeName;
            NavBrand.Text = _catalog.Get("nav.brand");
            NavDay.Content = _catalog.Get("desk.heading");
            NavCandidates.Content = _catalog.Get("candidate.open");
            NavLessons.Content = _catalog.Get("lesson.open");
            NavExams.Content = _catalog.Get("exam.open");
            NavCode.Content = _catalog.Get("code.open");
            NavLedger.Content = _catalog.Get("ledger.open");
            NavDocuments.Content = _catalog.Get("doc.open");
            OpenProgrammeButton.Content = _catalog.Get("programme.open");
            OpenCandidatesButton.Content = _catalog.Get("candidate.open");
            OpenLessonsButton.Content = _catalog.Get("lesson.open");
            OpenExamsButton.Content = _catalog.Get("exam.open");
            OpenLedgerButton.Content = _catalog.Get("ledger.open");
            OpenDocumentsButton.Content = _catalog.Get("doc.open");
            ApplySetupTexts();
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            var session = _signIn.SignIn(LoginUsernameBox.Text, LoginPassword);
            if (session == null)
            {
                SetLoginError(_catalog.Get("login.failed"));
                return;
            }

            SetLoginError("");

            _session = session;
            Gate.Grant(session);
            ApplyRole();
            _idle.Unlock();
            if (session.MustChangePassword)
            {
                ShowChoosePassword();
                return;
            }

            EnterApplication();
        }

        /// <summary>
        /// After sign-in: a valid licence opens everything. Without one, the free trial decides: while it runs the
        /// application opens, with the days left in the sidebar; once it is over only the licence screen opens.
        /// </summary>
        private void EnterApplication()
        {
            UpdateUpdatePlate();
            _fingerprint = WindowsMachineFingerprint.Read();
            var problem = LicenceProblem(out var decision);
            if (problem == null && decision != null)
            {
                Remember(decision);
                _licenseeName = decision.LicenseeName;
                _trialStatus = null;
                UpdateTrialPlate();
                ShowAfterLicence();
                return;
            }

            var trial = _trial.Check(DateTime.UtcNow);
            if (trial.IsActive)
            {
                // A licence that is there but refused is named when the person opens the licence screen.
                _licenceProblem = problem == "licence.missing" || problem == "licence.fingerprintUnavailable" ? null : problem;
                _trialStatus = trial;
                _nextTrialCheck = DateTime.UtcNow.AddMinutes(1);
                UpdateTrialPlate();
                ShowAfterLicence();
                return;
            }

            // The trial is over. A licence that was refused says why; no licence at all says the trial ended.
            _trialStatus = null;
            UpdateTrialPlate();
            ShowActivation(problem == "licence.missing" ? "licence.trialEnded" : problem ?? "licence.trialEnded");
        }

        /// <summary>The reason the licence in place is not accepted, or null when it is valid (then <paramref name="decision"/> is set).</summary>
        private string? LicenceProblem(out LicenceDecision? decision)
        {
            decision = null;
            if (string.IsNullOrEmpty(_fingerprint))
            {
                return "licence.fingerprintUnavailable";
            }

            if (!File.Exists(_paths.LicenceFile))
            {
                return "licence.missing";
            }

            string text;
            try
            {
                text = File.ReadAllText(_paths.LicenceFile);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return "licence.invalid";
            }

            var inspected = _verifier.Inspect(text, _fingerprint);
            if (!inspected.IsValid)
            {
                return FailureKey(inspected.Failure);
            }

            decision = inspected;
            return null;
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
                ShowLicenceStatus("licence.fingerprintUnavailable");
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

            string text;
            try
            {
                text = File.ReadAllText(dialog.FileName);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                ShowLicenceStatus("licence.invalid");
                return;
            }

            ActivateLicence(text, false);
        }

        /// <summary>The licence, from a file or from text pasted in the box: checked the same way, and kept as issued.</summary>
        private void ActivateLicence(string text, bool pasted)
        {
            if (_session == null || string.IsNullOrEmpty(_fingerprint))
            {
                ShowLicenceStatus("licence.fingerprintUnavailable");
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                ShowLicenceStatus("licence.pasteEmpty");
                return;
            }

            var decision = _activation.Import(text, _fingerprint, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            if (!decision.IsValid)
            {
                ShowLicenceStatus(FailureKey(decision.Failure, pasted));
                return;
            }

            var directory = Path.GetDirectoryName(_paths.LicenceFile);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_paths.LicenceFile, decision.CanonicalText.Length > 0 ? decision.CanonicalText : text);
            _licenseeName = decision.LicenseeName;
            // A licence ends the trial: no reminder, nothing left to count.
            _trialStatus = null;
            UpdateTrialPlate();
            LicenceTextBox.Text = "";
            ShowLicenceActivated(decision);
        }

        private static string FailureKey(LicenceFailure failure, bool pasted = false)
        {
            if (failure == LicenceFailure.WrongMachine)
            {
                return "licence.wrongMachine";
            }

            if (failure == LicenceFailure.UnsupportedFormat)
            {
                return "licence.unsupported";
            }

            if (pasted)
            {
                // A text that is not even shaped like a licence is most often cut short; the others are refused as a file would be.
                return failure == LicenceFailure.Unreadable || failure == LicenceFailure.Incomplete ? "licence.pasteUnreadable" : "licence.pasteInvalid";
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
            ReloadSection();
        }

        /// <summary>Rebuilds the open screen so rows and tiles built in code pick up the new language.</summary>
        private void ReloadSection()
        {
            switch (_section)
            {
                case "home":
                    ShowHome();
                    break;
                case "candidates":
                    ShowCandidates();
                    break;
                case "board":
                    ShowCandidateBoard();
                    break;
                case "lessons":
                    ShowLessons();
                    break;
                case "sessions":
                    ShowExamSessions();
                    break;
                case "ledger":
                    ShowLedger();
                    break;
                case "documents":
                    ShowDocuments();
                    break;
                case "settings":
                    ShowSettings(null);
                    break;
            }
        }

        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            _idle.RecordActivity();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            _idle.RecordActivity();
            if (e.Key == Key.Enter && HandleEnter())
            {
                e.Handled = true;
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            _idle.Tick(_store.IdleMinutes());
            if (_idle.IsLocked && LockPanel.Visibility != Visibility.Visible)
            {
                FillLockIdentity();
                LockPanel.Visibility = Visibility.Visible;
                LockPasswordBox.Focus();
            }

            CheckTrialWhileOpen();
            CheckUpdatesWhileOpen();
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

        private void ShowAfterLicence()
        {
            if (_programmes.HasProposed() && Gate.Allows(Permissions.ProgrammesManage))
            {
                ShowProgramme(ProgrammeMode.Confirm);
                return;
            }

            ShowHome();
        }

    }
}
