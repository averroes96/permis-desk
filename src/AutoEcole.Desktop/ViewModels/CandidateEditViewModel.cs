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
    /// "Modifier le candidat", the side panel over the candidate file: the identity with each changed field marked and its
    /// old value, the category shown but locked, a warning when the change reaches a list already at the delegation,
    /// and the history of the file from the audit table.
    /// </summary>
    public sealed class CandidateEditViewModel : ObservableObject
    {
        private readonly CandidateEditor _candidates;
        private readonly Func<Guid?> _currentUser;
        private CandidateFile? _file;
        private string _enrolmentId = "";
        private bool _isOpen;
        private string _error = "";

        public CandidateEditViewModel(Localizer localizer, CandidateEditor candidates, Func<Guid?> currentUser)
        {
            L = localizer;
            _candidates = candidates;
            _currentUser = currentUser;
            Form = new CandidateFormViewModel(localizer);
            Form.Changed += (sender, args) => Refresh();
            SaveCommand = Gate.Command(Permissions.CandidatesWrite, Save);
            CloseCommand = new RelayCommand(Close);
        }

        /// <summary>The identity was saved: the shell reloads the file.</summary>
        public event EventHandler? Saved;

        public event EventHandler<string>? Notify;

        public Localizer L { get; }

        public CandidateFormViewModel Form { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand CloseCommand { get; }

        public bool IsOpen
        {
            get => _isOpen;
            private set => SetProperty(ref _isOpen, value);
        }

        public string Caption { get; private set; } = "";

        public string CategoryCode { get; private set; } = "";

        public string CategoryTitle { get; private set; } = "";

        public ObservableCollection<HistoryItemViewModel> History { get; } = new ObservableCollection<HistoryItemViewModel>();

        public bool HasNoHistory => History.Count == 0;

        public string ChangedText { get; private set; } = "";

        public bool CanSave { get; private set; }

        /// <summary>A name, birth date or sex changed while the candidate is on a list already at the delegation.</summary>
        public string OfficialWarning { get; private set; } = "";

        public bool HasOfficialWarning => OfficialWarning.Length > 0;

        public string ErrorSummary { get; private set; } = "";

        public bool HasErrorSummary => ErrorSummary.Length > 0;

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

        public void Open(CandidateFile file, string enrolmentId)
        {
            _file = file;
            _enrolmentId = enrolmentId;
            Error = "";
            Form.Fill(file);
            LoadHistory();
            Refresh();
            IsOpen = true;
        }

        public void Close()
        {
            IsOpen = false;
            Error = "";
        }

        public void Relabel()
        {
            Form.Relabel();
            if (_file != null)
            {
                LoadHistory();
                Refresh();
            }
        }

        private EnrolmentRecord? Enrolment => _file?.Enrolments.FirstOrDefault(item => item.Id == _enrolmentId) ?? _file?.Enrolments.LastOrDefault();

        private void Refresh()
        {
            if (_file == null)
            {
                return;
            }

            var enrolment = Enrolment;
            CategoryCode = enrolment?.CategoryCode ?? "";
            Caption = Upper(enrolment == null ? L.Format("edit.captionNoEnrolment", _file.PublicCode) : L.Format("edit.caption", enrolment.PublicCode, enrolment.CategoryCode));
            CategoryTitle = enrolment == null ? "" : L.Format("edit.categoryTitle", enrolment.PublicCode,
                L["phase." + (Phases.Known(enrolment.Phase) ? enrolment.Phase : Phases.Code)].ToLowerInvariant());
            var changed = Form.ChangedKeys;
            ChangedText = changed.Count == 0 ? L["edit.noChange"] : L.Format(changed.Count == 1 ? "edit.changedOne" : "edit.changedMany", changed.Count);
            CanSave = changed.Count > 0;
            var deposited = _file.DepositedSessions.FirstOrDefault();
            OfficialWarning = deposited != null && changed.Any(CandidateFields.Official)
                ? L.Format("edit.officialWarning", Display(deposited.ExamOn), Display(deposited.DepositOn))
                : "";
            var missing = Form.Tried ? Form.Check() : Array.Empty<string>();
            ErrorSummary = missing.Count == 0 ? "" : L.Format("edit.errors", string.Join(", ", missing.Select(Form.FieldName)));
            foreach (var name in new[]
            {
                nameof(Caption), nameof(CategoryCode), nameof(CategoryTitle), nameof(ChangedText), nameof(CanSave),
                nameof(OfficialWarning), nameof(HasOfficialWarning), nameof(ErrorSummary), nameof(HasErrorSummary)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private void LoadHistory()
        {
            History.Clear();
            if (_file == null)
            {
                return;
            }

            foreach (var entry in _candidates.History(_file.Id))
            {
                History.Add(new HistoryItemViewModel(When(entry.OccurredAt), entry.UserName.Length > 0 ? entry.UserName : "—", What(entry)));
            }

            OnPropertyChanged(nameof(HasNoHistory));
        }

        private string What(CandidateHistoryEntry entry)
        {
            switch (entry.Operation)
            {
                case CandidateOperations.Create:
                    return L.Format("history.created", entry.EnrolmentCode, entry.CategoryCode);
                case CandidateOperations.Enrol:
                    return L.Format("history.enrolled", entry.EnrolmentCode, entry.CategoryCode);
                case CandidateOperations.Archive:
                    return L["history.archived"];
                case CandidateOperations.Restore:
                    return L["history.restored"];
                default:
                    return entry.Changes.Count == 0
                        ? L["history.updated"]
                        : string.Join("\n", entry.Changes.Select(Change));
            }
        }

        private string Change(CandidateChange change)
        {
            if (change.Field == CandidateFields.Photo)
            {
                return L["history.photo"];
            }

            return L.Format("history.change", L["history.field." + change.Field], Value(change.Field, change.Before), Value(change.Field, change.After));
        }

        private string Value(string field, string value)
        {
            if (value.Length == 0)
            {
                return "—";
            }

            if (field == CandidateFields.Sex && (value == Sexes.Male || value == Sexes.Female))
            {
                return L["candidate.sex." + value].ToLowerInvariant();
            }

            return field == CandidateFields.Birth ? Display(value) : value;
        }

        private void Save()
        {
            var user = _currentUser();
            if (user == null || _file == null || !CanSave)
            {
                return;
            }

            var missing = Form.Check();
            if (missing.Count > 0)
            {
                Refresh();
                return;
            }

            var categoryId = Enrolment?.CategoryId ?? "";
            var official = HasOfficialWarning;
            var errors = _candidates.Update(_file.Id, Form.Draft(categoryId, _file.PhotoRelativePath), user.Value, Now());
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            IsOpen = false;
            Notify?.Invoke(this, official ? L["edit.toast.reprint"] : L["edit.toast.saved"]);
            Saved?.Invoke(this, EventArgs.Empty);
        }

        private string Upper(string text)
        {
            return L.Language == "ar" ? text : text.ToUpper(CultureInfo.GetCultureInfo("fr-FR"));
        }

        private static string When(string occurredAt)
        {
            return DateTime.TryParseExact(occurredAt, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
                ? at.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
                : occurredAt;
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

    public sealed class HistoryItemViewModel
    {
        public HistoryItemViewModel(string when, string who, string what)
        {
            When = when;
            Who = who;
            What = what;
        }

        public string When { get; }

        public string Who { get; }

        public string What { get; }
    }
}
