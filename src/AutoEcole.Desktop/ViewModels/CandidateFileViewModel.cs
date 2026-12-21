using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// The candidate file: the header band (photo, names, file number, enrolment, delegation) and the tabs
    /// Aperçu, Dossier, Examens, Paiements, Leçons for the enrolment picked in the header.
    /// The Dossier tab is <see cref="Dossier"/>; with no file open it is the new-candidate form, alone.
    /// </summary>
    public sealed partial class CandidateFileViewModel : ObservableObject
    {
        public const string Overview = "overview";
        public const string FileTab = "file";
        public const string ExamsTab = "exams";
        public const string PaymentsTab = "payments";
        public const string LessonsTab = "lessons";

        private static readonly string[] TabKeys = { Overview, FileTab, ExamsTab, PaymentsTab, LessonsTab };

        private readonly ExamEditor _exams;
        private readonly LedgerEditor _ledger;
        private readonly LessonEditor _lessons;
        private readonly Func<Guid?> _currentUser;
        private readonly Func<string, string> _fullPath;
        private CandidateFile? _file;
        private bool _creating;
        private string _enrolmentId = "";
        private string _tab = Overview;
        private string _preferredEnrolmentId = "";
        private IReadOnlyList<ExamRecord> _attempts = Array.Empty<ExamRecord>();
        private IReadOnlyList<LedgerRow> _entries = Array.Empty<LedgerRow>();
        private IReadOnlyList<LessonRecord> _lessonRows = Array.Empty<LessonRecord>();
        private long _balanceMinor;
        private ImageSource? _photo;
        private string _error = "";
        private bool _isPayOpen;
        private string _payKind = LedgerKinds.Payment;
        private string _payChargeCode = "extra_lesson";
        private LedgerStatement _statement = new LedgerStatement();
        private string _payMethodId = "";
        private string _payAmount = "";
        private string _payDate = "";
        private string _payReference = "";
        private string _payNotes = "";
        private string _payError = "";

        public CandidateFileViewModel(Localizer localizer, CandidateJourneyViewModel journey, CandidateDossierViewModel dossier,
            CandidateNewViewModel newCandidate, CandidateEditViewModel edit, ExamEditor exams, LedgerEditor ledger,
            LessonEditor lessons, Func<Guid?> currentUser, Func<string, string> fullPath)
        {
            L = localizer;
            Journey = journey;
            Dossier = dossier;
            NewCandidate = newCandidate;
            Edit = edit;
            Dossier.EditRequested += (sender, args) =>
            {
                if (_file != null)
                {
                    Edit.Open(_file, _enrolmentId);
                }
            };
            Dossier.OpenEnrolmentRequested += (sender, enrolmentId) => SelectedEnrolmentId = enrolmentId;
            Dossier.EnrolmentOpened += (sender, enrolmentId) =>
            {
                _preferredEnrolmentId = enrolmentId;
                Changed?.Invoke(this, EventArgs.Empty);
            };
            _exams = exams;
            _ledger = ledger;
            _lessons = lessons;
            _currentUser = currentUser;
            _fullPath = fullPath;
            Journey.PayRequested += (sender, enrolmentId) => OpenPay(LedgerKinds.Payment);
            BackCommand = new RelayCommand(() => BackRequested?.Invoke(this, EventArgs.Empty));
            PayCommand = Gate.Command(Permissions.FinanceWrite, () => OpenPay(LedgerKinds.Payment));
            ChargeCommand = Gate.Command(Permissions.FinanceWrite, () => OpenPay(LedgerKinds.Charge));
            PrintCardCommand = new RelayCommand(() => Raise(PrintCardRequested));
            PrintProgressCommand = new RelayCommand(() => Raise(ProgressRequested));
            StatementCommand = Gate.Command(Permissions.FinanceRead, () => Raise(StatementRequested));
            PlanLessonCommand = Gate.Command(Permissions.ScheduleWrite, () => PlanLessonRequested?.Invoke(this, _enrolmentId));
            SavePayCommand = Gate.Command(Permissions.FinanceWrite, SavePay);
            CancelPayCommand = new RelayCommand(() => IsPayOpen = false);
            ConfirmReverseCommand = Gate.Command(Permissions.FinanceReverse, ConfirmReverse);
            CancelReverseCommand = new RelayCommand(() => IsReverseOpen = false);
        }

        /// <summary>The file changed (payment, reversal…): the shell reloads the candidate, which calls <see cref="Load"/>.</summary>
        public event EventHandler? Changed;

        public event EventHandler<string>? Notify;

        public event EventHandler? BackRequested;

        /// <summary>Annex 04 for the enrolment shown; carries its id.</summary>
        public event EventHandler<string>? PrintCardRequested;

        /// <summary>Progress sheet for the enrolment shown; carries its id.</summary>
        public event EventHandler<string>? ProgressRequested;

        /// <summary>Account statement for the enrolment shown; carries its id.</summary>
        public event EventHandler<string>? StatementRequested;

        /// <summary>Receipt for a payment or refund; carries the transaction id.</summary>
        public event EventHandler<string>? ReceiptRequested;

        /// <summary>Opens Planning with the booking dialog for this enrolment; carries its id.</summary>
        public event EventHandler<string>? PlanLessonRequested;

        /// <summary>The payment dialog opened; the shell shows it as a modal window.</summary>
        public event EventHandler? PayDialogRequested;

        /// <summary>The confirmation of a cancellation, with its reason, should open.</summary>
        public event EventHandler? ReverseDialogRequested;

        public RelayCommand ConfirmReverseCommand { get; }

        public RelayCommand CancelReverseCommand { get; }

        private LedgerRow? _reversing;
        private bool _reverseOpen;
        private string _reverseReason = "";
        private string _reverseError = "";

        public bool IsReverseOpen
        {
            get => _reverseOpen;
            set => SetProperty(ref _reverseOpen, value);
        }

        /// <summary>"Annuler l'écriture TR-0416 ?"</summary>
        public string ReverseTitle => _reversing == null ? "" : L.Format("caisse.reverseTitle", _reversing.PublicCode);

        /// <summary>"Paiement de 5 000 DA pour MERABET Yacine, le 16/12/2026. Reçu REC-415."</summary>
        public string ReverseText
        {
            get
            {
                if (_reversing == null || _file == null)
                {
                    return "";
                }

                var text = L.Format("caisse.reverseText", L["ledger.kind." + _reversing.Kind], Money(_reversing.AmountMinor),
                    _file.FamilyName.ToUpperInvariant() + " " + _file.GivenName, FleetRules.ToDisplayDate(_reversing.OccurredOn));
                return _reversing.ReceiptNumber.Length > 0 ? text + " " + L.Format("caisse.reverseReceipt", _reversing.ReceiptNumber) : text;
            }
        }

        public string ReverseReason
        {
            get => _reverseReason;
            set => SetProperty(ref _reverseReason, value ?? "");
        }

        public string ReverseError
        {
            get => _reverseError;
            private set
            {
                if (SetProperty(ref _reverseError, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasReverseError));
                }
            }
        }

        public bool HasReverseError => _reverseError.Length > 0;

        public Localizer L { get; }

        public CandidateJourneyViewModel Journey { get; }

        public CandidateDossierViewModel Dossier { get; }

        /// <summary>The "Nouveau candidat" page, shown instead of a file.</summary>
        public CandidateNewViewModel NewCandidate { get; }

        /// <summary>The "Modifier le candidat" panel, over the file.</summary>
        public CandidateEditViewModel Edit { get; }

        /// <summary>The new-candidate page is shown.</summary>
        public bool IsCreating => _creating;

        /// <summary>A file (or nothing yet) is shown, not the new-candidate page.</summary>
        public bool ShowsFile => !_creating;


        public RelayCommand BackCommand { get; }

        public RelayCommand PayCommand { get; }

        public RelayCommand ChargeCommand { get; }

        public RelayCommand PrintCardCommand { get; }

        public RelayCommand PrintProgressCommand { get; }

        public RelayCommand StatementCommand { get; }

        public RelayCommand PlanLessonCommand { get; }

        public RelayCommand SavePayCommand { get; }

        public RelayCommand CancelPayCommand { get; }

        public string EnrolmentId => _enrolmentId;

        public bool HasFile => _file != null;

        public bool HasEnrolment => _enrolmentId.Length > 0;

        /// <summary>The Dossier tab shows, and alone for a new candidate or a file without enrolment.</summary>
        public bool IsDossier => _file != null && (_tab == FileTab || _enrolmentId.Length == 0);

        public bool IsOverview => HasEnrolment && _tab == Overview;

        public bool IsExams => HasEnrolment && _tab == ExamsTab;

        public bool IsPayments => HasEnrolment && _tab == PaymentsTab;

        public bool IsLessons => HasEnrolment && _tab == LessonsTab;

        // Header

        public string Caption { get; private set; } = "";

        public string Name { get; private set; } = "";

        /// <summary>The name in capitals, as on the header band and the breadcrumb.</summary>
        public string HeaderName => Upper(Name);

        /// <summary>"CANDIDATS", the breadcrumb back to the board.</summary>
        public string BackLabel => Upper(L["board.title"]);

        public string PayLabel => Upper(L["file.pay"]);

        public string ArabicName { get; private set; } = "";

        public string Details { get; private set; } = "";

        public string CategoryCode { get; private set; } = "";

        public string EnrolmentLine { get; private set; } = "";

        public string DelegationLine { get; private set; } = "";

        public ImageSource? Photo
        {
            get => _photo;
            private set
            {
                if (SetProperty(ref _photo, value))
                {
                    OnPropertyChanged(nameof(HasPhoto));
                    OnPropertyChanged(nameof(HasNoPhoto));
                }
            }
        }

        public bool HasPhoto => _photo != null;

        public bool HasNoPhoto => _photo == null;

        public ObservableCollection<OptionViewModel> EnrolmentChoices { get; } = new ObservableCollection<OptionViewModel>();

        public bool HasManyEnrolments => EnrolmentChoices.Count > 1;

        public string SelectedEnrolmentId
        {
            get => _enrolmentId;
            set
            {
                var id = value ?? "";
                if (_file == null || id == _enrolmentId || _file.Enrolments.All(enrolment => enrolment.Id != id))
                {
                    return;
                }

                _enrolmentId = id;
                LoadEnrolment();
                Rebuild();
            }
        }

        public ObservableCollection<FileTabViewModel> Tabs { get; } = new ObservableCollection<FileTabViewModel>();

        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value))
                {
                    OnPropertyChanged(nameof(HasError));
                }
            }
        }

        public bool HasError => _error.Length > 0;

        // Exams tab

        public ObservableCollection<PhaseCardViewModel> PhaseCards { get; } = new ObservableCollection<PhaseCardViewModel>();

        public ObservableCollection<ExamHistoryRowViewModel> ExamHistory { get; } = new ObservableCollection<ExamHistoryRowViewModel>();

        public bool HasExamHistory => ExamHistory.Count > 0;

        public bool HasNoExamHistory => ExamHistory.Count == 0;

        // Payments tab

        public string ChargedText { get; private set; } = "";

        public string DiscountText { get; private set; } = "";

        public string PaidText { get; private set; } = "";

        public string BalanceText { get; private set; } = "";

        public bool HasBalanceDue => _balanceMinor > 0;

        public ObservableCollection<LedgerEntryViewModel> Entries { get; } = new ObservableCollection<LedgerEntryViewModel>();

        public bool HasEntries => Entries.Count > 0;

        public bool HasNoEntries => Entries.Count == 0;

        // Lessons tab

        public ObservableCollection<FileLessonViewModel> Lessons { get; } = new ObservableCollection<FileLessonViewModel>();

        public bool HasLessons => Lessons.Count > 0;

        public bool HasNoLessons => Lessons.Count == 0;

        // Payment dialog

        public bool IsPayOpen
        {
            get => _isPayOpen;
            set => SetProperty(ref _isPayOpen, value);
        }

        public string PayTitle => L.Format("file.payTitle", Name);

        public ObservableCollection<OptionViewModel> PayKinds { get; } = new ObservableCollection<OptionViewModel>();

        public ObservableCollection<OptionViewModel> ChargeCodes { get; } = new ObservableCollection<OptionViewModel>();

        public ObservableCollection<OptionViewModel> Methods { get; } = new ObservableCollection<OptionViewModel>();

        public string PayKind
        {
            get => _payKind;
            set
            {
                // A ComboBox writes null while its list is rebuilt: that is not a choice, so it is ignored.
                if (value != null && SetProperty(ref _payKind, value))
                {
                    OnPropertyChanged(nameof(ShowsMethod));
                    OnPropertyChanged(nameof(ShowsChargeCode));
                }
            }
        }

        public bool ShowsMethod => _payKind == LedgerKinds.Payment || _payKind == LedgerKinds.Refund;

        public bool ShowsChargeCode => _payKind == LedgerKinds.Charge;

        public string PayChargeCode
        {
            get => _payChargeCode;
            set
            {
                if (value != null)
                {
                    SetProperty(ref _payChargeCode, value);
                }
            }
        }

        public string PayMethodId
        {
            get => _payMethodId;
            set => SetProperty(ref _payMethodId, value ?? "");
        }

        public string PayAmount
        {
            get => _payAmount;
            set => SetProperty(ref _payAmount, value ?? "");
        }

        /// <summary>dd/MM/yyyy, bound to the DateField.</summary>
        public string PayDate
        {
            get => _payDate;
            set => SetProperty(ref _payDate, value ?? "");
        }

        public string PayReference
        {
            get => _payReference;
            set => SetProperty(ref _payReference, value ?? "");
        }

        public string PayNotes
        {
            get => _payNotes;
            set => SetProperty(ref _payNotes, value ?? "");
        }

        public string PayError
        {
            get => _payError;
            private set
            {
                if (SetProperty(ref _payError, value))
                {
                    OnPropertyChanged(nameof(HasPayError));
                }
            }
        }

        public bool HasPayError => _payError.Length > 0;

        /// <summary>Shows a file. Keeps the enrolment and tab already open when they still apply.</summary>
        public void Load(CandidateFile file, string? tab = null)
        {
            var sameCandidate = _file != null && _file.Id == file.Id;
            _file = file;
            _creating = false;
            if (!sameCandidate)
            {
                Edit.Close();
            }

            if (!sameCandidate || file.Enrolments.All(enrolment => enrolment.Id != _enrolmentId))
            {
                // The newest enrolment: the store lists them oldest first.
                _enrolmentId = file.Enrolments.Count == 0 ? "" : file.Enrolments[file.Enrolments.Count - 1].Id;
                _tab = Overview;
            }

            if (_preferredEnrolmentId.Length > 0 && file.Enrolments.Any(enrolment => enrolment.Id == _preferredEnrolmentId))
            {
                _enrolmentId = _preferredEnrolmentId;
            }

            _preferredEnrolmentId = "";
            if (tab != null && TabKeys.Contains(tab))
            {
                _tab = tab;
            }

            if (!ShownTabs().Contains(_tab))
            {
                _tab = Overview;
            }

            Error = "";
            Photo = LoadPhoto(file.PhotoRelativePath);
            LoadEnrolment();
            Rebuild();
        }

        /// <summary>No file open: the new-candidate form, alone.</summary>
        public void StartNew()
        {
            _file = null;
            _enrolmentId = "";
            _tab = Overview;
            _attempts = Array.Empty<ExamRecord>();
            _entries = Array.Empty<LedgerRow>();
            _lessonRows = Array.Empty<LessonRecord>();
            Photo = null;
            _creating = true;
            Edit.Close();
            Journey.Clear();
            NewCandidate.Start();
            Rebuild();
        }

        public void Relabel()
        {
            Rebuild();
            Dossier.Relabel();
            NewCandidate.Relabel();
            Edit.Relabel();
        }

        private void LoadEnrolment()
        {
            if (_file == null || _enrolmentId.Length == 0)
            {
                _attempts = Array.Empty<ExamRecord>();
                _entries = Array.Empty<LedgerRow>();
                _lessonRows = Array.Empty<LessonRecord>();
                _balanceMinor = 0;
                _statement = new LedgerStatement();
                _price = new EnrolmentPrice();
                Journey.Clear();
                if (_file != null)
                {
                    Dossier.Load(_file, "");
                }

                return;
            }

            _attempts = _exams.Attempts(_enrolmentId);
            _entries = _ledger.Entries(_enrolmentId);
            _statement = _ledger.Statement(_enrolmentId);
            _price = _ledger.PriceOf(_enrolmentId);
            _balanceMinor = _statement.BalanceMinor;
            _lessonRows = _lessons.LessonsFor(_enrolmentId);
            Journey.Load(_file, _enrolmentId);
            Dossier.Load(_file, _enrolmentId);
        }

        private void Rebuild()
        {
            var enrolment = _file?.Enrolments.FirstOrDefault(item => item.Id == _enrolmentId);
            BuildHeader(enrolment);
            BuildTabs(enrolment);
            BuildExams(enrolment);
            BuildPayments();
            BuildLessons();
            foreach (var name in new[]
            {
                nameof(HasFile), nameof(IsCreating), nameof(ShowsFile), nameof(HasEnrolment), nameof(IsDossier), nameof(IsOverview), nameof(IsExams), nameof(IsPayments),
                nameof(IsLessons), nameof(Caption), nameof(Name), nameof(HeaderName), nameof(BackLabel), nameof(PayLabel), nameof(ArabicName), nameof(Details), nameof(CategoryCode), nameof(EnrolmentLine),
                nameof(DelegationLine), nameof(HasManyEnrolments), nameof(SelectedEnrolmentId), nameof(HasExamHistory), nameof(HasNoExamHistory), nameof(ChargedText),
                nameof(DiscountText), nameof(PaidText), nameof(BalanceText), nameof(HasBalanceDue), nameof(HasEntries), nameof(HasNoEntries), nameof(HasLessons), nameof(HasNoLessons), nameof(PayTitle)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private void BuildHeader(EnrolmentRecord? enrolment)
        {
            EnrolmentChoices.Clear();
            if (_file == null)
            {
                Caption = Name = ArabicName = Details = CategoryCode = EnrolmentLine = DelegationLine = "";
                return;
            }

            Name = _file.FamilyName + " " + _file.GivenName;
            ArabicName = (_file.ArabicFamilyName + " " + _file.ArabicGivenName).Trim();
            var details = new List<string>();
            var born = Display(_file.BirthDate);
            if (born.Length > 0)
            {
                details.Add(_file.BirthPlace.Length > 0 ? L.Format("file.bornAt", born, _file.BirthPlace) : L.Format("file.born", born));
            }

            if (_file.Sex == Sexes.Male || _file.Sex == Sexes.Female)
            {
                details.Add(L["candidate.sex." + _file.Sex]);
            }

            if (_file.Phone.Length > 0)
            {
                details.Add(_file.Phone);
            }

            Details = string.Join(" · ", details);
            foreach (var item in _file.Enrolments.AsEnumerable().Reverse())
            {
                EnrolmentChoices.Add(new OptionViewModel(item.Id, L.Format("file.enrolmentChoice", item.PublicCode, item.CategoryCode)));
            }

            if (enrolment == null)
            {
                Caption = Upper(L.Format("file.captionNoEnrolment", _file.PublicCode));
                CategoryCode = "";
                EnrolmentLine = L["file.noEnrolment"];
                DelegationLine = "";
                return;
            }

            var number = enrolment.DelegationFileNumber.Length > 0 ? enrolment.DelegationFileNumber : enrolment.PublicCode;
            var phase = Phases.Known(enrolment.Phase) ? enrolment.Phase : Phases.Code;
            Caption = Upper(L.Format("file.caption", number, enrolment.CategoryCode, L["phase." + phase]));
            CategoryCode = enrolment.CategoryCode;
            EnrolmentLine = L.Format("file.enrolment", enrolment.PublicCode, enrolment.CategoryCode, Display(enrolment.RegisteredOn));
            DelegationLine = enrolment.DelegationFileNumber.Length > 0 || enrolment.DelegationFiledOn.Length > 0
                ? L.Format("file.delegation", Dash(Display(enrolment.DelegationFiledOn)), Dash(enrolment.DelegationFileNumber))
                : L["file.delegationNone"];
        }

        private void BuildTabs(EnrolmentRecord? enrolment)
        {
            Tabs.Clear();
            if (enrolment == null)
            {
                return;
            }

            var mandatory = enrolment.Documents.Where(document => document.Mandatory).ToList();
            var validated = mandatory.Count(document => document.Status == DocumentStatuses.Validated);
            var sat = _attempts.Count(exam => exam.Result == ExamResults.Passed || exam.Result == ExamResults.Failed || exam.Result == ExamResults.Absent);
            var counts = new Dictionary<string, string>
            {
                { Overview, "" },
                { FileTab, validated + "/" + mandatory.Count },
                { ExamsTab, sat > 0 ? sat.ToString(CultureInfo.InvariantCulture) : "" },
                { PaymentsTab, "" },
                { LessonsTab, _lessonRows.Count > 0 ? _lessonRows.Count.ToString(CultureInfo.InvariantCulture) : "" }
            };
            foreach (var key in ShownTabs())
            {
                var tab = key;
                Tabs.Add(new FileTabViewModel(Upper(L["file.tab." + key]), counts[key], key == _tab, new RelayCommand(() => SelectTab(tab))));
            }
        }

        /// <summary>Payments is for the roles that see the cash (finance.read).</summary>
        private static string[] ShownTabs()
        {
            return TabKeys.Where(key => key != PaymentsTab || Gate.Allows(Permissions.FinanceRead)).ToArray();
        }

        private void SelectTab(string tab)
        {
            if (_tab == tab)
            {
                return;
            }

            _tab = tab;
            foreach (var item in Tabs)
            {
                item.IsSelected = false;
            }

            var index = Array.IndexOf(ShownTabs(), tab);
            if (index >= 0 && index < Tabs.Count)
            {
                Tabs[index].IsSelected = true;
            }

            foreach (var name in new[] { nameof(IsDossier), nameof(IsOverview), nameof(IsExams), nameof(IsPayments), nameof(IsLessons) })
            {
                OnPropertyChanged(name);
            }
        }

        private void BuildExams(EnrolmentRecord? enrolment)
        {
            PhaseCards.Clear();
            ExamHistory.Clear();
            if (enrolment == null)
            {
                return;
            }

            var journey = CandidateJourneyRules.Build(enrolment, _attempts);
            for (var index = 0; index < ExamTypes.All.Count; index++)
            {
                var type = ExamTypes.All[index];
                var step = journey.Steps[index + 1];
                var tries = _attempts.Where(exam => exam.ExamType == type
                    && (exam.Result == ExamResults.Passed || exam.Result == ExamResults.Failed || exam.Result == ExamResults.Absent)).ToList();
                var status = step.State == StepStates.Done
                    ? (step.Date.Length > 0 ? L.Format("journey.passedOn", Display(step.Date)) : L["journey.passed"])
                    : step.State == StepStates.Current
                        ? L["file.phaseCurrent"]
                        : L.Format("file.phaseAfter", L["exam.type." + ExamTypes.All[index - 1]]);
                var detail = tries.Count == 0
                    ? L["file.noAttempt"]
                    : L.Format("file.attempts", tries.Count, tries.Count(exam => exam.Result != ExamResults.Passed));
                PhaseCards.Add(new PhaseCardViewModel(
                    (index + 1).ToString(CultureInfo.InvariantCulture), L["exam.type." + type], L["board.hint." + type], status, detail, step.State));
            }

            foreach (var exam in journey.History)
            {
                ExamHistory.Add(new ExamHistoryRowViewModel(
                    Display(exam.ExamOn),
                    L["exam.type." + exam.ExamType],
                    exam.CentreName.Length > 0 ? exam.CentreName : "—",
                    exam.Result,
                    L["exam.result." + exam.Result]));
            }
        }

        private void BuildPayments()
        {
            Entries.Clear();
            // The programme's price is owed from the enrolment; charges for its parts are not added on top.
            ChargedText = Money(_statement.ProgrammeMinor + _statement.ExtraMinor);
            DiscountText = Money(_statement.DiscountMinor);
            PaidText = Money(_statement.PaidMinor);
            BalanceText = _balanceMinor > 0 ? Money(_balanceMinor) : _balanceMinor < 0 ? L.Format("file.credit", Money(-_balanceMinor)) : L["board.paid"];
            RaisePrice();
            foreach (var row in _entries.OrderByDescending(row => row.OccurredOn).ThenByDescending(row => row.PublicCode))
            {
                var id = row.Id;
                var increase = row.Effect == "increase_balance";
                var references = new List<string> { row.PublicCode };
                if (row.ExternalReference.Length > 0)
                {
                    references.Add(row.ExternalReference);
                }

                if (row.Notes.Length > 0)
                {
                    references.Add(row.Notes);
                }

                var receipt = row.Kind == LedgerKinds.Payment || row.Kind == LedgerKinds.Refund;
                var method = L.Language == "ar" ? row.MethodLabelAr : row.MethodLabelFr;
                Entries.Add(new LedgerEntryViewModel
                {
                    Date = Display(row.OccurredOn),
                    Label = row.Kind == LedgerKinds.Charge ? L["ledger.charge." + row.ChargeCode] : L["ledger.kind." + row.Kind],
                    Reference = string.Join(" · ", references),
                    Method = method.Length > 0 ? method : "—",
                    AmountText = (increase ? "+ " : "− ") + Money(row.AmountMinor),
                    IsDecrease = !increase,
                    IsReversed = row.Reversed,
                    CanReceipt = receipt,
                    CanReverse = !row.Reversed && row.Kind != LedgerKinds.Reversal,
                    ReceiptCommand = Gate.Command(Permissions.FinanceRead, () => ReceiptRequested?.Invoke(this, id)),
                    ReverseCommand = Gate.Command(Permissions.FinanceReverse, () => Reverse(id))
                });
            }

            PayKinds.Clear();
            foreach (var kind in new[] { LedgerKinds.Payment, LedgerKinds.Charge, LedgerKinds.Discount, LedgerKinds.Refund })
            {
                PayKinds.Add(new OptionViewModel(kind, L["ledger.kind." + kind]));
            }

            ChargeCodes.Clear();
            foreach (var code in AutoEcole.Application.ChargeCodes.Offered)
            {
                ChargeCodes.Add(new OptionViewModel(code, L["ledger.charge." + code]));
            }
        }

        private void BuildLessons()
        {
            Lessons.Clear();
            foreach (var lesson in _lessonRows.OrderByDescending(item => item.StartsAt, StringComparer.Ordinal))
            {
                var instructor = lesson.InstructorGivenName.Length > 0
                    ? lesson.InstructorGivenName.Substring(0, 1) + ". " + lesson.InstructorFamilyName
                    : lesson.InstructorFamilyName;
                Lessons.Add(new FileLessonViewModel
                {
                    Date = lesson.StartsAt.Length >= 10 ? LessonRules.DisplayDate(lesson.StartsAt) : "",
                    Time = LessonRules.Clock(lesson.StartsAt) + " – " + LessonRules.Clock(lesson.EndsAt),
                    Type = L["lesson.type." + lesson.LessonType],
                    Instructor = instructor,
                    Vehicle = lesson.RegistrationNumber.Length > 0 ? lesson.RegistrationNumber : "—",
                    StatusKey = lesson.Status,
                    Status = L["lesson.status." + lesson.Status]
                });
            }
        }

        private void OpenPay(string kind)
        {
            if (_enrolmentId.Length == 0)
            {
                return;
            }

            Methods.Clear();
            foreach (var method in _ledger.Methods())
            {
                Methods.Add(new OptionViewModel(method.Id, L.Language == "ar" ? method.LabelAr : method.LabelFr));
            }

            _payChargeCode = "extra_lesson";
            OnPropertyChanged(nameof(PayChargeCode));
            PayMethodId = Methods.Count > 0 ? Methods[0].Id : "";
            PayAmount = kind == LedgerKinds.Payment && _balanceMinor > 0 ? LedgerRules.FormatDinars(_balanceMinor) : "";
            _payKind = "";
            PayKind = kind;
            PayDate = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            PayReference = "";
            PayNotes = "";
            PayError = "";
            OnPropertyChanged(nameof(PayTitle));
            IsPayOpen = true;
            PayDialogRequested?.Invoke(this, EventArgs.Empty);
        }

        private void SavePay()
        {
            var user = _currentUser();
            if (user == null || _enrolmentId.Length == 0)
            {
                return;
            }

            var amount = LedgerRules.ParseDinars(PayAmount);
            if (amount == null)
            {
                PayError = L["ledger.amountInvalid"];
                return;
            }

            var saved = _ledger.Post(new LedgerDraft
            {
                EnrolmentId = _enrolmentId,
                Kind = PayKind,
                ChargeCode = ShowsChargeCode ? PayChargeCode : "",
                AmountMinor = amount.Value,
                OccurredOn = PayDate.Trim(),
                PaymentMethodId = ShowsMethod ? PayMethodId : "",
                ExternalReference = PayReference.Trim(),
                Notes = PayNotes.Trim()
            }, user.Value, Now());
            if (saved.Errors.Count > 0)
            {
                PayError = string.Join(" ", saved.Errors.Select(key => L[key]));
                return;
            }

            IsPayOpen = false;
            Done(L.Format("file.posted", L["ledger.kind." + PayKind], Money(amount.Value)));
        }

        /// <summary>Opens the confirmation, as in the Caisse: what is cancelled, that nothing is erased, and why.</summary>
        private void Reverse(string transactionId)
        {
            _reversing = _entries.FirstOrDefault(row => row.Id == transactionId);
            if (_reversing == null || _currentUser() == null)
            {
                return;
            }

            ReverseReason = "";
            ReverseError = "";
            OnPropertyChanged(nameof(ReverseTitle));
            OnPropertyChanged(nameof(ReverseText));
            IsReverseOpen = true;
            ReverseDialogRequested?.Invoke(this, EventArgs.Empty);
        }

        private void ConfirmReverse()
        {
            var user = _currentUser();
            if (user == null || _reversing == null)
            {
                return;
            }

            var code = _reversing.PublicCode;
            var saved = _ledger.Reverse(_reversing.Id, DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), _reverseReason.Trim(), user.Value, Now());
            if (saved.Errors.Count > 0)
            {
                ReverseError = string.Join(" ", saved.Errors.Distinct().Select(key => L[key]));
                return;
            }

            IsReverseOpen = false;
            _reversing = null;
            Done(L.Format("caisse.reversed", code));
        }

        private void Done(string message)
        {
            Error = "";
            Notify?.Invoke(this, message);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Raise(EventHandler<string>? handler)
        {
            if (_enrolmentId.Length > 0)
            {
                handler?.Invoke(this, _enrolmentId);
            }
        }

        private ImageSource? LoadPhoto(string relativePath)
        {
            return string.IsNullOrWhiteSpace(relativePath) ? null : PhotoLoader.Load(_fullPath(relativePath));
        }

        private string Upper(string text)
        {
            return L.Language == "ar" ? text : text.ToUpper(CultureInfo.GetCultureInfo("fr-FR"));
        }

        private string Money(long minor)
        {
            return LedgerRules.FormatDinars(minor) + " " + L["ledger.currency"];
        }

        private static string Dash(string value)
        {
            return value.Length > 0 ? value : "—";
        }

        private static string Now()
        {
            return DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string Display(string iso)
        {
            return CandidatesBoardViewModel.Display(iso.Length > 10 ? iso.Substring(0, 10) : iso);
        }
    }

    /// <summary>Loads a photo into memory, so the file stays free to be replaced; null when missing or unreadable.</summary>
    public static class PhotoLoader
    {
        public static ImageSource? Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                image.DecodePixelWidth = 160;
                image.UriSource = new Uri(path, UriKind.Absolute);
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch (Exception exception) when (exception is IOException || exception is NotSupportedException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                return null;
            }
        }
    }

    public sealed class OptionViewModel
    {
        public OptionViewModel(string id, string label)
        {
            Id = id;
            Label = label;
        }

        public string Id { get; }

        public string Label { get; }
    }

    public sealed class FileTabViewModel : ObservableObject
    {
        private bool _isSelected;

        public FileTabViewModel(string label, string count, bool isSelected, RelayCommand command)
        {
            Label = label;
            Count = count;
            _isSelected = isSelected;
            Command = command;
        }

        public string Label { get; }

        public string Count { get; }

        public bool HasCount => Count.Length > 0;

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        public RelayCommand Command { get; }
    }

    public sealed class PhaseCardViewModel
    {
        public PhaseCardViewModel(string number, string label, string hint, string status, string detail, string state)
        {
            Number = number;
            Label = label;
            Hint = hint;
            Status = status;
            Detail = detail;
            State = state;
        }

        public string Number { get; }

        public string Label { get; }

        public string Hint { get; }

        public string Status { get; }

        public string Detail { get; }

        /// <summary>done, current or upcoming.</summary>
        public string State { get; }
    }

    public sealed class LedgerEntryViewModel
    {
        private static readonly RelayCommand Nothing = new RelayCommand(() => { });

        public string Date { get; set; } = "";

        public string Label { get; set; } = "";

        public string Reference { get; set; } = "";

        public string Method { get; set; } = "";

        public string AmountText { get; set; } = "";

        /// <summary>Payments and discounts lower what is owed: shown in green.</summary>
        public bool IsDecrease { get; set; }

        public bool IsReversed { get; set; }

        public bool CanReceipt { get; set; }

        public bool CanReverse { get; set; }

        public RelayCommand ReceiptCommand { get; set; } = Nothing;

        public RelayCommand ReverseCommand { get; set; } = Nothing;
    }

    public sealed class FileLessonViewModel
    {
        public string Date { get; set; } = "";

        public string Time { get; set; } = "";

        public string Type { get; set; } = "";

        public string Instructor { get; set; } = "";

        public string Vehicle { get; set; } = "";

        /// <summary>scheduled, completed, cancelled, candidate_absent, instructor_absent: drives the plate colour.</summary>
        public string StatusKey { get; set; } = "";

        public string Status { get; set; } = "";
    }
}
