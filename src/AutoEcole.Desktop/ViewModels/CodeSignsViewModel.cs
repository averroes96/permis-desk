using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// The sign catalogue, as on the "Code · panneaux" mockup: every sign of the bank, filtered by family and searched by
    /// its French or Arabic name; the chosen one large with its names, what it asks of the driver, what its shape says and
    /// the questions that show it. Projecting shows it full screen for the classroom.
    /// </summary>
    public sealed class CodeSignsViewModel : ObservableObject
    {
        /// <summary>The families in the order of the chips, with the shape their chip shows.</summary>
        private static readonly (string Family, string Shape)[] Families =
        {
            ("danger", "triangle"), ("priorite", "triangle"), ("interdiction", "ring"), ("obligation", "disc"), ("indication", "square"), ("panonceau", "plate"), ("marquage", "road")
        };

        private readonly CodeBank _bank;
        private string _family = "";
        private string _search = "";
        private CodeSignCard? _selected;
        private bool _isProjecting;

        public CodeSignsViewModel(Localizer localizer, CodeBank bank)
        {
            L = localizer;
            _bank = bank;
            PreviousCommand = new RelayCommand(() => Step(-1));
            NextCommand = new RelayCommand(() => Step(1));
            ProjectCommand = new RelayCommand(() =>
            {
                if (_selected != null)
                {
                    ProjectRequested?.Invoke(this, EventArgs.Empty);
                }
            });
            BackCommand = new RelayCommand(() => BackRequested?.Invoke(this, EventArgs.Empty));
            Relabel();
            Filter();
        }

        /// <summary>Asks the shell for the full-screen window; it shows <see cref="Selected"/> and follows its changes.</summary>
        public event EventHandler? ProjectRequested;

        /// <summary>Back to the Code hub.</summary>
        public event EventHandler? BackRequested;

        public Localizer L { get; }

        public RelayCommand PreviousCommand { get; }

        public RelayCommand NextCommand { get; }

        public RelayCommand ProjectCommand { get; }

        public RelayCommand BackCommand { get; }

        public ObservableCollection<CodeFamilyChip> Chips { get; } = new ObservableCollection<CodeFamilyChip>();

        public ObservableCollection<CodeSignCard> Cards { get; } = new ObservableCollection<CodeSignCard>();

        public ObservableCollection<CodeSignQuestion> Questions { get; } = new ObservableCollection<CodeSignQuestion>();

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

        public CodeSignCard? Selected
        {
            get => _selected;
            set
            {
                if (_selected == value)
                {
                    return;
                }

                if (_selected != null)
                {
                    _selected.IsSelected = false;
                }

                _selected = value;
                if (_selected != null)
                {
                    _selected.IsSelected = true;
                }

                OnPropertyChanged();
                ShowSelected();
            }
        }

        public bool HasSelection => _selected != null;

        public bool HasNoCards => Cards.Count == 0;

        /// <summary>Set by the shell while the full-screen window is open.</summary>
        public bool IsProjecting
        {
            get => _isProjecting;
            set => SetProperty(ref _isProjecting, value);
        }

        public string Count => L.Format("code.signs.count", _bank.Signs.Count, _bank.Version);

        public string Sign => _selected?.Sign.Slug ?? "";

        public string French => _selected?.Sign.French ?? "";

        public string Arabic => _selected?.Sign.Arabic ?? "";

        public string DoFrench => _selected?.Sign.DoFrench ?? "";

        public string DoArabic => _selected?.Sign.DoArabic ?? "";

        public bool HasDo => DoFrench.Length > 0 || DoArabic.Length > 0;

        public string ShapeFrench => _selected?.Sign.ShapeFrench ?? "";

        public string ShapeArabic => _selected?.Sign.ShapeArabic ?? "";

        /// <summary>The family plate: "DANGER · إشارات الخطر".</summary>
        public string FamilyText => _selected == null ? "" : L["code.family." + _selected.Sign.Family];

        /// <summary>Red plate for danger, priority and bans; blue for obligations and information; black for sub-plates and road markings.</summary>
        public bool IsRedFamily => _selected != null && _selected.Sign.Family != "obligation" && _selected.Sign.Family != "indication" && !IsInkFamily;

        public bool IsInkFamily => _selected?.Sign.Family == "panonceau" || _selected?.Sign.Family == "marquage";

        public string QuestionsTitle => L.Format("code.signs.questions", Questions.Count + (HasSelection ? 1 : 0));

        /// <summary>Its own question ("what does this sign / sub-plate / marking mean?") and where it is asked: the Signs or the Priorities series.</summary>
        public string OwnQuestionText
        {
            get
            {
                if (_selected == null)
                {
                    return "";
                }

                var own = _bank.Questions.FirstOrDefault(question => question.Id == "sign." + _selected.Slug);
                var asked = own == null ? "" : L.Language == "ar" ? own.Arabic : own.French;
                return L.Format("code.signs.ownQuestion", asked,
                    L["code.theme." + (_selected.Sign.Family == "priorite" ? CodeThemes.Priorities : CodeThemes.Signs)]);
            }
        }

        public string Position
        {
            get
            {
                var index = _selected == null ? -1 : Cards.IndexOf(_selected);
                return index < 0 ? "" : (index + 1).ToString(CultureInfo.InvariantCulture) + " / " + Cards.Count.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Back to all signs, the first one chosen: each visit starts from the top.</summary>
        public void Reset()
        {
            _family = "";
            _search = "";
            OnPropertyChanged(nameof(Search));
            Relabel();
            Filter();
        }

        public void Relabel()
        {
            Chips.Clear();
            Chips.Add(new CodeFamilyChip("", "", L["code.signs.all"], _bank.Signs.Count, _family.Length == 0, new RelayCommand(() => Pick(""))));
            foreach (var (family, shape) in Families)
            {
                var count = _bank.Signs.Count(sign => sign.Family == family);
                if (count > 0)
                {
                    Chips.Add(new CodeFamilyChip(family, shape, L["code.familyShort." + family], count, _family == family, new RelayCommand(() => Pick(family))));
                }
            }

            OnPropertyChanged(nameof(Count));
            ShowSelected();
        }

        /// <summary>Keys of the screen and of the full-screen window: ← → step through the signs shown.</summary>
        public void Step(int step)
        {
            if (Cards.Count == 0)
            {
                return;
            }

            var index = _selected == null ? -1 : Cards.IndexOf(_selected);
            Selected = Cards[((index + step) % Cards.Count + Cards.Count) % Cards.Count];
        }

        private void Pick(string family)
        {
            _family = family;
            foreach (var chip in Chips)
            {
                chip.IsSelected = chip.Family == family;
            }

            Filter();
        }

        private void Filter()
        {
            var words = Fold(Search.Trim());
            var kept = _selected?.Sign.Slug;
            Cards.Clear();
            foreach (var sign in _bank.Signs.Where(sign => (_family.Length == 0 || sign.Family == _family)
                         && (words.Length == 0 || Fold(sign.French).Contains(words) || Fold(sign.Arabic).Contains(words))))
            {
                Cards.Add(new CodeSignCard(sign, new RelayCommand<CodeSignCard>(card => Selected = card)));
            }

            _selected = null;
            Selected = Cards.FirstOrDefault(card => card.Sign.Slug == kept) ?? Cards.FirstOrDefault();
            OnPropertyChanged(nameof(HasNoCards));
            OnPropertyChanged(nameof(Position));
        }

        private void ShowSelected()
        {
            Questions.Clear();
            if (_selected != null)
            {
                foreach (var question in _bank.WrittenAbout(_selected.Sign.Slug))
                {
                    var answer = question.Answers[question.Correct];
                    Questions.Add(new CodeSignQuestion(question.French, question.Arabic, answer.French, answer.Arabic));
                }
            }

            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(Sign));
            OnPropertyChanged(nameof(French));
            OnPropertyChanged(nameof(Arabic));
            OnPropertyChanged(nameof(DoFrench));
            OnPropertyChanged(nameof(DoArabic));
            OnPropertyChanged(nameof(HasDo));
            OnPropertyChanged(nameof(ShapeFrench));
            OnPropertyChanged(nameof(ShapeArabic));
            OnPropertyChanged(nameof(FamilyText));
            OnPropertyChanged(nameof(IsRedFamily));
            OnPropertyChanged(nameof(IsInkFamily));
            OnPropertyChanged(nameof(QuestionsTitle));
            OnPropertyChanged(nameof(OwnQuestionText));
            OnPropertyChanged(nameof(Position));
        }

        /// <summary>Search text without case or French accents, and without Arabic short vowels, hamza forms or tatweel.</summary>
        internal static string Fold(string text)
        {
            var builder = new StringBuilder(text.Length);
            foreach (var character in text.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark || character == '\u0640')
                {
                    continue;
                }

                switch (character)
                {
                    case 'أ':
                    case 'إ':
                    case 'آ':
                        builder.Append('ا');
                        break;
                    case 'ى':
                        builder.Append('ي');
                        break;
                    case 'ة':
                        builder.Append('ه');
                        break;
                    default:
                        builder.Append(char.ToLowerInvariant(character));
                        break;
                }
            }

            return builder.ToString();
        }
    }

    /// <summary>A family chip above the grid: its shape, name and count.</summary>
    public sealed class CodeFamilyChip : ObservableObject
    {
        private bool _isSelected;

        public CodeFamilyChip(string family, string shape, string label, int count, bool isSelected, RelayCommand command)
        {
            Family = family;
            Shape = shape;
            Label = label;
            Count = count.ToString(CultureInfo.InvariantCulture);
            _isSelected = isSelected;
            Command = command;
        }

        public string Family { get; }

        /// <summary>triangle, ring, disc, square, or empty for "all".</summary>
        public string Shape { get; }

        public string Label { get; }

        public string Count { get; }

        public RelayCommand Command { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }

    /// <summary>A sign in the grid.</summary>
    public sealed class CodeSignCard : ObservableObject
    {
        private bool _isSelected;

        public CodeSignCard(RoadSign sign, RelayCommand<CodeSignCard> pick)
        {
            Sign = sign;
            PickCommand = pick;
        }

        public RoadSign Sign { get; }

        public string Slug => Sign.Slug;

        public string French => Sign.French;

        public string Arabic => Sign.Arabic;

        public RelayCommand<CodeSignCard> PickCommand { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }

    /// <summary>A written question that shows the sign, with its right answer.</summary>
    public sealed class CodeSignQuestion
    {
        public CodeSignQuestion(string french, string arabic, string answerFrench, string answerArabic)
        {
            French = french;
            Arabic = arabic;
            AnswerFrench = answerFrench;
            AnswerArabic = answerArabic;
        }

        public string French { get; }

        public string Arabic { get; }

        public string AnswerFrench { get; }

        public string AnswerArabic { get; }
    }
}
