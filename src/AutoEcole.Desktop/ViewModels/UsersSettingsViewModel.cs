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
    /// Paramètres › Utilisateurs: the accounts, their role, a new password, deactivation. The school always keeps one
    /// active manager, and nobody deactivates their own account. Every change goes to the audit table.
    /// </summary>
    public sealed class UsersSettingsViewModel : SettingsSection
    {
        private readonly UserAdminEditor _users;
        private readonly Func<Guid?> _currentUser;
        private readonly Func<IReadOnlyList<InstructorRecord>> _instructors;
        private IReadOnlyList<UserAccount> _accounts = Array.Empty<UserAccount>();
        private Guid _selectedId = Guid.Empty;
        private bool _adding;
        private string _error = "";

        public UsersSettingsViewModel(Localizer localizer, UserAdminEditor users, Func<Guid?> currentUser, Func<IReadOnlyList<InstructorRecord>> instructors)
            : base(localizer, "users")
        {
            _users = users;
            _currentUser = currentUser;
            _instructors = instructors;
            AddCommand = new RelayCommand(StartAdding);
            SaveCommand = new RelayCommand(Save);
            CancelCommand = new RelayCommand(Close);
            ToggleActiveCommand = new RelayCommand(ToggleActive);
        }

        /// <summary>The password boxes should be emptied (they cannot be bound).</summary>
        public event EventHandler? PasswordsCleared;

        public RelayCommand AddCommand { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand CancelCommand { get; }

        public RelayCommand ToggleActiveCommand { get; }

        public ObservableCollection<UserRowViewModel> Rows { get; } = new ObservableCollection<UserRowViewModel>();

        public ObservableCollection<OptionViewModel> RoleChoices { get; } = new ObservableCollection<OptionViewModel>();

        /// <summary>The instructor records a Moniteur account can be linked to; the first choice is none.</summary>
        public ObservableCollection<OptionViewModel> InstructorChoices { get; } = new ObservableCollection<OptionViewModel>();

        public ObservableCollection<RoleCardViewModel> RoleCards { get; } = new ObservableCollection<RoleCardViewModel>();

        /// <summary>The card under the table is open, to add an account or change one.</summary>
        public bool IsEditing => _adding || _selectedId != Guid.Empty;

        public bool IsAdding => _adding;

        public bool IsChanging => !_adding && _selectedId != Guid.Empty;

        public string EditTitle { get; private set; } = "";

        public string Username { get; set; } = "";

        public string DisplayName { get; set; } = "";

        private string _roleCode = Roles.Receptionist;

        /// <summary>A ComboBox writes null while its list is rebuilt: that is not a choice, so it is ignored.</summary>
        public string RoleCode
        {
            get => _roleCode;
            set
            {
                if (value != null)
                {
                    _roleCode = value;
                    OnPropertyChanged(nameof(IsInstructorRole));
                }
            }
        }

        public bool IsInstructorRole => _roleCode == Roles.Instructor;

        private string _instructorId = "";

        /// <summary>"" when the account is not linked. Null from a list being rebuilt is ignored.</summary>
        public string InstructorId
        {
            get => _instructorId;
            set
            {
                if (value != null)
                {
                    _instructorId = value;
                }
            }
        }

        /// <summary>Set from the password box by the view.</summary>
        public string Password { get; set; } = "";

        public string ConfirmPassword { get; set; } = "";

        public string PasswordHint => _adding ? L["users.passwordHintNew"] : L["users.passwordHintChange"];

        public string ToggleActiveText { get; private set; } = "";

        public bool CanToggleActive { get; private set; }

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
            _accounts = _users.Users();
            if (_selectedId != Guid.Empty && _accounts.All(account => account.Id != _selectedId))
            {
                _selectedId = Guid.Empty;
            }

            RoleChoices.Clear();
            RoleCards.Clear();
            foreach (var role in Roles.All)
            {
                RoleChoices.Add(new OptionViewModel(role, L["role." + role]));
                RoleCards.Add(new RoleCardViewModel(L["role." + role], L["role." + role + ".hint"]));
            }

            InstructorChoices.Clear();
            InstructorChoices.Add(new OptionViewModel("", L["users.instructorNone"]));
            foreach (var instructor in _instructors().OrderBy(item => item.FamilyName).ThenBy(item => item.GivenName))
            {
                InstructorChoices.Add(new OptionViewModel(instructor.Id, instructor.FamilyName.ToUpperInvariant() + " " + instructor.GivenName));
            }

            BuildRows();
            Summary = L.Format("settings.summary.users", _accounts.Count(account => account.IsActive));
            HasAlert = false;
            Changed();
        }

        private void BuildRows()
        {
            Rows.Clear();
            var me = _currentUser();
            foreach (var account in _accounts)
            {
                var id = account.Id;
                Rows.Add(new UserRowViewModel(
                    account.DisplayName,
                    account.Username,
                    account.RoleCode,
                    L["role." + account.RoleCode].ToUpperInvariant(),
                    account.IsActive ? L["users.active"] : L["users.inactive"],
                    account.IsActive,
                    me == id ? L["users.you"] : "",
                    id == _selectedId,
                    new RelayCommand(() => Select(id))));
            }

            var selected = _accounts.FirstOrDefault(account => account.Id == _selectedId);
            ToggleActiveText = selected == null ? "" : selected.IsActive ? L["users.deactivate"] : L["users.activate"];
            CanToggleActive = selected != null && selected.Id != me;
            foreach (var name in new[] { nameof(IsEditing), nameof(IsAdding), nameof(IsChanging), nameof(EditTitle), nameof(Username), nameof(DisplayName), nameof(RoleCode), nameof(IsInstructorRole), nameof(InstructorId), nameof(PasswordHint), nameof(ToggleActiveText), nameof(CanToggleActive) })
            {
                OnPropertyChanged(name);
            }
        }

        private void StartAdding()
        {
            _adding = true;
            _selectedId = Guid.Empty;
            Username = DisplayName = "";
            RoleCode = Roles.Receptionist;
            InstructorId = "";
            EditTitle = L["users.addTitle"];
            ClearPasswords();
            Error = "";
            BuildRows();
        }

        private void Select(Guid id)
        {
            var account = _accounts.FirstOrDefault(item => item.Id == id);
            if (account == null)
            {
                return;
            }

            _adding = false;
            _selectedId = id;
            Username = account.Username;
            DisplayName = account.DisplayName;
            RoleCode = account.RoleCode;
            InstructorId = account.InstructorId?.ToString() ?? "";
            EditTitle = account.DisplayName;
            ClearPasswords();
            Error = "";
            BuildRows();
        }

        private void Close()
        {
            _adding = false;
            _selectedId = Guid.Empty;
            ClearPasswords();
            Error = "";
            BuildRows();
        }

        private void Save()
        {
            var me = _currentUser();
            if (me == null)
            {
                return;
            }

            if (_adding)
            {
                var errors = _users.Add(new NewUserDraft
                {
                    Username = Username,
                    DisplayName = DisplayName,
                    RoleCode = RoleCode,
                    Password = Password,
                    ConfirmPassword = ConfirmPassword
                }, me.Value, Now(), out var created);
                if (Failed(errors))
                {
                    return;
                }

                if (RoleCode == Roles.Instructor)
                {
                    _users.SetInstructor(created, LinkedInstructor(), me.Value, Now());
                }

                _adding = false;
                _selectedId = Guid.Empty;
                ClearPasswords();
                Refresh();
                Toast(L.Format("users.toast.added", Username.Trim()));
                return;
            }

            var account = _accounts.FirstOrDefault(item => item.Id == _selectedId);
            if (account == null)
            {
                return;
            }

            if (RoleCode != account.RoleCode && Failed(_users.SetRole(account.Id, RoleCode, me.Value, Now())))
            {
                return;
            }

            if (RoleCode == Roles.Instructor)
            {
                _users.SetInstructor(account.Id, LinkedInstructor(), me.Value, Now());
            }

            if ((Password.Length > 0 || ConfirmPassword.Length > 0) && Failed(_users.ResetPassword(account.Id, Password, ConfirmPassword, me.Value, Now())))
            {
                return;
            }

            ClearPasswords();
            _selectedId = Guid.Empty;
            Refresh();
            Toast(L["settings.saved"]);
        }

        private void ToggleActive()
        {
            var me = _currentUser();
            var account = _accounts.FirstOrDefault(item => item.Id == _selectedId);
            if (me == null || account == null)
            {
                return;
            }

            if (Failed(_users.SetActive(account.Id, !account.IsActive, me.Value, Now())))
            {
                return;
            }

            _selectedId = Guid.Empty;
            Refresh();
            Toast(L.Format(account.IsActive ? "users.toast.deactivated" : "users.toast.activated", account.DisplayName));
        }

        private Guid? LinkedInstructor()
        {
            return Guid.TryParse(_instructorId, out var id) ? id : (Guid?)null;
        }

        private bool Failed(IReadOnlyList<string> errors)
        {
            Error = string.Join(" ", errors.Distinct().Select(key => L[key]));
            return errors.Count > 0;
        }

        private void ClearPasswords()
        {
            Password = ConfirmPassword = "";
            PasswordsCleared?.Invoke(this, EventArgs.Empty);
        }
    }

    public sealed class UserRowViewModel
    {
        public UserRowViewModel(string name, string username, string roleCode, string roleText, string stateText, bool isActive, string youText, bool isSelected, RelayCommand command)
        {
            Name = name;
            Username = username;
            RoleCode = roleCode;
            RoleText = roleText;
            StateText = stateText;
            IsActive = isActive;
            YouText = youText;
            IsSelected = isSelected;
            Command = command;
        }

        public string Name { get; }

        public string Username { get; }

        /// <summary>owner gets the filled plate.</summary>
        public string RoleCode { get; }

        public string RoleText { get; }

        public string StateText { get; }

        public bool IsActive { get; }

        /// <summary>"Vous" on the manager's own row.</summary>
        public string YouText { get; }

        public bool IsYou => YouText.Length > 0;

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class RoleCardViewModel
    {
        public RoleCardViewModel(string title, string text)
        {
            Title = title;
            Text = text;
        }

        public string Title { get; }

        public string Text { get; }
    }
}
