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
        private readonly List<BackupRow> _backupRows = new List<BackupRow>();
        private readonly List<DocumentRow> _documentRows = new List<DocumentRow>();
        private UserSession? _session;
        private string? _logoSource;
        private string _fingerprint = "";
        private string _licenseeName = "";
        private int _step;
        private ProgrammeMode _programmeMode;
        private string _editingCategoryId = "";
        private bool _loadingProgramme;
        private string _openCandidateId = "";
        private string _photoRelativePath = "";
        private bool _loadingCandidate;
        private string _section = "";

        public ShellWindow(DataPaths paths, TextCatalog catalog)
        {
            _paths = paths;
            _store = new SqliteSchoolStore(paths.DatabaseFile);
            _signIn = new SignInService(_store);
            _verifier = new RsaLicenceVerifier(DevelopmentLicenceKey.Load());
            _activation = new LicenceActivationService(_verifier, new SqliteLicenceStore(paths.DatabaseFile));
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
                new ExamSessionEditor(new SqliteExamSessionStore(paths.DatabaseFile)), new ExamEditor(examStore), () => _session?.UserId)
            {
                CategoryForNewSessions = () => _programmes.CurrentProgrammes().Select(programme => programme.CategoryId).FirstOrDefault() ?? ""
            };
            _examSessions = new ViewModels.ExamSessionsViewModel(_localizer,
                new ExamSessionEditor(new SqliteExamSessionStore(paths.DatabaseFile)), () => _session?.UserId)
            {
                CategoryForNewSessions = _board.CategoryForNewSessions
            };
            _examSessions.SingleExamsRequested += (sender, args) => ShowExams();
            _examSessions.PrintListRequested += (sender, sessionId) => PrintExamList(sessionId);
            _journey = new ViewModels.CandidateJourneyViewModel(_localizer, _exams,
                new ExamSessionEditor(new SqliteExamSessionStore(paths.DatabaseFile)), _candidateEditor, _ledger, () => _session?.UserId);
            _journey.Notify += (sender, text) => ShowToastText(text);
            _journey.Changed += (sender, args) => ReloadCandidate();
            _candidateFile = new ViewModels.CandidateFileViewModel(_localizer, _journey, _exams, _ledger, _lessons, () => _session?.UserId,
                relative => Path.Combine(paths.Root, relative.Replace('/', Path.DirectorySeparatorChar)))
            {
                Confirm = message => MessageBox.Show(this, message, _catalog.Get("ledger.open"), MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK
            };
            _candidateFile.Notify += (sender, text) => ShowToastText(text);
            _candidateFile.Changed += (sender, args) => ReloadCandidate();
            _candidateFile.BackRequested += (sender, args) => ShowCandidateBoard();
            _candidateFile.PrintCardRequested += (sender, enrolmentId) => PrintTrainingCard(enrolmentId);
            _candidateFile.StatementRequested += (sender, enrolmentId) => PrintStatement(enrolmentId);
            _candidateFile.ProgressRequested += (sender, enrolmentId) => PrintProgress(enrolmentId);
            _candidateFile.ReceiptRequested += (sender, transactionId) => PrintReceipt(transactionId);
            _candidateFile.PlanLessonRequested += (sender, args) => ShowLessons();
            _candidateFile.PayDialogRequested += (sender, args) =>
                new Views.PaymentWindow(_candidateFile) { Owner = this, FlowDirection = FlowDirection, FontFamily = FontFamily }.ShowDialog();
            _candidateFile.PropertyChanged += (sender, args) =>
            {
                if (args.PropertyName == nameof(ViewModels.CandidateFileViewModel.ShowsIdentityForm))
                {
                    CandidateIdentity.Visibility = _candidateFile.ShowsIdentityForm ? Visibility.Visible : Visibility.Collapsed;
                }
            };
            _today = new ViewModels.TodayViewModel(_localizer, new TodayEditor(new SqliteTodayStore(paths.DatabaseFile)), _lessons,
                new SqliteCandidateBoardStore(paths.DatabaseFile), () => _session?.DisplayName ?? "");
            _today.NewCandidateRequested += (sender, args) =>
            {
                ShowCandidates();
                CandidateNewButton_Click(this, new RoutedEventArgs());
            };
            _today.OpenLessonsRequested += (sender, args) => ShowLessons();
            _today.OpenLedgerRequested += (sender, args) => ShowLedger();
            _today.OpenVehiclesRequested += (sender, args) => OpenVehiclesButton_Click(this, new RoutedEventArgs());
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
            _board.OpenCandidateRequested += (sender, candidateId) =>
            {
                ShowCandidates();
                ShowCandidate(candidateId);
            };
            _board.NewCandidateRequested += (sender, args) =>
            {
                ShowCandidates();
                CandidateNewButton_Click(this, new RoutedEventArgs());
            };
            _idle = new IdleLock(new SystemClock());
            InitializeComponent();
            CandidateBoard.DataContext = _board;
            ExamSessionsBoard.DataContext = _examSessions;
            CandidateFileHost.DataContext = _candidateFile;
            TodayBoard.DataContext = _today;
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
            HideWorkPanels();
            SetDesk(true, "board");
            _timer.Start();
            Apply();
            _board.Refresh();
        }

        private void ShowExamSessions()
        {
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
            NavExams.Style = section == "exams" || section == "sessions" ? selected : idle;
            ExamSessionsBoard.Visibility = section == "sessions" ? Visibility.Visible : Visibility.Collapsed;
            NavLedger.Style = section == "ledger" ? selected : idle;
            NavDocuments.Style = section == "documents" ? selected : idle;
            NavInstructors.Style = section == "instructors" ? selected : idle;
            NavVehicles.Style = section == "vehicles" ? selected : idle;
            NavProgramme.Style = section == "programme" ? selected : idle;
            NavBackup.Style = section == "backup" ? selected : idle;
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
            InstructorPanel.Visibility = Visibility.Collapsed;
            VehiclePanel.Visibility = Visibility.Collapsed;
            LessonPanel.Visibility = Visibility.Collapsed;
            ExamPanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            BackupPanel.Visibility = Visibility.Collapsed;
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
            InstructorPanel.Visibility = Visibility.Collapsed;
            VehiclePanel.Visibility = Visibility.Collapsed;
            LessonPanel.Visibility = Visibility.Collapsed;
            ExamPanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            BackupPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Visible;
            LoginError.Text = "";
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
            InstructorPanel.Visibility = Visibility.Collapsed;
            VehiclePanel.Visibility = Visibility.Collapsed;
            LessonPanel.Visibility = Visibility.Collapsed;
            ExamPanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            BackupPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Visible;
            SetDesk(true, "home");
            _timer.Start();
            Apply();
            RefreshDashboard();
            try
            {
                _backups.RunScheduled(DateTime.Now);
            }
            catch (Exception)
            {
            }
        }

        private void ShowActivation(string errorKey)
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            InstructorPanel.Visibility = Visibility.Collapsed;
            VehiclePanel.Visibility = Visibility.Collapsed;
            LessonPanel.Visibility = Visibility.Collapsed;
            ExamPanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            BackupPanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Visible;
            SetDesk(false, "");
            LicenceError.Text = string.IsNullOrEmpty(errorKey) ? "" : _catalog.Get(errorKey);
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
            DateField.UiLanguage = _catalog.Language;
            DateField.TodayLabel = _catalog.Get("desk.heading");
            var french = _catalog.Language == "fr";
            NavFrenchButton.Background = Themed(french ? "Brush.Primary" : "Brush.SidebarHover");
            NavFrenchButton.Foreground = french ? Brushes.White : Themed("Brush.SidebarText");
            NavArabicButton.Background = Themed(french ? "Brush.SidebarHover" : "Brush.Primary");
            NavArabicButton.Foreground = french ? Themed("Brush.SidebarText") : Brushes.White;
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
            LanguageLabel.Text = _catalog.Get("shell.switchLanguage");
            UseFrenchButton.Content = _catalog.Get("language.fr");
            UseArabicButton.Content = _catalog.Get("language.ar");
            NavLanguageLabel.Text = _catalog.Get("shell.switchLanguage");
            NavFrenchButton.Content = _catalog.Get("language.fr");
            NavArabicButton.Content = _catalog.Get("language.ar");
            NavSchool.Text = _store.Get("school.name") ?? "";
            NavSchool.ToolTip = string.IsNullOrEmpty(_licenseeName) ? null : _catalog.Get("shell.licensee") + " " + _licenseeName;
            NavBrand.Text = _catalog.Get("nav.brand");
            NavMoreLabel.Text = _catalog.Get("nav.more");
            NavDay.Content = _catalog.Get("desk.heading");
            NavCandidates.Content = _catalog.Get("candidate.open");
            NavLessons.Content = _catalog.Get("lesson.open");
            NavExams.Content = _catalog.Get("exam.open");
            NavLedger.Content = _catalog.Get("ledger.open");
            NavDocuments.Content = _catalog.Get("doc.open");
            NavInstructors.Content = _catalog.Get("fleet.instructors");
            NavVehicles.Content = _catalog.Get("fleet.vehicles");
            NavProgramme.Content = _catalog.Get("programme.open");
            NavBackup.Content = _catalog.Get("home.backup");
            LicenceTitle.Text = _catalog.Get("licence.title");
            LicenceExplain.Text = _catalog.Get("licence.explain");
            FingerprintLabel.Text = _catalog.Get("licence.fingerprint");
            FingerprintBox.Text = _fingerprint;
            LicenceImportButton.Content = _catalog.Get("licence.import");
            LicenceLanguageLabel.Text = _catalog.Get("shell.switchLanguage");
            LicenceFrenchButton.Content = _catalog.Get("language.fr");
            LicenceArabicButton.Content = _catalog.Get("language.ar");
            OpenProgrammeButton.Content = _catalog.Get("programme.open");
            OpenCandidatesButton.Content = _catalog.Get("candidate.open");
            OpenInstructorsButton.Content = _catalog.Get("fleet.instructors");
            OpenVehiclesButton.Content = _catalog.Get("fleet.vehicles");
            OpenLessonsButton.Content = _catalog.Get("lesson.open");
            LessonTitle.Text = _catalog.Get("lesson.open");
            LessonBackButton.Content = _catalog.Get("wizard.back");
            LessonPrevButton.Content = _catalog.Get("lesson.previous");
            LessonNextButton.Content = _catalog.Get("lesson.next");
            LessonPrevButton.ToolTip = _catalog.Get("lesson.previous");
            LessonNextButton.ToolTip = _catalog.Get("lesson.next");
            LessonShowButton.Content = _catalog.Get("lesson.show");
            LessonDayButton.Content = _catalog.Get("lesson.day");
            LessonWeekButton.Content = _catalog.Get("lesson.week");
            LessonNewButton.Content = _catalog.Get("lesson.new");
            LessonEnrolmentLabel.Text = _catalog.Get("lesson.enrolment");
            LessonTypeLabel.Text = _catalog.Get("lesson.type");
            LessonInstructorLabel.Text = _catalog.Get("lesson.instructor");
            LessonVehicleLabel.Text = _catalog.Get("lesson.vehicle");
            LessonStatusLabel.Text = _catalog.Get("lesson.statusLabel");
            LessonStartLabel.Text = _catalog.Get("lesson.start");
            LessonEndLabel.Text = _catalog.Get("lesson.end");
            LessonCommentsLabel.Text = _catalog.Get("lesson.comments");
            LessonSaveButton.Content = _catalog.Get("candidate.save");
            OpenExamsButton.Content = _catalog.Get("exam.open");
            ExamTitle.Text = _catalog.Get("exam.open");
            ExamBackButton.Content = _catalog.Get("wizard.back");
            ExamNewButton.Content = _catalog.Get("exam.new");
            ExamEnrolmentLabel.Text = _catalog.Get("lesson.enrolment");
            ExamAttemptLabel.Text = _catalog.Get("exam.attempt");
            ExamTypeLabel.Text = _catalog.Get("lesson.type");
            ExamDateLabel.Text = _catalog.Get("exam.dateLabel");
            ExamCentreLabel.Text = _catalog.Get("exam.centre");
            ExamResultLabel.Text = _catalog.Get("exam.result");
            ExamCommentsLabel.Text = _catalog.Get("lesson.comments");
            ExamSaveButton.Content = _catalog.Get("candidate.save");
            OpenLedgerButton.Content = _catalog.Get("ledger.open");
            LedgerTitle.Text = _catalog.Get("ledger.open");
            LedgerBackButton.Content = _catalog.Get("wizard.back");
            LedgerEnrolmentLabel.Text = _catalog.Get("lesson.enrolment");
            LedgerKindLabel.Text = _catalog.Get("ledger.kindLabel");
            LedgerChargeLabel.Text = _catalog.Get("ledger.chargeLabel");
            LedgerMethodLabel.Text = _catalog.Get("ledger.method");
            LedgerAmountLabel.Text = _catalog.Get("ledger.amount");
            LedgerDateLabel.Text = _catalog.Get("ledger.dateLabel");
            LedgerReferenceLabel.Text = _catalog.Get("ledger.reference");
            LedgerNotesLabel.Text = _catalog.Get("candidate.notes");
            LedgerSaveButton.Content = _catalog.Get("candidate.save");
            OpenDocumentsButton.Content = _catalog.Get("doc.open");
            DocumentTitle.Text = _catalog.Get("doc.open");
            DocumentBackButton.Content = _catalog.Get("wizard.back");
            DocumentTypeLabel.Text = _catalog.Get("doc.type");
            DocumentEnrolmentLabel.Text = _catalog.Get("lesson.enrolment");
            DocumentDateLabel.Text = _catalog.Get("doc.date");
            DocumentPaymentLabel.Text = _catalog.Get("doc.receipt");
            DocumentPreviewButton.Content = _catalog.Get("doc.preview");
            DocumentPdfButton.Content = _catalog.Get("doc.pdf");
            OpenBackupButton.Content = _catalog.Get("home.backup");
            BackupTitle.Text = _catalog.Get("backup.title");
            BackupInstructions.Text = _catalog.Get("backup.instructions");
            BackupFolderLabel.Text = _catalog.Get("backup.folder");
            BackupFolderButton.Content = _catalog.Get("backup.browse");
            BackupPasswordLabel.Text = _catalog.Get("backup.password");
            BackupPasswordHint.Text = _catalog.Get("backup.passwordHint");
            BackupNowButton.Content = _catalog.Get("backup.now");
            BackupRestoreButton.Content = _catalog.Get("backup.restore");
            BackupBackButton.Content = _catalog.Get("wizard.back");
            InstructorTitle.Text = _catalog.Get("fleet.instructors");
            InstructorBackButton.Content = _catalog.Get("wizard.back");
            InstructorNewButton.Content = _catalog.Get("fleet.instructorNew");
            InstructorFamilyLabel.Text = _catalog.Get("candidate.family");
            InstructorGivenLabel.Text = _catalog.Get("candidate.given");
            InstructorPhoneLabel.Text = _catalog.Get("candidate.phone");
            InstructorAddressLabel.Text = _catalog.Get("candidate.address");
            InstructorQualificationsLabel.Text = _catalog.Get("fleet.qualifications");
            InstructorStatusLabel.Text = _catalog.Get("fleet.statusLabel");
            InstructorNotesLabel.Text = _catalog.Get("candidate.notes");
            InstructorCategoriesLabel.Text = _catalog.Get("fleet.categories");
            InstructorAvailabilityLabel.Text = _catalog.Get("fleet.availabilityLabel");
            AddAvailabilityButton.Content = _catalog.Get("fleet.addWindow");
            InstructorSaveButton.Content = _catalog.Get("candidate.save");
            VehicleTitle.Text = _catalog.Get("fleet.vehicles");
            VehicleBackButton.Content = _catalog.Get("wizard.back");
            VehicleNewButton.Content = _catalog.Get("fleet.vehicleNew");
            RegistrationLabel.Text = _catalog.Get("fleet.registration");
            BrandLabel.Text = _catalog.Get("fleet.brand");
            ModelLabel.Text = _catalog.Get("fleet.model");
            VehicleTypeLabel.Text = _catalog.Get("fleet.type");
            TransmissionLabel.Text = _catalog.Get("fleet.transmissionLabel");
            InsuranceLabel.Text = _catalog.Get("fleet.insurance");
            InspectionLabel.Text = _catalog.Get("fleet.inspection");
            VehicleStatusLabel.Text = _catalog.Get("fleet.statusLabel");
            VehicleNotesLabel.Text = _catalog.Get("candidate.notes");
            VehicleCategoriesLabel.Text = _catalog.Get("fleet.categories");
            VehicleSaveButton.Content = _catalog.Get("candidate.save");
            FamilyLabel.Text = _catalog.Get("candidate.family");
            GivenLabel.Text = _catalog.Get("candidate.given");
            ArabicFamilyLabel.Text = _catalog.Get("candidate.arabicFamily");
            ArabicGivenLabel.Text = _catalog.Get("candidate.arabicGiven");
            BirthLabel.Text = _catalog.Get("candidate.birth");
            BirthPlaceLabel.Text = _catalog.Get("candidate.birthPlace");
            CandidatePhoneLabel.Text = _catalog.Get("candidate.phone");
            CandidateAddressLabel.Text = _catalog.Get("candidate.address");
            CandidateCommuneLabel.Text = _catalog.Get("candidate.commune");
            CandidateSexLabel.Text = _catalog.Get("candidate.sexLabel");
            CandidateSexNone.Content = "—";
            CandidateSexMale.Content = _catalog.Get("candidate.sex.M");
            CandidateSexFemale.Content = _catalog.Get("candidate.sex.F");
            CandidateNotesLabel.Text = _catalog.Get("candidate.notes");
            CandidateCategoryLabel.Text = _catalog.Get("candidate.category");
            CandidatePhotoButton.Content = _catalog.Get("candidate.photo");
            CandidateSaveButton.Content = _catalog.Get("candidate.save");
            CandidateArchiveButton.Content = _catalog.Get("candidate.archive");
            CandidateEnrolButton.Content = _catalog.Get("candidate.enrol");
            ProgrammeTitle.Text = _programmeMode == ProgrammeMode.Revise ? _catalog.Get("programme.open") : _catalog.Get("wizard.step.programme");
            ProgrammeProposal.Text = _catalog.Get("programme.proposal");
            TheoryHoursLabel.Text = _catalog.Get("programme.theoryHours");
            PracticalHoursLabel.Text = _catalog.Get("programme.practicalHours");
            LessonMinutesLabel.Text = _catalog.Get("programme.lessonMinutes");
            DocumentsLabel.Text = _catalog.Get("programme.documents");
            MandatoryHeader.Text = _catalog.Get("programme.mandatory");
            LabelFrHeader.Text = _catalog.Get("programme.labelFr");
            LabelArHeader.Text = _catalog.Get("programme.labelAr");
            AddDocumentButton.Content = _catalog.Get("programme.addDocument");
            NewCategoryTitle.Text = _catalog.Get("programme.newCategory");
            CategoryCodeLabel.Text = _catalog.Get("programme.categoryCode");
            CategoryNameFrLabel.Text = _catalog.Get("programme.categoryNameFr");
            CategoryNameArLabel.Text = _catalog.Get("programme.categoryNameAr");
            ProgrammeBackButton.Content = _catalog.Get("wizard.back");
            ProgrammeSaveButton.Content = _programmeMode == ProgrammeMode.Wizard ? _catalog.Get("wizard.finish") : _catalog.Get("programme.save");
            LockTitle.Text = _catalog.Get("lock.title");
            LockPasswordLabel.Text = _catalog.Get("lock.password");
            UnlockButton.Content = _catalog.Get("lock.unlock");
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
            NextButton.Content = _catalog.Get("wizard.next");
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

            if (!AccountIsValid())
            {
                return;
            }

            ShowProgramme(ProgrammeMode.Wizard);
        }

        private bool AccountIsValid()
        {
            var request = BuildRequest();
            var errors = FirstRunValidator.Validate(request, _store.UsernameExists(request.Username.Trim()));
            if (errors.Count > 0)
            {
                WizardError.Text = _catalog.Get(errors[0]);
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
            ShowAfterLicence();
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
            ShowAfterLicence();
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
                case "exams":
                    ShowExams();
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
                case "instructors":
                    ShowInstructors();
                    break;
                case "vehicles":
                    ShowVehicles();
                    break;
                case "backup":
                    ShowBackup();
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

        private void ShowAfterLicence()
        {
            if (_programmes.HasProposed())
            {
                ShowProgramme(ProgrammeMode.Confirm);
                return;
            }

            ShowHome();
        }

        private void OpenProgrammeButton_Click(object sender, RoutedEventArgs e)
        {
            ShowProgramme(ProgrammeMode.Revise);
        }

        private void ShowProgramme(ProgrammeMode mode)
        {
            _programmeMode = mode;
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Visible;
            SetDesk(true, "programme");
            CandidatePanel.Visibility = Visibility.Collapsed;
            InstructorPanel.Visibility = Visibility.Collapsed;
            VehiclePanel.Visibility = Visibility.Collapsed;
            LessonPanel.Visibility = Visibility.Collapsed;
            ExamPanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            BackupPanel.Visibility = Visibility.Collapsed;
            ProgrammeError.Text = "";
            var programmes = _programmes.CurrentProgrammes();
            var selected = mode == ProgrammeMode.Wizard
                ? programmes.First(programme => programme.IsProposed)
                : programmes.First();
            _loadingProgramme = true;
            CategoryList.Items.Clear();
            foreach (var programme in programmes)
            {
                CategoryList.Items.Add(new ComboBoxItem
                {
                    Content = _catalog.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr,
                    Tag = programme
                });
            }

            CategoryList.SelectedIndex = programmes.ToList().FindIndex(programme => programme.CategoryId == selected.CategoryId);
            _loadingProgramme = false;
            CategoryList.Visibility = mode == ProgrammeMode.Revise && programmes.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            NewCategoryPanel.Visibility = mode == ProgrammeMode.Revise ? Visibility.Visible : Visibility.Collapsed;
            ProgrammeBackButton.Visibility = mode == ProgrammeMode.Confirm ? Visibility.Collapsed : Visibility.Visible;
            NewCategoryCodeBox.Text = "";
            NewCategoryNameFrBox.Text = "";
            NewCategoryNameArBox.Text = "";
            FillProgramme(selected);
            _timer.Start();
            Apply();
        }

        private void CategoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingProgramme || CategoryList.SelectedItem is not ComboBoxItem item || item.Tag is not ProgrammeView programme)
            {
                return;
            }

            FillProgramme(programme);
        }

        private void FillProgramme(ProgrammeView programme)
        {
            _editingCategoryId = programme.CategoryId;
            TheoryHoursBox.Text = (programme.TheoryMinutes / 60).ToString();
            PracticalHoursBox.Text = (programme.PracticalMinutes / 60).ToString();
            LessonMinutesBox.Text = programme.LessonMinutes.ToString();
            ProgrammeProposal.Visibility = programme.IsProposed ? Visibility.Visible : Visibility.Collapsed;
            DocumentList.Children.Clear();
            _documentRows.Clear();
            foreach (var document in programme.Documents)
            {
                AddDocumentRow(document);
            }
        }

        private void AddDocumentButton_Click(object sender, RoutedEventArgs e)
        {
            AddDocumentRow(new DocumentLine { Mandatory = true });
        }

        private void AddDocumentRow(DocumentLine document)
        {
            var row = new Grid { Margin = new Thickness(8, 4, 8, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var mandatory = new CheckBox { IsChecked = document.Mandatory, VerticalAlignment = VerticalAlignment.Center };
            var french = new TextBox { Text = document.LabelFr, Margin = new Thickness(8, 0, 8, 0) };
            var arabic = new TextBox { Text = document.LabelAr };
            Grid.SetColumn(french, 1);
            Grid.SetColumn(arabic, 2);
            row.Children.Add(mandatory);
            row.Children.Add(french);
            row.Children.Add(arabic);
            DocumentList.Children.Add(row);
            _documentRows.Add(new DocumentRow { Line = document, Mandatory = mandatory, LabelFr = french, LabelAr = arabic });
        }

        private void ProgrammeBackButton_Click(object sender, RoutedEventArgs e)
        {
            if (_programmeMode == ProgrammeMode.Wizard)
            {
                _step = 3;
                ProgrammePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            InstructorPanel.Visibility = Visibility.Collapsed;
            VehiclePanel.Visibility = Visibility.Collapsed;
            LessonPanel.Visibility = Visibility.Collapsed;
            ExamPanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            BackupPanel.Visibility = Visibility.Collapsed;
                WizardPanel.Visibility = Visibility.Visible;
                ShowStep();
                return;
            }

            ShowHome();
        }

        private void ProgrammeSaveButton_Click(object sender, RoutedEventArgs e)
        {
            ProgrammeError.Text = "";
            var save = ReadProgramme();
            var savedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
            var addingCategory = _programmeMode == ProgrammeMode.Revise && !string.IsNullOrWhiteSpace(NewCategoryCodeBox.Text);
            if (!addingCategory)
            {
                var preview = ProgrammeRules.Validate(save);
                if (preview.Count > 0)
                {
                    ProgrammeError.Text = _catalog.Get(preview[0]);
                    return;
                }
            }

            IReadOnlyList<string> errors;
            if (_programmeMode == ProgrammeMode.Revise && !string.IsNullOrWhiteSpace(NewCategoryCodeBox.Text))
            {
                errors = _programmeEditor.AddCategory(new NewCategory
                {
                    Code = NewCategoryCodeBox.Text,
                    NameFr = NewCategoryNameFrBox.Text,
                    NameAr = NewCategoryNameArBox.Text
                }, save, _session == null ? (Guid?)null : _session.UserId, savedAt);
            }
            else
            {
                Guid? userId = _session == null ? (Guid?)null : _session.UserId;
                if (_programmeMode == ProgrammeMode.Wizard)
                {
                    if (!AccountIsValid())
                    {
                        ProgrammeError.Text = WizardError.Text;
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

                errors = _programmeEditor.Save(_editingCategoryId, save, userId, savedAt);
            }

            if (errors.Count > 0)
            {
                ProgrammeError.Text = _catalog.Get(errors[0]);
                return;
            }

            if (_programmeMode == ProgrammeMode.Wizard)
            {
                ShowLogin();
                return;
            }

            ShowHome();
        }

        private ProgrammeSave ReadProgramme()
        {
            return new ProgrammeSave
            {
                TheoryMinutes = HoursToMinutes(TheoryHoursBox.Text),
                PracticalMinutes = HoursToMinutes(PracticalHoursBox.Text),
                LessonMinutes = WholeNumber(LessonMinutesBox.Text),
                Documents = _documentRows.Select(row => new DocumentLine
                {
                    TypeId = row.Line.TypeId,
                    Code = row.Line.Code,
                    LabelFr = row.LabelFr.Text,
                    LabelAr = row.LabelAr.Text,
                    Mandatory = row.Mandatory.IsChecked == true
                }).ToList()
            };
        }

        private static int HoursToMinutes(string text)
        {
            var hours = WholeNumber(text);
            if (hours < 1)
            {
                return 0;
            }

            return hours * 60;
        }

        private static int WholeNumber(string text)
        {
            return int.TryParse((text ?? "").Trim(), out var value) && value > 0 ? value : 0;
        }

        private enum ProgrammeMode
        {
            Wizard,
            Confirm,
            Revise
        }

        private sealed class DocumentRow
        {
            public DocumentLine Line { get; set; } = new DocumentLine();

            public CheckBox Mandatory { get; set; } = null!;

            public TextBox LabelFr { get; set; } = null!;

            public TextBox LabelAr { get; set; } = null!;
        }
    }
}
