using System;
using System.Collections.Generic;
using System.Linq;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// One text field of the candidate form: its value, the error shown under it once the person tried to save,
    /// and, when editing, whether it differs from the value on file (shown as "MODIFIÉ", with the old value).
    /// </summary>
    public sealed class FormFieldViewModel : ObservableObject
    {
        private readonly Action _changed;
        private string _value = "";
        private string _original = "";
        private string _error = "";
        private string _label = "";
        private string _hint = "";
        private bool _tracked;
        private string _changedLabel = "";
        private string _beforeLabel = "";

        public FormFieldViewModel(string key, bool required, bool arabic, Action changed)
        {
            Key = key;
            IsRequired = required;
            IsArabic = arabic;
            _changed = changed;
        }

        /// <summary>One of <see cref="CandidateFields"/>.</summary>
        public string Key { get; }

        public bool IsRequired { get; }

        /// <summary>Typed right to left, in the Arabic font.</summary>
        public bool IsArabic { get; }

        public string Label
        {
            get => _label;
            set => SetProperty(ref _label, value ?? "");
        }

        /// <summary>A short line under the field (what it is printed on).</summary>
        public string Hint
        {
            get => _hint;
            set
            {
                if (SetProperty(ref _hint, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasHint));
                }
            }
        }

        public bool HasHint => _hint.Length > 0 && !HasError;

        public string Value
        {
            get => _value;
            set
            {
                if (SetProperty(ref _value, value ?? ""))
                {
                    OnPropertyChanged(nameof(IsChanged));
                    _changed();
                }
            }
        }

        /// <summary>The value on file differs from the one typed (editing only).</summary>
        public bool IsChanged => _tracked && !string.Equals(_value.Trim(), _original.Trim(), StringComparison.Ordinal);

        public string Before => _original.Trim().Length > 0 ? _original.Trim() : "—";

        /// <summary>"Avant : 0550 00 00 00", under a changed field.</summary>
        public string BeforeText => _beforeLabel + " " + Before;

        /// <summary>"MODIFIÉ", the tag on a changed field.</summary>
        public string ChangedLabel
        {
            get => _changedLabel;
            set => SetProperty(ref _changedLabel, value ?? "");
        }

        public string BeforeLabel
        {
            set
            {
                _beforeLabel = value ?? "";
                OnPropertyChanged(nameof(BeforeText));
            }
        }

        public string Error
        {
            get => _error;
            set
            {
                if (SetProperty(ref _error, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasError));
                    OnPropertyChanged(nameof(HasHint));
                }
            }
        }

        public bool HasError => _error.Length > 0;

        /// <summary>Sets the value without telling the form; <paramref name="track"/> keeps it as the value on file.</summary>
        public void Reset(string value, bool track)
        {
            _value = value ?? "";
            _original = _value;
            _tracked = track;
            _error = "";
            foreach (var name in new[] { nameof(Value), nameof(IsChanged), nameof(Before), nameof(BeforeText), nameof(Error), nameof(HasError), nameof(HasHint) })
            {
                OnPropertyChanged(name);
            }
        }
    }

    /// <summary>
    /// The candidate's identity as typed, shared by the new-candidate page and the edit panel. Errors show field by field,
    /// from the first attempt to save on, and follow the typing after that.
    /// </summary>
    public sealed class CandidateFormViewModel : ObservableObject
    {
        private string _sex = "";
        private string _originalSex = "";
        private bool _tracked;
        private bool _tried;
        private string _sexError = "";
        private bool _needsCategory;
        private Func<string> _categoryId = () => "";

        public CandidateFormViewModel(Localizer localizer)
        {
            L = localizer;
            Family = new FormFieldViewModel(CandidateFields.Family, true, false, Touched);
            Given = new FormFieldViewModel(CandidateFields.Given, true, false, Touched);
            ArabicFamily = new FormFieldViewModel(CandidateFields.ArabicFamily, false, true, Touched);
            ArabicGiven = new FormFieldViewModel(CandidateFields.ArabicGiven, false, true, Touched);
            Birth = new FormFieldViewModel(CandidateFields.Birth, true, false, Touched);
            BirthPlace = new FormFieldViewModel(CandidateFields.BirthPlace, false, false, Touched);
            Phone = new FormFieldViewModel(CandidateFields.Phone, true, false, Touched);
            Address = new FormFieldViewModel(CandidateFields.Address, true, false, Touched);
            Commune = new FormFieldViewModel(CandidateFields.Commune, true, false, Touched);
            Notes = new FormFieldViewModel(CandidateFields.Notes, false, false, Touched);
            MaleCommand = new RelayCommand(() => Sex = Sexes.Male);
            FemaleCommand = new RelayCommand(() => Sex = Sexes.Female);
            Relabel();
        }

        /// <summary>Something was typed or picked.</summary>
        public event EventHandler? Changed;

        public Localizer L { get; }

        public FormFieldViewModel Family { get; }

        public FormFieldViewModel Given { get; }

        public FormFieldViewModel ArabicFamily { get; }

        public FormFieldViewModel ArabicGiven { get; }

        public FormFieldViewModel Birth { get; }

        public FormFieldViewModel BirthPlace { get; }

        public FormFieldViewModel Phone { get; }

        public FormFieldViewModel Address { get; }

        public FormFieldViewModel Commune { get; }

        public FormFieldViewModel Notes { get; }

        public IEnumerable<FormFieldViewModel> Fields => new[] { Family, Given, Birth, BirthPlace, ArabicFamily, ArabicGiven, Phone, Commune, Address, Notes };

        public RelayCommand MaleCommand { get; }

        public RelayCommand FemaleCommand { get; }

        public string Sex
        {
            get => _sex;
            set
            {
                if (SetProperty(ref _sex, value ?? ""))
                {
                    OnPropertyChanged(nameof(IsMale));
                    OnPropertyChanged(nameof(IsFemale));
                    OnPropertyChanged(nameof(SexChanged));
                    Touched();
                }
            }
        }

        public bool IsMale => _sex == Sexes.Male;

        public bool IsFemale => _sex == Sexes.Female;

        public bool SexChanged => _tracked && _sex != _originalSex;

        public string SexBefore => _originalSex == Sexes.Male || _originalSex == Sexes.Female ? L["candidate.sex." + _originalSex] : "—";

        public string SexBeforeText => L["form.before"] + " " + SexBefore;

        public string SexChangedLabel { get; private set; } = "";

        public string SexError
        {
            get => _sexError;
            private set
            {
                if (SetProperty(ref _sexError, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasSexError));
                }
            }
        }

        public bool HasSexError => _sexError.Length > 0;

        /// <summary>The person tried to save: errors show and follow the typing.</summary>
        public bool Tried => _tried;

        /// <summary>The category error (new candidate only), as a text.</summary>
        public string CategoryError { get; private set; } = "";

        public bool HasCategoryError => CategoryError.Length > 0;

        /// <summary>Keys of the fields that differ from the file (editing).</summary>
        public IReadOnlyList<string> ChangedKeys
        {
            get
            {
                var keys = Fields.Where(field => field.IsChanged).Select(field => field.Key).ToList();
                if (SexChanged)
                {
                    keys.Add(CandidateFields.Sex);
                }

                return keys;
            }
        }

        /// <summary>The form names, for the error summary: "nom, téléphone".</summary>
        public string FieldName(string key)
        {
            return L["history.field." + key].ToLowerInvariant();
        }

        /// <summary>Empty, for a new candidate.</summary>
        public void Clear(Func<string> categoryId)
        {
            _tracked = false;
            _tried = false;
            _needsCategory = true;
            _categoryId = categoryId;
            foreach (var field in Fields)
            {
                field.Reset("", false);
            }

            _sex = _originalSex = "";
            ClearErrors();
            Notify();
        }

        /// <summary>The file's identity, kept as the reference for "MODIFIÉ".</summary>
        public void Fill(CandidateFile file)
        {
            _tracked = true;
            _tried = false;
            _needsCategory = false;
            _categoryId = () => "";
            Family.Reset(file.FamilyName, true);
            Given.Reset(file.GivenName, true);
            ArabicFamily.Reset(file.ArabicFamilyName, true);
            ArabicGiven.Reset(file.ArabicGivenName, true);
            Birth.Reset(CandidateRules.ToDisplayDate(file.BirthDate), true);
            BirthPlace.Reset(file.BirthPlace, true);
            Phone.Reset(file.Phone, true);
            Address.Reset(file.AddressLine, true);
            Commune.Reset(file.Commune, true);
            Notes.Reset(file.Notes, true);
            _sex = _originalSex = file.Sex;
            ClearErrors();
            Notify();
        }

        public CandidateDraft Draft(string categoryId, string photoRelativePath)
        {
            return new CandidateDraft
            {
                FamilyName = Family.Value.Trim(),
                GivenName = Given.Value.Trim(),
                ArabicFamilyName = ArabicFamily.Value.Trim(),
                ArabicGivenName = ArabicGiven.Value.Trim(),
                BirthDate = Birth.Value.Trim(),
                BirthPlace = BirthPlace.Value.Trim(),
                Sex = _sex,
                Phone = Phone.Value.Trim(),
                AddressLine = Address.Value.Trim(),
                Commune = Commune.Value.Trim(),
                Notes = Notes.Value.Trim(),
                CategoryId = categoryId,
                PhotoRelativePath = photoRelativePath
            };
        }

        /// <summary>Marks the fields in error; from now on errors follow the typing. Returns the keys in error, in form order.</summary>
        public IReadOnlyList<string> Check()
        {
            _tried = true;
            OnPropertyChanged(nameof(Tried));
            return ShowErrors();
        }

        public void Relabel()
        {
            foreach (var field in Fields)
            {
                field.Label = L["form.field." + field.Key];
                field.ChangedLabel = L["form.changed"];
                field.BeforeLabel = L["form.before"];
            }

            SexChangedLabel = L["form.changed"];
            OnPropertyChanged(nameof(SexChangedLabel));
            OnPropertyChanged(nameof(SexBeforeText));

            Birth.Hint = L["form.hint.birth"];
            BirthPlace.Hint = L["form.hint.birthPlace"];
            Notes.Hint = "";
            if (_tried)
            {
                ShowErrors();
            }

            OnPropertyChanged(nameof(SexBefore));
        }

        private IReadOnlyList<string> ShowErrors()
        {
            var errors = CandidateRules.FieldErrors(Draft(_categoryId(), ""), _needsCategory);
            foreach (var field in Fields)
            {
                field.Error = errors.TryGetValue(field.Key, out var key) ? L[key] : "";
            }

            SexError = errors.TryGetValue(CandidateFields.Sex, out var sexKey) ? L[sexKey] : "";
            CategoryError = errors.TryGetValue(CandidateFields.Category, out var categoryKey) ? L[categoryKey] : "";
            OnPropertyChanged(nameof(CategoryError));
            OnPropertyChanged(nameof(HasCategoryError));
            var order = new[]
            {
                CandidateFields.Family, CandidateFields.Given, CandidateFields.Birth, CandidateFields.Sex, CandidateFields.Phone,
                CandidateFields.Commune, CandidateFields.Address, CandidateFields.Category
            };
            return order.Where(errors.ContainsKey).ToList();
        }

        private void ClearErrors()
        {
            foreach (var field in Fields)
            {
                field.Error = "";
            }

            SexError = "";
            CategoryError = "";
            OnPropertyChanged(nameof(CategoryError));
            OnPropertyChanged(nameof(HasCategoryError));
        }

        /// <summary>The category was picked again (new candidate): its error follows too.</summary>
        public void Recheck()
        {
            Touched();
        }

        private void Touched()
        {
            if (_tried)
            {
                ShowErrors();
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Notify()
        {
            foreach (var name in new[] { nameof(Sex), nameof(IsMale), nameof(IsFemale), nameof(SexChanged), nameof(SexBefore), nameof(SexBeforeText), nameof(Tried) })
            {
                OnPropertyChanged(name);
            }
        }
    }
}
