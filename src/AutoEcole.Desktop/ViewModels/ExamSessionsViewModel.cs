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
    /// Exam sessions: the lists the school deposits (official Model 01), then the results of the day.
    /// Recording a pass moves the candidate to the next phase.
    /// </summary>
    public sealed class ExamSessionsViewModel : ObservableObject
    {
        private readonly ExamSessionEditor _sessions;
        private readonly Func<Guid?> _currentUser;
        private readonly DispatcherTimer _toastTimer;
        private IReadOnlyList<ExamSessionSummary> _summaries = Array.Empty<ExamSessionSummary>();
        private ExamSessionRecord? _record;
        private string _selectedId = "";
        private bool _isNew;
        private bool _resultsMode;
        private string _centre = "";
        private string _examDate = "";
        private string _depositDate = "";
        private string _inspector = "";
        private string _toast = "";
        private string _error = "";

        public ExamSessionsViewModel(Localizer localizer, ExamSessionEditor sessions, Func<Guid?> currentUser)
        {
            L = localizer;
            _sessions = sessions;
            _currentUser = currentUser;
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _toastTimer.Tick += (sender, args) =>
            {
                _toastTimer.Stop();
                Toast = "";
            };
            NewSessionCommand = new RelayCommand(StartNew);
            SaveCommand = new RelayCommand(Save);
            ShowListCommand = new RelayCommand(() => ResultsMode = false);
            ShowResultsCommand = new RelayCommand(() => ResultsMode = true);
            SingleExamsCommand = new RelayCommand(() => SingleExamsRequested?.Invoke(this, EventArgs.Empty));
            SaveSettingsCommand = new RelayCommand(SaveSettings);
            PrintListCommand = new RelayCommand(() =>
            {
                if (IsExisting)
                {
                    PrintListRequested?.Invoke(this, _selectedId);
                }
            });
        }

        /// <summary>Asks the shell for the older one-exam-at-a-time screen (exams outside a session).</summary>
        public event EventHandler? SingleExamsRequested;

        /// <summary>Asks the shell to print the session's official list (Model 01); carries the session id.</summary>
        public event EventHandler<string>? PrintListRequested;

        public Localizer L { get; }

        /// <summary>The licence category new sessions are created for; set by the shell.</summary>
        public Func<string> CategoryForNewSessions { get; set; } = () => "";

        public ObservableCollection<SessionItemViewModel> Sessions { get; } = new ObservableCollection<SessionItemViewModel>();

        public ObservableCollection<SessionListViewModel> Lists { get; } = new ObservableCollection<SessionListViewModel>();

        public ObservableCollection<TallyRowViewModel> Tally { get; } = new ObservableCollection<TallyRowViewModel>();

        public RelayCommand NewSessionCommand { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand ShowListCommand { get; }

        public RelayCommand ShowResultsCommand { get; }

        public RelayCommand SingleExamsCommand { get; }

        public RelayCommand SaveSettingsCommand { get; }

        /// <summary>Rows per list (Model 01), as typed.</summary>
        public string MaxPerListText { get; set; } = "";

        /// <summary>Every exam needs the account settled first; the circulation exam always does.</summary>
        public bool RequirePaid { get; set; }

        public string SettingsError { get; private set; } = "";

        public bool HasSettingsError => SettingsError.Length > 0;

        /// <summary>The session's day has come: results can be recorded.</summary>
        public bool ResultsAllowed => _record != null && string.CompareOrdinal(_record.ExamOn, DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) <= 0;

        public string ResultsHint => _record != null && !ResultsAllowed
            ? L.Format("sessions.resultsFrom", Display(_record.ExamOn))
            : L["sessions.resultsHint"];

        public RelayCommand PrintListCommand { get; }

        public bool HasSessions => Sessions.Count > 0;

        public bool HasDetail => _record != null || _isNew;

        public bool HasNoDetail => !HasDetail;

        public bool IsExisting => _record != null && !_isNew;

        public string Heading => _isNew || _record == null ? L["sessions.newHeading"] : L.Format("sessions.heading", Display(_record.ExamOn));

        public string StatusText => _record == null || _isNew ? "" : L["sessions.status." + _record.Status];

        public bool HasNoCandidates => IsExisting && Lists.Count == 0;

        public bool ResultsMode
        {
            get => _resultsMode;
            set
            {
                if (SetProperty(ref _resultsMode, value))
                {
                    OnPropertyChanged(nameof(ListMode));
                    foreach (var list in Lists)
                    {
                        foreach (var entry in list.Entries)
                        {
                            entry.ResultsMode = value;
                        }
                    }
                }
            }
        }

        public bool ListMode => !_resultsMode;

        public string Centre
        {
            get => _centre;
            set => SetProperty(ref _centre, value ?? "");
        }

        public string ExamDate
        {
            get => _examDate;
            set => SetProperty(ref _examDate, value ?? "");
        }

        public string DepositDate
        {
            get => _depositDate;
            set => SetProperty(ref _depositDate, value ?? "");
        }

        public string Inspector
        {
            get => _inspector;
            set => SetProperty(ref _inspector, value ?? "");
        }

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

        /// <summary>Reloads the session list (upcoming ones and those of the last two months).</summary>
        public void Refresh()
        {
            var settings = _sessions.Settings();
            MaxPerListText = settings.MaxPerList.ToString(CultureInfo.InvariantCulture);
            RequirePaid = settings.RequirePaid;
            OnPropertyChanged(nameof(MaxPerListText));
            OnPropertyChanged(nameof(RequirePaid));
            var from = DateTime.Today.AddDays(-60).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            _summaries = _sessions.Sessions(from);
            if (_selectedId.Length == 0 && !_isNew)
            {
                var today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var next = _summaries.FirstOrDefault(session => string.CompareOrdinal(session.ExamOn, today) >= 0) ?? _summaries.LastOrDefault();
                _selectedId = next == null ? "" : next.Id;
            }

            _record = _isNew || _selectedId.Length == 0 ? null : _sessions.Load(_selectedId);
            if (_record != null)
            {
                Centre = _record.CentreName;
                ExamDate = Display(_record.ExamOn);
                DepositDate = Display(_record.DepositOn);
                Inspector = _record.InspectorName;
            }

            Rebuild();
        }

        /// <summary>Rebuilds the labels after a language switch, from what is already loaded (no database access).</summary>
        /// <summary>Opens the screen on a session (from the board's "Voir la session"); the shell refreshes it next.</summary>
        public void Show(string sessionId)
        {
            _selectedId = sessionId ?? "";
            _isNew = false;
            Error = "";
        }

        public void Relabel()
        {
            Rebuild();
        }

        private void Rebuild()
        {
            Sessions.Clear();
            foreach (var summary in _summaries.OrderByDescending(session => session.ExamOn))
            {
                var id = summary.Id;
                Sessions.Add(new SessionItemViewModel(
                    L.Format("sessions.item", Display(summary.ExamOn), summary.CentreName),
                    L.Format("sessions.itemSub", summary.CandidateCount, L["sessions.status." + summary.Status]),
                    id == _selectedId && !_isNew,
                    new RelayCommand(() => Select(id))));
            }

            OnPropertyChanged(nameof(HasSessions));
            BuildDetail();
        }

        private void Select(string id)
        {
            _selectedId = id;
            _isNew = false;
            Error = "";
            Refresh();
        }

        private void StartNew()
        {
            Centre = LastCentre();
            _isNew = true;
            _record = null;
            ExamDate = "";
            DepositDate = "";
            Inspector = "";
            Error = "";
            Refresh();
        }

        private string LastCentre()
        {
            var last = _selectedId.Length > 0 ? _sessions.Load(_selectedId) : null;
            return last == null ? "" : last.CentreName;
        }

        private void BuildDetail()
        {
            Lists.Clear();
            Tally.Clear();
            if (_record != null)
            {
                foreach (var list in _record.Lists)
                {
                    var item = new SessionListViewModel(
                        L.Format("sessions.listTitle", list.ListNumber),
                        L.Format("sessions.listCount", list.Entries.Count, _record.MaxPerList));
                    var number = 1;
                    foreach (var entry in list.Entries)
                    {
                        item.Entries.Add(Entry(entry, number++));
                    }

                    Lists.Add(item);
                }

                foreach (var row in ExamSessionRules.Tally(_record))
                {
                    Tally.Add(new TallyRowViewModel(
                        row.ExamType == "total" ? L["sessions.tally.total"] : L["exam.type." + row.ExamType],
                        row.ExamType == "total",
                        row.ExaminedMen, row.ExaminedWomen, row.PassedMen, row.PassedWomen));
                }
            }

            OnPropertyChanged(nameof(HasDetail));
            OnPropertyChanged(nameof(HasNoDetail));
            OnPropertyChanged(nameof(IsExisting));
            OnPropertyChanged(nameof(Heading));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(HasNoCandidates));
            OnPropertyChanged(nameof(ResultsAllowed));
            OnPropertyChanged(nameof(ResultsHint));
        }

        private SessionEntryViewModel Entry(ExamSessionEntry entry, int number)
        {
            var name = entry.FamilyName + " " + entry.GivenName;
            var examinationId = entry.ExaminationId;
            return new SessionEntryViewModel
            {
                Number = number.ToString("00", CultureInfo.InvariantCulture),
                FileNumber = entry.DelegationFileNumber.Length > 0 ? entry.DelegationFileNumber : "—",
                Name = name,
                ArabicName = (entry.ArabicFamilyName + " " + entry.ArabicGivenName).Trim(),
                BirthDate = Display(entry.BirthDate),
                Sex = entry.Sex.Length > 0 ? L["board.sex." + entry.Sex] : "",
                Category = entry.CategoryCode,
                ExamKey = entry.ExamType,
                ExamText = L["exam.type." + entry.ExamType],
                LastExam = entry.LastExamOn.Length == 0 ? L["board.lastExam.new"] : Display(entry.LastExamOn),
                ResultKey = entry.Result,
                ResultText = L["exam.result." + entry.Result],
                IsPending = entry.Result == ExamResults.Pending,
                ResultsMode = _resultsMode,
                ResultsAllowed = ResultsAllowed,
                PassCommand = new RelayCommand(() => Record(examinationId, name, ExamResults.Passed)),
                FailCommand = new RelayCommand(() => Record(examinationId, name, ExamResults.Failed)),
                AbsentCommand = new RelayCommand(() => Record(examinationId, name, ExamResults.Absent)),
                WithdrawCommand = new RelayCommand(() => Withdraw(examinationId, name))
            };
        }

        private void Record(string examinationId, string name, string result)
        {
            var saved = _sessions.RecordResult(examinationId, result, Now());
            if (saved.Errors.Count > 0)
            {
                Error = string.Join(" ", saved.Errors.Select(key => L[key]));
                return;
            }

            Error = "";
            ShowToast(L.Format("sessions.toast.result", name, L["exam.result." + result]));
            Refresh();
        }

        private void Withdraw(string examinationId, string name)
        {
            var saved = _sessions.Withdraw(examinationId, Now());
            if (saved.Errors.Count > 0)
            {
                Error = string.Join(" ", saved.Errors.Select(key => L[key]));
                return;
            }

            ShowToast(L.Format("sessions.toast.withdrawn", name));
            Refresh();
        }

        private void SaveSettings()
        {
            var errors = _sessions.SaveSettings(MaxPerListText, RequirePaid);
            SettingsError = string.Join(" ", errors.Select(key => L[key]));
            OnPropertyChanged(nameof(SettingsError));
            OnPropertyChanged(nameof(HasSettingsError));
            if (errors.Count == 0)
            {
                ShowToast(L["shell.saved"]);
                Refresh();
            }
        }

        private void Save()
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            var saved = _sessions.Save(_isNew ? "" : _selectedId, new ExamSessionDraft
            {
                CategoryId = _record != null ? _record.CategoryId : CategoryForNewSessions(),
                CentreName = Centre,
                ExamDate = ExamDate,
                DepositDate = DepositDate,
                InspectorName = Inspector
            }, user.Value, Now());
            if (saved.Errors.Count > 0)
            {
                Error = string.Join(" ", saved.Errors.Select(key => L[key]));
                return;
            }

            Error = "";
            _isNew = false;
            _selectedId = saved.Id;
            ShowToast(L["sessions.toast.saved"]);
            Refresh();
        }

        private void ShowToast(string text)
        {
            Toast = text;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private static string Now()
        {
            return DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string Display(string iso)
        {
            return CandidatesBoardViewModel.Display(iso);
        }
    }

    public sealed class SessionItemViewModel
    {
        public SessionItemViewModel(string title, string detail, bool isSelected, RelayCommand command)
        {
            Title = title;
            Detail = detail;
            IsSelected = isSelected;
            Command = command;
        }

        public string Title { get; }

        public string Detail { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class SessionListViewModel
    {
        public SessionListViewModel(string title, string count)
        {
            Title = title;
            Count = count;
        }

        public string Title { get; }

        public string Count { get; }

        public ObservableCollection<SessionEntryViewModel> Entries { get; } = new ObservableCollection<SessionEntryViewModel>();
    }

    public sealed class SessionEntryViewModel : ObservableObject
    {
        private bool _resultsMode;

        public string Number { get; set; } = "";

        public string FileNumber { get; set; } = "";

        public string Name { get; set; } = "";

        public string ArabicName { get; set; } = "";

        public string BirthDate { get; set; } = "";

        public string Sex { get; set; } = "";

        public string Category { get; set; } = "";

        /// <summary>code, manoeuvres or circulation: drives the plate colour.</summary>
        public string ExamKey { get; set; } = "";

        public string ExamText { get; set; } = "";

        public string LastExam { get; set; } = "";

        /// <summary>pending, passed, failed or absent: drives the plate colour.</summary>
        public string ResultKey { get; set; } = "";

        public string ResultText { get; set; } = "";

        public bool IsPending { get; set; }

        public bool ResultsMode
        {
            get => _resultsMode;
            set
            {
                if (SetProperty(ref _resultsMode, value))
                {
                    OnPropertyChanged(nameof(ShowPlate));
                    OnPropertyChanged(nameof(ShowResultButtons));
                    OnPropertyChanged(nameof(CanWithdraw));
                }
            }
        }

        /// <summary>
        /// Result buttons only on pending rows: a pass has already moved the candidate on,
        /// so a recorded result is not re-entered from here.
        /// </summary>
        public bool ShowResultButtons => _resultsMode && IsPending && ResultsAllowed;

        /// <summary>The session's day has come; before it a result is refused.</summary>
        public bool ResultsAllowed { get; set; }

        public bool ShowPlate => !ShowResultButtons;

        public bool CanWithdraw => !_resultsMode && IsPending;

        public RelayCommand PassCommand { get; set; } = new RelayCommand(() => { });

        public RelayCommand FailCommand { get; set; } = new RelayCommand(() => { });

        public RelayCommand AbsentCommand { get; set; } = new RelayCommand(() => { });

        public RelayCommand WithdrawCommand { get; set; } = new RelayCommand(() => { });
    }

    public sealed class TallyRowViewModel
    {
        public TallyRowViewModel(string label, bool isTotal, int examinedMen, int examinedWomen, int passedMen, int passedWomen)
        {
            Label = label;
            IsTotal = isTotal;
            ExaminedMen = examinedMen.ToString("00", CultureInfo.InvariantCulture);
            ExaminedWomen = examinedWomen.ToString("00", CultureInfo.InvariantCulture);
            PassedMen = passedMen.ToString("00", CultureInfo.InvariantCulture);
            PassedWomen = passedWomen.ToString("00", CultureInfo.InvariantCulture);
        }

        public string Label { get; }

        public bool IsTotal { get; }

        public string ExaminedMen { get; }

        public string ExaminedWomen { get; }

        public string PassedMen { get; }

        public string PassedWomen { get; }
    }
}
