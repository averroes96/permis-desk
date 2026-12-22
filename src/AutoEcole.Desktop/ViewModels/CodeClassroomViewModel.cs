using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// One question of a series on screen, in French and Arabic together: its sign, its text, its answers lettered
    /// A, B, C, and once shown, the right answer and why. The classroom and the practice windows build on it.
    /// </summary>
    public abstract class CodeSeriesViewModel : ObservableObject
    {
        private int _index;

        protected CodeSeriesViewModel(Localizer localizer, string title)
        {
            L = localizer;
            Title = title;
        }

        public Localizer L { get; }

        public string Title { get; }

        public ObservableCollection<CodeAnswerRow> Answers { get; } = new ObservableCollection<CodeAnswerRow>();

        protected IReadOnlyList<CodeQuestion> Questions { get; set; } = Array.Empty<CodeQuestion>();

        protected CodeQuestion? Current => Index < Questions.Count ? Questions[Index] : null;

        public int Index
        {
            get => _index;
            protected set
            {
                _index = value;
                OnPropertyChanged();
                ShowQuestion();
            }
        }

        public string Counter => L.Format("code.counter", Math.Min(Index + 1, Questions.Count), Questions.Count);

        /// <summary>How far into the series, 0 to 100, for the bar under the header.</summary>
        public double Progress => Questions.Count == 0 ? 0 : 100.0 * (Index + 1) / Questions.Count;

        public bool IsLast => Index >= Questions.Count - 1;

        public string Sign => Current?.Sign ?? "";

        public bool HasSign => Sign.Length > 0;

        public string French => Current?.French ?? "";

        public string Arabic => Current?.Arabic ?? "";

        public string WhyFrench => Current?.WhyFrench ?? "";

        public string WhyArabic => Current?.WhyArabic ?? "";

        public bool HasWhy => WhyFrench.Length > 0 || WhyArabic.Length > 0;

        protected void ShowQuestion()
        {
            Answers.Clear();
            var question = Current;
            if (question != null)
            {
                for (var i = 0; i < question.Answers.Count; i++)
                {
                    Answers.Add(new CodeAnswerRow(i, ((char)('A' + i)).ToString(), question.Answers[i].French, question.Answers[i].Arabic));
                }
            }

            OnPropertyChanged(nameof(Counter));
            OnPropertyChanged(nameof(Progress));
            OnPropertyChanged(nameof(IsLast));
            OnPropertyChanged(nameof(Sign));
            OnPropertyChanged(nameof(HasSign));
            OnPropertyChanged(nameof(French));
            OnPropertyChanged(nameof(Arabic));
            OnPropertyChanged(nameof(WhyFrench));
            OnPropertyChanged(nameof(WhyArabic));
            OnPropertyChanged(nameof(HasWhy));
        }

        /// <summary>Marks the right answer, and the one chosen when it is wrong.</summary>
        protected void Mark(int chosen)
        {
            var question = Current;
            if (question == null)
            {
                return;
            }

            foreach (var answer in Answers)
            {
                answer.State = answer.Index == question.Correct ? CodeAnswerRow.Right
                    : answer.Index == chosen ? CodeAnswerRow.Wrong
                    : CodeAnswerRow.Faded;
            }
        }
    }

    /// <summary>
    /// A classroom session, full screen on the room's projector and driven by the keyboard or a presenter remote: forward
    /// shows the answer, then the next question; back hides it, then goes to the previous one.
    /// </summary>
    public sealed class CodeClassroomViewModel : CodeSeriesViewModel
    {
        private bool _isRevealed;

        public CodeClassroomViewModel(Localizer localizer, string title, IReadOnlyList<CodeQuestion> questions)
            : base(localizer, title)
        {
            Questions = questions;
            ForwardCommand = new RelayCommand(Forward);
            BackCommand = new RelayCommand(Back);
            RevealCommand = new RelayCommand(() => IsRevealed = !IsRevealed);
            CloseCommand = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
            ShowQuestion();
        }

        public event EventHandler? CloseRequested;

        public RelayCommand ForwardCommand { get; }

        public RelayCommand BackCommand { get; }

        public RelayCommand RevealCommand { get; }

        public RelayCommand CloseCommand { get; }

        public bool IsRevealed
        {
            get => _isRevealed;
            set
            {
                if (SetProperty(ref _isRevealed, value))
                {
                    if (value)
                    {
                        Mark(-1);
                    }
                    else
                    {
                        foreach (var answer in Answers)
                        {
                            answer.State = CodeAnswerRow.Idle;
                        }
                    }

                    OnPropertyChanged(nameof(ShowsWhy));
                    OnPropertyChanged(nameof(ForwardText));
                }
            }
        }

        public bool ShowsWhy => IsRevealed && HasWhy;

        public string ForwardText => !IsRevealed ? L["code.reveal"] : IsLast ? L["code.end"] : L["code.next"];

        public string KeysHint => L["code.keys"];

        public void Forward()
        {
            if (!IsRevealed)
            {
                IsRevealed = true;
            }
            else if (!IsLast)
            {
                _ = SetProperty(ref _isRevealed, false, nameof(IsRevealed));
                Index++;
                OnPropertyChanged(nameof(ShowsWhy));
                OnPropertyChanged(nameof(ForwardText));
            }
            else
            {
                CloseRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Back()
        {
            if (IsRevealed)
            {
                IsRevealed = false;
            }
            else if (Index > 0)
            {
                Index--;
                OnPropertyChanged(nameof(ForwardText));
            }
        }
    }

    /// <summary>An answer of the question on screen. Its state colours it: idle, chosen, right, wrong or faded.</summary>
    public sealed class CodeAnswerRow : ObservableObject
    {
        public const string Idle = "idle";
        public const string Chosen = "chosen";
        public const string Right = "right";
        public const string Wrong = "wrong";
        public const string Faded = "faded";

        private string _state = Idle;

        public CodeAnswerRow(int index, string letter, string french, string arabic)
        {
            Index = index;
            Letter = letter;
            French = french;
            Arabic = arabic;
        }

        public int Index { get; }

        public string Letter { get; }

        public string French { get; }

        public string Arabic { get; }

        public string State
        {
            get => _state;
            set => SetProperty(ref _state, value);
        }
    }
}
