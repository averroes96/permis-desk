using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AutoEcole.Application;
using Microsoft.Win32;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// Paramètres (the manager's page) and the helpers several screens share. The page itself is
    /// <see cref="ViewModels.SettingsViewModel"/>; the shell opens it, keeps the sidebar badge up to date and does what
    /// a view model cannot: file and folder pickers.
    /// </summary>
    public partial class ShellWindow
    {
        /// <summary>Paramètres is for the roles with settings.manage (the manager): the other roles do not see it.</summary>
        private bool IsManager => Gate.Allows(Permissions.SettingsManage);

        private void NavSettings_Click(object sender, RoutedEventArgs e)
        {
            ShowSettings(null);
        }

        /// <summary>Opens Paramètres, on <paramref name="section"/> when given (from a warning on the home screen).</summary>
        private void ShowSettings(string? section)
        {
            if (!IsManager)
            {
                ShowToastText(_catalog.Get("settings.managerOnly"));
                return;
            }

            HideWorkPanels();
            SetDesk(true, "settings");
            _timer.Start();
            Apply();
            _settings.Show(section);
            UpdateSettingsBadge();
        }

        /// <summary>The sidebar entry: shown to the manager only, with the number of sections to review.</summary>
        private void UpdateSettingsBadge()
        {
            NavSettingsGroup.Visibility = IsManager ? Visibility.Visible : Visibility.Collapsed;
            NavSettingsText.Text = _catalog.Get("settings.title.nav");
            var count = _settings.AlertCount;
            NavSettingsBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            NavSettingsCount.Text = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Picks a logo and copies it under Documents\School; null when cancelled.</summary>
        private string? PickLogo()
        {
            var dialog = new OpenFileDialog { Filter = "PNG, JPEG|*.png;*.jpg;*.jpeg" };
            if (dialog.ShowDialog(this) != true)
            {
                return null;
            }

            try
            {
                var directory = Path.Combine(_paths.Root, "Documents", "School");
                Directory.CreateDirectory(directory);
                var target = Path.Combine(directory, "logo" + Path.GetExtension(dialog.FileName));
                File.Copy(dialog.FileName, target, true);
                return Path.Combine("Documents", "School", Path.GetFileName(target));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                ShowToastText(exception.Message);
                return null;
            }
        }

        private string? PickFolder()
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : null;
            }
        }

        private void HideWorkPanels()
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
        }

        private void FillTagged(ComboBox box, string[] values, string keyPrefix, string selected)
        {
            box.Items.Clear();
            foreach (var value in values)
            {
                var item = new ComboBoxItem { Content = _catalog.Get(keyPrefix + value), Tag = value };
                box.Items.Add(item);
                if (value == selected)
                {
                    box.SelectedItem = item;
                }
            }

            if (box.SelectedItem == null && box.Items.Count > 0)
            {
                box.SelectedIndex = 0;
            }
        }

        private static string SelectedTag(ComboBox box)
        {
            return box.SelectedItem is ComboBoxItem item && item.Tag is string value ? value : "";
        }

        private void FillFixed(ComboBox box, string[] values, string prefix, string selected)
        {
            box.Items.Clear();
            foreach (var value in values)
            {
                AddChoice(box, _catalog.Get(prefix + value), value, value == selected);
            }

            SelectFirst(box);
        }

        private static void AddChoice(ComboBox box, string label, string id, bool selected)
        {
            var item = new ComboBoxItem { Content = label, Tag = id };
            box.Items.Add(item);
            if (selected)
            {
                box.SelectedItem = item;
            }
        }

        private static void SelectTag(ComboBox box, string id)
        {
            foreach (var entry in box.Items)
            {
                if (entry is ComboBoxItem item && item.Tag is string tag && tag == id)
                {
                    box.SelectedItem = item;
                    return;
                }
            }
        }

        private static void SelectFirst(ComboBox box)
        {
            if (box.SelectedItem == null && box.Items.Count > 0)
            {
                box.SelectedIndex = 0;
            }
        }
    }
}
