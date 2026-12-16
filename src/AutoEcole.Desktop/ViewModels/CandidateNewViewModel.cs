using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// The "Nouveau candidat" page, as on its mockup: identity, Arabic name, contact, category (with the documents it will
    /// ask for), photo and notes; a preview of the file about to open; a warning, never a refusal, when someone with the
    /// same name is already on file.
    /// </summary>
    public sealed class CandidateNewViewModel : ObservableObject
    {
        private readonly CandidateEditor _candidates;
        private readonly Func<Guid?> _currentUser;
        private readonly Func<IReadOnlyList<ProgrammeView>> _programmes;
        private readonly Func<string, string?> _pickPhoto;
        private readonly Func<string, ImageSource?> _loadPhoto;
        private IReadOnlyList<ProgrammeView> _current = Array.Empty<ProgrammeView>();
        private string _categoryId = "";
        private string _photoPath = "";
        private string _photoFolder = "";
        private string _duplicateKey = "";
        private bool _duplicatesDismissed;
        private ImageSource? _photo;
        private string _error = "";

        public CandidateNewViewModel(Localizer localizer, CandidateEditor candidates, Func<Guid?> currentUser,
            Func<IReadOnlyList<ProgrammeView>> programmes, Func<string, string?> pickPhoto, Func<string, ImageSource?> loadPhoto)
        {
            L = localizer;
            _candidates = candidates;
            _currentUser = currentUser;
            _programmes = programmes;
            _pickPhoto = pickPhoto;
            _loadPhoto = loadPhoto;
            Form = new CandidateFormViewModel(localizer);
            Form.Changed += (sender, args) => Refresh();
            SaveCommand = Gate.Command(Permissions.CandidatesWrite, () => Save(false));
            SaveAndNextCommand = Gate.Command(Permissions.CandidatesWrite, () => Save(true));
            CancelCommand = new RelayCommand(() => Cancelled?.Invoke(this, EventArgs.Empty));
            ChangePhotoCommand = new RelayCommand(ChangePhoto);
            DismissDuplicatesCommand = new RelayCommand(() =>
            {
                _duplicatesDismissed = true;
                OnPropertyChanged(nameof(HasDuplicates));
            });
        }

        /// <summary>The candidate was saved; carries their id, to open the file on its Dossier tab.</summary>
        public event EventHandler<string>? Registered;

        /// <summary>A possible duplicate was opened instead; carries its id.</summary>
        public event EventHandler<string>? OpenCandidateRequested;

        public event EventHandler? Cancelled;

        public event EventHandler<string>? Notify;

        public Localizer L { get; }

        public CandidateFormViewModel Form { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand SaveAndNextCommand { get; }

        public RelayCommand CancelCommand { get; }

        public RelayCommand ChangePhotoCommand { get; }

        public RelayCommand DismissDuplicatesCommand { get; }

        public ObservableCollection<CategoryPlateViewModel> Categories { get; } = new ObservableCollection<CategoryPlateViewModel>();

        public ObservableCollection<DocumentChipViewModel> Documents { get; } = new ObservableCollection<DocumentChipViewModel>();

        public ObservableCollection<DuplicateViewModel> Duplicates { get; } = new ObservableCollection<DuplicateViewModel>();

        public bool HasDuplicates => Duplicates.Count > 0 && !_duplicatesDismissed;

        public bool HasNoCategory => Categories.Count == 0;

        public string CategoryCode { get; private set; } = "";

        public string DocumentsTitle { get; private set; } = "";

        public string AgeText { get; private set; } = "";

        public bool HasAge => AgeText.Length > 0;

        public bool IsMinor { get; private set; }

        public string ErrorSummary { get; private set; } = "";

        public bool HasErrorSummary => ErrorSummary.Length > 0;

        public string PreviewCaption { get; private set; } = "";

        public string PreviewName { get; private set; } = "";

        public string PreviewArabicName { get; private set; } = "";

        public bool HasPreviewArabicName => PreviewArabicName.Length > 0;

        public string PreviewDetails { get; private set; } = "";

        public string EnrolmentStep { get; private set; } = "";

        public string DocumentsStep { get; private set; } = "";

        public ImageSource? Photo
        {
            get => _photo;
            private set
            {
                if (SetProperty(ref _photo, value))
                {
                    OnPropertyChanged(nameof(HasPhoto));
                    OnPropertyChanged(nameof(HasNoPhoto));
                }
            }
        }

        public bool HasPhoto => _photo != null;

        public bool HasNoPhoto => _photo == null;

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

        /// <summary>An empty form, on the first category of the programmes in force.</summary>
        public void Start()
        {
            _current = _programmes();
            _categoryId = _current.Select(programme => programme.CategoryId).FirstOrDefault() ?? "";
            _photoPath = "";
            _photoFolder = Guid.NewGuid().ToString();
            Photo = null;
            _duplicateKey = "";
            _duplicatesDismissed = false;
            Duplicates.Clear();
            Error = "";
            Form.Clear(() => _categoryId);
            BuildCategories();
            Refresh();
        }

        public void Relabel()
        {
            Form.Relabel();
            BuildCategories();
            Refresh();
        }

        private void PickCategory(string categoryId)
        {
            _categoryId = categoryId;
            BuildCategories();
            Form.Recheck();
            Refresh();
        }

        private void BuildCategories()
        {
            Categories.Clear();
            foreach (var programme in _current)
            {
                var id = programme.CategoryId;
                Categories.Add(new CategoryPlateViewModel(programme.CategoryCode,
                    L.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr,
                    id == _categoryId, new RelayCommand(() => PickCategory(id))));
            }
        }

        private void Refresh()
        {
            var today = Today();
            var age = CandidateRules.Age(Form.Birth.Value, today);
            AgeText = age.HasValue && age.Value >= 0 && age.Value < 120 ? L.Format("form.age", age.Value) : "";
            IsMinor = age.HasValue && age.Value >= 0 && age.Value < CandidateRules.MajorityAge;

            var chosen = _current.FirstOrDefault(programme => programme.CategoryId == _categoryId);
            CategoryCode = chosen?.CategoryCode ?? "";
            Documents.Clear();
            if (chosen != null)
            {
                foreach (var document in chosen.Documents.OrderByDescending(line => line.Mandatory || Parental(line)))
                {
                    var mandatory = document.Mandatory || (IsMinor && Parental(document));
                    Documents.Add(new DocumentChipViewModel(L.Language == "ar" && document.LabelAr.Length > 0 ? document.LabelAr : document.LabelFr, mandatory));
                }
            }

            DocumentsTitle = Upper(L.Format("form.documentsFor", CategoryCode));
            DocumentsStep = L.Format("form.step.documents", Documents.Count, Documents.Count(document => document.IsMandatory));
            EnrolmentStep = L.Format("form.step.enrolment", CategoryCode, Display(today));
            PreviewCaption = Upper(L.Format("form.preview.caption", CategoryCode));
            var name = (Form.Family.Value.Trim().ToUpperInvariant() + " " + Form.Given.Value.Trim()).Trim();
            PreviewName = name.Length > 0 ? Upper(name) : Upper(L["form.preview.noName"]);
            PreviewArabicName = (Form.ArabicFamily.Value.Trim() + " " + Form.ArabicGiven.Value.Trim()).Trim();
            var details = new List<string>();
            var birth = Form.Birth.Value.Trim();
            if (birth.Length > 0)
            {
                details.Add(Form.BirthPlace.Value.Trim().Length > 0 ? L.Format("file.bornAt", birth, Form.BirthPlace.Value.Trim()) : L.Format("file.born", birth));
            }

            if (Form.IsMale || Form.IsFemale)
            {
                details.Add(L["candidate.sex." + Form.Sex].ToLowerInvariant());
            }

            if (Form.Phone.Value.Trim().Length > 0)
            {
                details.Add(Form.Phone.Value.Trim());
            }

            PreviewDetails = details.Count > 0 ? string.Join(" · ", details) : "—";
            ErrorSummary = Form.Tried ? Summary(Form.Check()) : "";

            FindDuplicates();
            foreach (var property in new[]
            {
                nameof(HasNoCategory), nameof(CategoryCode), nameof(DocumentsTitle), nameof(DocumentsStep), nameof(EnrolmentStep), nameof(AgeText),
                nameof(HasAge), nameof(IsMinor), nameof(PreviewCaption), nameof(PreviewName), nameof(PreviewArabicName), nameof(HasPreviewArabicName),
                nameof(PreviewDetails), nameof(ErrorSummary), nameof(HasErrorSummary)
            })
            {
                OnPropertyChanged(property);
            }
        }

        /// <summary>Looks again only when the family or given name changed.</summary>
        private void FindDuplicates()
        {
            var key = CandidateRules.NameKey(Form.Family.Value) + "|" + CandidateRules.NameKey(Form.Given.Value);
            if (key == _duplicateKey)
            {
                return;
            }

            _duplicateKey = key;
            _duplicatesDismissed = false;
            Duplicates.Clear();
            foreach (var match in _candidates.PossibleDuplicates(Form.Family.Value, Form.Given.Value))
            {
                var id = match.Id;
                Duplicates.Add(new DuplicateViewModel(
                    match.CategoryCode,
                    match.FamilyName.ToUpperInvariant() + " " + match.GivenName,
                    MatchDetail(match),
                    new RelayCommand(() => OpenCandidateRequested?.Invoke(this, id))));
            }

            OnPropertyChanged(nameof(HasDuplicates));
        }

        private string MatchDetail(CandidateMatch match)
        {
            var parts = new List<string> { match.PublicCode, L.Format("file.born", Display(match.BirthDate)) };
            if (match.Status == "archived")
            {
                parts.Add(L["form.duplicate.archived"]);
            }
            else if (match.CategoryCode.Length > 0)
            {
                parts.Add(match.Phase == Phases.Licensed
                    ? L.Format("form.duplicate.licensed", match.CategoryCode)
                    : L.Format("form.duplicate.phase", match.CategoryCode, L["phase." + (Phases.Known(match.Phase) ? match.Phase : Phases.Code)].ToLowerInvariant()));
            }

            return string.Join(" · ", parts);
        }

        private void ChangePhoto()
        {
            var picked = _pickPhoto(_photoFolder);
            if (picked == null)
            {
                return;
            }

            _photoPath = picked;
            Photo = _loadPhoto(picked);
        }

        private void Save(bool next)
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            var missing = Form.Check();
            if (missing.Count > 0)
            {
                ErrorSummary = Summary(missing);
                Error = "";
                OnPropertyChanged(nameof(ErrorSummary));
                OnPropertyChanged(nameof(HasErrorSummary));
                return;
            }

            var errors = _candidates.Register(Form.Draft(_categoryId, _photoPath), user.Value, Now(), out var candidateId);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            var name = Form.Family.Value.Trim().ToUpperInvariant() + " " + Form.Given.Value.Trim();
            if (next)
            {
                Notify?.Invoke(this, L.Format("form.toast.next", name));
                Start();
                return;
            }

            Notify?.Invoke(this, L["dossier.toast.registered"]);
            Registered?.Invoke(this, candidateId);
        }

        private string Summary(IReadOnlyList<string> missing)
        {
            return missing.Count == 0 ? "" : L.Format(missing.Count == 1 ? "form.errors.one" : "form.errors.many", missing.Count,
                string.Join(", ", missing.Select(key => key == CandidateFields.Category ? L["form.field.category"].ToLowerInvariant() : Form.FieldName(key))));
        }

        private static bool Parental(DocumentLine line)
        {
            return line.Code == CandidateRules.ParentalAuthorization;
        }

        private string Upper(string text)
        {
            return L.Language == "ar" ? text : text.ToUpper(CultureInfo.GetCultureInfo("fr-FR"));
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

    /// <summary>A licence category as a sign plate to pick: its letter and name.</summary>
    public sealed class CategoryPlateViewModel
    {
        public CategoryPlateViewModel(string code, string name, bool isSelected, RelayCommand command)
        {
            Code = code;
            Name = name;
            IsSelected = isSelected;
            Command = command;
        }

        public string Code { get; }

        public string Name { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class DocumentChipViewModel
    {
        public DocumentChipViewModel(string name, bool isMandatory)
        {
            Name = name;
            IsMandatory = isMandatory;
        }

        public string Name { get; }

        public bool IsMandatory { get; }
    }

    /// <summary>Someone already on file under the same name.</summary>
    public sealed class DuplicateViewModel
    {
        public DuplicateViewModel(string categoryCode, string name, string detail, RelayCommand openCommand)
        {
            CategoryCode = categoryCode;
            Name = name;
            Detail = detail;
            OpenCommand = openCommand;
        }

        public string CategoryCode { get; }

        public bool HasCategory => CategoryCode.Length > 0;

        public string Name { get; }

        public string Detail { get; }

        public RelayCommand OpenCommand { get; }
    }
}
