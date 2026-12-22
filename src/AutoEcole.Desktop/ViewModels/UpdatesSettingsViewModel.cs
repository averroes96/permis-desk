using System;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>Where the updater stands, as the shell knows it.</summary>
    public sealed class UpdateState
    {
        /// <summary>1.2.0, or 0.0.0-g5b90704 for a build of main.</summary>
        public string Version { get; set; } = "";

        /// <summary>A Release build with a release number: it looks for updates. Test builds never do.</summary>
        public bool Enabled { get; set; }

        public bool Checking { get; set; }

        /// <summary>When the last check ended (local time), whether it reached GitHub or not.</summary>
        public DateTime? LastCheck { get; set; }

        /// <summary>The last check could not reach GitHub (offline, blocked).</summary>
        public bool LastCheckFailed { get; set; }

        /// <summary>A newer version downloaded and checked against the signature, ready to install.</summary>
        public string ReadyVersion { get; set; } = "";

        /// <summary>The person signed in may install it (the owner).</summary>
        public bool MayInstall { get; set; }
    }

    /// <summary>
    /// Paramètres › Mises à jour: this computer's version, what the last check found, a check on demand, and the install
    /// button once a newer version is downloaded and checked.
    /// </summary>
    public sealed class UpdatesSettingsViewModel : SettingsSection
    {
        private readonly Func<UpdateState> _state;
        private UpdateState _current = new UpdateState();

        public UpdatesSettingsViewModel(Localizer localizer, Func<UpdateState> state, Action checkNow, Action install)
            : base(localizer, "updates")
        {
            _state = state;
            CheckCommand = new RelayCommand(checkNow, () => _current.Enabled && !_current.Checking);
            InstallCommand = new RelayCommand(install, () => CanInstall);
        }

        public RelayCommand CheckCommand { get; }

        public RelayCommand InstallCommand { get; }

        public string Version => _current.Version;

        public bool IsTestBuild => !_current.Enabled;

        public bool CanCheck => _current.Enabled;

        public bool Checking => _current.Checking;

        public bool HasReady => _current.ReadyVersion.Length > 0;

        /// <summary>The status line beside "Vérifier maintenant"; a ready version says it in its own green box instead.</summary>
        public bool ShowStatusLine => !HasReady;

        public bool CanInstall => HasReady && _current.MayInstall && !_current.Checking;

        public string CheckLabel => _current.Checking ? L["settings.updates.checking"] : L["settings.updates.checkNow"];

        /// <summary>What the last check found, in a sentence.</summary>
        public string StatusText
        {
            get
            {
                if (!_current.Enabled)
                {
                    return L["settings.updates.testBuild"];
                }

                if (_current.Checking)
                {
                    return L["settings.updates.searching"];
                }

                if (HasReady)
                {
                    return L.Format("settings.updates.ready", _current.ReadyVersion);
                }

                if (_current.LastCheck == null)
                {
                    return L["settings.updates.notYet"];
                }

                return _current.LastCheckFailed ? L["settings.updates.offline"] : L["settings.updates.upToDate"];
            }
        }

        public string LastCheckText => _current.LastCheck.HasValue
            ? L.Format("settings.updates.lastCheck", _current.LastCheck.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture))
            : "";

        public bool HasLastCheck => _current.Enabled && _current.LastCheck.HasValue;

        public override void Refresh()
        {
            _current = _state();
            Summary = HasReady
                ? L.Format("settings.summary.updateReady", _current.ReadyVersion)
                : L.Format("settings.summary.version", _current.Version);
            HasAlert = false;
            foreach (var name in new[]
            {
                nameof(Version), nameof(IsTestBuild), nameof(CanCheck), nameof(Checking), nameof(HasReady), nameof(ShowStatusLine), nameof(CanInstall),
                nameof(CheckLabel), nameof(StatusText), nameof(LastCheckText), nameof(HasLastCheck)
            })
            {
                OnPropertyChanged(name);
            }

            CheckCommand.NotifyCanExecuteChanged();
            InstallCommand.NotifyCanExecuteChanged();
            Changed();
        }
    }
}
