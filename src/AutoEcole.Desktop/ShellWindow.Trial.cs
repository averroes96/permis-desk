using System;
using System.Globalization;
using System.Windows;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// The free trial in the shell: the plate of days left in the sidebar, the way from it to the licence screen, and the check
    /// while the application stays open, so a trial that ends on the third evening ends on the third evening.
    /// </summary>
    public partial class ShellWindow
    {
        /// <summary>"7 jours restants", "2 jours restants", "Dernier jour".</summary>
        private string TrialDaysText()
        {
            var days = _trialStatus?.DaysLeft ?? 0;
            return days <= 1
                ? _catalog.Get("trial.lastDay")
                : days == 2
                    ? _catalog.Get("trial.remainingTwo")
                    : string.Format(CultureInfo.InvariantCulture, _catalog.Get("trial.remaining"), days);
        }

        /// <summary>The sidebar's reminder: shown while a trial runs, amber, then red for the last two days.</summary>
        private void UpdateTrialPlate()
        {
            if (_trialStatus == null)
            {
                NavTrial.Visibility = Visibility.Collapsed;
                return;
            }

            var urgent = _trialStatus.DaysLeft <= 2;
            var colour = Themed(urgent ? "Brush.Danger" : "Brush.Warning");
            NavTrial.BorderBrush = colour;
            NavTrialCaption.Foreground = colour;
            NavTrialCaption.Text = Caps("trial.caption");
            NavTrialDays.Text = TrialDaysText();
            NavTrialButton.Content = _catalog.Get("trial.activate");
            NavTrial.Visibility = Visibility.Visible;
        }

        /// <summary>The way to the licence screen during the trial; the same screen as at the end, with a way back.</summary>
        private void NavTrialButton_Click(object sender, RoutedEventArgs e)
        {
            if (_trialStatus == null)
            {
                return;
            }

            ShowActivation(_licenceProblem ?? "licence.trialActive");
        }

        private void LicenceTrialButton_Click(object sender, RoutedEventArgs e)
        {
            if (_trialStatus != null)
            {
                ShowAfterLicence();
            }
        }

        private string _licenceBackupPath = "";

        /// <summary>
        /// The backup card shows when the application is closed for want of a licence (not while a trial runs, not once a licence is
        /// in), for the people allowed to back up: a school never loses its data to a licence.
        /// </summary>
        private void ShowLicenceBackup(bool closed)
        {
            var show = closed && _trialStatus == null && _session != null && _session.Has(Permissions.BackupCreate);
            LicenceBackupCard.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show)
            {
                LicenceBackupStatus.Text = "";
                LicenceBackupOpenButton.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>A full copy of the data (database, documents, licence) in the backup folder, as in Paramètres › Sauvegarde.</summary>
        private void LicenceBackupButton_Click(object sender, RoutedEventArgs e)
        {
            LicenceBackupOpenButton.Visibility = Visibility.Collapsed;
            LicenceBackupStatus.Text = "";
            BackupResult result;
            var previous = Cursor;
            try
            {
                Cursor = System.Windows.Input.Cursors.Wait;
                result = _backups.CreateSafely(BackupKinds.Manual, "", DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            }
            finally
            {
                Cursor = previous;
            }

            if (result.Errors.Count > 0)
            {
                LicenceBackupStatus.Foreground = Themed("Brush.Danger");
                LicenceBackupStatus.Text = _catalog.Get(result.Errors[0]);
                return;
            }

            _licenceBackupPath = result.Path;
            LicenceBackupStatus.Foreground = Themed("Brush.Success");
            LicenceBackupStatus.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("licence.backup.done"), result.Path);
            LicenceBackupOpenButton.Visibility = Visibility.Visible;
        }

        /// <summary>Shows the new archive in Windows' file explorer.</summary>
        private void LicenceBackupOpenButton_Click(object sender, RoutedEventArgs e)
        {
            if (_licenceBackupPath.Length == 0)
            {
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + _licenceBackupPath + "\"") { UseShellExecute = true });
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception || exception is InvalidOperationException)
            {
                // No explorer to show it in: the path is written under the button.
            }
        }

        /// <summary>
        /// Once a minute while a trial runs: the days left follow the clock, and the end of the trial closes the application
        /// on the licence screen wherever the person was.
        /// </summary>
        private void CheckTrialWhileOpen()
        {
            if (_trialStatus == null || DateTime.UtcNow < _nextTrialCheck)
            {
                return;
            }

            _nextTrialCheck = DateTime.UtcNow.AddMinutes(1);
            var trial = _trial.Check(DateTime.UtcNow);
            if (trial.IsActive)
            {
                var changed = trial.DaysLeft != _trialStatus.DaysLeft;
                _trialStatus = trial;
                if (changed)
                {
                    UpdateTrialPlate();
                }

                return;
            }

            _trialStatus = null;
            UpdateTrialPlate();
            ShowActivation("licence.trialEnded");
        }
    }
}
