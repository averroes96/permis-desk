using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// Paramètres › Sauvegarde: a red band when the last backup failed, the folder (better a USB key or another disk),
    /// how many are kept, backing up now, and restoring one (after a safety copy of the current data).
    /// </summary>
    public sealed class BackupSettingsViewModel : SettingsSection
    {
        private readonly BackupEditor _backups;
        private readonly Func<string?> _pickFolder;
        private readonly Func<string, bool> _confirm;
        private readonly Func<Guid?> _currentUser;
        private string _status = "";

        public BackupSettingsViewModel(Localizer localizer, BackupEditor backups, Func<string?> pickFolder, Func<string, bool> confirm, Func<Guid?> currentUser)
            : base(localizer, "backup")
        {
            _backups = backups;
            _pickFolder = pickFolder;
            _confirm = confirm;
            _currentUser = currentUser;
            BackupNowCommand = new RelayCommand(BackupNow);
            ChooseFolderCommand = new RelayCommand(ChooseFolder);
        }

        /// <summary>A backup was restored: the shell starts again from the home screen.</summary>
        public event EventHandler? Restored;

        public RelayCommand BackupNowCommand { get; }

        public RelayCommand ChooseFolderCommand { get; }

        /// <summary>Set from the password box by the view; never saved.</summary>
        public string Password { get; set; } = "";

        public bool Failed { get; private set; }

        public string FailureTitle { get; private set; } = "";

        public string FailureText { get; private set; } = "";

        public string Folder { get; private set; } = "";

        public bool SameDisk { get; private set; }

        public string RetentionText { get; private set; } = "";

        public ObservableCollection<BackupRowViewModel> Rows { get; } = new ObservableCollection<BackupRowViewModel>();

        public bool HasNoRows => Rows.Count == 0;

        /// <summary>The result of the last action (done, or why it failed).</summary>
        public string Status
        {
            get => _status;
            private set
            {
                if (SetProperty(ref _status, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasStatus));
                }
            }
        }

        public bool HasStatus => _status.Length > 0;

        public override void Refresh()
        {
            var health = _backups.Health();
            Failed = health.Failed;
            Folder = health.Folder;
            SameDisk = _backups.WarnSameDisk();
            FailureTitle = Failed ? L.Format("settings.backup.failedTitle", When(health.FailedAt)) : "";
            FailureText = Failed
                ? L[health.FailureKey.Length > 0 ? health.FailureKey : "backup.failure.other"] + " "
                  + (health.LastSuccessAt.Length > 0 ? L.Format("settings.backup.lastGood", When(health.LastSuccessAt)) : L["settings.backup.none"])
                : "";
            var keep = _backups.Retention();
            RetentionText = L.Format("settings.backup.retention", keep.Daily, keep.Weekly, keep.Monthly);
            Rows.Clear();
            foreach (var row in _backups.List().OrderByDescending(item => item.CreatedAt, StringComparer.Ordinal))
            {
                var path = row.Path;
                Rows.Add(new BackupRowViewModel(
                    When(row.CreatedAt),
                    L["backup.kind." + row.Kind],
                    Size(row.SizeBytes),
                    string.IsNullOrEmpty(row.VerifiedAt) ? "—" : L["settings.backup.verified"],
                    new RelayCommand(() => Restore(path))));
            }

            Summary = Failed ? L["settings.summary.backupFailed"]
                : health.LastSuccessAt.Length > 0 ? L.Format("settings.summary.backupLast", When(health.LastSuccessAt))
                : L["settings.summary.backupNone"];
            HasAlert = Failed;
            foreach (var name in new[] { nameof(Failed), nameof(FailureTitle), nameof(FailureText), nameof(Folder), nameof(SameDisk), nameof(RetentionText), nameof(HasNoRows) })
            {
                OnPropertyChanged(name);
            }

            Changed();
        }

        private void BackupNow()
        {
            var result = _backups.CreateSafely(BackupKinds.Manual, Password, Now());
            Status = result.Errors.Count == 0 ? L["backup.done"] : L[result.Errors[0]];
            Refresh();
            if (result.Errors.Count == 0)
            {
                Toast(L["backup.done"]);
            }
        }

        private void ChooseFolder()
        {
            var folder = _pickFolder();
            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            _backups.ChangeFolder(folder!);
            Status = "";
            Refresh();
        }

        private void Restore(string path)
        {
            if (!_confirm(L["backup.confirm"]))
            {
                return;
            }

            var user = _currentUser();
            var restored = _backups.Restore(path, Password, user?.ToString() ?? "", Now());
            if (restored.Errors.Count > 0)
            {
                Status = L[restored.Errors[0]];
                Refresh();
                return;
            }

            Status = "";
            Toast(L["backup.restored"]);
            Restored?.Invoke(this, EventArgs.Empty);
        }

        private static string When(string at)
        {
            return DateTime.TryParseExact(at, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
                ? value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
                : at;
        }

        private string Size(long bytes)
        {
            return bytes >= 1024 * 1024
                ? L.Format("settings.backup.mb", Math.Round(bytes / (1024.0 * 1024.0), 1).ToString(CultureInfo.InvariantCulture))
                : L.Format("settings.backup.kb", Math.Max(1, bytes / 1024));
        }
    }

    public sealed class BackupRowViewModel
    {
        public BackupRowViewModel(string when, string kind, string size, string verified, RelayCommand restoreCommand)
        {
            When = when;
            Kind = kind;
            Size = size;
            Verified = verified;
            RestoreCommand = restoreCommand;
        }

        public string When { get; }

        public string Kind { get; }

        public string Size { get; }

        public string Verified { get; }

        public RelayCommand RestoreCommand { get; }
    }
}
