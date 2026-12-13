using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    public partial class ShellWindow
    {
        private string _selectedBackupPath = "";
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
            BackupList.Children.Clear();
            foreach (var row in _backups.List())
            {
                _backupRows.Add(row);
                var size = row.SizeBytes < 1024 ? row.SizeBytes + " o" : (row.SizeBytes / 1024) + " Ko";
                var button = new Button
                {
                    Style = RowStyle,
                    Content = new TextBlock
                    {
                        Text = row.CreatedAt + "\n" + KindCaption(row.Kind) + "    " + size,
                        TextWrapping = TextWrapping.Wrap
                    },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = row.Path
                };
                button.Click += OpenBackup_Click;
                BackupList.Children.Add(button);
            }

            if (_backupRows.Count == 0)
            {
                _selectedBackupPath = "";
                BackupList.Children.Add(new TextBlock { Text = _catalog.Get("backup.empty"), Foreground = FindResource("Brush.Muted") as Brush, TextWrapping = TextWrapping.Wrap });
                return;
            }

            if (_backupRows.All(row => !string.Equals(row.Path, _selectedBackupPath, StringComparison.OrdinalIgnoreCase)))
            {
                _selectedBackupPath = _backupRows[0].Path;
            }

            MarkButtons(BackupList, _selectedBackupPath);
        }

        private void OpenBackup_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string path)
            {
                _selectedBackupPath = path;
                MarkButtons(BackupList, path);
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
            if (created.Errors.Count == 0)
            {
                _selectedBackupPath = created.Path;
            }

            BackupStatus.Text = created.Errors.Count == 0
                ? _catalog.Get("backup.done")
                : _catalog.Get(created.Errors[0]);
            BackupWarning.Text = _backups.WarnSameDisk() ? _catalog.Get("backup.warning") : "";
            ReloadBackups();
        }

        private void BackupRestoreButton_Click(object sender, RoutedEventArgs e)
        {
            var row = _backupRows.FirstOrDefault(item => string.Equals(item.Path, _selectedBackupPath, StringComparison.OrdinalIgnoreCase));
            if (row == null)
            {
                return;
            }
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
