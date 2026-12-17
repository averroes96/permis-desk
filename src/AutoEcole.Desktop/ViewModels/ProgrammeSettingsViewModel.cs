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
    /// Paramètres › Programme et catégories: hours, lesson length and the document checklist of each category, and a
    /// new category. A change applies to new enrolments; open ones keep their list.
    /// </summary>
    public sealed class ProgrammeSettingsViewModel : SettingsSection
    {
        private readonly ProgrammeEditor _editor;
        private readonly Func<IReadOnlyList<ProgrammeView>> _programmes;
        private readonly Func<Guid?> _currentUser;
        private IReadOnlyList<ProgrammeView> _current = Array.Empty<ProgrammeView>();
        private string _categoryId = "";
        private bool _addingCategory;
        private string _error = "";

        public ProgrammeSettingsViewModel(Localizer localizer, ProgrammeEditor editor, Func<IReadOnlyList<ProgrammeView>> programmes, Func<Guid?> currentUser)
            : base(localizer, "programme")
        {
            _editor = editor;
            _programmes = programmes;
            _currentUser = currentUser;
            SaveCommand = new RelayCommand(Save);
            AddDocumentCommand = new RelayCommand(() => Documents.Add(new ProgrammeDocumentViewModel(new DocumentLine { Mandatory = true }, "", true)));
            AddCategoryCommand = new RelayCommand(() => SetAdding(true));
            CancelCategoryCommand = new RelayCommand(() => SetAdding(false));
        }

        public RelayCommand SaveCommand { get; }

        public RelayCommand AddDocumentCommand { get; }

        public RelayCommand AddCategoryCommand { get; }

        public RelayCommand CancelCategoryCommand { get; }

        public ObservableCollection<CategoryPlateViewModel> Categories { get; } = new ObservableCollection<CategoryPlateViewModel>();

        public ObservableCollection<ProgrammeDocumentViewModel> Documents { get; } = new ObservableCollection<ProgrammeDocumentViewModel>();

        public string TheoryHours { get; set; } = "";

        public string PracticalHours { get; set; } = "";

        public string LessonMinutes { get; set; } = "";

        private string _theoryPrice = "";
        private string _practicalPrice = "";

        /// <summary>In dinars, as typed ("25000" or "25 000,50"); empty means no price.</summary>
        public string TheoryPrice
        {
            get => _theoryPrice;
            set
            {
                if (SetProperty(ref _theoryPrice, value ?? ""))
                {
                    OnPropertyChanged(nameof(TotalPrice));
                }
            }
        }

        public string PracticalPrice
        {
            get => _practicalPrice;
            set
            {
                if (SetProperty(ref _practicalPrice, value ?? ""))
                {
                    OnPropertyChanged(nameof(TotalPrice));
                }
            }
        }

        /// <summary>Theory plus practical, or a dash while one of them cannot be read.</summary>
        public string TotalPrice
        {
            get
            {
                var theory = Price(_theoryPrice);
                var practical = Price(_practicalPrice);
                return theory == null || practical == null ? "—" : LedgerRules.FormatDinars(theory.Value + practical.Value) + " " + L["ledger.currency"];
            }
        }

        /// <summary>The proposed defaults have not been confirmed yet.</summary>
        public bool IsProposed { get; private set; }

        public bool IsAddingCategory => _addingCategory;

        public bool IsEditingCategory => !_addingCategory;

        public string NewCode { get; set; } = "";

        public string NewNameFr { get; set; } = "";

        public string NewNameAr { get; set; } = "";

        public string DocumentsTitle { get; private set; } = "";

        public string SaveText => _addingCategory ? L["settings.programme.create"] : L["settings.programme.publish"];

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

        public override void Refresh()
        {
            _current = _programmes();
            if (_current.All(programme => programme.CategoryId != _categoryId))
            {
                _categoryId = _current.Select(programme => programme.CategoryId).FirstOrDefault() ?? "";
            }

            _addingCategory = false;
            Error = "";
            Fill();
            Summary = _current.Count == 0 ? L["settings.summary.programmeNone"] : L.Format("settings.summary.programme", string.Join(", ", _current.Select(programme => programme.CategoryCode)));
            HasAlert = _current.Count == 0;
            Changed();
        }

        private void Fill()
        {
            Categories.Clear();
            foreach (var programme in _current)
            {
                var id = programme.CategoryId;
                Categories.Add(new CategoryPlateViewModel(programme.CategoryCode, L.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr,
                    id == _categoryId && !_addingCategory, new RelayCommand(() => Pick(id))));
            }

            var chosen = _current.FirstOrDefault(programme => programme.CategoryId == _categoryId);
            TheoryHours = chosen == null ? "" : (chosen.TheoryMinutes / 60).ToString(CultureInfo.InvariantCulture);
            PracticalHours = chosen == null ? "" : (chosen.PracticalMinutes / 60).ToString(CultureInfo.InvariantCulture);
            LessonMinutes = chosen == null ? "" : chosen.LessonMinutes.ToString(CultureInfo.InvariantCulture);
            _theoryPrice = chosen == null ? "" : Typed(chosen.TheoryPriceMinor);
            _practicalPrice = chosen == null ? "" : Typed(chosen.PracticalPriceMinor);
            IsProposed = chosen?.IsProposed ?? false;
            Documents.Clear();
            if (chosen != null)
            {
                foreach (var document in chosen.Documents)
                {
                    Documents.Add(new ProgrammeDocumentViewModel(document,
                        document.Code == CandidateRules.ParentalAuthorization ? L["settings.programme.parentalNote"] : "", false));
                }
            }

            DocumentsTitle = (_addingCategory ? L["settings.programme.documentsNew"] : L.Format("settings.programme.documents", chosen?.CategoryCode ?? "")).ToUpperInvariant();
            foreach (var name in new[]
            {
                nameof(TheoryHours), nameof(PracticalHours), nameof(LessonMinutes), nameof(TheoryPrice), nameof(PracticalPrice), nameof(TotalPrice), nameof(IsProposed), nameof(IsAddingCategory),
                nameof(IsEditingCategory), nameof(DocumentsTitle), nameof(SaveText), nameof(NewCode), nameof(NewNameFr), nameof(NewNameAr)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private void Pick(string categoryId)
        {
            _categoryId = categoryId;
            _addingCategory = false;
            Error = "";
            Fill();
        }

        /// <summary>A new category starts from the hours and documents of the one shown.</summary>
        private void SetAdding(bool adding)
        {
            _addingCategory = adding;
            NewCode = NewNameFr = NewNameAr = "";
            Error = "";
            if (!adding)
            {
                Fill();
                return;
            }

            DocumentsTitle = L["settings.programme.documentsNew"].ToUpperInvariant();
            foreach (var row in Categories.ToList())
            {
                var index = Categories.IndexOf(row);
                Categories[index] = new CategoryPlateViewModel(row.Code, row.Name, false, row.Command);
            }

            foreach (var name in new[] { nameof(IsAddingCategory), nameof(IsEditingCategory), nameof(DocumentsTitle), nameof(SaveText), nameof(NewCode), nameof(NewNameFr), nameof(NewNameAr) })
            {
                OnPropertyChanged(name);
            }
        }

        private void Save()
        {
            var user = _currentUser();
            var save = new ProgrammeSave
            {
                TheoryMinutes = Hours(TheoryHours),
                PracticalMinutes = Hours(PracticalHours),
                LessonMinutes = Whole(LessonMinutes),
                TheoryPriceMinor = Price(_theoryPrice) ?? -1,
                PracticalPriceMinor = Price(_practicalPrice) ?? -1,
                Documents = Documents.Select(row => new DocumentLine
                {
                    TypeId = row.Line.TypeId,
                    Code = row.Line.Code,
                    LabelFr = row.LabelFr,
                    LabelAr = row.LabelAr,
                    Mandatory = row.Mandatory
                }).ToList()
            };
            IReadOnlyList<string> errors = ProgrammeRules.Validate(save);
            if (errors.Count == 0)
            {
                errors = _addingCategory
                    ? _editor.AddCategory(new NewCategory { Code = NewCode, NameFr = NewNameFr, NameAr = NewNameAr }, save, user, Now())
                    : _editor.Save(_categoryId, save, user, Now());
            }

            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            var added = _addingCategory;
            if (added)
            {
                _categoryId = _programmes().FirstOrDefault(programme => string.Equals(programme.CategoryCode, NewCode.Trim(), StringComparison.OrdinalIgnoreCase))?.CategoryId ?? _categoryId;
            }

            Refresh();
            Toast(added ? L["settings.programme.toastCreated"] : L["settings.programme.toastPublished"]);
        }

        private static int Hours(string text)
        {
            var hours = Whole(text);
            return hours < 1 ? 0 : hours * 60;
        }

        private static int Whole(string text)
        {
            return int.TryParse((text ?? "").Trim(), out var value) && value > 0 ? value : 0;
        }

        /// <summary>A typed price in centimes: empty or 0 is no price; null when it cannot be read.</summary>
        private static long? Price(string text)
        {
            var trimmed = (text ?? "").Trim().Replace(" ", "").Replace("\u00A0", "");
            if (trimmed.Length == 0 || trimmed.Trim('0', ',', '.').Length == 0)
            {
                return 0;
            }

            return LedgerRules.ParseDinars(trimmed);
        }

        /// <summary>A price as it is typed back into its box: "25000", "25000,50", or empty for none.</summary>
        private static string Typed(long minor)
        {
            if (minor <= 0)
            {
                return "";
            }

            return minor % 100 == 0
                ? (minor / 100).ToString(CultureInfo.InvariantCulture)
                : (minor / 100).ToString(CultureInfo.InvariantCulture) + "," + (minor % 100).ToString("00", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>One line of the checklist: mandatory or not; a new line also has its names to type.</summary>
    public sealed class ProgrammeDocumentViewModel : ObservableObject
    {
        public ProgrammeDocumentViewModel(DocumentLine line, string note, bool isNew)
        {
            Line = line;
            LabelFr = line.LabelFr;
            LabelAr = line.LabelAr;
            Mandatory = line.Mandatory;
            Note = note;
            IsNew = isNew;
        }

        public DocumentLine Line { get; }

        public string LabelFr { get; set; }

        public string LabelAr { get; set; }

        private bool _mandatory;

        public bool Mandatory
        {
            get => _mandatory;
            set => SetProperty(ref _mandatory, value);
        }

        public string Note { get; }

        public bool HasNote => Note.Length > 0;

        /// <summary>Added here: its names are typed in.</summary>
        public bool IsNew { get; }

        public bool IsKnown => !IsNew;
    }
}
