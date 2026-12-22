using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using AutoEcole.Application;
using AutoEcole.Desktop.Updates;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// Updates: a newer release is downloaded in the background while the computer is online, checked against the vendor's
    /// signature, and offered to the owner in the sidebar. Installing closes the application, runs the setup (which backs the data
    /// up first, and asks Windows for administrator rights), then reopens the application.
    /// </summary>
    public partial class ShellWindow
    {
        private static readonly TimeSpan UpdateInterval = TimeSpan.FromHours(6);
        private static readonly TimeSpan UpdateRetry = TimeSpan.FromHours(1);

        private UpdateService? _updates;
        private ReadyUpdate? _readyUpdate;
        private DateTime _nextUpdateCheck = DateTime.MinValue;
        private bool _updateChecking;
        private DateTime? _lastUpdateCheck;
        private bool _lastUpdateFailed;
        private ViewModels.UpdatesSettingsViewModel? _updatesSection;

        /// <summary>At start: what was downloaded earlier and still checks out is offered at once, even offline.</summary>
        private void StartUpdates()
        {
            try
            {
                _updates = UpdateSetup.Create();
                if (_updates == null)
                {
                    return;
                }

                _updates.RemoveInstalled();
                _readyUpdate = _updates.Ready();
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException || exception is System.Security.Cryptography.CryptographicException)
            {
                // A broken update folder never stops the application; the next check starts it again.
                _readyUpdate = null;
            }
        }

        /// <summary>From the timer: a check soon after start, then every six hours, an hour after a failure (offline).</summary>
        private void CheckUpdatesWhileOpen()
        {
            if (DateTime.UtcNow >= _nextUpdateCheck)
            {
                CheckUpdates(false);
            }
        }

        /// <summary>Paramètres › Mises à jour › Vérifier maintenant: the same check, at once, with its result in a toast.</summary>
        private void CheckUpdatesNow()
        {
            CheckUpdates(true);
        }

        private void CheckUpdates(bool asked)
        {
            if (_updates == null || _updateChecking)
            {
                return;
            }

            _updateChecking = true;
            _updatesSection?.Refresh();
            var service = _updates;
            Task.Run(() =>
            {
                try
                {
                    return Tuple.Create(service.CheckAndDownload(), true);
                }
                catch (Exception)
                {
                    // Offline, GitHub unreachable, disk full: keep what is already downloaded and try again later.
                    try
                    {
                        return Tuple.Create(service.Ready(), false);
                    }
                    catch (Exception)
                    {
                        return Tuple.Create<ReadyUpdate?, bool>(null, false);
                    }
                }
            }).ContinueWith(task =>
            {
                _updateChecking = false;
                _nextUpdateCheck = DateTime.UtcNow + (task.Result.Item2 ? UpdateInterval : UpdateRetry);
                _lastUpdateCheck = DateTime.Now;
                _lastUpdateFailed = !task.Result.Item2;
                _readyUpdate = task.Result.Item1;
                UpdateUpdatePlate();
                if (_updatesSection != null)
                {
                    _updatesSection.Refresh();
                    if (asked)
                    {
                        ShowToastText(_updatesSection.StatusText);
                    }
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>What Paramètres › Mises à jour shows.</summary>
        private ViewModels.UpdateState UpdateStateNow()
        {
            return new ViewModels.UpdateState
            {
                Version = UpdateSetup.DisplayVersion(),
                Enabled = _updates != null,
                Checking = _updateChecking,
                LastCheck = _lastUpdateCheck,
                LastCheckFailed = _lastUpdateFailed,
                ReadyVersion = _readyUpdate?.VersionText ?? "",
                MayInstall = MayInstallUpdates,
            };
        }

        private bool MayInstallUpdates => _session != null && _session.RoleCode == Roles.Owner;

        /// <summary>The sidebar plate: the owner only, once an update is downloaded and checked. Under it, this build's version.</summary>
        private void UpdateUpdatePlate()
        {
            NavVersion.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("nav.version"), UpdateSetup.DisplayVersion());
            if (_readyUpdate == null || !MayInstallUpdates)
            {
                NavUpdate.Visibility = Visibility.Collapsed;
                return;
            }

            NavUpdateCaption.Text = Caps("update.caption");
            NavUpdateVersion.Text = string.Format(CultureInfo.InvariantCulture, _catalog.Get("update.ready"), _readyUpdate.VersionText);
            NavUpdateButton.Content = _catalog.Get("update.install");
            NavUpdate.Visibility = Visibility.Visible;
        }

        private void NavUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            InstallUpdate();
        }

        /// <summary>From the sidebar plate or from Paramètres › Mises à jour.</summary>
        private void InstallUpdate()
        {
            var update = _readyUpdate;
            if (update == null || _updates == null || !MayInstallUpdates)
            {
                return;
            }

            var question = string.Format(CultureInfo.InvariantCulture, _catalog.Get("update.confirm"), update.VersionText, _updates.Current.ToString(3));
            if (MessageBox.Show(this, question, _catalog.Get("update.title"), MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
            {
                return;
            }

            // Checked again now, and held open so the file cannot change before the setup starts.
            using (var held = _updates.OpenVerified(update))
            {
                if (held == null)
                {
                    _readyUpdate = null;
                    _nextUpdateCheck = DateTime.MinValue;
                    UpdateUpdatePlate();
                    _updatesSection?.Refresh();
                    ShowToastText(_catalog.Get("update.invalid"));
                    return;
                }

                try
                {
                    // /RELAUNCH=1: the setup reopens the application for the person who was using it once it is done.
                    Process.Start(new ProcessStartInfo(update.SetupPath, "/SILENT /NORESTART /RELAUNCH=1") { UseShellExecute = true });
                }
                catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
                {
                    // The Windows administrator prompt was refused.
                    ShowToastText(_catalog.Get("update.cancelled"));
                    return;
                }
                catch (Win32Exception exception)
                {
                    ShowToastText(string.Format(CultureInfo.InvariantCulture, _catalog.Get("update.failed"), exception.Message));
                    return;
                }
            }

            // The setup waits for the application to close (AppMutex) before it backs the data up and replaces the program.
            System.Windows.Application.Current.Shutdown();
        }
    }
}
