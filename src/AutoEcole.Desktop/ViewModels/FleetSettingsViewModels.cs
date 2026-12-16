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
    /// <summary>A category to tick, for an instructor or a vehicle.</summary>
    public sealed class CategoryCheckViewModel : ObservableObject
    {
        private bool _isChecked;

        public CategoryCheckViewModel(string id, string code, string name, bool isChecked)
        {
            Id = id;
            Code = code;
            Name = name;
            _isChecked = isChecked;
        }

        public string Id { get; }

        public string Code { get; }

        public string Name { get; }

        public bool IsChecked
        {
            get => _isChecked;
            set => SetProperty(ref _isChecked, value);
        }
    }

    /// <summary>
    /// Paramètres › Moniteurs: the table of instructors, then the card to add or change one (categories and weekly
    /// availability). Availability only warns in the planning; it never blocks.
    /// </summary>
    public sealed class InstructorsSettingsViewModel : SettingsSection
    {
        private readonly FleetEditor _fleet;
        private readonly Func<IReadOnlyList<ProgrammeView>> _programmes;
        private IReadOnlyList<InstructorRecord> _records = Array.Empty<InstructorRecord>();
        private string _editingId = "";
        private bool _isEditing;
        private string _error = "";

        public InstructorsSettingsViewModel(Localizer localizer, FleetEditor fleet, Func<IReadOnlyList<ProgrammeView>> programmes)
            : base(localizer, "instructors")
        {
            _fleet = fleet;
            _programmes = programmes;
            AddCommand = new RelayCommand(() => Open(""));
            SaveCommand = new RelayCommand(Save);
            CancelCommand = new RelayCommand(Close);
            AddWindowCommand = new RelayCommand(AddWindow);
        }

        public RelayCommand AddCommand { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand CancelCommand { get; }

        public RelayCommand AddWindowCommand { get; }

        public ObservableCollection<InstructorRowViewModel> Rows { get; } = new ObservableCollection<InstructorRowViewModel>();

        public bool HasNoRows => Rows.Count == 0;

        public bool IsEditing => _isEditing;

        public string EditTitle { get; private set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string Phone { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string Qualifications { get; set; } = "";

        public string Notes { get; set; } = "";

        public ObservableCollection<OptionViewModel> Statuses { get; } = new ObservableCollection<OptionViewModel>();

        private string _status = "active";

        /// <summary>A ComboBox writes null while its list is rebuilt: that is not a choice, so it is ignored.</summary>
        public string Status
        {
            get => _status;
            set
            {
                if (value != null)
                {
                    _status = value;
                }
            }
        }

        public ObservableCollection<CategoryCheckViewModel> Categories { get; } = new ObservableCollection<CategoryCheckViewModel>();

        public ObservableCollection<WindowRowViewModel> Windows { get; } = new ObservableCollection<WindowRowViewModel>();

        public ObservableCollection<OptionViewModel> Weekdays { get; } = new ObservableCollection<OptionViewModel>();

        private string _newWeekday = "5";

        /// <summary>A ComboBox writes null while its list is rebuilt: that is not a choice, so it is ignored.</summary>
        public string NewWeekday
        {
            get => _newWeekday;
            set
            {
                if (value != null)
                {
                    _newWeekday = value;
                }
            }
        }

        public string NewStart { get; set; } = "08:00";

        public string NewEnd { get; set; } = "12:00";

        private readonly List<AvailabilityWindow> _windows = new List<AvailabilityWindow>();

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
            _records = _fleet.Instructors();
            Statuses.Clear();
            Statuses.Add(new OptionViewModel("active", L["fleet.employment.active"]));
            Statuses.Add(new OptionViewModel("inactive", L["fleet.employment.inactive"]));
            Weekdays.Clear();
            foreach (var day in new[] { 5, 6, 0, 1, 2, 3, 4 })
            {
                Weekdays.Add(new OptionViewModel(day.ToString(CultureInfo.InvariantCulture), L["fleet.weekday." + day]));
            }

            var codes = _programmes().ToDictionary(programme => programme.CategoryId, programme => programme.CategoryCode);
            Rows.Clear();
            foreach (var record in _records.OrderBy(item => item.EmploymentStatus != "active").ThenBy(item => item.FamilyName))
            {
                var id = record.Id;
                Rows.Add(new InstructorRowViewModel(
                    record.FamilyName.ToUpperInvariant() + " " + record.GivenName,
                    record.Phone,
                    record.CategoryIds.Select(category => codes.TryGetValue(category, out var code) ? code : "").Where(code => code.Length > 0).ToList(),
                    Availability(record.Availability),
                    L["fleet.employment." + record.EmploymentStatus],
                    record.EmploymentStatus == "active",
                    id == _editingId && _isEditing,
                    new RelayCommand(() => Open(id))));
            }

            Summary = L.Format("settings.summary.instructors", _records.Count(record => record.EmploymentStatus == "active"));
            HasAlert = false;
            OnPropertyChanged(nameof(HasNoRows));
            Changed();
        }

        /// <summary>"samedi, dimanche · 08:00–12:00 ; …", grouped by hours.</summary>
        private string Availability(IReadOnlyList<AvailabilityWindow> windows)
        {
            if (windows.Count == 0)
            {
                return L["settings.instructors.anytime"];
            }

            var order = new[] { 5, 6, 0, 1, 2, 3, 4 };
            return string.Join(" ; ", windows
                .GroupBy(window => window.StartsAt + "–" + window.EndsAt)
                .Select(group => string.Join(", ", group.OrderBy(window => Array.IndexOf(order, window.Weekday)).Select(window => L["fleet.weekday." + window.Weekday])) + " · " + group.Key));
        }

        private void Open(string id)
        {
            var record = id.Length > 0 ? _fleet.OpenInstructor(id) : null;
            _editingId = id;
            _isEditing = true;
            EditTitle = record == null ? L["settings.instructors.addTitle"] : record.FamilyName.ToUpperInvariant() + " " + record.GivenName;
            FamilyName = record?.FamilyName ?? "";
            GivenName = record?.GivenName ?? "";
            Phone = record?.Phone ?? "";
            AddressLine = record?.AddressLine ?? "";
            Qualifications = record?.Qualifications ?? "";
            Notes = record?.Notes ?? "";
            Status = record?.EmploymentStatus ?? "active";
            Categories.Clear();
            foreach (var programme in _programmes())
            {
                Categories.Add(new CategoryCheckViewModel(programme.CategoryId, programme.CategoryCode,
                    L.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr, record?.CategoryIds.Contains(programme.CategoryId) ?? false));
            }

            _windows.Clear();
            _windows.AddRange(record?.Availability ?? new List<AvailabilityWindow>());
            DrawWindows();
            Error = "";
            Refresh();
            foreach (var name in new[] { nameof(IsEditing), nameof(EditTitle), nameof(FamilyName), nameof(GivenName), nameof(Phone), nameof(AddressLine), nameof(Qualifications), nameof(Notes), nameof(Status) })
            {
                OnPropertyChanged(name);
            }
        }

        private void Close()
        {
            _isEditing = false;
            _editingId = "";
            Error = "";
            Refresh();
            OnPropertyChanged(nameof(IsEditing));
        }

        private void AddWindow()
        {
            var window = new AvailabilityWindow
            {
                Weekday = int.TryParse(NewWeekday, out var day) ? day : 0,
                StartsAt = (NewStart ?? "").Trim(),
                EndsAt = (NewEnd ?? "").Trim()
            };
            if (!FleetRules.TimeFits(window.StartsAt, window.EndsAt))
            {
                Error = L["fleet.availability"];
                return;
            }

            Error = "";
            _windows.Add(window);
            DrawWindows();
        }

        private void DrawWindows()
        {
            Windows.Clear();
            foreach (var window in _windows.ToList())
            {
                var item = window;
                Windows.Add(new WindowRowViewModel(L["fleet.weekday." + window.Weekday] + "   " + window.StartsAt + " – " + window.EndsAt,
                    new RelayCommand(() =>
                    {
                        _windows.Remove(item);
                        DrawWindows();
                    })));
            }
        }

        private void Save()
        {
            var errors = _fleet.SaveInstructor(_editingId, new InstructorDraft
            {
                FamilyName = FamilyName.Trim(),
                GivenName = GivenName.Trim(),
                Phone = Phone.Trim(),
                AddressLine = AddressLine.Trim(),
                Qualifications = Qualifications.Trim(),
                EmploymentStatus = Status,
                Notes = Notes.Trim(),
                CategoryIds = Categories.Where(category => category.IsChecked).Select(category => category.Id).ToList(),
                Availability = _windows.ToList()
            }, out _);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            Close();
            Toast(L["settings.saved"]);
        }
    }

    public sealed class InstructorRowViewModel
    {
        public InstructorRowViewModel(string name, string phone, IReadOnlyList<string> categories, string availability, string status, bool isActive, bool isSelected, RelayCommand command)
        {
            Name = name;
            Phone = phone;
            Categories = categories;
            Availability = availability;
            Status = status;
            IsActive = isActive;
            IsSelected = isSelected;
            Command = command;
        }

        public string Name { get; }

        public string Phone { get; }

        public IReadOnlyList<string> Categories { get; }

        public string Availability { get; }

        public string Status { get; }

        public bool IsActive { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class WindowRowViewModel
    {
        public WindowRowViewModel(string text, RelayCommand removeCommand)
        {
            Text = text;
            RemoveCommand = removeCommand;
        }

        public string Text { get; }

        public RelayCommand RemoveCommand { get; }
    }

    /// <summary>
    /// Paramètres › Véhicules: the table with insurance and inspection dates (amber when due soon), how many days before
    /// to warn, and the card to add or change a vehicle.
    /// </summary>
    public sealed class VehiclesSettingsViewModel : SettingsSection
    {
        public static readonly int[] WarningChoices = { 15, 30, 60 };

        private readonly FleetEditor _fleet;
        private readonly Func<IReadOnlyList<ProgrammeView>> _programmes;
        private readonly ISchoolSettingsStore _settings;
        private IReadOnlyList<VehicleRecord> _records = Array.Empty<VehicleRecord>();
        private string _editingId = "";
        private bool _isEditing;
        private string _warningDays = "30";
        private string _error = "";

        public VehiclesSettingsViewModel(Localizer localizer, FleetEditor fleet, Func<IReadOnlyList<ProgrammeView>> programmes, ISchoolSettingsStore settings)
            : base(localizer, "vehicles")
        {
            _fleet = fleet;
            _programmes = programmes;
            _settings = settings;
            AddCommand = new RelayCommand(() => Open(""));
            SaveCommand = new RelayCommand(Save);
            CancelCommand = new RelayCommand(Close);
        }

        public RelayCommand AddCommand { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand CancelCommand { get; }

        public ObservableCollection<VehicleRowViewModel> Rows { get; } = new ObservableCollection<VehicleRowViewModel>();

        public bool HasNoRows => Rows.Count == 0;

        public ObservableCollection<string> Warnings { get; } = new ObservableCollection<string>();

        public bool HasWarnings => Warnings.Count > 0;

        public ObservableCollection<OptionViewModel> WarningChoiceOptions { get; } = new ObservableCollection<OptionViewModel>();

        /// <summary>Days before an insurance or inspection date to warn; saved as soon as it is picked.</summary>
        public string WarningDays
        {
            get => _warningDays;
            set
            {
                if (value != null && SetProperty(ref _warningDays, value) && int.TryParse(_warningDays, out var days) && days > 0)
                {
                    _settings.Set("vehicles.expiry_warning_days", days.ToString(CultureInfo.InvariantCulture));
                    Refresh();
                }
            }
        }

        public bool IsEditing => _isEditing;

        public string EditTitle { get; private set; } = "";

        public string RegistrationNumber { get; set; } = "";

        public string Brand { get; set; } = "";

        public string Model { get; set; } = "";

        public string VehicleType { get; set; } = "";

        public ObservableCollection<OptionViewModel> Transmissions { get; } = new ObservableCollection<OptionViewModel>();

        private string _transmission = "manual";

        /// <summary>A ComboBox writes null while its list is rebuilt: that is not a choice, so it is ignored.</summary>
        public string Transmission
        {
            get => _transmission;
            set
            {
                if (value != null)
                {
                    _transmission = value;
                }
            }
        }

        public string InsuranceExpiresOn { get; set; } = "";

        public string InspectionExpiresOn { get; set; } = "";

        public ObservableCollection<OptionViewModel> Statuses { get; } = new ObservableCollection<OptionViewModel>();

        private string _status = "available";

        /// <summary>A ComboBox writes null while its list is rebuilt: that is not a choice, so it is ignored.</summary>
        public string Status
        {
            get => _status;
            set
            {
                if (value != null)
                {
                    _status = value;
                }
            }
        }

        public string Notes { get; set; } = "";

        public ObservableCollection<CategoryCheckViewModel> Categories { get; } = new ObservableCollection<CategoryCheckViewModel>();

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
            _records = _fleet.Vehicles();
            var saved = _settings.Get("vehicles.expiry_warning_days");
            _warningDays = int.TryParse(saved, out var days) && days > 0 ? days.ToString(CultureInfo.InvariantCulture) : "30";
            WarningChoiceOptions.Clear();
            foreach (var choice in WarningChoices.Union(new[] { int.Parse(_warningDays, CultureInfo.InvariantCulture) }).OrderBy(value => value))
            {
                WarningChoiceOptions.Add(new OptionViewModel(choice.ToString(CultureInfo.InvariantCulture), L.Format("settings.vehicles.days", choice)));
            }

            Transmissions.Clear();
            Transmissions.Add(new OptionViewModel("manual", L["fleet.gear.manual"]));
            Transmissions.Add(new OptionViewModel("automatic", L["fleet.gear.automatic"]));
            Statuses.Clear();
            foreach (var status in new[] { "available", "in_use", "under_maintenance", "unavailable" })
            {
                Statuses.Add(new OptionViewModel(status, L["fleet.vehicle." + status]));
            }

            var codes = _programmes().ToDictionary(programme => programme.CategoryId, programme => programme.CategoryCode);
            Rows.Clear();
            Warnings.Clear();
            foreach (var record in _records.OrderBy(item => item.Brand).ThenBy(item => item.Model))
            {
                var id = record.Id;
                var name = (record.Brand + " " + record.Model).Trim();
                Rows.Add(new VehicleRowViewModel(
                    name,
                    record.CategoryIds.Select(category => codes.TryGetValue(category, out var code) ? code : "").Where(code => code.Length > 0).ToList(),
                    record.RegistrationNumber,
                    L["fleet.gear." + record.Transmission],
                    Dash(FleetRules.ToDisplayDate(record.InsuranceExpiresOn)),
                    record.InsuranceWarning,
                    Dash(FleetRules.ToDisplayDate(record.InspectionExpiresOn)),
                    record.InspectionWarning,
                    L["fleet.vehicle." + record.Status],
                    id == _editingId && _isEditing,
                    new RelayCommand(() => Open(id))));
                if (record.InsuranceWarning)
                {
                    Warnings.Add(L.Format("settings.vehicles.insuranceDue", name, record.RegistrationNumber, FleetRules.ToDisplayDate(record.InsuranceExpiresOn)));
                }

                if (record.InspectionWarning)
                {
                    Warnings.Add(L.Format("settings.vehicles.inspectionDue", name, record.RegistrationNumber, FleetRules.ToDisplayDate(record.InspectionExpiresOn)));
                }
            }

            var due = _records.Count(record => record.InsuranceWarning || record.InspectionWarning);
            Summary = due > 0 ? L.Format("settings.summary.vehiclesDue", due) : L.Format("settings.summary.vehicles", _records.Count);
            HasAlert = due > 0;
            foreach (var name in new[] { nameof(HasNoRows), nameof(HasWarnings), nameof(WarningDays) })
            {
                OnPropertyChanged(name);
            }

            Changed();
        }

        private void Open(string id)
        {
            var record = id.Length > 0 ? _fleet.OpenVehicle(id) : null;
            _editingId = id;
            _isEditing = true;
            EditTitle = record == null ? L["settings.vehicles.addTitle"] : (record.Brand + " " + record.Model).Trim() + " · " + record.RegistrationNumber;
            RegistrationNumber = record?.RegistrationNumber ?? "";
            Brand = record?.Brand ?? "";
            Model = record?.Model ?? "";
            VehicleType = record?.VehicleType ?? "";
            Transmission = record?.Transmission ?? "manual";
            InsuranceExpiresOn = FleetRules.ToDisplayDate(record?.InsuranceExpiresOn ?? "");
            InspectionExpiresOn = FleetRules.ToDisplayDate(record?.InspectionExpiresOn ?? "");
            Status = record?.Status ?? "available";
            Notes = record?.Notes ?? "";
            Categories.Clear();
            foreach (var programme in _programmes())
            {
                Categories.Add(new CategoryCheckViewModel(programme.CategoryId, programme.CategoryCode,
                    L.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr, record?.CategoryIds.Contains(programme.CategoryId) ?? false));
            }

            Error = "";
            Refresh();
            foreach (var name in new[]
            {
                nameof(IsEditing), nameof(EditTitle), nameof(RegistrationNumber), nameof(Brand), nameof(Model), nameof(VehicleType), nameof(Transmission),
                nameof(InsuranceExpiresOn), nameof(InspectionExpiresOn), nameof(Status), nameof(Notes)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private void Close()
        {
            _isEditing = false;
            _editingId = "";
            Error = "";
            Refresh();
            OnPropertyChanged(nameof(IsEditing));
        }

        private void Save()
        {
            var errors = _fleet.SaveVehicle(_editingId, new VehicleDraft
            {
                RegistrationNumber = RegistrationNumber.Trim(),
                Brand = Brand.Trim(),
                Model = Model.Trim(),
                VehicleType = VehicleType.Trim(),
                Transmission = Transmission,
                InsuranceExpiresOn = InsuranceExpiresOn.Trim(),
                InspectionExpiresOn = InspectionExpiresOn.Trim(),
                Status = Status,
                Notes = Notes.Trim(),
                CategoryIds = Categories.Where(category => category.IsChecked).Select(category => category.Id).ToList()
            }, out _);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Select(key => L[key]));
                return;
            }

            Close();
            Toast(L["settings.saved"]);
        }

        private static string Dash(string text)
        {
            return text.Length > 0 ? text : "—";
        }
    }

    public sealed class VehicleRowViewModel
    {
        public VehicleRowViewModel(string name, IReadOnlyList<string> categories, string registration, string transmission, string insurance, bool insuranceDue,
            string inspection, bool inspectionDue, string status, bool isSelected, RelayCommand command)
        {
            Name = name;
            Categories = categories;
            Registration = registration;
            Transmission = transmission;
            Insurance = insurance;
            InsuranceDue = insuranceDue;
            Inspection = inspection;
            InspectionDue = inspectionDue;
            Status = status;
            IsSelected = isSelected;
            Command = command;
        }

        public string Name { get; }

        public IReadOnlyList<string> Categories { get; }

        public string Registration { get; }

        public string Transmission { get; }

        public string Insurance { get; }

        public bool InsuranceDue { get; }

        public string Inspection { get; }

        public bool InspectionDue { get; }

        public string Status { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }
}
