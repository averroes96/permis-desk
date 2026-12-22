using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// A candidate practising on the school's PC, as on the "Code · entraînement" mockup: they pick their name, answer each
    /// question and validate it (right or wrong is shown at once, with why), and at the end see their score against the
    /// pass mark and the questions to review. The result is saved in their file when the last question is validated.
    /// </summary>
    public sealed class CodePracticeViewModel : CodeSeriesViewModel
    {
        public const string Picking = "pick";
        public const string Asking = "ask";
        public const string Done = "done";

        private readonly CodeDesk _desk;
        private readonly string _theme;
        private readonly Func<Guid?> _currentUser;
        private readonly IReadOnlyList<CodeLearner> _learners;
        private readonly List<int> _answers = new List<int>();
        private CodeLearner? _learner;
        private CodeSettings _settings = new CodeSettings();
        private CodeResult? _result;
        private string _step = Picking;
        private string _search = "";
        private int _chosen = -1;
        private bool _isChecked;
        private string _saveError = "";

        public CodePracticeViewModel(Localizer localizer, CodeDesk desk, string theme, string title, Func<Guid?> currentUser,
            IReadOnlyList<CodeLearner> learners, string? enrolmentId)
            : base(localizer, title)
        {
            _desk = desk;
            _theme = theme ?? "";
            _currentUser = currentUser;
            _learners = learners;
            PickCommand = new RelayCommand<CodeLearner>(Start);
            ChooseCommand = new RelayCommand<CodeAnswerRow>(Choose);
            ValidateCommand = new RelayCommand(Validate, () => _chosen >= 0 && !_isChecked);
            NextCommand = new RelayCommand(Next);
            AgainCommand = new RelayCommand(() => Start(_learner));
            OtherCommand = new RelayCommand(() =>
            {
                _learner = null;
                Step = Picking;
            });
            CloseCommand = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
            Filter();
            var preset = learners.FirstOrDefault(learner => learner.EnrolmentId == enrolmentId);
            if (preset != null)
            {
                Start(preset);
            }
        }

        public event EventHandler? CloseRequested;

        /// <summary>A result was saved: the hub's table is out of date.</summary>
        public event EventHandler? Recorded;

        public RelayCommand<CodeLearner> PickCommand { get; }

        public RelayCommand<CodeAnswerRow> ChooseCommand { get; }

        public RelayCommand ValidateCommand { get; }

        public RelayCommand NextCommand { get; }

        public RelayCommand AgainCommand { get; }

        public RelayCommand OtherCommand { get; }

        public RelayCommand CloseCommand { get; }

        public ObservableCollection<CodeLearner> Learners { get; } = new ObservableCollection<CodeLearner>();

        public ObservableCollection<CodeMistakeRow> Mistakes { get; } = new ObservableCollection<CodeMistakeRow>();

        public string Step
        {
            get => _step;
            private set
            {
                if (SetProperty(ref _step, value))
                {
                    OnPropertyChanged(nameof(IsPicking));
                    OnPropertyChanged(nameof(IsAsking));
                    OnPropertyChanged(nameof(IsDone));
                }
            }
        }

        public bool IsPicking => Step == Picking;

        public bool IsAsking => Step == Asking;

        public bool IsDone => Step == Done;

        /// <summary>True while a series is under way: closing then loses the answers.</summary>
        public bool IsInProgress => IsAsking && _answers.Count > 0;

        public string Search
        {
            get => _search;
            set
            {
                if (SetProperty(ref _search, value ?? ""))
                {
                    Filter();
                }
            }
        }

        public bool HasNoLearners => _learners.Count == 0;

        public string LearnerName => _learner?.FullName ?? "";

        public bool IsChecked
        {
            get => _isChecked;
            private set
            {
                if (SetProperty(ref _isChecked, value))
                {
                    OnPropertyChanged(nameof(ShowsVerdict));
                    OnPropertyChanged(nameof(ShowsWhy));
                    ValidateCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public bool ShowsVerdict => IsChecked;

        public bool ShowsWhy => IsChecked && HasWhy;

        public bool IsRight => Current != null && _chosen == Current.Correct;

        public string Verdict => IsRight ? L["code.correct"] : L["code.wrong"];

        public string NextText => IsLast ? L["code.seeResult"] : L["code.next"];

        public string ScoreText => _result == null ? "" : CodeHubViewModel.Score(_result);

        public bool Passed => _result != null && CodeRules.Passed(_result.Score, _result.Total, _settings.PassMark);

        public string ResultTitle => Passed ? L["code.passed"] : L["code.failed"];

        public string PassMarkText => L.Format("code.passMark", _settings.PassMark);

        public bool HasMistakes => Mistakes.Count > 0;

        public string SavedText => _saveError.Length > 0 ? _saveError : L["code.saved"];

        public bool SaveFailed => _saveError.Length > 0;

        private void Filter()
        {
            Learners.Clear();
            var words = Search.Trim();
            foreach (var learner in _learners.Where(item => words.Length == 0
                         || item.FullName.IndexOf(words, StringComparison.CurrentCultureIgnoreCase) >= 0
                         || item.PublicCode.IndexOf(words, StringComparison.OrdinalIgnoreCase) >= 0)
                         .OrderBy(item => item.FamilyName, StringComparer.CurrentCultureIgnoreCase)
                         .ThenBy(item => item.GivenName, StringComparer.CurrentCultureIgnoreCase))
            {
                Learners.Add(learner);
            }
        }

        private void Start(CodeLearner? learner)
        {
            if (learner == null)
            {
                return;
            }

            _learner = learner;
            _settings = _desk.Settings();
            _result = null;
            _answers.Clear();
            Mistakes.Clear();
            Questions = _desk.Series(_theme, new Random());
            _chosen = -1;
            IsChecked = false;
            OnPropertyChanged(nameof(LearnerName));
            Index = 0;
            Step = Questions.Count == 0 ? Picking : Asking;
            OnPropertyChanged(nameof(NextText));
        }

        private void Choose(CodeAnswerRow? answer)
        {
            if (answer == null || IsChecked)
            {
                return;
            }

            _chosen = answer.Index;
            foreach (var row in Answers)
            {
                row.State = row.Index == _chosen ? CodeAnswerRow.Chosen : CodeAnswerRow.Idle;
            }

            ValidateCommand.NotifyCanExecuteChanged();
        }

        private void Validate()
        {
            if (_chosen < 0 || IsChecked)
            {
                return;
            }

            _answers.Add(_chosen);
            Mark(_chosen);
            IsChecked = true;
            OnPropertyChanged(nameof(IsRight));
            OnPropertyChanged(nameof(Verdict));
            OnPropertyChanged(nameof(IsInProgress));
        }

        private void Next()
        {
            if (!IsChecked)
            {
                return;
            }

            if (!IsLast)
            {
                _chosen = -1;
                IsChecked = false;
                Index++;
                OnPropertyChanged(nameof(NextText));
                ValidateCommand.NotifyCanExecuteChanged();
                return;
            }

            Finish();
        }

        private void Finish()
        {
            var learner = _learner;
            if (learner == null)
            {
                return;
            }

            try
            {
                _result = _desk.Record(learner.EnrolmentId, _theme, Questions, _answers, _currentUser()?.ToString(), DateTime.Now);
                _saveError = "";
                Recorded?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                var score = Questions.Where((question, index) => _answers[index] == question.Correct).Count();
                _result = new CodeResult { Score = score, Total = Questions.Count, Kind = string.IsNullOrEmpty(_theme) ? CodeResultKinds.Mock : CodeResultKinds.Theme };
                _saveError = L["code.saveFailed"];
            }

            Mistakes.Clear();
            for (var i = 0; i < Questions.Count; i++)
            {
                var question = Questions[i];
                if (_answers[i] != question.Correct)
                {
                    Mistakes.Add(new CodeMistakeRow(question.Sign, question.French, question.Arabic,
                        question.Answers[question.Correct].French, question.Answers[question.Correct].Arabic));
                }
            }

            Step = Done;
            OnPropertyChanged(nameof(ScoreText));
            OnPropertyChanged(nameof(Passed));
            OnPropertyChanged(nameof(ResultTitle));
            OnPropertyChanged(nameof(PassMarkText));
            OnPropertyChanged(nameof(HasMistakes));
            OnPropertyChanged(nameof(SavedText));
            OnPropertyChanged(nameof(SaveFailed));
            OnPropertyChanged(nameof(IsInProgress));
        }
    }

    /// <summary>A question answered wrong, with its right answer, on the result page.</summary>
    public sealed class CodeMistakeRow
    {
        public CodeMistakeRow(string sign, string french, string arabic, string answerFrench, string answerArabic)
        {
            Sign = sign;
            French = french;
            Arabic = arabic;
            AnswerFrench = answerFrench;
            AnswerArabic = answerArabic;
        }

        public string Sign { get; }

        public bool HasSign => Sign.Length > 0;

        public string French { get; }

        public string Arabic { get; }

        public string AnswerFrench { get; }

        public string AnswerArabic { get; }
    }
}
