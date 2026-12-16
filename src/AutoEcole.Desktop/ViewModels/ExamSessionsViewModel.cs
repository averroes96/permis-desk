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
    /// Exam sessions, as on the "Sessions d'examen · version 2" mockup: the sessions in a column (upcoming, then past;
    /// the next one marked), the one open with a slim header, a one-line progress and its list (Model 01), and the
    /// results of the day entered row by row and validated together. A pass moves the candidate to the next phase.
    /// Creating a session or changing its centre, dates and inspector happens in a small dialog. The tally by exam is
    /// no longer on screen: it is printed on Model 01.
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
        private bool _dialogOpen;
        private bool _resultsMode;
        private string _centre = "";
        private string _examDate = "";
        private string _depositDate = "";
        private string _inspector = "";
        private string _toast = "";
        private string _error = "";
        private string _validatedText = "";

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
            NewSessionCommand = Gate.Command(Permissions.ExamsManage, StartNew);
            SaveCommand = Gate.Command(Permissions.ExamsManage, Save);
            EditCommand = Gate.Command(Permissions.ExamsManage, StartEditing);
            CancelCommand = new RelayCommand(Cancel);
            ShowListCommand = new RelayCommand(() => ResultsMode = false);
            ShowResultsCommand = new RelayCommand(() =>
            {
                ValidatedText = "";
                ResultsMode = true;
            });
            ValidateResultsCommand = Gate.Command(Permissions.ExamsManage, ValidateResults);
            AddCandidatesCommand = Gate.Command(Permissions.ExamsManage, () => AddCandidatesRequested?.Invoke(this, EventArgs.Empty));
            PrintListCommand = new RelayCommand(() =>
            {
                if (IsExisting)
                {
                    PrintListRequested?.Invoke(this, _selectedId);
                }
            });
        }

        /// <summary>Asks the shell to print the session's official list (Model 01); carries the session id.</summary>
        public event EventHandler<string>? PrintListRequested;

        /// <summary>Asks the shell to open a candidate's file; carries the candidate id.</summary>
        public event EventHandler<string>? OpenCandidateRequested;

        /// <summary>Asks the shell for the candidates board, on the candidates ready for an exam.</summary>
        public event EventHandler? AddCandidatesRequested;

        public Localizer L { get; }

        /// <summary>The licence category new sessions are created for; set by the shell.</summary>
        public Func<string> CategoryForNewSessions { get; set; } = () => "";

        /// <summary>Sessions from today on, soonest first.</summary>
        public ObservableCollection<SessionItemViewModel> Upcoming { get; } = new ObservableCollection<SessionItemViewModel>();

        /// <summary>Sessions of the last two months, latest first.</summary>
        public ObservableCollection<SessionItemViewModel> Past { get; } = new ObservableCollection<SessionItemViewModel>();

        public bool HasUpcoming => Upcoming.Count > 0;

        public bool HasPast => Past.Count > 0;

        public ObservableCollection<SessionStepViewModel> Steps { get; } = new ObservableCollection<SessionStepViewModel>();

        public ObservableCollection<SessionListViewModel> Lists { get; } = new ObservableCollection<SessionListViewModel>();

        public RelayCommand NewSessionCommand { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand EditCommand { get; }

        public RelayCommand CancelCommand { get; }

        public RelayCommand ShowListCommand { get; }

        public RelayCommand ShowResultsCommand { get; }

        public RelayCommand ValidateResultsCommand { get; }

        public RelayCommand AddCandidatesCommand { get; }

        public RelayCommand PrintListCommand { get; }

        public bool HasSessions => Upcoming.Count + Past.Count > 0;

        /// <summary>No session yet: the empty screen.</summary>
        public bool IsEmpty => !HasSessions;

        public bool IsExisting => _record != null;

        /// <summary>The small dialog to create a session or change its centre, dates and inspector.</summary>
        public bool IsDialogOpen
        {
            get => _dialogOpen;
            private set => SetProperty(ref _dialogOpen, value);
        }

        public bool IsNew => _isNew;

        public string DialogTitle => _isNew ? L["sessions.newHeading"] : L["sessions.editTitle"];

        /// <summary>"CENTRE DE CHLEF · CATÉGORIE B", over the heading.</summary>
        public string Caption
        {
            get
            {
                if (_record == null)
                {
                    return "";
                }

                var text = _record.CentreName.Length > 0
                    ? L.Format("sessions.caption", _record.CentreName, _record.CategoryCode)
                    : L.Format("sessions.captionCategory", _record.CategoryCode);
                return Upper(text);
            }
        }

        /// <summary>"MERCREDI 16 DÉCEMBRE 2026".</summary>
        public string Heading => _record == null ? "" : Upper(LongDay(_record.ExamOn));

        public int CandidateCount => Entries().Count();

        /// <summary>"Déposée le 13/12/2026 · inspecteur : non renseigné".</summary>
        public string InfoLine
        {
            get
            {
                if (_record == null)
                {
                    return "";
                }

                var deposit = _record.DepositOn.Length == 0 ? L["sessions.info.notDeposited"]
                    : string.CompareOrdinal(_record.DepositOn, Today()) <= 0 ? L.Format("sessions.info.deposited", Display(_record.DepositOn))
                    : L.Format("sessions.info.depositDue", Display(_record.DepositOn));
                var inspector = _record.InspectorName.Length > 0 ? _record.InspectorName : L["sessions.info.noInspector"];
                return deposit + " · " + L.Format("sessions.info.inspector", inspector);
            }
        }

        /// <summary>Candidates can still be put on the session (until its day).</summary>
        public bool CanAddCandidates => _record != null && string.CompareOrdinal(_record.ExamOn, Today()) >= 0;

        public bool HasNoCandidates => IsExisting && Lists.Count == 0;

        public bool HasCandidates => IsExisting && Lists.Count > 0;

        /// <summary>More than one list (Model 01 "vehicle"): each gets a caption row.</summary>
        public bool HasManyLists => Lists.Count > 1;

        public string ListTabText => Upper(L.Format("sessions.tab.list", CandidateCount));

        public string ResultsTabText => Upper(L["sessions.tab.results"]);

        /// <summary>"9 / 15 places sur la liste 1", or the lists when there are several.</summary>
        public string PlacesText => _record == null || Lists.Count == 0 ? ""
            : Lists.Count == 1 ? L.Format("sessions.places", CandidateCount, _record.MaxPerList)
            : L.Format("sessions.placesMany", CandidateCount, Lists.Count);

        /// <summary>The session's day has come: results can be recorded.</summary>
        public bool ResultsAllowed => _record != null && string.CompareOrdinal(_record.ExamOn, Today()) <= 0;

        public bool ResultsLocked => _resultsMode && !ResultsAllowed;

        public string ResultsHint => _record == null ? "" : L.Format("sessions.resultsFrom", Display(_record.ExamOn));

        /// <summary>The results band (explanation and "Valider") shows while entering results on the day.</summary>
        public bool ShowValidateBand => _resultsMode && ResultsAllowed && PendingCount > 0;

        public int PendingCount => Entries().Count(entry => entry.IsPending);

        public int ChosenCount => Entries().Count(entry => entry.IsPending && entry.Choice.Length > 0);

        public string ChosenText => L.Format("sessions.results.chosen", ChosenCount, PendingCount);

        public bool CanValidate => ChosenCount > 0;

        public bool ResultsMode
        {
            get => _resultsMode;
            set
            {
                if (SetProperty(ref _resultsMode, value))
                {
                    OnPropertyChanged(nameof(ListMode));
                    OnPropertyChanged(nameof(ResultsLocked));
                    OnPropertyChanged(nameof(ShowValidateBand));
                    foreach (var entry in Entries())
                    {
                        entry.ResultsMode = value;
                    }
                }
            }
        }

        public bool ListMode => !_resultsMode;

        public string PassLabel => L["sessions.result.passed"];

        public string FailLabel => L["sessions.result.failed"];

        public string AbsentLabel => L["sessions.result.absent"];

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

        /// <summary>What the last validation did; shown under the list until results are entered again.</summary>
        public string ValidatedText
        {
            get => _validatedText;
            private set
            {
                if (SetProperty(ref _validatedText, value))
                {
                    OnPropertyChanged(nameof(HasValidated));
                }
            }
        }

        public bool HasValidated => _validatedText.Length > 0;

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

        /// <summary>Reloads the sessions (upcoming ones and those of the last two months) and the one shown.</summary>
        public void Refresh()
        {
            var from = DateTime.Today.AddDays(-60).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            _summaries = _sessions.Sessions(from);
            if (_selectedId.Length > 0 && _summaries.All(session => session.Id != _selectedId))
            {
                _selectedId = "";
            }

            if (_selectedId.Length == 0)
            {
                var today = Today();
                var next = _summaries.OrderBy(session => session.ExamOn).FirstOrDefault(session => string.CompareOrdinal(session.ExamOn, today) >= 0)
                    ?? _summaries.OrderBy(session => session.ExamOn).LastOrDefault();
                _selectedId = next == null ? "" : next.Id;
            }

            _record = _selectedId.Length == 0 ? null : _sessions.Load(_selectedId);
            Rebuild();
        }

        /// <summary>Opens the screen on a session (from the board's "Voir la session"); the shell refreshes it next.</summary>
        public void Show(string sessionId)
        {
            _selectedId = sessionId ?? "";
            IsDialogOpen = false;
            ResultsMode = false;
            ValidatedText = "";
            Error = "";
        }

        /// <summary>Rebuilds the labels after a language switch, from what is already loaded (no database access).</summary>
        public void Relabel()
        {
            Rebuild();
        }

        private void Rebuild()
        {
            var today = Today();
            var upcoming = _summaries.Where(session => string.CompareOrdinal(session.ExamOn, today) >= 0).OrderBy(session => session.ExamOn).ToList();
            var nextId = upcoming.Select(session => session.Id).FirstOrDefault() ?? "";
            Upcoming.Clear();
            foreach (var summary in upcoming)
            {
                Upcoming.Add(Item(summary, summary.Id == nextId));
            }

            Past.Clear();
            foreach (var summary in _summaries.Where(session => string.CompareOrdinal(session.ExamOn, today) < 0).OrderByDescending(session => session.ExamOn))
            {
                Past.Add(Item(summary, false));
            }

            BuildDetail();
            foreach (var name in new[]
            {
                nameof(HasSessions), nameof(HasUpcoming), nameof(HasPast), nameof(IsEmpty), nameof(IsExisting), nameof(IsNew), nameof(DialogTitle),
                nameof(Caption), nameof(Heading), nameof(CandidateCount), nameof(InfoLine), nameof(CanAddCandidates), nameof(HasNoCandidates),
                nameof(HasCandidates), nameof(HasManyLists), nameof(ListTabText), nameof(ResultsTabText), nameof(PlacesText),
                nameof(ResultsAllowed), nameof(ResultsLocked), nameof(ResultsHint), nameof(PassLabel), nameof(FailLabel), nameof(AbsentLabel)
            })
            {
                OnPropertyChanged(name);
            }

            Recount();
        }

        private SessionItemViewModel Item(ExamSessionSummary summary, bool isNext)
        {
            var id = summary.Id;
            var detail = string.Join(" · ", new[]
            {
                summary.CentreName,
                L.Format("sessions.item.count", summary.CandidateCount),
                L["sessions.status." + summary.Status].ToLower(Culture())
            }.Where(part => part.Length > 0));
            return new SessionItemViewModel(ShortDay(summary.ExamOn), detail, id == _selectedId, isNext, L["sessions.next"], new RelayCommand(() => Select(id)));
        }

        private void Select(string id)
        {
            _selectedId = id;
            IsDialogOpen = false;
            ResultsMode = false;
            ValidatedText = "";
            Error = "";
            Refresh();
        }

        /// <summary>The dialog, empty but for the centre (Paramètres › Examens, else the one of the session shown).</summary>
        private void StartNew()
        {
            var defaultCentre = _sessions.Settings().DefaultCentre;
            Centre = defaultCentre.Length > 0 ? defaultCentre : _record != null ? _record.CentreName : "";
            ExamDate = "";
            DepositDate = "";
            Inspector = "";
            _isNew = true;
            Error = "";
            OpenDialog();
        }

        /// <summary>The dialog, on the centre, dates and inspector of the session shown.</summary>
        private void StartEditing()
        {
            if (_record == null)
            {
                return;
            }

            Centre = _record.CentreName;
            ExamDate = Display(_record.ExamOn);
            DepositDate = Display(_record.DepositOn);
            Inspector = _record.InspectorName;
            _isNew = false;
            Error = "";
            OpenDialog();
        }

        private void OpenDialog()
        {
            OnPropertyChanged(nameof(IsNew));
            OnPropertyChanged(nameof(DialogTitle));
            IsDialogOpen = true;
        }

        private void Cancel()
        {
            Error = "";
            _isNew = false;
            IsDialogOpen = false;
        }

        private void BuildDetail()
        {
            Lists.Clear();
            Steps.Clear();
            if (_record == null)
            {
                return;
            }

            foreach (var list in _record.Lists.Where(list => list.Entries.Count > 0))
            {
                var item = new SessionListViewModel(
                    Upper(L.Format("sessions.listTitle", list.ListNumber)),
                    L.Format("sessions.listCount", list.Entries.Count, _record.MaxPerList));
                var number = 1;
                foreach (var entry in list.Entries)
                {
                    item.Entries.Add(Entry(entry, number++));
                }

                Lists.Add(item);
            }

            BuildSteps();
        }

        /// <summary>1 list prepared, 2 list deposited, 3 exam, 4 results: done, current (the first not done) or to come.</summary>
        private void BuildSteps()
        {
            var record = _record!;
            var today = Today();
            var entries = record.Lists.SelectMany(list => list.Entries).ToList();
            var count = entries.Count;
            var recorded = entries.Count(entry => entry.Result != ExamResults.Pending);
            var deposited = record.DepositOn.Length > 0 && string.CompareOrdinal(record.DepositOn, today) <= 0;
            var examPassed = string.CompareOrdinal(record.ExamOn, today) < 0;
            var allRecorded = count > 0 && recorded == count;
            var done = new[] { count > 0, deposited, examPassed || allRecorded, allRecorded };
            var current = Array.IndexOf(done, false);

            var details = new[]
            {
                count > 0
                    ? L.Format("sessions.step.preparedDetail", count, record.Lists.Count(list => list.Entries.Count > 0))
                    : L["sessions.step.preparedEmpty"],
                record.DepositOn.Length == 0
                    ? L["sessions.step.depositNone"]
                    : L.Format(deposited ? "sessions.step.depositedOn" : "sessions.step.depositDue", Display(record.DepositOn)),
                record.ExamOn == today ? L["sessions.step.examToday"] : L.Format("sessions.step.examOn", Display(record.ExamOn)),
                recorded == 0 && !ResultsAllowed
                    ? L["sessions.step.resultsLater"]
                    : L.Format("sessions.step.resultsProgress", recorded, count)
            };
            var labels = new[] { "sessions.step.prepared", "sessions.step.deposited", "sessions.step.exam", "sessions.step.results" };
            for (var index = 0; index < 4; index++)
            {
                var state = done[index] ? SessionStepViewModel.Done : index == current ? SessionStepViewModel.Current : SessionStepViewModel.ToCome;
                Steps.Add(new SessionStepViewModel(
                    (index + 1).ToString(CultureInfo.InvariantCulture),
                    (index + 1).ToString(CultureInfo.InvariantCulture) + " · " + L[labels[index]],
                    details[index],
                    state,
                    index == 3));
            }
        }

        private SessionEntryViewModel Entry(ExamSessionEntry entry, int number)
        {
            var name = entry.FamilyName + " " + entry.GivenName;
            var examinationId = entry.ExaminationId;
            var candidateId = entry.CandidateId;
            var pending = entry.Result == ExamResults.Pending;
            var born = Display(entry.BirthDate);
            var sub = new List<string>();
            if (born.Length > 0)
            {
                sub.Add(L.Format(entry.Sex == Sexes.Female ? "sessions.bornF" : "sessions.bornM", born));
            }

            if (entry.Sex.Length > 0)
            {
                sub.Add(L["board.sex." + entry.Sex]);
            }

            sub.Add(entry.DelegationFileNumber.Length > 0 ? L.Format("sessions.fileNumber", entry.DelegationFileNumber) : L["sessions.fileNone"]);
            var row = new SessionEntryViewModel
            {
                ExaminationId = examinationId,
                Sub = string.Join(" · ", sub),
                Number = number.ToString("00", CultureInfo.InvariantCulture),
                FileNumber = entry.DelegationFileNumber.Length > 0 ? entry.DelegationFileNumber : "—",
                Name = name,
                ArabicName = (entry.ArabicFamilyName + " " + entry.ArabicGivenName).Trim(),
                ArabicWarning = CandidatesBoardViewModel.ArabicNameMissing(entry.ArabicFamilyName, entry.ArabicGivenName) ? L["sessions.arabicMissing"] : "",
                BirthDate = Display(entry.BirthDate),
                Sex = entry.Sex.Length > 0 ? L["board.sex." + entry.Sex] : "",
                Category = entry.CategoryCode,
                ExamKey = entry.ExamType,
                ExamText = L["exam.type." + entry.ExamType],
                LastExam = entry.LastExamOn.Length == 0 ? L["board.lastExam.new"] : Display(entry.LastExamOn),
                ResultKey = entry.Result,
                ResultText = pending ? "—" : Upper(L["sessions.result." + entry.Result]),
                IsPending = pending,
                ResultsAllowed = ResultsAllowed,
                ResultsMode = _resultsMode,
                OpenCommand = new RelayCommand(() => OpenCandidateRequested?.Invoke(this, candidateId)),
                WithdrawCommand = Gate.Command(Permissions.ExamsManage, () => Withdraw(examinationId, name))
            };
            row.ChoiceChanged = Recount;
            return row;
        }

        private IEnumerable<SessionEntryViewModel> Entries()
        {
            return Lists.SelectMany(list => list.Entries);
        }

        private void Recount()
        {
            OnPropertyChanged(nameof(PendingCount));
            OnPropertyChanged(nameof(ChosenCount));
            OnPropertyChanged(nameof(ChosenText));
            OnPropertyChanged(nameof(CanValidate));
            OnPropertyChanged(nameof(ShowValidateBand));
        }

        /// <summary>Records every result chosen on the list at once; admitted candidates move to the next phase.</summary>
        private void ValidateResults()
        {
            var chosen = Entries().Where(entry => entry.IsPending && entry.Choice.Length > 0).ToList();
            if (chosen.Count == 0)
            {
                Error = L["sessions.results.none"];
                return;
            }

            var errors = new List<string>();
            var passed = 0;
            var others = 0;
            foreach (var entry in chosen)
            {
                var saved = _sessions.RecordResult(entry.ExaminationId, entry.Choice, Now());
                if (saved.Errors.Count > 0)
                {
                    errors.Add(entry.Name + " : " + string.Join(" ", saved.Errors.Select(key => L[key])));
                    continue;
                }

                if (entry.Choice == ExamResults.Passed)
                {
                    passed++;
                }
                else
                {
                    others++;
                }
            }

            Error = string.Join(" ", errors);
            ResultsMode = errors.Count > 0;
            ValidatedText = passed + others > 0 ? L.Format("sessions.validatedDetail", passed, others) : "";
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

            Error = "";
            ShowToast(L.Format("sessions.toast.withdrawn", name));
            Refresh();
        }

        private void Save()
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            var saved = _sessions.Save(_isNew || _record == null ? "" : _selectedId, new ExamSessionDraft
            {
                CategoryId = !_isNew && _record != null ? _record.CategoryId : CategoryForNewSessions(),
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
            IsDialogOpen = false;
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

        private string Upper(string text)
        {
            return text.ToUpper(Culture());
        }

        /// <summary>"mercredi 16 décembre 2026", for an ISO date.</summary>
        private string LongDay(string iso)
        {
            return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day.ToString("dddd d MMMM yyyy", Culture())
                : iso;
        }

        /// <summary>"mer. 16/12/2026", for the list of sessions.</summary>
        private string ShortDay(string iso)
        {
            return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? Culture().DateTimeFormat.GetAbbreviatedDayName(day.DayOfWeek) + " " + Display(iso)
                : iso;
        }

        private CultureInfo Culture()
        {
            return CultureInfo.GetCultureInfo(L.Language == "ar" ? "ar-DZ" : "fr-FR");
        }

        private static string Today()
        {
            return DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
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

    /// <summary>A session in the column: its day, centre, count and status; the next one is marked.</summary>
    public sealed class SessionItemViewModel
    {
        public SessionItemViewModel(string title, string detail, bool isSelected, bool isNext, string nextLabel, RelayCommand command)
        {
            Title = title;
            Detail = detail;
            IsSelected = isSelected;
            IsNext = isNext;
            NextLabel = nextLabel;
            Command = command;
        }

        public string Title { get; }

        public string Detail { get; }

        public bool IsSelected { get; }

        /// <summary>The soonest session from today on.</summary>
        public bool IsNext { get; }

        public string NextLabel { get; }

        public RelayCommand Command { get; }
    }

    /// <summary>One of the four steps over the list: done (check), current (filled sign) or to come (empty ring).</summary>
    public sealed class SessionStepViewModel
    {
        public const string Done = "done";
        public const string Current = "current";
        public const string ToCome = "todo";

        public SessionStepViewModel(string number, string label, string detail, string state, bool isLast)
        {
            Number = number;
            Label = label;
            Detail = detail;
            State = state;
            IsLast = isLast;
        }

        public string Number { get; }

        /// <summary>The last step has no line after it.</summary>
        public bool IsLast { get; }

        public bool HasLine => !IsLast;

        public string Label { get; }

        public string Detail { get; }

        public string State { get; }

        public bool IsDone => State == Done;

        public bool IsCurrent => State == Current;

        public bool IsToCome => State == ToCome;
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
        private string _choice = "";

        public SessionEntryViewModel()
        {
            PassCommand = new RelayCommand(() => Toggle(ExamResults.Passed));
            FailCommand = new RelayCommand(() => Toggle(ExamResults.Failed));
            AbsentCommand = new RelayCommand(() => Toggle(ExamResults.Absent));
        }

        public string ExaminationId { get; set; } = "";

        public string Number { get; set; } = "";

        public string FileNumber { get; set; } = "";

        public string Name { get; set; } = "";

        public string ArabicName { get; set; } = "";

        public bool HasArabicName => ArabicName.Length > 0;

        /// <summary>The Arabic name is missing: Model 01 would print it empty.</summary>
        public string ArabicWarning { get; set; } = "";

        public bool HasArabicWarning => ArabicWarning.Length > 0;

        public string BirthDate { get; set; } = "";

        /// <summary>"née le 11/03/2005 · F · n° 15412/26", under the name.</summary>
        public string Sub { get; set; } = "";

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

        /// <summary>The session's day has come; before it a result is refused.</summary>
        public bool ResultsAllowed { get; set; }

        /// <summary>Called when a result is picked or unpicked, so the screen can count them.</summary>
        public Action? ChoiceChanged { get; set; }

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

        /// <summary>The result picked, not yet recorded: passed, failed, absent or empty.</summary>
        public string Choice
        {
            get => _choice;
            private set
            {
                if (SetProperty(ref _choice, value))
                {
                    OnPropertyChanged(nameof(PassChosen));
                    OnPropertyChanged(nameof(FailChosen));
                    OnPropertyChanged(nameof(AbsentChosen));
                    ChoiceChanged?.Invoke();
                }
            }
        }

        public bool PassChosen => _choice == ExamResults.Passed;

        public bool FailChosen => _choice == ExamResults.Failed;

        public bool AbsentChosen => _choice == ExamResults.Absent;

        /// <summary>
        /// Result buttons only on pending rows: a pass has already moved the candidate on,
        /// so a recorded result is not re-entered from here.
        /// </summary>
        public bool ShowResultButtons => _resultsMode && IsPending && ResultsAllowed;

        public bool ShowPlate => !ShowResultButtons;

        public bool CanWithdraw => !_resultsMode && IsPending;

        public RelayCommand PassCommand { get; }

        public RelayCommand FailCommand { get; }

        public RelayCommand AbsentCommand { get; }

        public RelayCommand OpenCommand { get; set; } = new RelayCommand(() => { });

        public RelayCommand WithdrawCommand { get; set; } = new RelayCommand(() => { });

        private void Toggle(string result)
        {
            Choice = _choice == result ? "" : result;
        }
    }
}
