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
    /// Candidates by phase (code, manoeuvres, circulation), with the two actions schools use every day:
    /// put candidates on the next exam session's list, and move them on once they pass.
    /// </summary>
    public sealed class CandidatesBoardViewModel : ObservableObject
    {
        private readonly ICandidateBoardStore _board;
        private readonly ExamSessionEditor _sessions;
        private readonly ExamEditor _exams;
        private readonly Func<Guid?> _currentUser;
        private readonly DispatcherTimer _toastTimer;
        private IReadOnlyList<CandidateBoardRow> _all = new CandidateBoardRow[0];
        private ExamSessionSummary? _nextSession;
        private List<string> _waitingForSession = new List<string>();
        private string _phase = Phases.Code;
        private string _filter = BoardFilters.All;
        private string _search = "";
        private string _toast = "";
        private string _error = "";
        private bool _isSessionFormOpen;
        private string _sessionCentre = "";
        private string _sessionExamDate = "";
        private string _sessionDepositDate = "";
        private string _sessionError = "";
        private int _selectionCount;

        public CandidatesBoardViewModel(Localizer localizer, ICandidateBoardStore board, ExamSessionEditor sessions, ExamEditor exams, Func<Guid?> currentUser)
        {
            L = localizer;
            _board = board;
            _sessions = sessions;
            _exams = exams;
            _currentUser = currentUser;
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _toastTimer.Tick += (sender, args) =>
            {
                _toastTimer.Stop();
                Toast = "";
            };
            EnrolSelectedCommand = new RelayCommand(() => Enrol(SelectedRows()));
            AdvanceSelectedCommand = new RelayCommand(() => Advance(SelectedRows()));
            ClearSelectionCommand = new RelayCommand(ClearSelection);
            OpenSessionFormCommand = new RelayCommand(() => OpenSessionForm(new List<string>()));
            SaveSessionCommand = new RelayCommand(SaveSession);
            CancelSessionCommand = new RelayCommand(() => IsSessionFormOpen = false);
            NewCandidateCommand = new RelayCommand(() => NewCandidateRequested?.Invoke(this, EventArgs.Empty));
        }

        public event EventHandler<string>? OpenCandidateRequested;

        public event EventHandler? NewCandidateRequested;

        public Localizer L { get; }

        public ObservableCollection<PhaseTabViewModel> Tabs { get; } = new ObservableCollection<PhaseTabViewModel>();

        public ObservableCollection<FilterViewModel> Filters { get; } = new ObservableCollection<FilterViewModel>();

        public ObservableCollection<BoardRowViewModel> Rows { get; } = new ObservableCollection<BoardRowViewModel>();

        public RelayCommand EnrolSelectedCommand { get; }

        public RelayCommand AdvanceSelectedCommand { get; }

        public RelayCommand ClearSelectionCommand { get; }

        public RelayCommand OpenSessionFormCommand { get; }

        public RelayCommand SaveSessionCommand { get; }

        public RelayCommand CancelSessionCommand { get; }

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

        public string Subtitle => L.Format("board.subtitle", _all.Count);

        public bool HasNextSession => _nextSession != null;

        public string NextSessionText => _nextSession == null
            ? L["board.session.none"]
            : L.Format("board.session.next", Display(_nextSession.ExamOn), _nextSession.CentreName, _nextSession.CandidateCount);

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

        public string AdvanceSelectedText => _phase == Phases.Circulation ? L["board.licensedAction"] : L.Format("board.bulk.advance", L["exam.type." + Phases.After(_phase)]);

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

        public bool IsSessionFormOpen
        {
            get => _isSessionFormOpen;
            set => SetProperty(ref _isSessionFormOpen, value);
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

        public string SessionError
        {
            get => _sessionError;
            private set
            {
                if (SetProperty(ref _sessionError, value))
                {
                    OnPropertyChanged(nameof(HasSessionError));
                }
            }
        }

        public bool HasSessionError => _sessionError.Length > 0;

        public void Refresh()
        {
            _all = _board.Rows();
            var today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            _nextSession = _sessions.Sessions(today).FirstOrDefault(session => session.Status != SessionStatuses.Completed);
            Rebuild();
        }

        /// <summary>Re-reads every text after a language switch.</summary>
        public void Relabel()
        {
            Rebuild();
        }

        private void Rebuild()
        {
            Tabs.Clear();
            foreach (var phase in new[] { Phases.Code, Phases.Manoeuvres, Phases.Circulation })
            {
                var inPhase = _all.Where(row => row.Phase == phase).ToList();
                Tabs.Add(new PhaseTabViewModel(
                    phase,
                    (Array.IndexOf(new[] { Phases.Code, Phases.Manoeuvres, Phases.Circulation }, phase) + 1).ToString(CultureInfo.InvariantCulture),
                    L["exam.type." + phase],
                    L["board.hint." + phase],
                    inPhase.Count,
                    L.Format("board.tab.detail", inPhase.Count(CandidateBoardRules.IsReady), inPhase.Count(row => row.IsRegistered)),
                    phase == _phase,
                    new RelayCommand(() => SelectPhase(phase))));
            }

            Filters.Clear();
            foreach (var filter in BoardFilters.Ordered)
            {
                var count = _all.Count(row => row.Phase == _phase && CandidateBoardRules.Matches(row, filter));
                Filters.Add(new FilterViewModel(filter, L["board.filter." + filter] + " · " + count, filter == _filter, new RelayCommand(() => SelectFilter(filter))));
            }

            foreach (var old in Rows)
            {
                old.PropertyChanged -= RowChanged;
            }

            Rows.Clear();
            foreach (var row in CandidateBoardRules.Visible(_all, _phase, _filter, _search))
            {
                var item = new BoardRowViewModel(row, L,
                    new RelayCommand(() => Enrol(new[] { row })),
                    new RelayCommand(() => Advance(new[] { row })),
                    new RelayCommand(() => OpenCandidateRequested?.Invoke(this, row.CandidateId)));
                item.PropertyChanged += RowChanged;
                Rows.Add(item);
            }

            SelectionCount = 0;
            OnPropertyChanged(nameof(Subtitle));
            OnPropertyChanged(nameof(HasNextSession));
            OnPropertyChanged(nameof(NextSessionText));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(AdvanceSelectedText));
        }

        private void RowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(BoardRowViewModel.IsSelected))
            {
                SelectionCount = Rows.Count(row => row.IsSelected);
            }
        }

        /// <summary>Opens the board on a phase tab and filter (from the home screen); the shell refreshes it next.</summary>
        public void Select(string phase, string filter)
        {
            _phase = phase == Phases.Manoeuvres || phase == Phases.Circulation ? phase : Phases.Code;
            _filter = BoardFilters.Ordered.Contains(filter) ? filter : BoardFilters.All;
            _search = "";
            OnPropertyChanged(nameof(Search));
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

        private void Enrol(IReadOnlyList<CandidateBoardRow> targets)
        {
            var user = _currentUser();
            if (user == null || targets.Count == 0)
            {
                return;
            }

            if (_nextSession == null)
            {
                OpenSessionForm(targets.Select(row => row.EnrolmentId).ToList());
                return;
            }

            var session = _nextSession;
            var problems = new List<string>();
            var done = 0;
            foreach (var row in targets.Where(row => !row.IsRegistered))
            {
                var saved = _sessions.Enrol(session.Id, row.EnrolmentId, user.Value, Today(), Now());
                if (saved.Errors.Count > 0)
                {
                    problems.Add(Name(row) + " : " + string.Join(" ", saved.Errors.Select(key => L[key])));
                }
                else
                {
                    done++;
                }
            }

            Error = string.Join(Environment.NewLine, problems);
            if (done > 0)
            {
                ShowToast(L.Format("board.toast.enrolled", done, Display(session.ExamOn)));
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

            var problems = new List<string>();
            foreach (var row in targets)
            {
                var errors = row.IsRegistered
                    ? _sessions.RecordResult(row.PendingExaminationId, ExamResults.Passed, Now()).Errors
                    : _exams.SetPhase(row.EnrolmentId, Phases.After(row.Phase), user.Value, Now()).ToList();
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

        private void OpenSessionForm(List<string> waiting)
        {
            _waitingForSession = waiting;
            SessionError = "";
            SessionExamDate = "";
            SessionDepositDate = "";
            IsSessionFormOpen = true;
        }

        private void SaveSession()
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            var saved = _sessions.Save("", new ExamSessionDraft
            {
                CategoryId = CategoryForNewSessions(),
                CentreName = SessionCentre,
                ExamDate = SessionExamDate,
                DepositDate = SessionDepositDate
            }, user.Value, Now());
            if (saved.Errors.Count > 0)
            {
                SessionError = string.Join(" ", saved.Errors.Select(key => L[key]));
                return;
            }

            IsSessionFormOpen = false;
            Refresh();
            var waiting = _all.Where(row => _waitingForSession.Contains(row.EnrolmentId)).ToList();
            _waitingForSession = new List<string>();
            if (waiting.Count > 0)
            {
                Enrol(waiting);
            }
            else
            {
                ShowToast(L["board.toast.sessionCreated"]);
            }
        }

        /// <summary>The licence category new sessions are created for; set by the shell (category B today).</summary>
        public Func<string> CategoryForNewSessions { get; set; } = () => "";

        private void ShowToast(string text)
        {
            Toast = text;
            _toastTimer.Stop();
            _toastTimer.Start();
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

    public sealed class PhaseTabViewModel
    {
        public PhaseTabViewModel(string key, string step, string label, string hint, int count, string detail, bool isSelected, RelayCommand command)
        {
            Key = key;
            Step = step;
            Label = label;
            Hint = hint;
            Count = count;
            Detail = detail;
            IsSelected = isSelected;
            Command = command;
        }

        public string Key { get; }

        public string Step { get; }

        public string Label { get; }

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

        public BoardRowViewModel(CandidateBoardRow row, Localizer l, RelayCommand enrol, RelayCommand advance, RelayCommand open)
        {
            Row = row;
            EnrolCommand = enrol;
            AdvanceCommand = advance;
            OpenCommand = open;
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
            RegisteredOn = CandidatesBoardViewModel.Display(row.RegisteredOn);
            LastExamKind = row.LastExamResult.Length == 0 ? "new" : row.LastExamResult == ExamResults.Passed ? "passed" : "failed";
            LastExamText = row.LastExamResult.Length == 0
                ? l["board.lastExam.new"]
                : l.Format("board.lastExam." + row.LastExamResult, l["exam.type." + row.LastExamType], CandidatesBoardViewModel.Display(row.LastExamOn));
            FileOk = row.HasCompleteFile;
            FileText = row.HasCompleteFile ? l["board.file.complete"] : l.Format("board.file.missing", row.MissingDocuments);
            HasBalance = row.BalanceMinor > 0;
            BalanceText = HasBalance ? l.Format("board.balance", LedgerRules.FormatDinars(row.BalanceMinor)) : l["board.paid"];
            IsRegistered = row.IsRegistered;
            RegisteredText = l.Format("board.registered", CandidatesBoardViewModel.Display(row.PendingExamOn));
            CanEnrol = CandidateBoardRules.IsReady(row);
            IsBlocked = !row.IsRegistered && !row.HasCompleteFile;
            BlockReason = l["board.blocked"];
            AdvanceText = row.Phase == Phases.Circulation ? l["board.licensedAction"] : l["board.advance"];
            AdvanceHint = row.IsRegistered ? l["board.advance.hintResult"] : l["board.advance.hintManual"];
        }

        public CandidateBoardRow Row { get; }

        public RelayCommand EnrolCommand { get; }

        public RelayCommand AdvanceCommand { get; }

        public RelayCommand OpenCommand { get; }

        public string Name { get; }

        public string ArabicName { get; }

        public string Initials { get; }

        public string Subline { get; }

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

        public string AdvanceText { get; }

        public string AdvanceHint { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }
}
