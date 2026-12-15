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
    /// <summary>A scan copied into the data folder for a document: its relative path and checksum.</summary>
    public sealed class AttachedScan
    {
        public AttachedScan(string relativePath, string sha256)
        {
            RelativePath = relativePath;
            Sha256 = sha256;
        }

        public string RelativePath { get; }

        public string Sha256 { get; }
    }

    /// <summary>
    /// The Dossier tab of the candidate file: whether the file is ready for the next exam, the documents with
    /// what can be done to each (attach a scan, received on paper, reuse from another enrolment, check, refuse),
    /// the identity card (read, then edit) and the enrolment card (delegation file, other enrolments, new one).
    /// With no file open it is the new-candidate form.
    /// </summary>
    public sealed class CandidateDossierViewModel : ObservableObject
    {
        private const string All = "all";
        private const string ToDo = "todo";
        private const string Missing = "missing";
        private const string Validated = "ok";
        private const int SoonDays = 30;

        private static readonly string[] Reasons = { "unreadable", "wrongDocument", "outdated", "other" };

        private readonly CandidateEditor _candidates;
        private readonly Func<Guid?> _currentUser;
        private readonly Func<IReadOnlyList<OptionViewModel>> _categories;
        private readonly Func<string, string, AttachedScan?> _attachScan;
        private readonly Func<string, string?> _pickPhoto;
        private readonly Func<string, ImageSource?> _loadPhoto;
        private CandidateFile? _file;
        private string _enrolmentId = "";
        private string _filter = All;
        private string _reviewId = "";
        private bool _editing;
        private string _error = "";
        private string _reviewError = "";
        private string _photoPath = "";
        private string _photoFolder = "";
        private ImageSource? _photo;

        public CandidateDossierViewModel(Localizer localizer, CandidateEditor candidates, Func<Guid?> currentUser,
            Func<IReadOnlyList<OptionViewModel>> categories, Func<string, string, AttachedScan?> attachScan,
            Func<string, string?> pickPhoto, Func<string, ImageSource?> loadPhoto)
        {
            L = localizer;
            _candidates = candidates;
            _currentUser = currentUser;
            _categories = categories;
            _attachScan = attachScan;
            _pickPhoto = pickPhoto;
            _loadPhoto = loadPhoto;
            EditCommand = new RelayCommand(StartEditing);
            SaveCommand = new RelayCommand(Save);
            CancelCommand = new RelayCommand(CancelEditing);
            ChangePhotoCommand = new RelayCommand(ChangePhoto);
            ValidateCommand = new RelayCommand(() => Review(true));
            RejectCommand = new RelayCommand(() => Review(false));
            CloseReviewCommand = new RelayCommand(() => SelectReview(""));
            ViewReviewFileCommand = new RelayCommand(() => OpenDocumentFile(_reviewId));
            SaveDelegationCommand = new RelayCommand(SaveDelegation);
            OpenEnrolmentCommand = new RelayCommand(OpenEnrolment);
            ArchiveCommand = new RelayCommand(Archive);
        }

        public event EventHandler<string>? Notify;

        /// <summary>The file changed: the shell reloads it.</summary>
        public event EventHandler? Changed;

        /// <summary>A new candidate was saved; carries their id.</summary>
        public event EventHandler<string>? Registered;

        public event EventHandler? Archived;

        /// <summary>Open a stored file (a scan) in the system viewer; carries its path relative to the data folder.</summary>
        public event EventHandler<string>? OpenFileRequested;

        /// <summary>Show another enrolment of this candidate; carries its id.</summary>
        public event EventHandler<string>? OpenEnrolmentRequested;

        /// <summary>A new enrolment was opened; carries its id so the file can show it.</summary>
        public event EventHandler<string>? EnrolmentOpened;

        public Localizer L { get; }

        /// <summary>Asks the person to confirm; set by the shell.</summary>
        public Func<string, bool> Confirm { get; set; } = message => true;

        public RelayCommand EditCommand { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand CancelCommand { get; }

        public RelayCommand ChangePhotoCommand { get; }

        public RelayCommand ValidateCommand { get; }

        public RelayCommand RejectCommand { get; }

        public RelayCommand CloseReviewCommand { get; }

        public RelayCommand ViewReviewFileCommand { get; }

        public RelayCommand SaveDelegationCommand { get; }

        public RelayCommand OpenEnrolmentCommand { get; }

        public RelayCommand ArchiveCommand { get; }

        public bool IsNew => _file == null;

        public bool HasFile => _file != null;

        public bool HasEnrolment => Enrolment != null;

        public bool Editing => _editing || _file == null;

        public bool Reading => !Editing;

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

        // Readiness band

        public bool Complete { get; private set; }

        public bool Incomplete => HasEnrolment && !Complete;

        public string BandTitle { get; private set; } = "";

        public string BandText { get; private set; } = "";

        public string MandatoryText { get; private set; } = "";

        // Documents

        public ObservableCollection<ChipViewModel> Filters { get; } = new ObservableCollection<ChipViewModel>();

        public ObservableCollection<DossierDocumentViewModel> Documents { get; } = new ObservableCollection<DossierDocumentViewModel>();

        public bool HasNoDocuments => HasEnrolment && Documents.Count == 0;

        // Review panel

        public bool IsReviewing => ReviewDocument != null;

        public string ReviewName { get; private set; } = "";

        public string ReviewDetail { get; private set; } = "";

        public bool ReviewHasExpiry => ReviewDocument?.HasExpiry ?? false;

        public bool ReviewHasFile => (ReviewDocument?.FileRelativePath.Length ?? 0) > 0;

        public string ReviewExpiry { get; set; } = "";

        public ObservableCollection<OptionViewModel> ReviewReasons { get; } = new ObservableCollection<OptionViewModel>();

        public string ReviewReason { get; set; } = Reasons[0];

        public string ReviewError
        {
            get => _reviewError;
            private set
            {
                if (SetProperty(ref _reviewError, value))
                {
                    OnPropertyChanged(nameof(HasReviewError));
                }
            }
        }

        public bool HasReviewError => _reviewError.Length > 0;

        // Identity: read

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

        public string ShownName { get; private set; } = "";

        public string ShownArabicName { get; private set; } = "";

        public string ShownBirth { get; private set; } = "";

        public string ShownSex { get; private set; } = "";

        public string ShownPhone { get; private set; } = "";

        public string ShownAddress { get; private set; } = "";

        public string ShownNotes { get; private set; } = "";

        public bool HasNotes => ShownNotes.Length > 0;

        // Identity: edit

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string ArabicFamilyName { get; set; } = "";

        public string ArabicGivenName { get; set; } = "";

        /// <summary>dd/MM/yyyy, bound to the DateField.</summary>
        public string BirthDate { get; set; } = "";

        public string BirthPlace { get; set; } = "";

        public string Sex { get; set; } = "";

        public string Phone { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Commune { get; set; } = "";

        public string Notes { get; set; } = "";

        public ObservableCollection<OptionViewModel> Sexes { get; } = new ObservableCollection<OptionViewModel>();

        /// <summary>Licence categories; chosen for a new candidate, or for a new enrolment.</summary>
        public ObservableCollection<OptionViewModel> Categories { get; } = new ObservableCollection<OptionViewModel>();

        public string CategoryId { get; set; } = "";

        // Enrolment card

        public string CategoryCode { get; private set; } = "";

        public string EnrolmentTitle { get; private set; } = "";

        public string EnrolmentDetail { get; private set; } = "";

        public string DelegationNumber { get; set; } = "";

        public string DelegationDate { get; set; } = "";

        public ObservableCollection<OtherEnrolmentViewModel> OtherEnrolments { get; } = new ObservableCollection<OtherEnrolmentViewModel>();

        public bool HasOtherEnrolments => OtherEnrolments.Count > 0;

        public string NewCategoryId { get; set; } = "";

        private EnrolmentRecord? Enrolment => _file?.Enrolments.FirstOrDefault(item => item.Id == _enrolmentId);

        private EnrolmentDocument? ReviewDocument => Enrolment?.Documents.FirstOrDefault(document => document.Id == _reviewId && ToCheck(document));

        /// <summary>Shows a file. Keeps the filter, the document under review and an identity being edited when the candidate is the same.</summary>
        public void Load(CandidateFile file, string enrolmentId)
        {
            var same = _file != null && _file.Id == file.Id;
            _file = file;
            _enrolmentId = enrolmentId;
            if (!same)
            {
                _filter = All;
                _reviewId = "";
                _editing = false;
            }

            if (!_editing)
            {
                FillFields(file);
            }

            _photoPath = file.PhotoRelativePath;
            _photoFolder = file.Id;
            Photo = _photoPath.Length > 0 ? _loadPhoto(_photoPath) : null;
            var enrolment = Enrolment;
            DelegationNumber = enrolment?.DelegationFileNumber ?? "";
            DelegationDate = Display(enrolment?.DelegationFiledOn ?? "");
            NewCategoryId = "";
            Error = "";
            Rebuild();
        }

        /// <summary>The new-candidate form, empty.</summary>
        public void StartNew()
        {
            _file = null;
            _enrolmentId = "";
            _reviewId = "";
            _editing = true;
            _photoPath = "";
            _photoFolder = Guid.NewGuid().ToString();
            Photo = null;
            FamilyName = GivenName = ArabicFamilyName = ArabicGivenName = BirthDate = BirthPlace = Sex = Phone = AddressLine = Commune = Notes = "";
            var categories = _categories();
            CategoryId = categories.Count > 0 ? categories[0].Id : "";
            Error = "";
            Rebuild();
        }

        public void Relabel()
        {
            Rebuild();
        }

        private void FillFields(CandidateFile file)
        {
            FamilyName = file.FamilyName;
            GivenName = file.GivenName;
            ArabicFamilyName = file.ArabicFamilyName;
            ArabicGivenName = file.ArabicGivenName;
            BirthDate = Display(file.BirthDate);
            BirthPlace = file.BirthPlace;
            Sex = file.Sex;
            Phone = file.Phone;
            AddressLine = file.AddressLine;
            Commune = file.Commune;
            Notes = file.Notes;
            CategoryId = Enrolment?.CategoryId ?? file.Enrolments.Select(item => item.CategoryId).LastOrDefault() ?? "";
        }

        private void Rebuild()
        {
            BuildChoices();
            BuildIdentity();
            BuildEnrolment();
            BuildDocuments();
            BuildReview();
            foreach (var name in new[]
            {
                nameof(IsNew), nameof(HasFile), nameof(HasEnrolment), nameof(Editing), nameof(Reading), nameof(Complete), nameof(Incomplete),
                nameof(BandTitle), nameof(BandText), nameof(MandatoryText), nameof(HasNoDocuments), nameof(ShownName), nameof(ShownArabicName),
                nameof(ShownBirth), nameof(ShownSex), nameof(ShownPhone), nameof(ShownAddress), nameof(ShownNotes), nameof(HasNotes),
                nameof(FamilyName), nameof(GivenName), nameof(ArabicFamilyName), nameof(ArabicGivenName), nameof(BirthDate), nameof(BirthPlace),
                nameof(Sex), nameof(Phone), nameof(AddressLine), nameof(Commune), nameof(Notes), nameof(CategoryId), nameof(CategoryCode),
                nameof(EnrolmentTitle), nameof(EnrolmentDetail), nameof(DelegationNumber), nameof(DelegationDate), nameof(HasOtherEnrolments),
                nameof(NewCategoryId)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private void BuildChoices()
        {
            Sexes.Clear();
            Sexes.Add(new OptionViewModel("", "—"));
            Sexes.Add(new OptionViewModel(Application.Sexes.Male, L["candidate.sex.M"]));
            Sexes.Add(new OptionViewModel(Application.Sexes.Female, L["candidate.sex.F"]));
            Categories.Clear();
            foreach (var category in _categories())
            {
                Categories.Add(category);
            }

            ReviewReasons.Clear();
            foreach (var reason in Reasons)
            {
                ReviewReasons.Add(new OptionViewModel(reason, L["dossier.reason." + reason]));
            }
        }

        private void BuildIdentity()
        {
            if (_file == null)
            {
                ShownName = ShownArabicName = ShownBirth = ShownSex = ShownPhone = ShownAddress = ShownNotes = "";
                return;
            }

            ShownName = _file.FamilyName.ToUpper(CultureInfo.GetCultureInfo("fr-FR")) + " " + _file.GivenName;
            ShownArabicName = (_file.ArabicFamilyName + " " + _file.ArabicGivenName).Trim();
            var born = Display(_file.BirthDate);
            ShownBirth = _file.BirthPlace.Length > 0 ? born + " · " + _file.BirthPlace : born;
            ShownSex = _file.Sex == Application.Sexes.Male || _file.Sex == Application.Sexes.Female ? L["candidate.sex." + _file.Sex] : "—";
            ShownPhone = _file.Phone;
            ShownAddress = string.Join(" · ", new[] { _file.AddressLine, _file.Commune }.Where(part => !string.IsNullOrWhiteSpace(part)));
            ShownNotes = _file.Notes;
        }

        private void BuildEnrolment()
        {
            OtherEnrolments.Clear();
            var enrolment = Enrolment;
            if (_file == null || enrolment == null)
            {
                CategoryCode = EnrolmentTitle = EnrolmentDetail = "";
                return;
            }

            CategoryCode = enrolment.CategoryCode;
            EnrolmentTitle = L.Format("dossier.enrolmentTitle", enrolment.PublicCode, enrolment.CategoryCode);
            var phase = Phases.Known(enrolment.Phase) ? enrolment.Phase : Phases.Code;
            EnrolmentDetail = L.Format("dossier.enrolmentDetail", Display(enrolment.RegisteredOn), L["phase." + phase].ToLowerInvariant());
            foreach (var other in _file.Enrolments.Where(item => item.Id != enrolment.Id).Reverse())
            {
                var id = other.Id;
                var state = other.Phase == Phases.Licensed ? L["phase.licensed"] : L["phase." + (Phases.Known(other.Phase) ? other.Phase : Phases.Code)];
                OtherEnrolments.Add(new OtherEnrolmentViewModel(other.CategoryCode, other.PublicCode + " · " + state.ToLowerInvariant(),
                    new RelayCommand(() => OpenEnrolmentRequested?.Invoke(this, id))));
            }
        }

        private void BuildDocuments()
        {
            Filters.Clear();
            Documents.Clear();
            var enrolment = Enrolment;
            if (enrolment == null)
            {
                Complete = false;
                BandTitle = BandText = MandatoryText = "";
                return;
            }

            var documents = enrolment.Documents.OrderByDescending(document => document.Mandatory).ThenBy(document => Label(document)).ToList();
            var mandatory = documents.Where(document => document.Mandatory).ToList();
            var blocking = mandatory.Where(document => document.Status != DocumentStatuses.Validated).ToList();
            Complete = blocking.Count == 0;
            MandatoryText = L.Format("dossier.mandatory", mandatory.Count - blocking.Count, mandatory.Count);
            BandTitle = Complete ? L["dossier.complete"] : L.Format(blocking.Count == 1 ? "dossier.blockingOne" : "dossier.blocking", blocking.Count);
            BandText = Complete
                ? L["dossier.completeHint"]
                : string.Join(" · ", blocking.Select(document => Label(document) + " (" + L["dossier.status." + document.Status].ToLowerInvariant() + ")"));

            var counts = new Dictionary<string, int>
            {
                { All, documents.Count },
                { ToDo, documents.Count(document => Matches(document, ToDo)) },
                { Missing, documents.Count(document => Matches(document, Missing)) },
                { Validated, documents.Count(document => Matches(document, Validated)) }
            };
            foreach (var key in new[] { All, ToDo, Missing, Validated })
            {
                var filter = key;
                Filters.Add(new ChipViewModel(L["dossier.filter." + key] + " · " + counts[key], key == _filter, new RelayCommand(() =>
                {
                    _filter = filter;
                    BuildDocuments();
                    OnPropertyChanged(nameof(HasNoDocuments));
                })));
            }

            var today = DateTime.Today;
            foreach (var document in documents.Where(item => Matches(item, _filter)))
            {
                Documents.Add(Row(document, enrolment, today));
            }
        }

        private DossierDocumentViewModel Row(EnrolmentDocument document, EnrolmentRecord enrolment, DateTime today)
        {
            var id = document.Id;
            var missing = IsMissing(document);
            var source = missing ? CopySource(document, enrolment.Id) : null;
            var notes = new List<string>();
            if (document.Status == DocumentStatuses.Rejected)
            {
                notes.Add(document.Comments.Length > 0 ? L.Format("dossier.note.rejected", document.Comments) : L["dossier.status.rejected"]);
            }
            else if (document.Status == DocumentStatuses.Expired)
            {
                notes.Add(L.Format("dossier.note.expired", Display(document.ExpiryOn)));
            }
            else if (!missing && document.FileRelativePath.Length == 0)
            {
                notes.Add(L["dossier.note.paper"]);
            }

            if (source != null)
            {
                notes.Add(L.Format("dossier.note.copyable", source.Value.Enrolment));
            }

            var expiryState = "none";
            var expiry = "—";
            if (document.ExpiryOn.Length > 0)
            {
                expiry = Display(document.ExpiryOn);
                var day = DateTime.ParseExact(document.ExpiryOn.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                expiryState = day < today ? "past" : (day - today).TotalDays <= SoonDays ? "soon" : "set";
            }
            else if (document.HasExpiry && ToCheck(document))
            {
                expiry = L["dossier.expiryToSet"];
                expiryState = "soon";
            }

            return new DossierDocumentViewModel
            {
                Name = document.LabelFr,
                ArabicName = document.LabelAr,
                Tag = L[document.Mandatory ? "dossier.mandatoryTag" : "dossier.optionalTag"],
                IsMandatory = document.Mandatory,
                Note = string.Join(" · ", notes),
                Mark = document.Status == DocumentStatuses.Validated ? "ok" : ToCheck(document) ? "check" : document.Mandatory ? "missing" : "optional",
                StatusKey = document.Status,
                StatusText = L["dossier.status." + document.Status],
                Submitted = document.SubmittedOn.Length > 0 ? Display(document.SubmittedOn) : "—",
                Expiry = expiry,
                ExpiryState = expiryState,
                IsSelected = id == _reviewId,
                CanReview = ToCheck(document),
                CanAttach = missing,
                CanCopy = source != null,
                CopyLabel = source == null ? "" : L.Format("dossier.copyFrom", source.Value.Enrolment),
                CanView = document.FileRelativePath.Length > 0 && !ToCheck(document),
                CanReplace = document.Status == DocumentStatuses.Validated,
                ReviewCommand = new RelayCommand(() => SelectReview(id)),
                AttachCommand = new RelayCommand(() => Attach(id)),
                PaperCommand = new RelayCommand(() => Received(id)),
                CopyCommand = new RelayCommand(() =>
                {
                    if (source != null)
                    {
                        Copy(id, source.Value.DocumentId);
                    }
                }),
                ViewCommand = new RelayCommand(() => OpenDocumentFile(id)),
                ReplaceCommand = new RelayCommand(() => Attach(id))
            };
        }

        private void BuildReview()
        {
            var document = ReviewDocument;
            if (document == null)
            {
                _reviewId = "";
                ReviewName = ReviewDetail = "";
            }
            else
            {
                ReviewName = Label(document);
                ReviewDetail = document.FileRelativePath.Length > 0
                    ? L.Format("dossier.reviewScan", Display(document.SubmittedOn))
                    : L.Format("dossier.reviewPaper", Display(document.SubmittedOn));
            }

            foreach (var name in new[] { nameof(IsReviewing), nameof(ReviewName), nameof(ReviewDetail), nameof(ReviewHasExpiry), nameof(ReviewHasFile), nameof(ReviewExpiry), nameof(ReviewReason) })
            {
                OnPropertyChanged(name);
            }
        }

        private void SelectReview(string documentId)
        {
            _reviewId = documentId;
            ReviewExpiry = "";
            ReviewReason = Reasons[0];
            ReviewError = "";
            foreach (var row in Documents)
            {
                row.IsSelected = false;
            }

            BuildDocuments();
            BuildReview();
        }

        private void Review(bool accepted)
        {
            var user = _currentUser();
            var document = ReviewDocument;
            if (user == null || document == null)
            {
                return;
            }

            var reason = ReviewReason == "other" || !Reasons.Contains(ReviewReason) ? L["dossier.reason.other"] : L["dossier.reason." + ReviewReason];
            var errors = _candidates.ReviewDocument(document.Id, accepted, document.HasExpiry, ReviewExpiry, reason, user.Value,
                DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Now());
            if (errors.Count > 0)
            {
                ReviewError = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            _reviewId = "";
            ReviewError = "";
            Done(L.Format(accepted ? "dossier.toast.validated" : "dossier.toast.rejected", Label(document)));
        }

        private void Attach(string documentId)
        {
            var document = Enrolment?.Documents.FirstOrDefault(item => item.Id == documentId);
            if (_file == null || document == null)
            {
                return;
            }

            var scan = _attachScan(_file.Id, documentId);
            if (scan == null)
            {
                return;
            }

            _candidates.AttachFile(documentId, scan.RelativePath, scan.Sha256, Now());
            _reviewId = documentId;
            Done(L.Format("dossier.toast.attached", Label(document)));
        }

        private void Received(string documentId)
        {
            var user = _currentUser();
            var document = Enrolment?.Documents.FirstOrDefault(item => item.Id == documentId);
            if (user == null || document == null)
            {
                return;
            }

            _candidates.MarkReceived(documentId, user.Value, Now());
            _reviewId = documentId;
            Done(L.Format("dossier.toast.paper", Label(document)));
        }

        private void Copy(string documentId, string sourceId)
        {
            var document = Enrolment?.Documents.FirstOrDefault(item => item.Id == documentId);
            if (document == null)
            {
                return;
            }

            var errors = _candidates.CopyFile(sourceId, _enrolmentId, Now());
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            _reviewId = documentId;
            Done(L.Format("dossier.toast.copied", Label(document)));
        }

        private void OpenDocumentFile(string documentId)
        {
            var document = Enrolment?.Documents.FirstOrDefault(item => item.Id == documentId);
            if (document != null && document.FileRelativePath.Length > 0)
            {
                OpenFileRequested?.Invoke(this, document.FileRelativePath);
            }
        }

        private void StartEditing()
        {
            if (_file != null)
            {
                FillFields(_file);
            }

            _editing = true;
            Error = "";
            Rebuild();
        }

        private void CancelEditing()
        {
            _editing = false;
            if (_file != null)
            {
                FillFields(_file);
                Photo = _file.PhotoRelativePath.Length > 0 ? _loadPhoto(_file.PhotoRelativePath) : null;
                _photoPath = _file.PhotoRelativePath;
            }

            Error = "";
            Rebuild();
        }

        private void ChangePhoto()
        {
            var picked = _pickPhoto(_photoFolder.Length > 0 ? _photoFolder : Guid.NewGuid().ToString());
            if (picked == null)
            {
                return;
            }

            _photoPath = picked;
            Photo = _loadPhoto(picked);
            if (_file != null && !_editing)
            {
                // Outside the form, a new photo is saved at once.
                SaveIdentity(FillDraftFromFile(_file), L["dossier.toast.photo"]);
            }
        }

        private CandidateDraft FillDraftFromFile(CandidateFile file)
        {
            return new CandidateDraft
            {
                FamilyName = file.FamilyName,
                GivenName = file.GivenName,
                ArabicFamilyName = file.ArabicFamilyName,
                ArabicGivenName = file.ArabicGivenName,
                BirthDate = Display(file.BirthDate),
                BirthPlace = file.BirthPlace,
                Sex = file.Sex,
                Phone = file.Phone,
                AddressLine = file.AddressLine,
                Commune = file.Commune,
                Notes = file.Notes,
                CategoryId = Enrolment?.CategoryId ?? file.Enrolments.Select(item => item.CategoryId).LastOrDefault() ?? "",
                PhotoRelativePath = _photoPath
            };
        }

        private void Save()
        {
            var draft = new CandidateDraft
            {
                FamilyName = FamilyName,
                GivenName = GivenName,
                ArabicFamilyName = ArabicFamilyName,
                ArabicGivenName = ArabicGivenName,
                BirthDate = BirthDate,
                BirthPlace = BirthPlace,
                Sex = Sex,
                Phone = Phone,
                AddressLine = AddressLine,
                Commune = Commune,
                Notes = Notes,
                CategoryId = CategoryId,
                PhotoRelativePath = _photoPath
            };
            if (_file == null)
            {
                var user = _currentUser();
                if (user == null)
                {
                    return;
                }

                var errors = _candidates.Register(draft, user.Value, Now(), out var candidateId);
                if (errors.Count > 0)
                {
                    Error = string.Join(" ", errors.Select(key => L[key]));
                    return;
                }

                _editing = false;
                Error = "";
                Notify?.Invoke(this, L["dossier.toast.registered"]);
                Registered?.Invoke(this, candidateId);
                return;
            }

            SaveIdentity(draft, L["shell.saved"]);
        }

        private void SaveIdentity(CandidateDraft draft, string message)
        {
            if (_file == null)
            {
                return;
            }

            var errors = _candidates.Update(_file.Id, draft, Now());
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            _editing = false;
            Done(message);
        }

        private void SaveDelegation()
        {
            if (Enrolment == null)
            {
                return;
            }

            var errors = _candidates.SetDelegationFile(_enrolmentId, DelegationNumber, DelegationDate, Now());
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            Done(L["shell.saved"]);
        }

        private void OpenEnrolment()
        {
            var user = _currentUser();
            if (user == null || _file == null)
            {
                return;
            }

            var errors = _candidates.Enrol(_file.Id, NewCategoryId, user.Value, Now(), out var enrolmentId);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            Error = "";
            Notify?.Invoke(this, L["dossier.toast.enrolled"]);
            EnrolmentOpened?.Invoke(this, enrolmentId);
        }

        private void Archive()
        {
            if (_file == null || !Confirm(L["dossier.archiveConfirm"]))
            {
                return;
            }

            _candidates.Archive(_file.Id, Now());
            Notify?.Invoke(this, L["dossier.toast.archived"]);
            Archived?.Invoke(this, EventArgs.Empty);
        }

        private void Done(string message)
        {
            Error = "";
            Notify?.Invoke(this, message);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The same document, with a scan, in another enrolment of the candidate.</summary>
        private (string DocumentId, string Enrolment)? CopySource(EnrolmentDocument document, string enrolmentId)
        {
            if (_file == null)
            {
                return null;
            }

            foreach (var other in _file.Enrolments.Where(item => item.Id != enrolmentId))
            {
                var found = other.Documents.FirstOrDefault(item => item.Code == document.Code && item.FileRelativePath.Length > 0);
                if (found != null)
                {
                    return (found.Id, other.PublicCode);
                }
            }

            return null;
        }

        private static bool ToCheck(EnrolmentDocument document)
        {
            return document.Status == DocumentStatuses.Submitted || document.Status == DocumentStatuses.UnderReview;
        }

        private static bool IsMissing(EnrolmentDocument document)
        {
            return document.Status == DocumentStatuses.Missing || document.Status == DocumentStatuses.Rejected || document.Status == DocumentStatuses.Expired;
        }

        private static bool Matches(EnrolmentDocument document, string filter)
        {
            switch (filter)
            {
                case ToDo:
                    return ToCheck(document) || (document.Mandatory && IsMissing(document));
                case Missing:
                    return IsMissing(document);
                case Validated:
                    return document.Status == DocumentStatuses.Validated;
                default:
                    return true;
            }
        }

        private string Label(EnrolmentDocument document)
        {
            return L.Language == "ar" && document.LabelAr.Length > 0 ? document.LabelAr : document.LabelFr;
        }

        private static string Now()
        {
            return DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string Display(string iso)
        {
            return CandidatesBoardViewModel.Display(iso.Length > 10 ? iso.Substring(0, 10) : iso);
        }
    }

    public sealed class DossierDocumentViewModel : ObservableObject
    {
        private static readonly RelayCommand Nothing = new RelayCommand(() => { });
        private bool _isSelected;

        public string Name { get; set; } = "";

        public string ArabicName { get; set; } = "";

        public string Tag { get; set; } = "";

        public bool IsMandatory { get; set; }

        public string Note { get; set; } = "";

        public bool HasNote => Note.Length > 0;

        /// <summary>ok (blue disc), check (triangle), missing (no-entry disc) or optional (dashed ring).</summary>
        public string Mark { get; set; } = "";

        public string StatusKey { get; set; } = "";

        public string StatusText { get; set; } = "";

        public string Submitted { get; set; } = "";

        public string Expiry { get; set; } = "";

        /// <summary>none, set, soon (within 30 days, or to be entered) or past.</summary>
        public string ExpiryState { get; set; } = "";

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        public bool CanReview { get; set; }

        public bool CanAttach { get; set; }

        public bool CanCopy { get; set; }

        public string CopyLabel { get; set; } = "";

        public bool CanView { get; set; }

        public bool CanReplace { get; set; }

        public RelayCommand ReviewCommand { get; set; } = Nothing;

        public RelayCommand AttachCommand { get; set; } = Nothing;

        public RelayCommand PaperCommand { get; set; } = Nothing;

        public RelayCommand CopyCommand { get; set; } = Nothing;

        public RelayCommand ViewCommand { get; set; } = Nothing;

        public RelayCommand ReplaceCommand { get; set; } = Nothing;
    }

    public sealed class OtherEnrolmentViewModel
    {
        public OtherEnrolmentViewModel(string categoryCode, string detail, RelayCommand command)
        {
            CategoryCode = categoryCode;
            Detail = detail;
            Command = command;
        }

        public string CategoryCode { get; }

        public string Detail { get; }

        public RelayCommand Command { get; }
    }
}
