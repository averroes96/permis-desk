using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// "Aujourd'hui": the date and greeting, quick actions, four figures (lessons, takings, incomplete files,
    /// exams of the week), today's lessons, the "À traiter" list and the exams of the week.
    /// Every link is an event the shell turns into navigation.
    /// </summary>
    public sealed class TodayViewModel : ObservableObject
    {
        private readonly TodayEditor _today;
        private readonly LessonEditor _lessons;
        private readonly ICandidateBoardStore _board;
        private readonly Func<string> _userName;
        private TodaySnapshot _snapshot = new TodaySnapshot();
        private IReadOnlyList<LessonRecord> _lessonRows = Array.Empty<LessonRecord>();
        private IReadOnlyList<CandidateBoardRow> _boardRows = Array.Empty<CandidateBoardRow>();
        private string _instructorFilter = "";
        private DateTime _now = DateTime.Now;

        public TodayViewModel(Localizer localizer, TodayEditor today, LessonEditor lessons, ICandidateBoardStore board, Func<string> userName)
        {
            L = localizer;
            _today = today;
            _lessons = lessons;
            _board = board;
            _userName = userName;
            NewCandidateCommand = Gate.Command(Permissions.CandidatesWrite, () => NewCandidateRequested?.Invoke(this, EventArgs.Empty));
            PlanLessonCommand = Gate.Command(Permissions.ScheduleWrite, () => OpenLessonsRequested?.Invoke(this, EventArgs.Empty));
            PayCommand = Gate.Command(Permissions.FinanceWrite, () => PayRequested?.Invoke(this, EventArgs.Empty));
        }

        public event EventHandler? NewCandidateRequested;

        public event EventHandler? OpenLessonsRequested;

        public event EventHandler? OpenLedgerRequested;

        /// <summary>The "pay" quick action: the Caisse with its payment dialog open.</summary>
        public event EventHandler? PayRequested;

        /// <summary>A warning about something set in Paramètres (vehicles, backup); carries the section.</summary>
        public event EventHandler<string>? OpenSettingsRequested;

        public event EventHandler? OpenSessionsRequested;

        public event EventHandler<OpenFileRequest>? OpenCandidateRequested;

        public event EventHandler<BoardRequest>? OpenBoardRequested;

        public Localizer L { get; }

        public RelayCommand NewCandidateCommand { get; }

        public RelayCommand PlanLessonCommand { get; }

        public RelayCommand PayCommand { get; }

        public string DateLine { get; private set; } = "";

        public string Greeting { get; private set; } = "";

        public ObservableCollection<FigureViewModel> Figures { get; } = new ObservableCollection<FigureViewModel>();

        public ObservableCollection<ChipViewModel> InstructorFilters { get; } = new ObservableCollection<ChipViewModel>();

        public ObservableCollection<TodayLessonViewModel> Lessons { get; } = new ObservableCollection<TodayLessonViewModel>();

        public bool HasLessons => Lessons.Count > 0;

        public bool HasNoLessons => Lessons.Count == 0;

        public string NowText { get; private set; } = "";

        public ObservableCollection<TodoViewModel> Todos { get; } = new ObservableCollection<TodoViewModel>();

        public bool HasTodos => Todos.Count > 0;

        public bool HasNoTodos => Todos.Count == 0;

        public ObservableCollection<WeekExamViewModel> Exams { get; } = new ObservableCollection<WeekExamViewModel>();

        public bool HasExams => Exams.Count > 0;

        public bool HasNoExams => Exams.Count == 0;

        /// <summary>Reads everything again (opening the screen, every few minutes, after an action elsewhere).</summary>
        public void Refresh()
        {
            _now = DateTime.Now;
            _snapshot = _today.Snapshot(_now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            _lessonRows = _lessons.Lessons(_now.Date, false);
            var own = Gate.Allows(Permissions.ScheduleWrite) ? null : Gate.Session?.InstructorId?.ToString();
            if (own != null)
            {
                // A Moniteur linked to its instructor record: its own lessons only.
                _lessonRows = _lessonRows.Where(lesson => string.Equals(lesson.InstructorId, own, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            _boardRows = _board.Rows();
            if (_instructorFilter.Length > 0 && _lessonRows.All(lesson => lesson.InstructorId != _instructorFilter))
            {
                _instructorFilter = "";
            }

            Rebuild();
        }

        public void Relabel()
        {
            Rebuild();
        }

        private void Rebuild()
        {
            var culture = Culture();
            var date = _now.ToString("dddd d MMMM yyyy", culture);
            DateLine = L.Language == "ar" ? date : date.ToUpper(culture);
            var name = (_userName() ?? "").Trim();
            Greeting = name.Length > 0 ? L.Format("today.greeting", name) : L["today.greetingNoName"];
            BuildFigures(culture);
            BuildLessons();
            BuildTodos();
            BuildExams(culture);
            foreach (var property in new[]
            {
                nameof(DateLine), nameof(Greeting), nameof(HasLessons), nameof(HasNoLessons), nameof(NowText),
                nameof(HasTodos), nameof(HasNoTodos), nameof(HasExams), nameof(HasNoExams)
            })
            {
                OnPropertyChanged(property);
            }
        }

        private void BuildFigures(CultureInfo culture)
        {
            Figures.Clear();
            var done = _lessonRows.Count(lesson => lesson.Status == LessonStatuses.Completed);
            var coming = _lessonRows.Count(lesson => lesson.Status == LessonStatuses.Scheduled);
            // Each figure and to-do is shown to the roles that can act on it.
            if (Screens.CanOpen(Gate.Allows, Screens.Planning))
            {
                Figures.Add(new FigureViewModel(L["today.lessons"], Count(_lessonRows.Count), L.Format("today.lessonsDetail", done, coming), false,
                    new RelayCommand(() => OpenLessonsRequested?.Invoke(this, EventArgs.Empty))));
            }

            if (Gate.Allows(Permissions.FinanceRead))
            {
                Figures.Add(new FigureViewModel(L["today.paid"], Money(_snapshot.PaidTodayMinor), L.Format("today.paidDetail", _snapshot.PaymentsToday, _snapshot.ReceiptsToday), false,
                    new RelayCommand(() => OpenLedgerRequested?.Invoke(this, EventArgs.Empty))));
            }

            var waiting = _snapshot.DocumentsToCheck.Count;
            if (Gate.Allows(Permissions.CandidatesRead))
            {
                Figures.Add(new FigureViewModel(L["today.incomplete"], Count(_snapshot.IncompleteFiles), L.Format("today.incompleteDetail", waiting), _snapshot.IncompleteFiles > 0,
                    new RelayCommand(() => OpenBoardRequested?.Invoke(this, new BoardRequest(Phases.Code, BoardFilters.Blocked)))));
            }

            var next = _snapshot.ExamsThisWeek.FirstOrDefault();
            if (Gate.Allows(Permissions.ExamsManage))
            {
                Figures.Add(new FigureViewModel(L["today.exams"], Count(_snapshot.ExamsThisWeek.Count),
                    next == null ? L["today.examsNone"] : L.Format("today.examsNext", ShortDay(next.ExamOn, culture), next.CentreName), false,
                    new RelayCommand(() => OpenSessionsRequested?.Invoke(this, EventArgs.Empty))));
            }
        }

        private void BuildLessons()
        {
            InstructorFilters.Clear();
            Lessons.Clear();
            var instructors = _lessonRows
                .GroupBy(lesson => lesson.InstructorId)
                .Select(group => group.First())
                .OrderBy(lesson => lesson.InstructorFamilyName)
                .ToList();
            if (instructors.Count > 1)
            {
                InstructorFilters.Add(new ChipViewModel(L["today.allInstructors"], _instructorFilter.Length == 0, new RelayCommand(() => FilterInstructor(""))));
                foreach (var instructor in instructors)
                {
                    var id = instructor.InstructorId;
                    InstructorFilters.Add(new ChipViewModel(Initial(instructor.InstructorGivenName, instructor.InstructorFamilyName), id == _instructorFilter,
                        new RelayCommand(() => FilterInstructor(id))));
                }
            }

            var marked = false;
            foreach (var lesson in _lessonRows.OrderBy(item => item.StartsAt, StringComparer.Ordinal))
            {
                if (_instructorFilter.Length > 0 && lesson.InstructorId != _instructorFilter)
                {
                    continue;
                }

                var marker = "";
                if (!marked && lesson.Status == LessonStatuses.Scheduled && TryTime(lesson.EndsAt, out var ends) && ends > _now)
                {
                    marker = TryTime(lesson.StartsAt, out var starts) && starts <= _now ? L["today.inProgress"] : L["today.next"];
                    marked = true;
                }

                var parts = new List<string> { L["lesson.type." + lesson.LessonType], Initial(lesson.InstructorGivenName, lesson.InstructorFamilyName) };
                if (lesson.RegistrationNumber.Length > 0)
                {
                    parts.Add(lesson.RegistrationNumber);
                }

                var candidateId = lesson.CandidateId;
                Lessons.Add(new TodayLessonViewModel
                {
                    Start = LessonRules.Clock(lesson.StartsAt),
                    End = LessonRules.Clock(lesson.EndsAt),
                    Name = lesson.FamilyName + " " + lesson.GivenName,
                    Detail = string.Join(" · ", parts),
                    StatusKey = lesson.Status,
                    Status = L["lesson.status." + lesson.Status],
                    Marker = marker,
                    OpenCommand = new RelayCommand(() => OpenCandidateRequested?.Invoke(this, new OpenFileRequest(candidateId, CandidateFileViewModel.LessonsTab)))
                });
            }

            NowText = L.Format("today.now", _now.ToString("HH:mm", CultureInfo.InvariantCulture));
        }

        private void FilterInstructor(string instructorId)
        {
            _instructorFilter = instructorId;
            BuildLessons();
            OnPropertyChanged(nameof(HasLessons));
            OnPropertyChanged(nameof(HasNoLessons));
        }

        private void BuildTodos()
        {
            Todos.Clear();
            var today = _now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            var documents = _snapshot.DocumentsToCheck;
            if (documents.Count > 0 && Gate.Allows(Permissions.DocumentsWrite))
            {
                var names = documents
                    .GroupBy(document => document.CandidateId)
                    .Select(group => group.First().FamilyName + " (" + string.Join(", ", group.Select(Label)) + ")")
                    .ToList();
                var first = documents[0].CandidateId;
                Todos.Add(new TodoViewModel(documents.Count, L["today.todo.documents"], Names(names), "warning",
                    new RelayCommand(() => OpenCandidateRequested?.Invoke(this, new OpenFileRequest(first, CandidateFileViewModel.FileTab)))));
            }

            var late = TodayRules.Overdue(_snapshot.Balances, today);
            if (late.Count > 0 && Gate.Allows(Permissions.FinanceRead))
            {
                var oldest = late[0];
                Todos.Add(new TodoViewModel(late.Count, L["today.todo.balances"],
                    L.Format("today.todo.balancesDetail", Money(late.Sum(balance => balance.BalanceMinor)), TodayRules.DaysBetween(oldest.OwedSince, today)), "danger",
                    new RelayCommand(() => OpenCandidateRequested?.Invoke(this, new OpenFileRequest(oldest.CandidateId, CandidateFileViewModel.PaymentsTab)))));
            }

            var ready = _boardRows.Where(CandidateBoardRules.IsReady).ToList();
            if (ready.Count > 0 && Gate.Allows(Permissions.ExamsManage))
            {
                var phase = ready.GroupBy(row => row.Phase).OrderByDescending(group => group.Count()).First().Key;
                Todos.Add(new TodoViewModel(ready.Count, L["today.todo.ready"],
                    L.Format("today.todo.readyDetail", Names(ready.Select(row => row.FamilyName).ToList())), "info",
                    new RelayCommand(() => OpenBoardRequested?.Invoke(this, new BoardRequest(phase, BoardFilters.Ready)))));
            }

            var vehicles = _snapshot.VehicleDeadlines;
            if (vehicles.Count > 0 && Gate.Allows(Permissions.SettingsManage))
            {
                var first = vehicles[0];
                var days = TodayRules.DaysBetween(today, first.DueOn);
                var when = days < 0 ? L.Format("today.todo.vehicleLate", -days) : days == 0 ? L["today.todo.vehicleToday"] : L.Format("today.todo.vehicleIn", days);
                var detail = string.Join(" · ", new[] { (first.Brand + " " + first.Model).Trim(), first.RegistrationNumber, L["today.todo.vehicle." + first.Kind] + " " + when }
                    .Where(part => part.Length > 0));
                Todos.Add(new TodoViewModel(vehicles.Count, L["today.todo.vehicles"], detail, days < 0 ? "danger" : "warning",
                    new RelayCommand(() => OpenSettingsRequested?.Invoke(this, "vehicles"))));
            }

            if (_snapshot.BackupFailedAt.Length > 0 && Gate.Allows(Permissions.SettingsManage))
            {
                var detail = L[_snapshot.BackupFailureKey.Length > 0 ? _snapshot.BackupFailureKey : "backup.failure.other"] + " "
                    + (_snapshot.LastBackupAt.Length > 0 ? L.Format("today.todo.backupLast", When(_snapshot.LastBackupAt)) : L["settings.backup.none"]);
                Todos.Insert(0, new TodoViewModel(1, L.Format("today.todo.backup", When(_snapshot.BackupFailedAt)), detail, "danger",
                    new RelayCommand(() => OpenSettingsRequested?.Invoke(this, "backup"))));
            }
        }

        private static string When(string at)
        {
            return DateTime.TryParseExact(at, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
                ? value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
                : at;
        }

        private void BuildExams(CultureInfo culture)
        {
            Exams.Clear();
            foreach (var exam in _snapshot.ExamsThisWeek)
            {
                var candidateId = exam.CandidateId;
                Exams.Add(new WeekExamViewModel
                {
                    Name = exam.FamilyName + " " + exam.GivenName,
                    ArabicName = (exam.ArabicFamilyName + " " + exam.ArabicGivenName).Trim(),
                    ExamKey = exam.ExamType,
                    ExamText = L["exam.type." + exam.ExamType],
                    Date = ShortDay(exam.ExamOn, culture),
                    Centre = exam.CentreName,
                    OpenCommand = new RelayCommand(() => OpenCandidateRequested?.Invoke(this, new OpenFileRequest(candidateId, CandidateFileViewModel.ExamsTab)))
                });
            }
        }

        private string Label(DocumentToCheck document)
        {
            var label = L.Language == "ar" && document.LabelAr.Length > 0 ? document.LabelAr : document.LabelFr;
            return L.Language == "ar" ? label : label.ToLower(CultureInfo.GetCultureInfo("fr-FR"));
        }

        /// <summary>Up to three names, then "…".</summary>
        private static string Names(IReadOnlyList<string> names)
        {
            return string.Join(", ", names.Take(3)) + (names.Count > 3 ? ", …" : "");
        }

        private CultureInfo Culture()
        {
            try
            {
                return CultureInfo.GetCultureInfo(L.Language == "ar" ? "ar-DZ" : "fr-FR");
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.InvariantCulture;
            }
        }

        private static string ShortDay(string iso, CultureInfo culture)
        {
            return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day.ToString("ddd", culture) + " " + day.ToString("dd/MM", CultureInfo.InvariantCulture)
                : iso;
        }

        private static bool TryTime(string value, out DateTime time)
        {
            return DateTime.TryParseExact(value.Length >= 16 ? value.Substring(0, 16) : value, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
        }

        private static string Initial(string given, string family)
        {
            return given.Length > 0 ? given.Substring(0, 1) + ". " + family : family;
        }

        private static string Count(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private string Money(long minor)
        {
            return LedgerRules.FormatDinars(minor) + " " + L["ledger.currency"];
        }
    }

    public sealed class OpenFileRequest : EventArgs
    {
        public OpenFileRequest(string candidateId, string tab)
        {
            CandidateId = candidateId;
            Tab = tab;
        }

        public string CandidateId { get; }

        public string Tab { get; }
    }

    public sealed class BoardRequest : EventArgs
    {
        public BoardRequest(string phase, string filter)
        {
            Phase = phase;
            Filter = filter;
        }

        public string Phase { get; }

        public string Filter { get; }
    }

    public sealed class FigureViewModel
    {
        public FigureViewModel(string caption, string value, string detail, bool isAlert, RelayCommand command)
        {
            Caption = caption;
            Value = value;
            Detail = detail;
            IsAlert = isAlert;
            Command = command;
        }

        public string Caption { get; }

        public string Value { get; }

        public string Detail { get; }

        /// <summary>The figure needs attention: shown in sign red.</summary>
        public bool IsAlert { get; }

        public RelayCommand Command { get; }
    }

    public sealed class ChipViewModel
    {
        public ChipViewModel(string label, bool isSelected, RelayCommand command)
        {
            Label = label;
            IsSelected = isSelected;
            Command = command;
        }

        public string Label { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class TodayLessonViewModel
    {
        private static readonly RelayCommand Nothing = new RelayCommand(() => { });

        public string Start { get; set; } = "";

        public string End { get; set; } = "";

        public string Name { get; set; } = "";

        public string Detail { get; set; } = "";

        public string StatusKey { get; set; } = "";

        public string Status { get; set; } = "";

        /// <summary>"En cours" or "À suivre" on the lesson happening now or next; empty otherwise.</summary>
        public string Marker { get; set; } = "";

        public bool HasMarker => Marker.Length > 0;

        public RelayCommand OpenCommand { get; set; } = Nothing;
    }

    public sealed class TodoViewModel
    {
        public TodoViewModel(int count, string title, string detail, string tone, RelayCommand command)
        {
            Count = count.ToString(CultureInfo.InvariantCulture);
            Title = title;
            Detail = detail;
            Tone = tone;
            Command = command;
        }

        public string Count { get; }

        public string Title { get; }

        public string Detail { get; }

        /// <summary>danger, warning or info: the colour of the count plate.</summary>
        public string Tone { get; }

        public RelayCommand Command { get; }
    }

    public sealed class WeekExamViewModel
    {
        private static readonly RelayCommand Nothing = new RelayCommand(() => { });

        public string Name { get; set; } = "";

        public string ArabicName { get; set; } = "";

        public string ExamKey { get; set; } = "";

        public string ExamText { get; set; } = "";

        public string Date { get; set; } = "";

        public string Centre { get; set; } = "";

        public RelayCommand OpenCommand { get; set; } = Nothing;
    }
}
