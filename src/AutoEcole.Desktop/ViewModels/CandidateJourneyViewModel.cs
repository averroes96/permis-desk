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
    /// The journey on the overview tab of the candidate file, for the enrolment the file shows: the phase stepper,
    /// the next step (enrol in a session, record the result), the file, balance, last exam and delegation cards,
    /// and the exam history.
    /// </summary>
    public sealed class CandidateJourneyViewModel : ObservableObject
    {
        private static readonly string[] OpenStatuses = { "draft", "active", "training_complete", "exam_ready", "suspended" };

        private readonly ExamEditor _exams;
        private readonly ExamSessionEditor _sessions;
        private readonly CandidateEditor _candidates;
        private readonly LedgerEditor _ledger;
        private readonly Func<Guid?> _currentUser;
        private CandidateFile? _file;
        private string _enrolmentId = "";
        private long _balanceMinor;
        private bool _requirePaid;
        private Dictionary<string, IReadOnlyList<ExamRecord>> _attempts = new Dictionary<string, IReadOnlyList<ExamRecord>>();
        private IReadOnlyList<ExamSessionSummary> _upcoming = Array.Empty<ExamSessionSummary>();
        private string _error = "";

        public CandidateJourneyViewModel(Localizer localizer, ExamEditor exams, ExamSessionEditor sessions, CandidateEditor candidates, LedgerEditor ledger, Func<Guid?> currentUser)
        {
            L = localizer;
            _exams = exams;
            _sessions = sessions;
            _candidates = candidates;
            _ledger = ledger;
            _currentUser = currentUser;
        }

        /// <summary>Raised after an action changed the file: the shell reloads the candidate.</summary>
        public event EventHandler? Changed;

        /// <summary>Raised with a short confirmation for the shell's toast.</summary>
        public event EventHandler<string>? Notify;

        /// <summary>"Encaisser" on the balance card; carries the enrolment id.</summary>
        public event EventHandler<string>? PayRequested;

        public Localizer L { get; }

        public ObservableCollection<EnrolmentJourneyViewModel> Enrolments { get; } = new ObservableCollection<EnrolmentJourneyViewModel>();

        public bool HasEnrolments => Enrolments.Count > 0;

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

        /// <summary>Shows one enrolment of the file (the one picked in the file header).</summary>
        public void Load(CandidateFile file, string enrolmentId)
        {
            _file = file;
            _enrolmentId = enrolmentId;
            _attempts = file.Enrolments.Where(enrolment => enrolment.Id == enrolmentId)
                .ToDictionary(enrolment => enrolment.Id, enrolment => _exams.Attempts(enrolment.Id));
            _balanceMinor = enrolmentId.Length == 0 ? 0 : _ledger.Statement(enrolmentId).BalanceMinor;
            var today = Today();
            _upcoming = _sessions.Sessions(today)
                .Where(session => ExamSessionRules.IsOpen(session, today))
                .OrderBy(session => session.ExamOn, StringComparer.Ordinal)
                .ToList();
            _requirePaid = _sessions.Settings().RequirePaid;
            Error = "";
            Rebuild();
        }

        public void Clear()
        {
            _file = null;
            _enrolmentId = "";
            _attempts = new Dictionary<string, IReadOnlyList<ExamRecord>>();
            Error = "";
            Rebuild();
        }

        /// <summary>Rebuilds the labels after a language switch, from what is already loaded.</summary>
        public void Relabel()
        {
            Rebuild();
        }

        private void Rebuild()
        {
            var typed = Enrolments.ToDictionary(card => card.EnrolmentId, card => card);
            Enrolments.Clear();
            if (_file != null)
            {
                foreach (var enrolment in _file.Enrolments.Where(item => item.Id == _enrolmentId))
                {
                    var attempts = _attempts.TryGetValue(enrolment.Id, out var found) ? found : Array.Empty<ExamRecord>();
                    var card = Card(enrolment, CandidateJourneyRules.Build(enrolment, attempts));
                    if (typed.TryGetValue(enrolment.Id, out var previous))
                    {
                        // Keep what was typed in the delegation fields across a language switch.
                        card.DelegationNumber = previous.DelegationNumber;
                        card.DelegationDate = previous.DelegationDate;
                        card.SchoolRegisteredDate = previous.SchoolRegisteredDate;
                    }

                    Enrolments.Add(card);
                }
            }

            OnPropertyChanged(nameof(HasEnrolments));
        }

        private EnrolmentJourneyViewModel Card(EnrolmentRecord enrolment, CandidateJourney journey)
        {
            var open = OpenStatuses.Contains(enrolment.Status);
            var phase = journey.Phase;
            var next = Phases.After(phase);
            var nextLabel = next == Phases.Licensed ? L["journey.step.licensed"] : L["exam.type." + next];
            var mandatory = enrolment.Documents.Where(document => document.Mandatory).ToList();
            var missing = mandatory.Count(document => document.Status != DocumentStatuses.Validated);
            var session = ExamSessionRules.OpenFor(_upcoming, enrolment.CategoryCode, Today()).FirstOrDefault();
            var pending = journey.PendingExam;
            var enrolmentId = enrolment.Id;
            // No licence without full payment: the circulation exam always needs the account settled, the others by setting.
            var paymentBlocks = _balanceMinor > 0 && (_requirePaid || phase == Phases.Circulation);
            var examDayCame = pending != null && string.CompareOrdinal(pending.ExamOn, Today()) <= 0;
            var card = new EnrolmentJourneyViewModel
            {
                EnrolmentId = enrolmentId,
                Title = L.Format("journey.title", enrolment.PublicCode, enrolment.CategoryCode),
                PhasePlate = journey.IsLicensed
                    ? L["phase.licensed"]
                    : L.Format("journey.phasePlate", ExamTypes.All.ToList().IndexOf(phase) + 1, L["exam.type." + phase]),
                IsClosed = !open && !journey.IsLicensed,
                ClosedText = L["journey.closed"],
                InProgress = open && !journey.IsLicensed,
                IsLicensed = journey.IsLicensed,
                LicensedText = journey.Steps[4].Date.Length > 0
                    ? L.Format("journey.licensedOn", Display(journey.Steps[4].Date))
                    : L["phase.licensed"],
                NextTitle = journey.IsLicensed ? "" : L.Format("journey.nextExam", L["exam.type." + phase]),
                IsRegistered = pending != null,
                RegisteredText = pending == null ? "" : L.Format("journey.registered", Display(pending.ExamOn), pending.CentreName),
                AdmitLabel = L.Format("journey.admit", nextLabel),
                IsBlocked = pending == null && (missing > 0 || paymentBlocks),
                BlockedText = missing > 0
                    ? L.Format("journey.blocked", missing)
                    : L.Format(phase == Phases.Circulation ? "journey.blockedLicence" : "journey.blockedBalance", Money(_balanceMinor)),
                BlockedByBalance = pending == null && missing == 0 && paymentBlocks,
                CanRecord = pending != null && examDayCame,
                CanWithdraw = pending != null && !examDayCame,
                CanEnrol = pending == null && missing == 0 && !paymentBlocks && session != null,
                EnrolLabel = session == null ? "" : L.Format("journey.enrol", Display(session.ExamOn), session.CentreName),
                HasNoSession = pending == null && missing == 0 && !paymentBlocks && session == null,
                SkipLabel = L.Format("journey.skip", nextLabel),
                DocumentsText = L.Format("journey.documents", mandatory.Count - missing, mandatory.Count),
                DocumentsComplete = missing == 0,
                LastExamText = journey.LastExam == null
                    ? L["journey.noExam"]
                    : L.Format("journey.lastExam", L["exam.type." + journey.LastExam.ExamType], Display(journey.LastExam.ExamOn)),
                LastResultKey = journey.LastExam == null ? "" : journey.LastExam.Result,
                LastResultText = journey.LastExam == null ? "" : L["exam.result." + journey.LastExam.Result],
                HasLastExam = journey.LastExam != null,
                AttemptsText = L.Format("journey.attempts", journey.AttemptCount),
                DelegationNumber = enrolment.DelegationFileNumber,
                DelegationDate = Display(enrolment.DelegationFiledOn),
                SchoolRegisteredDate = Display(enrolment.SchoolRegisteredOn),
                SchoolRegisteredHint = L.Format("dossier.schoolRegisteredHint", Display(_file?.CreatedOn ?? "")),
                BalanceText = _balanceMinor > 0 ? Money(_balanceMinor) : L["board.paid"],
                HasBalanceDue = _balanceMinor > 0
            };

            for (var i = 0; i < journey.Steps.Count; i++)
            {
                card.Steps.Add(Step(journey.Steps, i));
            }

            foreach (var exam in journey.History)
            {
                card.History.Add(new ExamHistoryRowViewModel(
                    Display(exam.ExamOn),
                    L["exam.type." + exam.ExamType],
                    exam.CentreName.Length > 0 ? exam.CentreName : "—",
                    exam.Result,
                    L["exam.result." + exam.Result]));
            }

            if (pending != null)
            {
                var examinationId = pending.Id;
                card.PassCommand = Gate.Command(Permissions.ExamsManage, () => Record(examinationId, ExamResults.Passed, next));
                card.FailCommand = Gate.Command(Permissions.ExamsManage, () => Record(examinationId, ExamResults.Failed, next));
                card.AbsentCommand = Gate.Command(Permissions.ExamsManage, () => Record(examinationId, ExamResults.Absent, next));
                card.WithdrawCommand = Gate.Command(Permissions.ExamsManage, () => Withdraw(examinationId));
            }

            if (session != null)
            {
                var sessionId = session.Id;
                var examOn = session.ExamOn;
                card.EnrolCommand = Gate.Command(Permissions.ExamsManage, () => Enrol(sessionId, examOn, enrolmentId));
            }

            card.SkipCommand = Gate.Command(Permissions.PhaseOverride, () => Skip(enrolmentId, next));
            card.SaveDelegationCommand = Gate.Command(Permissions.CandidatesWrite, () => SaveDelegation(card));
            card.PayCommand = Gate.Command(Permissions.FinanceWrite, () => PayRequested?.Invoke(this, enrolmentId));
            return card;
        }

        private JourneyStepViewModel Step(IReadOnlyList<JourneyStep> steps, int index)
        {
            var step = steps[index];
            string label;
            string sub;
            if (step.Key == JourneySteps.Registration)
            {
                label = L["journey.step.registration"];
                sub = Display(step.Date);
            }
            else if (step.Key == JourneySteps.Licensed)
            {
                label = L["journey.step.licensed"];
                sub = step.State == StepStates.Done
                    ? (step.Date.Length > 0 ? L.Format("journey.obtainedOn", Display(step.Date)) : L["journey.obtained"])
                    : L["journey.upcoming"];
            }
            else
            {
                label = index.ToString(CultureInfo.InvariantCulture) + " · " + L["exam.type." + step.Key];
                sub = step.State == StepStates.Done
                    ? (step.Date.Length > 0 ? L.Format("journey.passedOn", Display(step.Date)) : L["journey.passed"])
                    : step.State == StepStates.Current
                        ? L.Format("journey.inProgress", step.Attempts)
                        : L["journey.upcoming"];
            }

            var badge = step.State == StepStates.Done
                ? "✓"
                : step.Key == JourneySteps.Licensed ? "P" : index.ToString(CultureInfo.InvariantCulture);
            var reached = new Func<JourneyStep, bool>(item => item.State != StepStates.Upcoming);
            return new JourneyStepViewModel
            {
                Badge = badge,
                Label = label,
                Sub = sub,
                State = step.State,
                LeftLine = index == 0 ? "none" : steps[index - 1].State == StepStates.Done && reached(step) ? "done" : "todo",
                RightLine = index == steps.Count - 1 ? "none" : step.State == StepStates.Done && reached(steps[index + 1]) ? "done" : "todo"
            };
        }

        private void Record(string examinationId, string result, string next)
        {
            var saved = _sessions.RecordResult(examinationId, result, Now());
            if (Failed(saved.Errors))
            {
                return;
            }

            var name = Name();
            Done(result != ExamResults.Passed
                ? L.Format("sessions.toast.result", name, L["exam.result." + result])
                : next == Phases.Licensed
                    ? L.Format("board.toast.licensed", name)
                    : L.Format("board.toast.advanced", name, L["exam.type." + next]));
        }

        private void Withdraw(string examinationId)
        {
            var saved = _sessions.Withdraw(examinationId, Now());
            if (Failed(saved.Errors))
            {
                return;
            }

            Done(L.Format("sessions.toast.withdrawn", Name()));
        }

        private void Enrol(string sessionId, string examOn, string enrolmentId)
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            var saved = _sessions.Enrol(sessionId, enrolmentId, user.Value, Today(), Now());
            if (Failed(saved.Errors))
            {
                return;
            }

            var message = L.Format("board.toast.enrolled", 1, Display(examOn));
            if (_file != null && CandidatesBoardViewModel.ArabicNameMissing(_file.ArabicFamilyName, _file.ArabicGivenName))
            {
                message += " · " + L["exam.arabicMissing"];
            }

            Done(message);
        }

        private void Skip(string enrolmentId, string next)
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            if (Failed(_exams.SetPhase(enrolmentId, next, user.Value, Now())))
            {
                return;
            }

            Done(next == Phases.Licensed
                ? L.Format("board.toast.licensed", Name())
                : L.Format("board.toast.advanced", Name(), L["exam.type." + next]));
        }

        private void SaveDelegation(EnrolmentJourneyViewModel card)
        {
            if (Failed(_candidates.SetEnrolmentDates(card.EnrolmentId, card.DelegationNumber, card.DelegationDate, card.SchoolRegisteredDate, Now())))
            {
                return;
            }

            Done(L["shell.saved"]);
        }

        private bool Failed(IReadOnlyCollection<string> errors)
        {
            Error = string.Join(" ", errors.Select(key => L[key]));
            return errors.Count > 0;
        }

        private void Done(string message)
        {
            Notify?.Invoke(this, message);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private string Name()
        {
            return _file == null ? "" : _file.FamilyName + " " + _file.GivenName;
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

        private string Money(long minor)
        {
            return LedgerRules.FormatDinars(minor) + " " + L["ledger.currency"];
        }
    }

    public sealed class EnrolmentJourneyViewModel : ObservableObject
    {
        private static readonly RelayCommand Nothing = new RelayCommand(() => { });
        private string _delegationNumber = "";
        private string _delegationDate = "";
        private string _schoolRegisteredDate = "";

        public string EnrolmentId { get; set; } = "";

        public string Title { get; set; } = "";

        public string PhasePlate { get; set; } = "";

        public ObservableCollection<JourneyStepViewModel> Steps { get; } = new ObservableCollection<JourneyStepViewModel>();

        public bool InProgress { get; set; }

        public bool IsLicensed { get; set; }

        public string LicensedText { get; set; } = "";

        /// <summary>Enrolment closed without a licence (archived, cancelled…): shown read-only.</summary>
        public bool IsClosed { get; set; }

        public string ClosedText { get; set; } = "";

        public string NextTitle { get; set; } = "";

        public bool IsRegistered { get; set; }

        public bool IsNotRegistered => !IsRegistered;

        public string RegisteredText { get; set; } = "";

        public string AdmitLabel { get; set; } = "";

        public bool IsBlocked { get; set; }

        public string BlockedText { get; set; } = "";

        public bool CanEnrol { get; set; }

        public string EnrolLabel { get; set; } = "";

        public bool HasNoSession { get; set; }

        public string SkipLabel { get; set; } = "";

        public string DocumentsText { get; set; } = "";

        public bool DocumentsComplete { get; set; }

        public string LastExamText { get; set; } = "";

        public bool HasLastExam { get; set; }

        /// <summary>passed, failed or absent: drives the plate colour.</summary>
        public string LastResultKey { get; set; } = "";

        public string LastResultText { get; set; } = "";

        public string AttemptsText { get; set; } = "";

        public string DelegationNumber
        {
            get => _delegationNumber;
            set => SetProperty(ref _delegationNumber, value ?? "");
        }

        /// <summary>dd/MM/yyyy as typed.</summary>
        public string DelegationDate
        {
            get => _delegationDate;
            set => SetProperty(ref _delegationDate, value ?? "");
        }

        /// <summary>dd/MM/yyyy as typed; empty means the file's creation day (Annex 04).</summary>
        public string SchoolRegisteredDate
        {
            get => _schoolRegisteredDate;
            set => SetProperty(ref _schoolRegisteredDate, value ?? "");
        }

        public string SchoolRegisteredHint { get; set; } = "";

        public ObservableCollection<ExamHistoryRowViewModel> History { get; } = new ObservableCollection<ExamHistoryRowViewModel>();

        public bool HasHistory => History.Count > 0;

        public RelayCommand PassCommand { get; set; } = Nothing;

        public RelayCommand FailCommand { get; set; } = Nothing;

        public RelayCommand AbsentCommand { get; set; } = Nothing;

        public RelayCommand EnrolCommand { get; set; } = Nothing;

        public RelayCommand SkipCommand { get; set; } = Nothing;

        public RelayCommand SaveDelegationCommand { get; set; } = Nothing;

        public RelayCommand PayCommand { get; set; } = Nothing;

        public RelayCommand WithdrawCommand { get; set; } = Nothing;

        /// <summary>Booked, and the exam day has come: the result can be recorded.</summary>
        public bool CanRecord { get; set; }

        /// <summary>Booked, exam still to come: the candidate can be taken off the list.</summary>
        public bool CanWithdraw { get; set; }

        /// <summary>Only the balance stands in the way: "Encaisser" is offered beside the message.</summary>
        public bool BlockedByBalance { get; set; }

        public string BalanceText { get; set; } = "";

        public bool HasBalanceDue { get; set; }
    }

    public sealed class JourneyStepViewModel
    {
        public string Badge { get; set; } = "";

        public string Label { get; set; } = "";

        public string Sub { get; set; } = "";

        /// <summary>done, current or upcoming.</summary>
        public string State { get; set; } = "";

        /// <summary>Connector to the previous step: none, done or todo.</summary>
        public string LeftLine { get; set; } = "";

        /// <summary>Connector to the next step: none, done or todo.</summary>
        public string RightLine { get; set; } = "";
    }

    public sealed class ExamHistoryRowViewModel
    {
        public ExamHistoryRowViewModel(string date, string exam, string centre, string resultKey, string resultText)
        {
            Date = date;
            Exam = exam;
            Centre = centre;
            ResultKey = resultKey;
            ResultText = resultText;
        }

        public string Date { get; }

        public string Exam { get; }

        public string Centre { get; }

        public string ResultKey { get; }

        public string ResultText { get; }
    }
}
