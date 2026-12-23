using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// Code de la route, as on the "Code · accueil" mockup: the two ways in (a classroom session projected on the room's
    /// screen, a candidate practising alone on this PC), the themes with their question counts and the mock exam, the
    /// candidates in the Code phase with their last mock exams and readiness, and the version of the question bank.
    /// The classroom and practice windows are opened by the shell from the view models this one raises.
    /// </summary>
    public sealed class CodeHubViewModel : ObservableObject
    {
        private readonly CodeDesk _desk;
        private readonly Func<Guid?> _currentUser;
        private CodeSettings _settings = new CodeSettings();
        private IReadOnlyList<CodeLearnerSummary> _summaries = Array.Empty<CodeLearnerSummary>();
        private string _error = "";
        private bool _isBrowsingSigns;

        public CodeHubViewModel(Localizer localizer, CodeDesk desk, Func<Guid?> currentUser)
        {
            L = localizer;
            _desk = desk;
            _currentUser = currentUser;
            ClassroomCommand = new RelayCommand(() => OpenClassroom(""));
            PracticeCommand = new RelayCommand(() => OpenPractice("", null));
            Signs = new CodeSignsViewModel(localizer, desk.Bank);
            Signs.BackRequested += (sender, args) => IsBrowsingSigns = false;
            SignsCommand = new RelayCommand(() =>
            {
                Signs.Reset();
                IsBrowsingSigns = true;
            });
        }

        /// <summary>A classroom session to show full screen.</summary>
        public event EventHandler<CodeClassroomViewModel>? ClassroomRequested;

        /// <summary>A practice series to show in a window; the hub refreshes when it closes.</summary>
        public event EventHandler<CodePracticeViewModel>? PracticeRequested;

        public Localizer L { get; }

        public RelayCommand ClassroomCommand { get; }

        public RelayCommand PracticeCommand { get; }

        public RelayCommand SignsCommand { get; }

        /// <summary>The sign catalogue, shown in place of the hub while <see cref="IsBrowsingSigns"/>.</summary>
        public CodeSignsViewModel Signs { get; }

        public bool IsBrowsingSigns
        {
            get => _isBrowsingSigns;
            set
            {
                if (SetProperty(ref _isBrowsingSigns, value))
                {
                    OnPropertyChanged(nameof(IsOnHub));
                }
            }
        }

        public bool IsOnHub => !IsBrowsingSigns;

        public ObservableCollection<CodeThemeCard> Themes { get; } = new ObservableCollection<CodeThemeCard>();

        public ObservableCollection<CodeLearnerRow> Learners { get; } = new ObservableCollection<CodeLearnerRow>();

        public bool HasLearners => Learners.Count > 0;

        public bool HasNoLearners => Learners.Count == 0;

        public string MockDetail => L.Format("code.mock.hint", Math.Min(_settings.SeriesLength, _desk.Bank.Questions.Count), _settings.PassMark);

        public string BankDetail => L.Format("code.bank.detail", _desk.Bank.Version, _desk.Bank.Signs.Count, _desk.Bank.Questions.Count);

        public string LearnersTitle => L.Format("code.learners", Learners.Count);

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

        public bool HasError => Error.Length > 0;

        public void Refresh()
        {
            try
            {
                _settings = _desk.Settings();
                _summaries = _desk.Learners();
                Error = "";
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                _summaries = Array.Empty<CodeLearnerSummary>();
                Error = L["code.loadFailed"];
            }

            Relabel();
        }

        /// <summary>The sidebar's Code entry always opens the hub, even from the catalogue.</summary>
        public void ShowHub()
        {
            IsBrowsingSigns = false;
        }

        public void Relabel()
        {
            Signs.Relabel();
            Themes.Clear();
            foreach (var theme in CodeThemes.All)
            {
                var count = _desk.Bank.OfTheme(theme).Count;
                if (count == 0)
                {
                    continue;
                }

                Themes.Add(new CodeThemeCard(ThemeLabel(L, theme), L.Format("code.questions", count),
                    new RelayCommand(() => OpenClassroom(theme)), new RelayCommand(() => OpenPractice(theme, null))));
            }

            Learners.Clear();
            foreach (var summary in _summaries.OrderBy(item => item.Learner.FamilyName, StringComparer.CurrentCultureIgnoreCase)
                         .ThenBy(item => item.Learner.GivenName, StringComparer.CurrentCultureIgnoreCase))
            {
                var enrolmentId = summary.Learner.EnrolmentId;
                Learners.Add(new CodeLearnerRow(
                    summary.Learner.FullName,
                    string.Join(" · ", new[] { summary.Learner.PublicCode, summary.Learner.CategoryCode }.Where(part => !string.IsNullOrEmpty(part))),
                    summary.SeriesCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    summary.LastMocks.Count == 0 ? "—" : string.Join("  ·  ", summary.LastMocks.Select(Score)),
                    summary.LastMocks.Select(mock => CodeRules.Passed(mock.Score, mock.Total, _settings.PassMark)).FirstOrDefault(),
                    summary.LastMocks.Count > 0,
                    summary.WeakestTheme.Length == 0 ? "—" : ThemeLabel(L, summary.WeakestTheme),
                    ReadinessId(summary.Readiness),
                    L["code.ready." + ReadinessId(summary.Readiness)],
                    new RelayCommand(() => OpenPractice("", enrolmentId))));
            }

            OnPropertyChanged(nameof(HasLearners));
            OnPropertyChanged(nameof(HasNoLearners));
            OnPropertyChanged(nameof(MockDetail));
            OnPropertyChanged(nameof(BankDetail));
            OnPropertyChanged(nameof(LearnersTitle));
        }

        internal static string ThemeLabel(Localizer localizer, string theme)
        {
            return string.IsNullOrEmpty(theme) ? localizer["code.mock"] : localizer["code.theme." + theme];
        }

        internal static string Score(CodeResult result)
        {
            return result.Score + "/" + result.Total;
        }

        private static string ReadinessId(CodeReadiness readiness)
        {
            switch (readiness)
            {
                case CodeReadiness.Ready:
                    return "ready";
                case CodeReadiness.Review:
                    return "review";
                case CodeReadiness.InProgress:
                    return "progress";
                default:
                    return "none";
            }
        }

        private void OpenClassroom(string theme)
        {
            var questions = _desk.Series(theme, new Random());
            if (questions.Count > 0)
            {
                ClassroomRequested?.Invoke(this, new CodeClassroomViewModel(L, ThemeLabel(L, theme), questions));
            }
        }

        private void OpenPractice(string theme, string? enrolmentId)
        {
            var practice = new CodePracticeViewModel(L, _desk, theme, ThemeLabel(L, theme), _currentUser, _summaries.Select(item => item.Learner).ToList(), enrolmentId);
            PracticeRequested?.Invoke(this, practice);
        }
    }

    /// <summary>A theme on the hub: its name, how many questions, and the two ways to use it.</summary>
    public sealed class CodeThemeCard
    {
        public CodeThemeCard(string label, string count, RelayCommand projectCommand, RelayCommand trainCommand)
        {
            Label = label;
            Count = count;
            ProjectCommand = projectCommand;
            TrainCommand = trainCommand;
        }

        public string Label { get; }

        public string Count { get; }

        public RelayCommand ProjectCommand { get; }

        public RelayCommand TrainCommand { get; }
    }

    /// <summary>A candidate in the Code phase on the hub's table.</summary>
    public sealed class CodeLearnerRow
    {
        public CodeLearnerRow(string name, string detail, string seriesCount, string lastMocks, bool lastPassed, bool hasMocks,
            string weakTheme, string readiness, string readinessText, RelayCommand trainCommand)
        {
            Name = name;
            Detail = detail;
            SeriesCount = seriesCount;
            LastMocks = lastMocks;
            LastPassed = lastPassed;
            HasMocks = hasMocks;
            WeakTheme = weakTheme;
            Readiness = readiness;
            ReadinessText = readinessText;
            TrainCommand = trainCommand;
        }

        public string Name { get; }

        public string Detail { get; }

        public string SeriesCount { get; }

        /// <summary>The last two mock exams, newest first: "17/20 · 15/20".</summary>
        public string LastMocks { get; }

        public bool LastPassed { get; }

        public bool HasMocks { get; }

        public string WeakTheme { get; }

        /// <summary>none, progress, review or ready: picks the plate's colours.</summary>
        public string Readiness { get; }

        public string ReadinessText { get; }

        public RelayCommand TrainCommand { get; }
    }
}
