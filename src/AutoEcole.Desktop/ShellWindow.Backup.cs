using System.IO;
using System.Windows;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    public partial class ShellWindow
    {
        private void OpenBackupButton_Click(object sender, RoutedEventArgs e)
        {
            ShowBackup();
        }

        private void BackupBackButton_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void ShowBackup()
        {
            HideWorkPanels();
            BackupPanel.Visibility = Visibility.Visible;
            SetDesk(true, "backup");
            Apply();
            BackupFolderBox.Text = _store.Get("backup.folder") ?? "";
            BackupWarning.Text = _backups.WarnSameDisk() ? _catalog.Get("backup.warning") : "";
            BackupStatus.Text = "";
            ReloadBackups();
        }

        private void ReloadBackups()
        {
            _backupRows.Clear();
            BackupList.Items.Clear();
            foreach (var row in _backups.List())
            {
                _backupRows.Add(row);
                var size = row.SizeBytes < 1024 ? row.SizeBytes + " o" : (row.SizeBytes / 1024) + " Ko";
                BackupList.Items.Add(row.CreatedAt + "    " + KindCaption(row.Kind) + "    " + size);
            }

            if (_backupRows.Count == 0)
            {
                BackupStatus.Text = _catalog.Get("backup.empty");
            }
        }

        private string KindCaption(string kind)
        {
            var key = "backup.kind." + kind;
            return _catalog.Get(key);
        }

        private void BackupFolderButton_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _backups.ChangeFolder(dialog.SelectedPath);
                    BackupFolderBox.Text = dialog.SelectedPath;
                    BackupWarning.Text = _backups.WarnSameDisk() ? _catalog.Get("backup.warning") : "";
                }
            }
        }

        private void BackupNowButton_Click(object sender, RoutedEventArgs e)
        {
            var created = _backups.Create(BackupKinds.Manual, BackupPasswordBox.Password, System.DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            BackupStatus.Text = created.Errors.Count == 0
                ? _catalog.Get("backup.done")
                : _catalog.Get(created.Errors[0]);
            BackupWarning.Text = _backups.WarnSameDisk() ? _catalog.Get("backup.warning") : "";
            ReloadBackups();
        }

        private void BackupRestoreButton_Click(object sender, RoutedEventArgs e)
        {
            if (BackupList.SelectedIndex < 0 || BackupList.SelectedIndex >= _backupRows.Count)
            {
                return;
            }

            var row = _backupRows[BackupList.SelectedIndex];
            if (MessageBox.Show(this, _catalog.Get("backup.confirm"), _catalog.Get("backup.title"), MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK)
            {
                return;
            }

            var restored = _backups.Restore(row.Path, BackupPasswordBox.Password, _session == null ? "" : _session.UserId.ToString(), System.DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            if (restored.Errors.Count > 0)
            {
                BackupStatus.Text = _catalog.Get(restored.Errors[0]);
                ReloadBackups();
                return;
            }

            BackupStatus.Text = _catalog.Get("backup.restored");
            ShowHome();
        }
    }
}
