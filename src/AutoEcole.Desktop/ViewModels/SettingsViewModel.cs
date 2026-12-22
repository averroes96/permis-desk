using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// One section of Paramètres: its name and status line in the list on the left, and an alert (red) when something
    /// needs the manager (a vehicle deadline, a failed backup).
    /// </summary>
    public abstract class SettingsSection : ObservableObject
    {
        protected SettingsSection(Localizer localizer, string key)
        {
            L = localizer;
            Key = key;
        }

        /// <summary>A short message for the toast.</summary>
        public event EventHandler<string>? Notify;

        public Localizer L { get; }

        public string Key { get; }

        public string Title => L["settings.section." + Key];

        public string Summary { get; protected set; } = "";

        public bool HasAlert { get; protected set; }

        /// <summary>Reads the section's data again and rebuilds its status line.</summary>
        public abstract void Refresh();

        protected void Toast(string text)
        {
            Notify?.Invoke(this, text);
        }

        protected void Changed()
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(HasAlert));
        }

        protected static string Now()
        {
            return DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// The "Paramètres" page, as on its mockup: the sections on the left with a status line each, the chosen one on the
    /// right. For the manager only; the shell hides it from the other roles.
    /// </summary>
    public sealed class SettingsViewModel : ObservableObject
    {
        private string _selected = "school";

        public SettingsViewModel(Localizer localizer, IReadOnlyList<SettingsSection> sections)
        {
            L = localizer;
            All = sections;
            foreach (var section in sections)
            {
                section.PropertyChanged += (sender, args) =>
                {
                    if (args.PropertyName == nameof(SettingsSection.Summary) || args.PropertyName == nameof(SettingsSection.HasAlert))
                    {
                        BuildList();
                    }
                };
            }

            BuildList();
        }

        /// <summary>The red badge on "Paramètres" changed.</summary>
        public event EventHandler? AlertsChanged;

        public Localizer L { get; }

        public IReadOnlyList<SettingsSection> All { get; }

        public ObservableCollection<SettingsTabViewModel> Tabs { get; } = new ObservableCollection<SettingsTabViewModel>();

        public SettingsSection School => Section("school");

        public SettingsSection Users => Section("users");

        public SettingsSection Programme => Section("programme");

        public SettingsSection Instructors => Section("instructors");

        public SettingsSection Vehicles => Section("vehicles");

        public SettingsSection Exams => Section("exams");

        public SettingsSection Backup => Section("backup");

        public SettingsSection Updates => Section("updates");

        public bool IsSchool => _selected == "school";

        public bool IsUsers => _selected == "users";

        public bool IsProgramme => _selected == "programme";

        public bool IsInstructors => _selected == "instructors";

        public bool IsVehicles => _selected == "vehicles";

        public bool IsExams => _selected == "exams";

        public bool IsBackup => _selected == "backup";

        public bool IsUpdates => _selected == "updates";

        public string SelectedTitle => L["settings.section." + _selected].ToUpper(CultureInfo.GetCultureInfo(L.Language == "ar" ? "ar-DZ" : "fr-FR"));

        /// <summary>How many sections need the manager: the number on the sidebar badge.</summary>
        public int AlertCount => All.Count(section => section.HasAlert);

        /// <summary>Opens on a section (from the home screen's warnings); every section reads its data again.</summary>
        public void Show(string? section)
        {
            if (section != null && All.Any(item => item.Key == section))
            {
                _selected = section;
            }

            foreach (var item in All)
            {
                item.Refresh();
            }

            Rebuild();
        }

        /// <summary>Only what feeds the badge (vehicle deadlines, backups), for the sidebar while the page is closed.</summary>
        public void RefreshAlerts()
        {
            Vehicles.Refresh();
            Backup.Refresh();
            BuildList();
        }

        /// <summary>
        /// The shell calls this on every screen change, so it reads nothing: the section names follow the language, and
        /// the sections' own texts are rebuilt when the page is opened (<see cref="Show"/>).
        /// </summary>
        public void Relabel()
        {
            Rebuild();
        }

        private SettingsSection Section(string key)
        {
            return All.First(section => section.Key == key);
        }

        private void Select(string key)
        {
            _selected = key;
            Section(key).Refresh();
            Rebuild();
        }

        private void Rebuild()
        {
            BuildList();
            foreach (var name in new[] { nameof(IsSchool), nameof(IsUsers), nameof(IsProgramme), nameof(IsInstructors), nameof(IsVehicles), nameof(IsExams), nameof(IsBackup), nameof(IsUpdates), nameof(SelectedTitle) })
            {
                OnPropertyChanged(name);
            }
        }

        private void BuildList()
        {
            Tabs.Clear();
            foreach (var section in All)
            {
                var key = section.Key;
                Tabs.Add(new SettingsTabViewModel(section.Title, section.Summary, section.HasAlert, key == _selected, new RelayCommand(() => Select(key))));
            }

            OnPropertyChanged(nameof(AlertCount));
            AlertsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public sealed class SettingsTabViewModel
    {
        public SettingsTabViewModel(string title, string summary, bool hasAlert, bool isSelected, RelayCommand command)
        {
            Title = title;
            Summary = summary;
            HasAlert = hasAlert;
            IsSelected = isSelected;
            Command = command;
        }

        public string Title { get; }

        public string Summary { get; }

        public bool HasAlert { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    /// <summary>Paramètres › L'école: name, approval number, logo, address, receipts, idle lock.</summary>
    public sealed class SchoolSettingsViewModel : SettingsSection
    {
        private readonly SchoolSettingsEditor _editor;
        private readonly Func<Guid?> _currentUser;
        private readonly Func<string?> _pickLogo;
        private readonly Func<string, ImageSource?> _loadImage;
        private SchoolProfile _profile = new SchoolProfile();
        private string _wilaya = "";
        private string _receiptPrefix = "";
        private string _error = "";

        public SchoolSettingsViewModel(Localizer localizer, SchoolSettingsEditor editor, Func<Guid?> currentUser, Func<string?> pickLogo, Func<string, ImageSource?> loadImage)
            : base(localizer, "school")
        {
            _editor = editor;
            _currentUser = currentUser;
            _pickLogo = pickLogo;
            _loadImage = loadImage;
            SaveCommand = new RelayCommand(Save);
            ChangeLogoCommand = new RelayCommand(ChangeLogo);
        }

        /// <summary>The school's name or lock delay changed: the shell shows them again.</summary>
        public event EventHandler? Saved;

        public RelayCommand SaveCommand { get; }

        public RelayCommand ChangeLogoCommand { get; }

        public string Name { get; set; } = "";

        public string ApprovalNumber { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Commune { get; set; } = "";

        public string Wilaya
        {
            get => _wilaya;
            set
            {
                if (SetProperty(ref _wilaya, value ?? ""))
                {
                    OnPropertyChanged(nameof(WilayaArabic));
                }
            }
        }

        /// <summary>How the official forms will print it.</summary>
        public string WilayaArabic => _wilaya.Trim().Length == 0 ? "" : L.Format("settings.school.wilayaArabic", Application.Wilayas.Arabic(_wilaya));

        public string Phone { get; set; } = "";

        public string Email { get; set; } = "";

        public string ReceiptPrefix
        {
            get => _receiptPrefix;
            set
            {
                if (SetProperty(ref _receiptPrefix, value ?? ""))
                {
                    OnPropertyChanged(nameof(NextReceipt));
                }
            }
        }

        public string NextReceipt => L.Format("settings.school.nextReceipt", SchoolProfileRules.ReceiptNumber(_receiptPrefix, _profile.NextReceiptNumber));

        public ObservableCollection<OptionViewModel> IdleChoices { get; } = new ObservableCollection<OptionViewModel>();

        public string IdleMinutes { get; set; } = "15";

        public ImageSource? Logo { get; private set; }

        public bool HasLogo => Logo != null;

        public bool HasNoLogo => Logo == null;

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
            _profile = _editor.Load();
            Name = _profile.Name;
            ApprovalNumber = _profile.ApprovalNumber;
            AddressLine = _profile.AddressLine;
            Commune = _profile.Commune;
            Wilaya = _profile.Wilaya;
            Phone = _profile.Phone;
            Email = _profile.Email;
            ReceiptPrefix = _profile.ReceiptPrefix;
            IdleChoices.Clear();
            foreach (var minutes in SchoolProfileRules.IdleChoices.Union(new[] { _profile.IdleLockMinutes }).OrderBy(value => value))
            {
                IdleChoices.Add(new OptionViewModel(minutes.ToString(CultureInfo.InvariantCulture), L.Format("settings.school.minutes", minutes)));
            }

            IdleMinutes = _profile.IdleLockMinutes.ToString(CultureInfo.InvariantCulture);
            Logo = _profile.LogoRelativePath.Length > 0 ? _loadImage(_profile.LogoRelativePath) : null;
            Summary = L["settings.summary.school"];
            HasAlert = false;
            Error = "";
            foreach (var name in new[]
            {
                nameof(Name), nameof(ApprovalNumber), nameof(AddressLine), nameof(Commune), nameof(Phone), nameof(Email),
                nameof(IdleMinutes), nameof(Logo), nameof(HasLogo), nameof(HasNoLogo), nameof(NextReceipt), nameof(WilayaArabic)
            })
            {
                OnPropertyChanged(name);
            }

            Changed();
        }

        private void ChangeLogo()
        {
            var picked = _pickLogo();
            if (picked == null)
            {
                return;
            }

            _profile.LogoRelativePath = picked;
            Logo = _loadImage(picked);
            OnPropertyChanged(nameof(Logo));
            OnPropertyChanged(nameof(HasLogo));
            OnPropertyChanged(nameof(HasNoLogo));
        }

        private void Save()
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            var profile = new SchoolProfile
            {
                Name = Name,
                ApprovalNumber = ApprovalNumber,
                AddressLine = AddressLine,
                Commune = Commune,
                Wilaya = Wilaya,
                Phone = Phone,
                Email = Email,
                LogoRelativePath = _profile.LogoRelativePath,
                ReceiptPrefix = ReceiptPrefix,
                IdleLockMinutes = int.TryParse(IdleMinutes, out var minutes) ? minutes : 15
            };
            var errors = _editor.Save(profile, user.Value, Now());
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            Refresh();
            Toast(L["settings.saved"]);
            Saved?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Paramètres › Examens: rows per list, the payment rule, the centre new sessions start with.</summary>
    public sealed class ExamRulesSettingsViewModel : SettingsSection
    {
        private readonly ExamSessionEditor _sessions;
        private bool _requirePaid;
        private bool _trainingCardFromApp = true;
        private string _error = "";

        public ExamRulesSettingsViewModel(Localizer localizer, ExamSessionEditor sessions)
            : base(localizer, "exams")
        {
            _sessions = sessions;
            SaveCommand = new RelayCommand(Save);
        }

        public RelayCommand SaveCommand { get; }

        public string MaxPerListText { get; set; } = "";

        public bool RequirePaid
        {
            get => _requirePaid;
            set
            {
                if (SetProperty(ref _requirePaid, value))
                {
                    OnPropertyChanged(nameof(PaidNote));
                }
            }
        }

        /// <summary>Annex 04 history filled from the lessons and exams; off, it is printed empty for handwriting.</summary>
        public bool TrainingCardFromApp
        {
            get => _trainingCardFromApp;
            set => SetProperty(ref _trainingCardFromApp, value);
        }

        public string PaidNote => L["sessions.licenceRule"] + " " + (_requirePaid ? L["settings.exams.paidAll"] : L["settings.exams.paidLicence"]);

        public string DefaultCentre { get; set; } = "";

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
            var settings = _sessions.Settings();
            MaxPerListText = settings.MaxPerList.ToString(CultureInfo.InvariantCulture);
            RequirePaid = settings.RequirePaid;
            TrainingCardFromApp = settings.TrainingCardFromApp;
            DefaultCentre = settings.DefaultCentre;
            Summary = L.Format("settings.summary.exams", settings.MaxPerList, settings.RequirePaid ? L["settings.summary.paidAll"] : L["settings.summary.paidLicence"]);
            HasAlert = false;
            Error = "";
            OnPropertyChanged(nameof(MaxPerListText));
            OnPropertyChanged(nameof(DefaultCentre));
            OnPropertyChanged(nameof(PaidNote));
            Changed();
        }

        private void Save()
        {
            var errors = _sessions.SaveSettings(MaxPerListText, RequirePaid, DefaultCentre, TrainingCardFromApp);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            Refresh();
            Toast(L["settings.saved"]);
        }
    }
}
