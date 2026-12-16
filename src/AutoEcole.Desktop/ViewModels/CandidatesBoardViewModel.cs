using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Threading;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// Candidates by phase (code, manoeuvres, circulation) and the former ones (licensed, archived), with the two actions
    /// schools use every day: put candidates on an exam session's list (after a short confirmation that shows the list
    /// and what could stop them), and move them on once they pass. A search looks in every phase.
    /// </summary>
    public sealed class CandidatesBoardViewModel : ObservableObject
    {
        public const string FormerTab = "former";

        private static readonly string[] PhaseOrder = { Phases.Code, Phases.Manoeuvres, Phases.Circulation };

        private readonly ICandidateBoardStore _board;
        private readonly ExamSessionEditor _sessions;
        private readonly ExamEditor _exams;
        private readonly CandidateEditor _candidates;
        private readonly Func<Guid?> _currentUser;
        private readonly DispatcherTimer _toastTimer;
        private IReadOnlyList<CandidateBoardRow> _all = new CandidateBoardRow[0];
        private IReadOnlyList<CandidateBoardRow> _former = new CandidateBoardRow[0];
        private IReadOnlyList<ExamSessionSummary> _open = new ExamSessionSummary[0];
        private ExamEnrolmentSettings _settings = new ExamEnrolmentSettings();
        private string _phase = Phases.Code;
        private string _filter = BoardFilters.All;
        private string _search = "";
        private string _toast = "";
        private string _error = "";
        private int _selectionCount;

        // Enrolment dialog
        private bool _isDialogOpen;
        private List<CandidateBoardRow> _dialogRows = new List<CandidateBoardRow>();
        private string _dialogCategoryId = "";
        private string _selectedSessionId = "";
        private string _sessionCentre = "";
        private string _sessionExamDate = "";
        private string _sessionDepositDate = "";
        private string _dialogError = "";

        public CandidatesBoardViewModel(Localizer localizer, ICandidateBoardStore board, ExamSessionEditor sessions, ExamEditor exams,
            CandidateEditor candidates, Func<Guid?> currentUser)
        {
            L = localizer;
            _board = board;
            _sessions = sessions;
            _exams = exams;
            _candidates = candidates;
            _currentUser = currentUser;
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _toastTimer.Tick += (sender, args) =>
            {
                _toastTimer.Stop();
                Toast = "";
            };
            EnrolSelectedCommand = Gate.Command(Permissions.ExamsManage, () => OpenDialog(SelectedRows()));
            AdvanceSelectedCommand = Gate.Command(Permissions.ExamsManage, () => Advance(SelectedRows()));
            ClearSelectionCommand = new RelayCommand(ClearSelection);
            NewSessionCommand = Gate.Command(Permissions.ExamsManage, () => OpenDialog(new CandidateBoardRow[0]));
            OpenNextSessionCommand = Gate.Command(Permissions.ExamsManage, () =>
            {
                if (NextSession != null)
                {
                    OpenSessionRequested?.Invoke(this, NextSession.Id);
                }
            });
            ConfirmDialogCommand = Gate.Command(Permissions.ExamsManage, ConfirmDialog);
            CancelDialogCommand = new RelayCommand(() => IsDialogOpen = false);
            NewCandidateCommand = Gate.Command(Permissions.CandidatesWrite, () => NewCandidateRequested?.Invoke(this, EventArgs.Empty));
        }

        /// <summary>Open a candidate's file, on a tab when one is named.</summary>
        public event EventHandler<OpenFileRequest>? OpenCandidateRequested;

        public event EventHandler? NewCandidateRequested;

        /// <summary>Show a session on the exam sessions screen; carries its id.</summary>
        public event EventHandler<string>? OpenSessionRequested;

        public Localizer L { get; }

        /// <summary>The licence category new sessions are created for when no candidate says otherwise; set by the shell.</summary>
        public Func<string> CategoryForNewSessions { get; set; } = () => "";

        public ObservableCollection<PhaseTabViewModel> Tabs { get; } = new ObservableCollection<PhaseTabViewModel>();

        public ObservableCollection<FilterViewModel> Filters { get; } = new ObservableCollection<FilterViewModel>();

        public ObservableCollection<BoardRowViewModel> Rows { get; } = new ObservableCollection<BoardRowViewModel>();

        public RelayCommand EnrolSelectedCommand { get; }

        public RelayCommand AdvanceSelectedCommand { get; }

        public RelayCommand ClearSelectionCommand { get; }

        public RelayCommand NewSessionCommand { get; }

        public RelayCommand OpenNextSessionCommand { get; }

        public RelayCommand ConfirmDialogCommand { get; }

        public RelayCommand CancelDialogCommand { get; }

        public RelayCommand NewCandidateCommand { get; }

        public string Search
        {
            get => _search;
            set
            {
                if (SetProperty(ref _search, value ?? ""))
                {
                    Rebuild();
                }
            }
        }

        public bool IsSearching => _search.Trim().Length > 0;

        public bool IsFormerTab => _phase == FormerTab;

        public bool HasFilters => !IsFormerTab;

        public string Subtitle => L.Format("board.subtitle", _all.Count, _former.Count(row => row.IsLicensed), _former.Count(row => row.IsArchived));

        // Next session strip

        private ExamSessionSummary? NextSession => _open.FirstOrDefault();

        public bool HasNextSession => NextSession != null;

        public string NextSessionText
        {
            get
            {
                var next = NextSession;
                if (next == null)
                {
                    return L["board.session.none"];
                }

                var deposit = next.DepositOn.Length > 0 ? L.Format("board.session.deposited", Display(next.DepositOn)) : L["board.session.notDeposited"];
                var category = _open.Select(session => session.CategoryCode).Distinct().Count() > 1 ? " (" + next.CategoryCode + ")" : "";
                return L.Format("board.session.next", LongDay(next.ExamOn) + category, next.CentreName, deposit, next.CandidateCount);
            }
        }

        public string NextSessionDetail
        {
            get
            {
                var next = NextSession;
                if (next == null)
                {
                    return "";
                }

                var placement = ExamSessionRules.Placement(next);
                var more = _open.Count - 1;
                return L.Format("board.session.places", placement.ListNumber, placement.Count, placement.Max)
                    + (more > 0 ? " · " + L.Format("board.session.more", more) : "");
            }
        }

        public string AdvanceNote => L["board.advanceNote"];

        public bool IsEmpty => Rows.Count == 0;

        public int SelectionCount
        {
            get => _selectionCount;
            private set
            {
                if (SetProperty(ref _selectionCount, value))
                {
                    OnPropertyChanged(nameof(HasSelection));
                    OnPropertyChanged(nameof(SelectionText));
                }
            }
        }

        public bool HasSelection => SelectionCount > 0;

        public string SelectionText => L.Format("board.selected", SelectionCount);

        public string AdvanceSelectedText => _phase == Phases.Circulation ? L["board.licensedAction"] : PhaseOrder.Contains(_phase) ? L.Format("board.bulk.advance", L["exam.type." + Phases.After(_phase)]) : "";

        public string Toast
        {
            get => _toast;
            private set
            {
                if (SetProperty(ref _toast, value))
                {
                    OnPropertyChanged(nameof(HasToast));
                }
            }
        }

        public bool HasToast => _toast.Length > 0;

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

        // Enrolment dialog

        public bool IsDialogOpen
        {
            get => _isDialogOpen;
            set => SetProperty(ref _isDialogOpen, value);
        }

        public string DialogTitle { get; private set; } = "";

        public ObservableCollection<EnrolCandidateViewModel> DialogCandidates { get; } = new ObservableCollection<EnrolCandidateViewModel>();

        public bool HasDialogCandidates => DialogCandidates.Count > 0;

        public ObservableCollection<string> DialogSkipped { get; } = new ObservableCollection<string>();

        public bool HasDialogSkipped => DialogSkipped.Count > 0;

        public ObservableCollection<OptionViewModel> SessionChoices { get; } = new ObservableCollection<OptionViewModel>();

        public bool HasSessionChoices => SessionChoices.Count > 0;

        /// <summary>No open session for the category: the dialog creates one.</summary>
        public bool NeedsNewSession => SessionChoices.Count == 0;

        public string NoSessionText { get; private set; } = "";

        public string SelectedSessionId
        {
            get => _selectedSessionId;
            set
            {
                if (SetProperty(ref _selectedSessionId, value ?? ""))
                {
                    OnPropertyChanged(nameof(PlacementText));
                }
            }
        }

        public string PlacementText
        {
            get
            {
                var session = _open.FirstOrDefault(item => item.Id == _selectedSessionId);
                if (session == null || DialogCandidates.Count == 0)
                {
                    return "";
                }

                var placement = ExamSessionRules.Placement(session);
                return DialogCandidates.Count == 1
                    ? L.Format("board.dialog.placementOne", placement.ListNumber, placement.Count + 1, placement.Max)
                    : L.Format("board.dialog.placementMany", DialogCandidates.Count, placement.ListNumber, placement.Count, placement.Max);
            }
        }

        public string SessionCentre
        {
            get => _sessionCentre;
            set => SetProperty(ref _sessionCentre, value ?? "");
        }

        public string SessionExamDate
        {
            get => _sessionExamDate;
            set => SetProperty(ref _sessionExamDate, value ?? "");
        }

        public string SessionDepositDate
        {
            get => _sessionDepositDate;
            set => SetProperty(ref _sessionDepositDate, value ?? "");
        }

        public string DialogError
        {
            get => _dialogError;
            private set
            {
                if (SetProperty(ref _dialogError, value))
                {
                    OnPropertyChanged(nameof(HasDialogError));
                }
            }
        }

        public bool HasDialogError => _dialogError.Length > 0;

        /// <summary>Something to do: candidates to put on a list, or a session to create.</summary>
        public bool CanConfirm => DialogCandidates.Count > 0 || _dialogRows.Count == 0;

        public string ConfirmText => DialogCandidates.Count > 0 ? L["board.dialog.confirm"] : L["board.session.create"];

        public void Refresh()
        {
            _all = _board.Rows();
            _former = _board.Former();
            _settings = _sessions.Settings();
            var today = Today();
            _open = _sessions.Sessions(today).Where(session => ExamSessionRules.IsOpen(session, today)).OrderBy(session => session.ExamOn, StringComparer.Ordinal).ToList();
            Rebuild();
        }

        /// <summary>Re-reads every text after a language switch.</summary>
        public void Relabel()
        {
            Rebuild();
        }

        /// <summary>Opens the board on a phase tab and filter (from the home screen); the shell refreshes it next.</summary>
        /// <summary>Keeps the phase shown and filters on the candidates ready for an exam (from a session's "Ajouter des candidats").</summary>
        public void ShowReady()
        {
            Select(_phase == FormerTab ? Phases.Code : _phase, BoardFilters.Ready);
        }

        /// <summary>Model 01 is written in Arabic: a candidate without an Arabic name prints with an empty name there.</summary>
        public static bool ArabicNameMissing(string family, string given)
        {
            return string.IsNullOrWhiteSpace(family) || string.IsNullOrWhiteSpace(given);
        }

        public void Select(string phase, string filter)
        {
            _phase = PhaseOrder.Contains(phase) || phase == FormerTab ? phase : Phases.Code;
            _filter = BoardFilters.Ordered.Contains(filter) ? filter : BoardFilters.All;
            _search = "";
            OnPropertyChanged(nameof(Search));
        }

        private void Rebuild()
        {
            var requirePaid = _settings.RequirePaid;
            Tabs.Clear();
            for (var index = 0; index < PhaseOrder.Length; index++)
            {
                var phase = PhaseOrder[index];
                var inPhase = _all.Where(row => row.Phase == phase).ToList();
                Tabs.Add(new PhaseTabViewModel(
                    phase,
                    (index + 1).ToString(CultureInfo.InvariantCulture),
                    L["exam.type." + phase],
                    L["board.arabic." + phase],
                    L["board.hint." + phase],
                    inPhase.Count,
                    L.Format("board.tab.detail", inPhase.Count(row => CandidateBoardRules.IsReady(row, requirePaid)), inPhase.Count(row => row.IsRegistered)),
                    phase == _phase,
                    new RelayCommand(() => SelectPhase(phase))));
            }

            Tabs.Add(new PhaseTabViewModel(
                FormerTab,
                "✓",
                L["board.former"],
                L["board.arabic.former"],
                L["board.hint.former"],
                _former.Count,
                L.Format("board.tab.formerDetail", _former.Count(row => row.IsLicensed), _former.Count(row => row.IsArchived)),
                _phase == FormerTab,
                new RelayCommand(() => SelectPhase(FormerTab))));

            Filters.Clear();
            if (!IsFormerTab)
            {
                foreach (var filter in BoardFilters.Ordered)
                {
                    var count = _all.Count(row => row.Phase == _phase && CandidateBoardRules.Matches(row, filter, requirePaid));
                    Filters.Add(new FilterViewModel(filter, L["board.filter." + filter] + " · " + count, filter == _filter, new RelayCommand(() => SelectFilter(filter))));
                }
            }

            foreach (var old in Rows)
            {
                old.PropertyChanged -= RowChanged;
            }

            Rows.Clear();
            var today = Today();
            IEnumerable<CandidateBoardRow> shown;
            if (IsFormerTab)
            {
                shown = _former.Where(row => CandidateBoardRules.MatchesSearch(row, _search));
            }
            else
            {
                shown = CandidateBoardRules.Visible(_all, _phase, _filter, _search, requirePaid);
                if (IsSearching)
                {
                    shown = shown.Concat(_former.Where(row => CandidateBoardRules.MatchesSearch(row, _search)));
                }
            }

            foreach (var row in shown)
            {
                var item = new BoardRowViewModel(row, L, requirePaid, today, IsSearching || IsFormerTab,
                    enrol: Gate.Command(Permissions.ExamsManage, () => OpenDialog(new[] { row })),
                    advance: Gate.Command(Permissions.ExamsManage, () => Advance(new[] { row })),
                    open: new RelayCommand(() => OpenCandidateRequested?.Invoke(this, new OpenFileRequest(row.CandidateId, CandidateFileViewModel.Overview))),
                    block: new RelayCommand(() => OpenCandidateRequested?.Invoke(this, new OpenFileRequest(row.CandidateId,
                        row.HasCompleteFile ? CandidateFileViewModel.PaymentsTab : CandidateFileViewModel.FileTab))),
                    withdraw: Gate.Command(Permissions.ExamsManage, () => Withdraw(row)),
                    restore: Gate.Command(Permissions.CandidatesWrite, () => Restore(row)));
                item.PropertyChanged += RowChanged;
                Rows.Add(item);
            }

            SelectionCount = 0;
            foreach (var name in new[]
            {
                nameof(Subtitle), nameof(HasNextSession), nameof(NextSessionText), nameof(NextSessionDetail), nameof(IsEmpty),
                nameof(AdvanceSelectedText), nameof(IsFormerTab), nameof(HasFilters), nameof(IsSearching), nameof(AdvanceNote)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private void RowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(BoardRowViewModel.IsSelected))
            {
                SelectionCount = Rows.Count(row => row.IsSelected);
            }
        }

        private void SelectPhase(string phase)
        {
            _phase = phase;
            _filter = BoardFilters.All;
            Rebuild();
        }

        private void SelectFilter(string filter)
        {
            _filter = filter;
            Rebuild();
        }

        private IReadOnlyList<CandidateBoardRow> SelectedRows()
        {
            return Rows.Where(row => row.IsSelected).Select(row => row.Row).ToList();
        }

        private void ClearSelection()
        {
            foreach (var row in Rows)
            {
                row.IsSelected = false;
            }
        }

        /// <summary>
        /// The enrolment dialog: who goes on the list and who is left out (and why), the sessions open for their category,
        /// the list they land on. With no open session it creates one; with no candidate it only creates a session.
        /// </summary>
        private void OpenDialog(IReadOnlyList<CandidateBoardRow> targets)
        {
            var requirePaid = _settings.RequirePaid;
            _dialogRows = targets.ToList();
            DialogCandidates.Clear();
            DialogSkipped.Clear();
            var ready = targets.Where(row => CandidateBoardRules.IsReady(row, requirePaid)).ToList();
            var categoryId = ready.Count > 0 ? ready[0].CategoryId : targets.Count > 0 ? targets[0].CategoryId : CategoryForNewSessions();
            var categoryCode = ready.Count > 0 ? ready[0].CategoryCode : targets.Count > 0 ? targets[0].CategoryCode : _open.Select(session => session.CategoryCode).FirstOrDefault() ?? "";
            foreach (var row in targets)
            {
                var reason = row.IsRegistered ? L.Format("board.skip.registered", Display(row.PendingExamOn))
                    : !row.HasCompleteFile ? L["board.skip.file"]
                    : CandidateBoardRules.PaymentBlocks(row, requirePaid) ? L.Format(row.Phase == Phases.Circulation ? "board.skip.balanceLicence" : "board.skip.balance", Money(row.BalanceMinor))
                    : row.CategoryId != categoryId ? L.Format("board.skip.category", row.CategoryCode)
                    : "";
                if (reason.Length > 0)
                {
                    DialogSkipped.Add(Name(row) + " : " + reason);
                    continue;
                }

                var phase = row.Phase;
                DialogCandidates.Add(new EnrolCandidateViewModel(
                    Name(row),
                    (row.DelegationFileNumber.Length > 0 ? L.Format("board.fileNumber", row.DelegationFileNumber) : row.PublicCode) + " · " + L.Format("board.dialog.category", row.CategoryCode),
                    L["exam.type." + phase],
                    L["board.arabic." + phase],
                    row.LastExamOn.Length == 0 ? L["board.dialog.firstAttempt"] : L.Format("board.dialog.lastExam", Display(row.LastExamOn)),
                    row.BalanceMinor > 0 ? L.Format("board.dialog.owes", Money(row.BalanceMinor)) : L["board.dialog.paid"],
                    row.BalanceMinor > 0,
                    ArabicNameMissing(row.ArabicFamilyName, row.ArabicGivenName) ? L["exam.arabicMissing"] : ""));
            }

            _dialogCategoryId = categoryId;
            SessionChoices.Clear();
            foreach (var session in ExamSessionRules.OpenFor(_open, categoryCode, Today()))
            {
                var placement = ExamSessionRules.Placement(session);
                SessionChoices.Add(new OptionViewModel(session.Id,
                    L.Format("board.dialog.sessionChoice", LongDay(session.ExamOn), session.CentreName, placement.ListNumber, placement.Count, placement.Max)));
            }

            DialogTitle = targets.Count == 0 ? L["board.session.title"]
                : DialogCandidates.Count <= 1 ? L["board.dialog.title"] : L.Format("board.dialog.titleMany", DialogCandidates.Count);
            NoSessionText = L.Format("board.dialog.noSession", categoryCode);
            SessionCentre = _settings.DefaultCentre.Length > 0 ? _settings.DefaultCentre : _open.Select(session => session.CentreName).FirstOrDefault() ?? "";
            SessionExamDate = "";
            SessionDepositDate = "";
            DialogError = DialogCandidates.Count == 0 && targets.Count > 0 ? L["board.dialog.nobody"] : "";
            _selectedSessionId = SessionChoices.Count > 0 ? SessionChoices[0].Id : "";
            foreach (var name in new[]
            {
                nameof(DialogTitle), nameof(HasDialogCandidates), nameof(HasDialogSkipped), nameof(HasSessionChoices), nameof(NeedsNewSession),
                nameof(NoSessionText), nameof(SelectedSessionId), nameof(PlacementText), nameof(CanConfirm), nameof(ConfirmText)
            })
            {
                OnPropertyChanged(name);
            }

            IsDialogOpen = true;
        }

        private void ConfirmDialog()
        {
            var user = _currentUser();
            if (user == null || !CanConfirm)
            {
                return;
            }

            var sessionId = _selectedSessionId;
            var examOn = _open.FirstOrDefault(session => session.Id == sessionId)?.ExamOn ?? "";
            if (NeedsNewSession)
            {
                var saved = _sessions.Save("", new ExamSessionDraft
                {
                    CategoryId = _dialogCategoryId,
                    CentreName = SessionCentre,
                    ExamDate = SessionExamDate,
                    DepositDate = SessionDepositDate
                }, user.Value, Now());
                if (saved.Errors.Count > 0)
                {
                    DialogError = string.Join(" ", saved.Errors.Select(key => L[key]));
                    return;
                }

                sessionId = saved.Id;
                examOn = CandidateRules.ToIsoDate(SessionExamDate);
                if (DialogCandidates.Count == 0)
                {
                    IsDialogOpen = false;
                    ShowToast(L["board.toast.sessionCreated"]);
                    Refresh();
                    return;
                }
            }

            var requirePaid = _settings.RequirePaid;
            var problems = new List<string>();
            var done = 0;
            foreach (var row in _dialogRows.Where(row => CandidateBoardRules.IsReady(row, requirePaid) && row.CategoryId == _dialogCategoryId))
            {
                var saved = _sessions.Enrol(sessionId, row.EnrolmentId, user.Value, Today(), Now());
                if (saved.Errors.Count > 0)
                {
                    problems.Add(Name(row) + " : " + string.Join(" ", saved.Errors.Select(key => L[key])));
                }
                else
                {
                    done++;
                }
            }

            IsDialogOpen = false;
            Error = string.Join(Environment.NewLine, problems);
            if (done > 0)
            {
                ShowToast(L.Format("board.toast.enrolled", done, Display(examOn)));
            }

            Refresh();
        }

        private void Advance(IReadOnlyList<CandidateBoardRow> targets)
        {
            var user = _currentUser();
            if (user == null || targets.Count == 0)
            {
                return;
            }

            var today = Today();
            var problems = new List<string>();
            foreach (var row in targets)
            {
                IReadOnlyList<string> errors;
                if (row.IsRegistered)
                {
                    // The result of the session's exam; it can only be recorded from the exam day.
                    errors = string.CompareOrdinal(row.PendingExamOn, today) > 0
                        ? new[] { "exam.resultTooEarly" }
                        : _sessions.RecordResult(row.PendingExaminationId, ExamResults.Passed, Now()).Errors;
                }
                else
                {
                    errors = _exams.SetPhase(row.EnrolmentId, Phases.After(row.Phase), user.Value, Now());
                }

                if (errors.Count > 0)
                {
                    problems.Add(Name(row) + " : " + string.Join(" ", errors.Select(key => L[key])));
                }
            }

            Error = string.Join(Environment.NewLine, problems);
            if (problems.Count < targets.Count)
            {
                var next = Phases.After(targets[0].Phase);
                ShowToast(targets.Count == 1
                    ? (next == Phases.Licensed ? L.Format("board.toast.licensed", Name(targets[0])) : L.Format("board.toast.advanced", Name(targets[0]), L["exam.type." + next]))
                    : L.Format("board.toast.advancedMany", targets.Count - problems.Count));
            }

            Refresh();
        }

        private void Withdraw(CandidateBoardRow row)
        {
            var saved = _sessions.Withdraw(row.PendingExaminationId, Now());
            Error = saved.Errors.Count > 0 ? Name(row) + " : " + string.Join(" ", saved.Errors.Select(key => L[key])) : "";
            if (saved.Errors.Count == 0)
            {
                ShowToast(L.Format("sessions.toast.withdrawn", Name(row)));
            }

            Refresh();
        }

        private void Restore(CandidateBoardRow row)
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            _candidates.Restore(row.CandidateId, user.Value, Now());
            ShowToast(L.Format("board.toast.restored", Name(row)));
            Refresh();
        }

        private void ShowToast(string text)
        {
            Toast = text;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private string Money(long minor)
        {
            return LedgerRules.FormatDinars(minor) + " " + L["ledger.currency"];
        }

        /// <summary>"mercredi 16/12" in the interface language.</summary>
        private string LongDay(string iso)
        {
            if (!DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                return iso;
            }

            CultureInfo culture;
            try
            {
                culture = CultureInfo.GetCultureInfo(L.Language == "ar" ? "ar-DZ" : "fr-FR");
            }
            catch (CultureNotFoundException)
            {
                culture = CultureInfo.InvariantCulture;
            }

            return day.ToString("dddd", culture) + " " + day.ToString("dd/MM", CultureInfo.InvariantCulture);
        }

        private static string Name(CandidateBoardRow row)
        {
            return row.FamilyName + " " + row.GivenName;
        }

        private static string Today()
        {
            return DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static string Now()
        {
            return DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        internal static string Display(string iso)
        {
            return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : iso;
        }
    }

    /// <summary>One candidate in the enrolment dialog.</summary>
    public sealed class EnrolCandidateViewModel
    {
        public EnrolCandidateViewModel(string name, string detail, string exam, string examArabic, string lastExam, string balance, bool owes, string warning = "")
        {
            Warning = warning;
            Name = name;
            Detail = detail;
            Exam = exam;
            ExamArabic = examArabic;
            LastExam = lastExam;
            Balance = balance;
            Owes = owes;
        }

        public string Name { get; }

        public string Detail { get; }

        public string Exam { get; }

        public string ExamArabic { get; }

        public string LastExam { get; }

        public string Balance { get; }

        /// <summary>Still owes money (allowed for this exam): shown in amber as a reminder.</summary>
        public bool Owes { get; }

        /// <summary>Something to fix before the list is printed (the name in Arabic); enrolling is still allowed.</summary>
        public string Warning { get; }

        public bool HasWarning => Warning.Length > 0;
    }

    public sealed class PhaseTabViewModel
    {
        public PhaseTabViewModel(string key, string step, string label, string arabicLabel, string hint, int count, string detail, bool isSelected, RelayCommand command)
        {
            Key = key;
            Step = step;
            Label = label;
            ArabicLabel = arabicLabel;
            Hint = hint;
            Count = count;
            Detail = detail;
            IsSelected = isSelected;
            Command = command;
        }

        public string Key { get; }

        public string Step { get; }

        public string Label { get; }

        /// <summary>The phase's Arabic name, under the label (as on the official forms).</summary>
        public string ArabicLabel { get; }

        public string Hint { get; }

        public int Count { get; }

        public string Detail { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class FilterViewModel
    {
        public FilterViewModel(string key, string label, bool isSelected, RelayCommand command)
        {
            Key = key;
            Label = label;
            IsSelected = isSelected;
            Command = command;
        }

        public string Key { get; }

        public string Label { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class BoardRowViewModel : ObservableObject
    {
        private bool _isSelected;

        public BoardRowViewModel(CandidateBoardRow row, Localizer l, bool requirePaid, string today, bool showPhase,
            RelayCommand enrol, RelayCommand advance, RelayCommand open, RelayCommand block, RelayCommand withdraw, RelayCommand restore)
        {
            Row = row;
            EnrolCommand = enrol;
            AdvanceCommand = advance;
            OpenCommand = open;
            BlockCommand = block;
            WithdrawCommand = withdraw;
            RestoreCommand = restore;
            Name = row.FamilyName + " " + row.GivenName;
            ArabicName = (row.ArabicFamilyName + " " + row.ArabicGivenName).Trim();
            Initials = (row.FamilyName.Length > 0 ? row.FamilyName.Substring(0, 1) : "") + (row.GivenName.Length > 0 ? row.GivenName.Substring(0, 1) : "");
            var parts = new List<string>();
            parts.Add(row.DelegationFileNumber.Length > 0 ? l.Format("board.fileNumber", row.DelegationFileNumber) : row.PublicCode);
            if (row.Sex.Length > 0)
            {
                parts.Add(l["board.sex." + row.Sex]);
            }

            Subline = string.Join(" · ", parts);
            IsFormer = row.IsLicensed || row.IsArchived;
            ShowPhase = showPhase;
            PhaseText = row.IsArchived ? l["board.archived"] : row.IsLicensed ? l["phase.licensed"] : l["exam.type." + row.Phase];
            RegisteredOn = CandidatesBoardViewModel.Display(row.RegisteredOn);
            LastExamKind = row.LastExamResult.Length == 0 ? "new" : row.LastExamResult == ExamResults.Passed ? "passed" : "failed";
            LastExamText = row.LastExamResult.Length == 0
                ? l["board.lastExam.new"]
                : l.Format("board.lastExam." + row.LastExamResult, l["exam.type." + row.LastExamType], CandidatesBoardViewModel.Display(row.LastExamOn));
            FileOk = row.HasCompleteFile;
            FileText = row.HasCompleteFile ? l["board.file.complete"] : l.Format("board.file.missing", row.MissingDocuments);
            HasBalance = row.BalanceMinor > 0;
            BalanceText = HasBalance ? l.Format("board.balance", LedgerRules.FormatDinars(row.BalanceMinor)) : l["board.paid"];
            IsRegistered = row.IsRegistered && !IsFormer;
            RegisteredText = l.Format("board.registered", CandidatesBoardViewModel.Display(row.PendingExamOn));
            var examDayCame = string.CompareOrdinal(row.PendingExamOn, today) <= 0;
            CanEnrol = !IsFormer && CandidateBoardRules.IsReady(row, requirePaid);
            var paymentBlocks = CandidateBoardRules.PaymentBlocks(row, requirePaid);
            IsBlocked = !IsFormer && !row.IsRegistered && (!row.HasCompleteFile || paymentBlocks);
            BlockReason = !row.HasCompleteFile ? l["board.blocked"] : row.Phase == Phases.Circulation ? l["board.blockedLicence"] : l["board.blockedBalance"];
            CanWithdraw = IsRegistered && !examDayCame;
            CanAdvance = !IsFormer && (!row.IsRegistered || examDayCame);
            AdvanceText = row.Phase == Phases.Circulation ? l["board.licensedAction"] : l["board.advance"];
            AdvanceHint = row.IsRegistered ? l["board.advance.hintResult"] : l["board.advance.hintManual"];
            FormerText = row.IsArchived ? l["board.archived"]
                : row.LicensedOn.Length > 0 ? l.Format("board.licensedOn", CandidatesBoardViewModel.Display(row.LicensedOn)) : l["phase.licensed"];
            CanRestore = row.IsArchived;
            CanSelect = !IsFormer;
        }

        public CandidateBoardRow Row { get; }

        public RelayCommand EnrolCommand { get; }

        public RelayCommand AdvanceCommand { get; }

        public RelayCommand OpenCommand { get; }

        /// <summary>Opens the file where the block is solved: Dossier for documents, Paiements for the balance.</summary>
        public RelayCommand BlockCommand { get; }

        public RelayCommand WithdrawCommand { get; }

        public RelayCommand RestoreCommand { get; }

        public string Name { get; }

        public string ArabicName { get; }

        public string Initials { get; }

        public string Subline { get; }

        /// <summary>Shown beside the name when the row may come from another tab (a search, the former list).</summary>
        public bool ShowPhase { get; }

        public string PhaseText { get; }

        public string RegisteredOn { get; }

        /// <summary>new, passed or failed: drives the plate colour.</summary>
        public string LastExamKind { get; }

        public string LastExamText { get; }

        public bool FileOk { get; }

        public string FileText { get; }

        public bool HasBalance { get; }

        public string BalanceText { get; }

        public bool IsRegistered { get; }

        public string RegisteredText { get; }

        public bool CanEnrol { get; }

        public bool IsBlocked { get; }

        public string BlockReason { get; }

        /// <summary>Registered, exam still to come: the candidate can be taken off the list.</summary>
        public bool CanWithdraw { get; }

        /// <summary>"Admis →": a manual phase change, or the session result once the exam day has come.</summary>
        public bool CanAdvance { get; }

        public string AdvanceText { get; }

        public string AdvanceHint { get; }

        public bool IsFormer { get; }

        public string FormerText { get; }

        public bool CanRestore { get; }

        public bool CanSelect { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }
}
