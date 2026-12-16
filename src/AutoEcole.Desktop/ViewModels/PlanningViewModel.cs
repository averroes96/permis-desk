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
    /// The Planning screen, as on its mockup: the week's days, one day as a time grid by instructor or by vehicle,
    /// "À planifier" beside it (candidates whose practice is behind, the week's exams), and a dialog to book or change a
    /// lesson that says, while it is filled, whether the instructor, the vehicle and the candidate are free.
    /// The store still refuses a double booking; the dialog only says it first.
    /// </summary>
    public sealed class PlanningViewModel : ObservableObject
    {
        private const int Quarter = 15;

        private readonly LessonEditor _lessons;
        private readonly FleetEditor _fleet;
        private readonly Func<IReadOnlyList<ProgrammeView>> _programmes;
        private readonly DispatcherTimer _toastTimer;
        private DateTime _day = DateTime.Today;
        private bool _byVehicle;
        private IReadOnlyList<LessonRecord> _week = Array.Empty<LessonRecord>();
        private IReadOnlyList<InstructorRecord> _instructors = Array.Empty<InstructorRecord>();
        private IReadOnlyList<VehicleRecord> _vehicles = Array.Empty<VehicleRecord>();
        private IReadOnlyList<EnrolmentOption> _enrolments = Array.Empty<EnrolmentOption>();
        private int _firstHour = 8;
        private int _lastHour = 18;
        private string _toast = "";

        // The dialog
        private bool _dialogOpen;
        private string _lessonId = "";
        private string _enrolmentId = "";
        private string _lessonType = LessonTypes.Practical;
        private string _instructorId = "";
        private string _vehicleId = "";
        private string _date = "";
        private string _start = "";
        private string _end = "";
        private string _status = LessonStatuses.Scheduled;
        private string _comments = "";
        private string _error = "";
        private bool _loadingDialog;

        public PlanningViewModel(Localizer localizer, LessonEditor lessons, FleetEditor fleet, Func<IReadOnlyList<ProgrammeView>> programmes)
        {
            L = localizer;
            _lessons = lessons;
            _fleet = fleet;
            _programmes = programmes;
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _toastTimer.Tick += (sender, args) =>
            {
                _toastTimer.Stop();
                Toast = "";
            };
            PreviousWeekCommand = new RelayCommand(() => Move(_day.AddDays(-7)));
            NextWeekCommand = new RelayCommand(() => Move(_day.AddDays(7)));
            TodayCommand = new RelayCommand(() => Move(DateTime.Today));
            ByInstructorCommand = new RelayCommand(() => SetView(false));
            ByVehicleCommand = new RelayCommand(() => SetView(true));
            NewLessonCommand = Gate.Command(Permissions.ScheduleWrite, () => OpenNew("", "", "", NextHour()));
            PracticalCommand = new RelayCommand(() => LessonType = LessonTypes.Practical);
            TheoryCommand = new RelayCommand(() => LessonType = LessonTypes.Theory);
            SaveCommand = Gate.Command(Permissions.ScheduleWrite + "|" + Permissions.LessonsRecord, Save);
            CancelCommand = new RelayCommand(() => IsDialogOpen = false);
            OpenCandidateCommand = new RelayCommand(() =>
            {
                var option = Enrolment();
                if (option != null)
                {
                    IsDialogOpen = false;
                    OpenCandidateRequested?.Invoke(this, option.CandidateId);
                }
            });
        }

        /// <summary>Asks the shell to open a candidate's file; carries the candidate id.</summary>
        public event EventHandler<string>? OpenCandidateRequested;

        public Localizer L { get; }

        public RelayCommand PreviousWeekCommand { get; }

        public RelayCommand NextWeekCommand { get; }

        public RelayCommand TodayCommand { get; }

        public RelayCommand ByInstructorCommand { get; }

        public RelayCommand ByVehicleCommand { get; }

        public RelayCommand NewLessonCommand { get; }

        public RelayCommand PracticalCommand { get; }

        public RelayCommand TheoryCommand { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand CancelCommand { get; }

        public RelayCommand OpenCandidateCommand { get; }

        /// <summary>"SEMAINE DU 14 AU 20 DÉCEMBRE 2026".</summary>
        public string WeekCaption { get; private set; } = "";

        public ObservableCollection<PlanningDayViewModel> Days { get; } = new ObservableCollection<PlanningDayViewModel>();

        public bool ByVehicle => _byVehicle;

        public bool ByInstructor => !_byVehicle;

        public string RowHeader => Upper(_byVehicle ? L["planning.vehicle"] : L["planning.instructor"]);

        public ObservableCollection<string> Hours { get; } = new ObservableCollection<string>();

        public int HourCount => _lastHour - _firstHour;

        /// <summary>Quarter-hours shown: the columns blocks are placed on.</summary>
        public int QuarterCount => HourCount * 4;

        public ObservableCollection<PlanningRowViewModel> Rows { get; } = new ObservableCollection<PlanningRowViewModel>();

        public bool HasNoRows => Rows.Count == 0;

        public string NoRowsText => _byVehicle ? L["planning.noVehicles"] : L["planning.noInstructors"];

        /// <summary>The red line of the current time, when the day shown is today.</summary>
        public bool ShowNow { get; private set; }

        public int NowColumn { get; private set; }

        public ObservableCollection<PracticeDueViewModel> PracticeDue { get; } = new ObservableCollection<PracticeDueViewModel>();

        public bool HasPracticeDue => PracticeDue.Count > 0;

        public bool HasNoPracticeDue => PracticeDue.Count == 0;

        public ObservableCollection<ExamDayViewModel> Exams { get; } = new ObservableCollection<ExamDayViewModel>();

        public bool HasExams => Exams.Count > 0;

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

        /// <summary>Opens on today.</summary>
        public void Show()
        {
            _day = DateTime.Today;
            IsDialogOpen = false;
            Refresh();
        }

        /// <summary>Opens on today with the dialog for this enrolment (from a candidate's file).</summary>
        public void PlanFor(string enrolmentId)
        {
            Show();
            OpenNew(enrolmentId, "", "", NextHour());
        }

        public void Relabel()
        {
            FillStatuses();
            Build();
        }

        public void Refresh()
        {
            _week = _lessons.Lessons(_day, true);
            _instructors = _fleet.Instructors();
            _vehicles = _fleet.Vehicles();
            _enrolments = _lessons.OpenEnrolments();
            PracticeDue.Clear();
            foreach (var due in _lessons.PracticeDue(DateTime.Now))
            {
                var enrolmentId = due.EnrolmentId;
                var candidateId = due.CandidateId;
                PracticeDue.Add(new PracticeDueViewModel(
                    due.FamilyName.ToUpperInvariant() + " " + due.GivenName,
                    PracticeDetail(due),
                    Gate.Command(Permissions.ScheduleWrite, () => OpenNew(enrolmentId, "", "", NextHour())),
                    new RelayCommand(() => OpenCandidateRequested?.Invoke(this, candidateId))));
            }

            Exams.Clear();
            foreach (var day in _lessons.ExamsOfWeek(_day).GroupBy(exam => exam.ExamOn))
            {
                var lines = day.GroupBy(exam => exam.ExamType).Select(group =>
                    L["exam.type." + group.Key] + " : " + string.Join(", ", group.Select(exam => Initial(exam.GivenName) + " " + Title(exam.FamilyName))));
                var centre = day.Select(exam => exam.CentreName).FirstOrDefault(name => name.Length > 0) ?? "";
                Exams.Add(new ExamDayViewModel(Upper(L.Format("planning.examsOn", LongDay(day.Key))), string.Join("\n", lines), centre));
            }

            Build();
        }

        private void Move(DateTime day)
        {
            _day = day.Date;
            Refresh();
        }

        private void Pick(DateTime day)
        {
            var sameWeek = WeekStart(day) == WeekStart(_day);
            _day = day.Date;
            if (sameWeek)
            {
                Build();
            }
            else
            {
                Refresh();
            }
        }

        private void SetView(bool byVehicle)
        {
            _byVehicle = byVehicle && !OwnRowOnly;
            Build();
        }

        private void Build()
        {
            var culture = Culture();
            var start = WeekStart(_day);
            var end = start.AddDays(6);
            WeekCaption = Upper(start.Month == end.Month
                ? L.Format("planning.week", start.Day, end.ToString("d MMMM yyyy", culture))
                : L.Format("planning.week", start.ToString("d MMMM", culture), end.ToString("d MMMM yyyy", culture)));

            Days.Clear();
            for (var index = 0; index < 7; index++)
            {
                var day = start.AddDays(index);
                var count = Occupying(day).Count();
                Days.Add(new PlanningDayViewModel(
                    Upper(culture.DateTimeFormat.GetAbbreviatedDayName(day.DayOfWeek)).TrimEnd('.'),
                    day.Day.ToString(CultureInfo.InvariantCulture),
                    count == 0 ? L["planning.none"] : L.Format(count == 1 ? "planning.lessonOne" : "planning.lessons", count),
                    day == _day, day == DateTime.Today,
                    new RelayCommand(() => Pick(day))));
            }

            var lessons = Occupying(_day).ToList();
            _firstHour = Math.Min(8, lessons.Select(lesson => Minutes(lesson.StartsAt) / 60).DefaultIfEmpty(8).Min());
            _lastHour = Math.Max(18, lessons.Select(lesson => (Minutes(lesson.EndsAt) + 59) / 60).DefaultIfEmpty(18).Max());
            _firstHour = Math.Max(6, _firstHour);
            _lastHour = Math.Min(22, Math.Max(_firstHour + 1, _lastHour));
            Hours.Clear();
            for (var hour = _firstHour; hour < _lastHour; hour++)
            {
                Hours.Add(hour.ToString("00", CultureInfo.InvariantCulture) + ":00");
            }

            Rows.Clear();
            if (_byVehicle)
            {
                foreach (var vehicle in _vehicles.OrderBy(item => item.Brand).ThenBy(item => item.Model))
                {
                    Rows.Add(VehicleRow(vehicle, lessons.Where(lesson => lesson.VehicleId == vehicle.Id).ToList()));
                }
            }
            else
            {
                var own = OwnRowOnly ? Gate.Session?.InstructorId?.ToString() : null;
                foreach (var instructor in _instructors.Where(item => item.EmploymentStatus == "active" || lessons.Any(lesson => lesson.InstructorId == item.Id))
                    .Where(item => own == null || string.Equals(item.Id, own, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(item => item.FamilyName).ThenBy(item => item.GivenName))
                {
                    Rows.Add(InstructorRow(instructor, lessons.Where(lesson => lesson.InstructorId == instructor.Id).ToList()));
                }
            }

            var now = DateTime.Now;
            var nowMinutes = now.Hour * 60 + now.Minute;
            ShowNow = _day == DateTime.Today && nowMinutes >= _firstHour * 60 && nowMinutes < _lastHour * 60;
            NowColumn = ShowNow ? (nowMinutes - _firstHour * 60) / Quarter : 0;
            foreach (var name in new[]
            {
                nameof(WeekCaption), nameof(ByVehicle), nameof(ByInstructor), nameof(RowHeader), nameof(HourCount), nameof(QuarterCount),
                nameof(HasNoRows), nameof(NoRowsText), nameof(CanSchedule), nameof(CanSwitchView), nameof(ShowNow), nameof(NowColumn), nameof(HasPracticeDue), nameof(HasNoPracticeDue), nameof(HasExams)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private PlanningRowViewModel InstructorRow(InstructorRecord instructor, IReadOnlyList<LessonRecord> lessons)
        {
            var codes = CategoryCodes(instructor.CategoryIds);
            var row = new PlanningRowViewModel(Initial(instructor.GivenName) + " " + Title(instructor.FamilyName),
                codes.Length > 0 ? L.Format("planning.categories", codes) : "");
            var instructorId = instructor.Id;
            AddSlots(row, hour => OpenNew("", instructorId, "", hour));
            // Outside the weekly windows: shaded (a warning, never a block).
            var windows = instructor.Availability.Where(window => window.Weekday == LessonRules.Weekday(_day)).ToList();
            if (instructor.EmploymentStatus != "active")
            {
                row.Blocks.Add(Off(_firstHour * 60, _lastHour * 60, L["planning.inactive"]));
            }
            else if (instructor.Availability.Count > 0)
            {
                var free = windows.Select(window => (Start: FleetRules.Minutes(window.StartsAt) ?? 0, End: FleetRules.Minutes(window.EndsAt) ?? 0)).OrderBy(range => range.Start).ToList();
                var cursor = _firstHour * 60;
                foreach (var range in free)
                {
                    if (range.Start > cursor)
                    {
                        row.Blocks.Add(Off(cursor, Math.Min(range.Start, _lastHour * 60), L["planning.unavailable"]));
                    }

                    cursor = Math.Max(cursor, range.End);
                }

                if (cursor < _lastHour * 60)
                {
                    row.Blocks.Add(Off(cursor, _lastHour * 60, L["planning.unavailable"]));
                }
            }

            foreach (var lesson in lessons)
            {
                var detail = lesson.LessonType == LessonTypes.Theory ? L["lesson.type.theory"] : VehicleName(lesson.VehicleId);
                row.Blocks.Add(Block(lesson, CandidateShort(lesson), detail));
            }

            return row;
        }

        private PlanningRowViewModel VehicleRow(VehicleRecord vehicle, IReadOnlyList<LessonRecord> lessons)
        {
            var row = new PlanningRowViewModel((vehicle.Brand + " " + vehicle.Model).Trim(), vehicle.RegistrationNumber);
            var vehicleId = vehicle.Id;
            AddSlots(row, hour => OpenNew("", "", vehicleId, hour));
            if (vehicle.Status == "under_maintenance" || vehicle.Status == "unavailable")
            {
                row.Blocks.Add(Off(_firstHour * 60, _lastHour * 60, L["fleet.vehicle." + vehicle.Status]));
            }

            foreach (var lesson in lessons)
            {
                row.Blocks.Add(Block(lesson, CandidateShort(lesson), Initial(lesson.InstructorGivenName) + " " + Title(lesson.InstructorFamilyName)));
            }

            return row;
        }

        private void AddSlots(PlanningRowViewModel row, Action<int> book)
        {
            for (var hour = _firstHour; hour < _lastHour; hour++)
            {
                var at = hour;
                row.Slots.Add(new PlanningSlotViewModel((hour - _firstHour) * 4, 4,
                    L.Format("planning.bookAt", row.Name, at.ToString("00", CultureInfo.InvariantCulture) + ":00"),
                    Gate.Command(Permissions.ScheduleWrite, () => book(at))));
            }
        }

        private PlanningBlockViewModel Block(LessonRecord lesson, string title, string detail)
        {
            var start = Minutes(lesson.StartsAt);
            var end = Math.Max(start + Quarter, Minutes(lesson.EndsAt));
            var now = DateTime.Now;
            var nowMinutes = now.Hour * 60 + now.Minute;
            var kind = lesson.Status == LessonStatuses.Completed ? "done"
                : lesson.Status == LessonStatuses.CandidateAbsent || lesson.Status == LessonStatuses.InstructorAbsent ? "absent"
                : lesson.Status == LessonStatuses.Cancelled ? "cancelled"
                : _day == DateTime.Today && nowMinutes >= start && nowMinutes < end ? "now"
                : lesson.LessonType == LessonTypes.Theory ? "theory"
                : "practical";
            var note = kind == "done" ? L["planning.done"]
                : kind == "absent" ? L["lesson.status." + lesson.Status]
                : kind == "cancelled" ? L["lesson.status.cancelled"]
                : kind == "now" ? L["planning.now"]
                : "";
            var id = lesson.Id;
            return new PlanningBlockViewModel(Column(start), Span(start, end), title,
                string.Join(" · ", new[] { detail, note }.Where(part => part.Length > 0)),
                LessonRules.Clock(lesson.StartsAt) + " – " + LessonRules.Clock(lesson.EndsAt) + " · " + lesson.FamilyName + " " + lesson.GivenName,
                kind, true, new RelayCommand(() => OpenExisting(id)));
        }

        private PlanningBlockViewModel Off(int start, int end, string text)
        {
            return new PlanningBlockViewModel(Column(start), Span(start, end), text, "", text, "off", false, new RelayCommand(() => { }));
        }

        private int Column(int minutes)
        {
            return Math.Max(0, Math.Min(QuarterCount - 1, (minutes - _firstHour * 60) / Quarter));
        }

        private int Span(int start, int end)
        {
            var from = Column(start);
            var to = Math.Min(QuarterCount, (Math.Min(end, _lastHour * 60) - _firstHour * 60 + Quarter - 1) / Quarter);
            return Math.Max(1, to - from);
        }

        // ---- The dialog ----

        public bool IsDialogOpen
        {
            get => _dialogOpen;
            private set => SetProperty(ref _dialogOpen, value);
        }

        public bool IsExisting => _lessonId.Length > 0;

        /// <summary>Booking and moving lessons (manager, Accueil). Without it the dialog's fields are read-only.</summary>
        public bool CanSchedule => Gate.Allows(Permissions.ScheduleWrite);

        /// <summary>A Moniteur linked to its instructor record sees only its own row, by instructor.</summary>
        public bool OwnRowOnly => !CanSchedule && Gate.Session?.InstructorId != null;

        public bool CanSwitchView => !OwnRowOnly;

        /// <summary>Status and comments: whoever books, and a Moniteur on a lesson that is theirs (any lesson when not linked).</summary>
        public bool CanRecord => CanSchedule || (_lessonId.Length > 0 && Gate.Allows(Permissions.LessonsRecord) && IsOwnLesson(_instructorId));

        public bool CanSave => CanSchedule || CanRecord;

        public string DialogTitle => Upper(_lessonId.Length > 0 ? L["planning.dialog.edit"] : L["planning.dialog.new"]);

        public ObservableCollection<OptionViewModel> EnrolmentChoices { get; } = new ObservableCollection<OptionViewModel>();

        public string EnrolmentId
        {
            get => _enrolmentId;
            set
            {
                // A ComboBox writes null while its list is rebuilt: that is not a choice.
                if (value == null)
                {
                    return;
                }

                if (SetProperty(ref _enrolmentId, value))
                {
                    if (!_loadingDialog)
                    {
                        FillPeople();
                        if (_lessonId.Length == 0)
                        {
                            SetEndFromLength();
                        }
                    }

                    OnPropertyChanged(nameof(ProgressText));
                    OnPropertyChanged(nameof(HasEnrolment));
                    Check();
                }
            }
        }

        public bool HasEnrolment => _enrolmentId.Length > 0;

        /// <summary>"Pratique 9 h / 30 h · code 30 h / 30 h".</summary>
        public string ProgressText
        {
            get
            {
                var option = Enrolment();
                if (option == null)
                {
                    return "";
                }

                var progress = _lessons.Progress(option.Id);
                return L.Format("planning.progress", HoursText(progress.PracticalMinutes), HoursText(progress.PracticalRequired), HoursText(progress.TheoryMinutes), HoursText(progress.TheoryRequired));
            }
        }

        public string LessonType
        {
            get => _lessonType;
            set
            {
                if (SetProperty(ref _lessonType, value ?? LessonTypes.Practical))
                {
                    OnPropertyChanged(nameof(IsPractical));
                    OnPropertyChanged(nameof(IsTheory));
                    Check();
                }
            }
        }

        public bool IsPractical => _lessonType == LessonTypes.Practical;

        public bool IsTheory => _lessonType == LessonTypes.Theory;

        public ObservableCollection<OptionViewModel> InstructorChoices { get; } = new ObservableCollection<OptionViewModel>();

        public string InstructorId
        {
            get => _instructorId;
            set
            {
                if (value != null && SetProperty(ref _instructorId, value))
                {
                    Check();
                }
            }
        }

        public ObservableCollection<OptionViewModel> VehicleChoices { get; } = new ObservableCollection<OptionViewModel>();

        public string VehicleId
        {
            get => _vehicleId;
            set
            {
                if (value != null && SetProperty(ref _vehicleId, value))
                {
                    Check();
                }
            }
        }

        public string LessonDate
        {
            get => _date;
            set
            {
                if (SetProperty(ref _date, value ?? ""))
                {
                    Check();
                }
            }
        }

        public string StartsAt
        {
            get => _start;
            set
            {
                if (SetProperty(ref _start, value ?? ""))
                {
                    Check();
                }
            }
        }

        public string EndsAt
        {
            get => _end;
            set
            {
                if (SetProperty(ref _end, value ?? ""))
                {
                    Check();
                }
            }
        }

        public ObservableCollection<OptionViewModel> StatusChoices { get; } = new ObservableCollection<OptionViewModel>();

        public string Status
        {
            get => _status;
            set
            {
                if (value != null)
                {
                    SetProperty(ref _status, value);
                }
            }
        }

        public string Comments
        {
            get => _comments;
            set => SetProperty(ref _comments, value ?? "");
        }

        /// <summary>Who is already taken at that time, or "Aucun conflit".</summary>
        public string CheckText { get; private set; } = "";

        public bool HasCheck => CheckText.Length > 0;

        /// <summary>red (a booking clash: saving will be refused), amber (outside hours: a warning) or blue (all free).</summary>
        public string CheckTone { get; private set; } = "";

        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasError));
                }
            }
        }

        public bool HasError => _error.Length > 0;

        private void OpenNew(string enrolmentId, string instructorId, string vehicleId, int hour)
        {
            _loadingDialog = true;
            _lessonId = "";
            FillEnrolments();
            _enrolmentId = enrolmentId;
            _lessonType = LessonTypes.Practical;
            _date = _day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            _start = hour.ToString("00", CultureInfo.InvariantCulture) + ":00";
            _end = (hour + 1).ToString("00", CultureInfo.InvariantCulture) + ":00";
            _status = LessonStatuses.Scheduled;
            _comments = "";
            FillPeople();
            if (instructorId.Length > 0 && InstructorChoices.Any(option => option.Id == instructorId))
            {
                _instructorId = instructorId;
            }

            if (vehicleId.Length > 0 && VehicleChoices.Any(option => option.Id == vehicleId))
            {
                _vehicleId = vehicleId;
            }

            SetEndFromLength();
            _loadingDialog = false;
            Error = "";
            OpenDialog();
        }

        private void OpenExisting(string id)
        {
            var lesson = _lessons.Open(id);
            _loadingDialog = true;
            _lessonId = lesson.Id;
            FillEnrolments();
            if (EnrolmentChoices.All(option => option.Id != lesson.EnrolmentId))
            {
                EnrolmentChoices.Add(new OptionViewModel(lesson.EnrolmentId, lesson.PublicCode + " · " + lesson.FamilyName + " " + lesson.GivenName));
            }

            _enrolmentId = lesson.EnrolmentId;
            _lessonType = lesson.LessonType;
            _date = LessonRules.DisplayDate(lesson.StartsAt);
            _start = LessonRules.Clock(lesson.StartsAt);
            _end = LessonRules.Clock(lesson.EndsAt);
            _status = lesson.Status;
            _comments = lesson.Comments;
            FillPeople(lesson.InstructorId, lesson.VehicleId);
            _instructorId = lesson.InstructorId;
            _vehicleId = lesson.VehicleId;
            _loadingDialog = false;
            Error = "";
            OpenDialog();
        }

        private void OpenDialog()
        {
            if (StatusChoices.Count == 0)
            {
                FillStatuses();
            }

            foreach (var name in new[]
            {
                nameof(IsExisting), nameof(DialogTitle), nameof(EnrolmentId), nameof(HasEnrolment), nameof(ProgressText), nameof(LessonType), nameof(IsPractical),
                nameof(IsTheory), nameof(InstructorId), nameof(VehicleId), nameof(LessonDate), nameof(StartsAt), nameof(EndsAt), nameof(Status), nameof(Comments),
                nameof(CanSchedule), nameof(CanRecord), nameof(CanSave)
            })
            {
                OnPropertyChanged(name);
            }

            Check();
            IsDialogOpen = true;
        }

        /// <summary>Built once (and again on a language change), so the list is never empty under a chosen status.</summary>
        private void FillStatuses()
        {
            var status = _status;
            StatusChoices.Clear();
            foreach (var choice in new[] { LessonStatuses.Scheduled, LessonStatuses.Completed, LessonStatuses.CandidateAbsent, LessonStatuses.InstructorAbsent, LessonStatuses.Cancelled })
            {
                StatusChoices.Add(new OptionViewModel(choice, L["lesson.status." + choice]));
            }

            _status = status;
            OnPropertyChanged(nameof(Status));
        }

        private void FillEnrolments()
        {
            EnrolmentChoices.Clear();
            foreach (var option in _enrolments)
            {
                var name = L.Language == "ar" && option.ArabicFamilyName.Length > 0
                    ? option.ArabicFamilyName + " " + option.ArabicGivenName
                    : option.FamilyName.ToUpperInvariant() + " " + option.GivenName;
                EnrolmentChoices.Add(new OptionViewModel(option.Id, name + " · " + option.PublicCode + " · " + option.CategoryCode));
            }
        }

        /// <summary>Instructors and vehicles allowed for the candidate's category (a vehicle in repair only if already on the lesson).</summary>
        private void FillPeople(string keepInstructor = "", string keepVehicle = "")
        {
            var categoryId = Enrolment()?.CategoryId ?? "";
            var instructor = keepInstructor.Length > 0 ? keepInstructor : _instructorId;
            var vehicle = keepVehicle.Length > 0 ? keepVehicle : _vehicleId;
            InstructorChoices.Clear();
            foreach (var item in _instructors.Where(item => (categoryId.Length == 0 || item.CategoryIds.Contains(categoryId)) && (item.EmploymentStatus == "active" || item.Id == instructor)))
            {
                InstructorChoices.Add(new OptionViewModel(item.Id, Initial(item.GivenName) + " " + Title(item.FamilyName)));
            }

            VehicleChoices.Clear();
            foreach (var item in _vehicles.Where(item => (categoryId.Length == 0 || item.CategoryIds.Contains(categoryId))
                && (item.Id == vehicle || (item.Status != "under_maintenance" && item.Status != "unavailable"))))
            {
                VehicleChoices.Add(new OptionViewModel(item.Id, (item.Brand + " " + item.Model).Trim() + " · " + item.RegistrationNumber));
            }

            _instructorId = InstructorChoices.Any(option => option.Id == instructor) ? instructor : InstructorChoices.Select(option => option.Id).FirstOrDefault() ?? "";
            _vehicleId = VehicleChoices.Any(option => option.Id == vehicle) ? vehicle : VehicleChoices.Select(option => option.Id).FirstOrDefault() ?? "";
            OnPropertyChanged(nameof(InstructorId));
            OnPropertyChanged(nameof(VehicleId));
        }

        /// <summary>A new lesson lasts the programme's lesson length.</summary>
        private void SetEndFromLength()
        {
            var option = Enrolment();
            if (option != null && FleetRules.Minutes(_start) is int start)
            {
                var end = Math.Min(start + Math.Max(option.LessonMinutes, Quarter), 23 * 60 + 45);
                _end = (end / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (end % 60).ToString("00", CultureInfo.InvariantCulture);
                OnPropertyChanged(nameof(EndsAt));
            }
        }

        /// <summary>Says, while the dialog is filled, who is already taken at that time.</summary>
        private void Check()
        {
            if (_loadingDialog)
            {
                return;
            }

            CheckText = "";
            CheckTone = "";
            var option = Enrolment();
            var start = FleetRules.Minutes(_start);
            var end = FleetRules.Minutes(_end);
            if (option != null && start is int from && end is int to && to > from
                && DateTime.TryParseExact(_date.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                var others = (WeekStart(day) == WeekStart(_day) ? _week : _lessons.Lessons(day, false))
                    .Where(lesson => lesson.Id != _lessonId && LessonStatuses.OccupiesSlot(lesson.Status)
                        && lesson.StartsAt.StartsWith(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), StringComparison.Ordinal)
                        && Minutes(lesson.StartsAt) < to && Minutes(lesson.EndsAt) > from)
                    .ToList();
                var clashes = new List<string>();
                foreach (var lesson in others.Where(lesson => lesson.InstructorId == _instructorId))
                {
                    clashes.Add(L.Format("planning.clash.instructor", Clock(lesson), CandidateShort(lesson)));
                }

                if (IsPractical)
                {
                    foreach (var lesson in others.Where(lesson => _vehicleId.Length > 0 && lesson.VehicleId == _vehicleId))
                    {
                        clashes.Add(L.Format("planning.clash.vehicle", Clock(lesson), Initial(lesson.InstructorGivenName) + " " + Title(lesson.InstructorFamilyName)));
                    }
                }

                foreach (var lesson in others.Where(lesson => lesson.CandidateId == option.CandidateId))
                {
                    clashes.Add(L.Format("planning.clash.candidate", Clock(lesson)));
                }

                var instructor = _instructors.FirstOrDefault(item => item.Id == _instructorId);
                var outside = instructor != null && instructor.Availability.Count > 0
                    && !instructor.Availability.Any(window => window.Weekday == LessonRules.Weekday(day)
                        && FleetRules.Minutes(window.StartsAt) <= from && FleetRules.Minutes(window.EndsAt) >= to);
                if (clashes.Count > 0)
                {
                    CheckText = string.Join("\n", clashes);
                    CheckTone = "red";
                }
                else if (outside)
                {
                    CheckText = L["planning.outsideHours"];
                    CheckTone = "amber";
                }
                else
                {
                    CheckText = L["planning.allFree"];
                    CheckTone = "blue";
                }
            }

            OnPropertyChanged(nameof(CheckText));
            OnPropertyChanged(nameof(HasCheck));
            OnPropertyChanged(nameof(CheckTone));
        }

        private static bool IsOwnLesson(string instructorId)
        {
            var own = Gate.Session?.InstructorId;
            return own == null || string.Equals(own.Value.ToString(), instructorId, StringComparison.OrdinalIgnoreCase);
        }

        private void Save()
        {
            if (!CanSchedule)
            {
                RecordOnly();
                return;
            }

            var result = _lessons.Save(_lessonId, new LessonDraft
            {
                EnrolmentId = _enrolmentId,
                InstructorId = _instructorId,
                VehicleId = IsPractical ? _vehicleId : "",
                LessonType = _lessonType,
                Status = _lessonId.Length == 0 ? LessonStatuses.Scheduled : _status,
                LessonDate = _date.Trim(),
                StartsAt = _start.Trim(),
                EndsAt = _end.Trim(),
                Comments = _comments.Trim()
            }, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            if (result.Errors.Count > 0)
            {
                Error = string.Join(" ", result.Errors.Distinct().Select(key => L[key]));
                return;
            }

            IsDialogOpen = false;
            if (DateTime.TryParseExact(_date.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                _day = day;
            }

            Refresh();
            ShowToast(result.Warnings.Count > 0 ? L["shell.saved"] + " · " + string.Join(" ", result.Warnings.Select(key => L[key])) : L["shell.saved"]);
        }

        /// <summary>A Moniteur saves the status and the comment only: the rest is taken back from the stored lesson.</summary>
        private void RecordOnly()
        {
            if (_lessonId.Length == 0)
            {
                return;
            }

            var lesson = _lessons.Open(_lessonId);
            if (!Gate.Allows(Permissions.LessonsRecord) || !IsOwnLesson(lesson.InstructorId))
            {
                return;
            }

            var result = _lessons.Save(_lessonId, new LessonDraft
            {
                EnrolmentId = lesson.EnrolmentId,
                InstructorId = lesson.InstructorId,
                VehicleId = lesson.VehicleId,
                LessonType = lesson.LessonType,
                Status = _status,
                LessonDate = LessonRules.DisplayDate(lesson.StartsAt),
                StartsAt = LessonRules.Clock(lesson.StartsAt),
                EndsAt = LessonRules.Clock(lesson.EndsAt),
                Comments = _comments.Trim()
            }, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            if (result.Errors.Count > 0)
            {
                Error = string.Join(" ", result.Errors.Distinct().Select(key => L[key]));
                return;
            }

            IsDialogOpen = false;
            Refresh();
            ShowToast(L["shell.saved"]);
        }

        // ---- Helpers ----

        private EnrolmentOption? Enrolment()
        {
            return _enrolments.FirstOrDefault(option => option.Id == _enrolmentId);
        }

        private IEnumerable<LessonRecord> Shown(DateTime day)
        {
            var prefix = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return _week.Where(lesson => lesson.StartsAt.StartsWith(prefix, StringComparison.Ordinal));
        }

        /// <summary>The day's lessons that take a slot (planned or given); absences show too, cancelled ones do not.</summary>
        private IEnumerable<LessonRecord> Occupying(DateTime day)
        {
            return Shown(day).Where(lesson => lesson.Status != LessonStatuses.Cancelled);
        }

        private string PracticeDetail(PracticeDue due)
        {
            var parts = new List<string>();
            if (due.RemainingMinutes is int remaining)
            {
                parts.Add(L.Format("planning.remaining", HoursText(remaining)));
            }

            if (due.LastPracticalOn.Length == 0)
            {
                parts.Add(L["planning.noPracticeYet"]);
            }
            else if (DateTime.TryParseExact(due.LastPracticalOn, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var last))
            {
                var days = (DateTime.Today - last).Days;
                parts.Add(days <= 0 ? L["planning.lastToday"] : L.Format("planning.lastDaysAgo", days));
            }

            return string.Join(" · ", parts);
        }

        private string CategoryCodes(IEnumerable<string> categoryIds)
        {
            var codes = _programmes().GroupBy(programme => programme.CategoryId).ToDictionary(group => group.Key, group => group.First().CategoryCode);
            return string.Join(", ", categoryIds.Select(id => codes.TryGetValue(id, out var code) ? code : "").Where(code => code.Length > 0).Distinct());
        }

        private string VehicleName(string vehicleId)
        {
            var vehicle = _vehicles.FirstOrDefault(item => item.Id == vehicleId);
            return vehicle == null ? "" : vehicle.Model.Length > 0 ? vehicle.Model : vehicle.Brand;
        }

        private string HoursText(int minutes)
        {
            return minutes % 60 == 0
                ? L.Format("planning.hours", minutes / 60)
                : L.Format("planning.hoursMinutes", minutes / 60, (minutes % 60).ToString("00", CultureInfo.InvariantCulture));
        }

        private static string CandidateShort(LessonRecord lesson)
        {
            return Initial(lesson.GivenName) + " " + Title(lesson.FamilyName);
        }

        private static string Clock(LessonRecord lesson)
        {
            return LessonRules.Clock(lesson.StartsAt) + "–" + LessonRules.Clock(lesson.EndsAt);
        }

        private static string Initial(string name)
        {
            var trimmed = (name ?? "").Trim();
            return trimmed.Length == 0 ? "" : char.ToUpperInvariant(trimmed[0]) + ".";
        }

        /// <summary>BENALI → Benali.</summary>
        private static string Title(string name)
        {
            var trimmed = (name ?? "").Trim();
            return trimmed.Length == 0 ? "" : CultureInfo.GetCultureInfo("fr-FR").TextInfo.ToTitleCase(trimmed.ToLowerInvariant());
        }

        private static int Minutes(string startsAt)
        {
            return FleetRules.Minutes(LessonRules.Clock(startsAt)) ?? 0;
        }

        private static DateTime WeekStart(DateTime day)
        {
            return day.Date.AddDays(-LessonRules.Weekday(day));
        }

        private int NextHour()
        {
            return _day == DateTime.Today ? Math.Min(20, Math.Max(8, DateTime.Now.Hour + 1)) : 8;
        }

        private string LongDay(string iso)
        {
            return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day.ToString("dddd d", Culture())
                : iso;
        }

        private string Upper(string text)
        {
            return text.ToUpper(Culture());
        }

        private CultureInfo Culture()
        {
            return CultureInfo.GetCultureInfo(L.Language == "ar" ? "ar-DZ" : "fr-FR");
        }

        private void ShowToast(string text)
        {
            Toast = text;
            _toastTimer.Stop();
            _toastTimer.Start();
        }
    }

    public sealed class PlanningDayViewModel
    {
        public PlanningDayViewModel(string name, string number, string count, bool isSelected, bool isToday, RelayCommand command)
        {
            Name = name;
            Number = number;
            Count = count;
            IsSelected = isSelected;
            IsToday = isToday;
            Command = command;
        }

        public string Name { get; }

        public string Number { get; }

        public string Count { get; }

        public bool IsSelected { get; }

        public bool IsToday { get; }

        public RelayCommand Command { get; }
    }

    /// <summary>One instructor or vehicle: its "+" slots, then its lessons and unavailable stretches on quarter-hour columns.</summary>
    public sealed class PlanningRowViewModel
    {
        public PlanningRowViewModel(string name, string sub)
        {
            Name = name;
            Sub = sub;
        }

        public string Name { get; }

        public string Sub { get; }

        public ObservableCollection<PlanningSlotViewModel> Slots { get; } = new ObservableCollection<PlanningSlotViewModel>();

        public ObservableCollection<PlanningBlockViewModel> Blocks { get; } = new ObservableCollection<PlanningBlockViewModel>();
    }

    public sealed class PlanningSlotViewModel
    {
        public PlanningSlotViewModel(int column, int span, string label, RelayCommand command)
        {
            Column = column;
            Span = span;
            Label = label;
            Command = command;
        }

        public int Column { get; }

        public int Span { get; }

        public string Label { get; }

        public RelayCommand Command { get; }
    }

    public sealed class PlanningBlockViewModel
    {
        public PlanningBlockViewModel(int column, int span, string title, string detail, string tooltip, string kind, bool isLesson, RelayCommand command)
        {
            Column = column;
            Span = span;
            Title = title;
            Detail = detail;
            Tooltip = tooltip;
            Kind = kind;
            IsLesson = isLesson;
            Command = command;
        }

        public int Column { get; }

        public int Span { get; }

        public string Title { get; }

        public string Detail { get; }

        public string Tooltip { get; }

        /// <summary>practical, theory, now, done, absent, cancelled or off.</summary>
        public string Kind { get; }

        /// <summary>A lesson opens the dialog; an unavailable stretch lets clicks through to the slots.</summary>
        public bool IsLesson { get; }

        public RelayCommand Command { get; }
    }

    public sealed class PracticeDueViewModel
    {
        public PracticeDueViewModel(string name, string detail, RelayCommand proposeCommand, RelayCommand openCommand)
        {
            Name = name;
            Detail = detail;
            ProposeCommand = proposeCommand;
            OpenCommand = openCommand;
        }

        public string Name { get; }

        public string Detail { get; }

        public RelayCommand ProposeCommand { get; }

        public RelayCommand OpenCommand { get; }
    }

    public sealed class ExamDayViewModel
    {
        public ExamDayViewModel(string title, string lines, string centre)
        {
            Title = title;
            Lines = lines;
            Centre = centre;
        }

        public string Title { get; }

        public string Lines { get; }

        public string Centre { get; }

        public bool HasCentre => Centre.Length > 0;
    }
}
