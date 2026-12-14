using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    public partial class ShellWindow
    {
        private string _openInstructorId = "";
        private string _openVehicleId = "";
        private readonly List<AvailabilityWindow> _windows = new List<AvailabilityWindow>();

        private void OpenInstructorsButton_Click(object sender, RoutedEventArgs e)
        {
            ShowInstructors();
        }

        private void OpenVehiclesButton_Click(object sender, RoutedEventArgs e)
        {
            ShowVehicles();
        }

        private void ShowInstructors()
        {
            HideWorkPanels();
            InstructorPanel.Visibility = Visibility.Visible;
            SetDesk(true, "instructors");
            InstructorError.Text = "";
            _timer.Start();
            Apply();
            FillTagged(InstructorStatusList, new[] { "active", "inactive" }, "fleet.employment.", "active");
            FillTagged(AvailabilityWeekdayList, new[] { "0", "1", "2", "3", "4", "5", "6" }, "fleet.weekday.", "0");
            RefreshInstructors();
            BeginInstructor();
        }

        private void ShowVehicles()
        {
            HideWorkPanels();
            VehiclePanel.Visibility = Visibility.Visible;
            SetDesk(true, "vehicles");
            VehicleError.Text = "";
            _timer.Start();
            Apply();
            FillTagged(TransmissionList, new[] { "manual", "automatic" }, "fleet.gear.", "manual");
            FillTagged(VehicleStatusList, new[] { "available", "in_use", "under_maintenance", "unavailable" }, "fleet.vehicle.", "available");
            RefreshVehicles();
            BeginVehicle();
        }

        private void HideWorkPanels()
        {
            WizardPanel.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Collapsed;
            LicencePanel.Visibility = Visibility.Collapsed;
            ProgrammePanel.Visibility = Visibility.Collapsed;
            CandidatePanel.Visibility = Visibility.Collapsed;
            InstructorPanel.Visibility = Visibility.Collapsed;
            VehiclePanel.Visibility = Visibility.Collapsed;
            LessonPanel.Visibility = Visibility.Collapsed;
            ExamPanel.Visibility = Visibility.Collapsed;
            LedgerPanel.Visibility = Visibility.Collapsed;
            DocumentPanel.Visibility = Visibility.Collapsed;
            BackupPanel.Visibility = Visibility.Collapsed;
        }

        private void InstructorBackButton_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void VehicleBackButton_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void RefreshInstructors()
        {
            InstructorResults.Children.Clear();
            var rows = _fleet.Instructors();
            if (rows.Count == 0)
            {
                InstructorResults.Children.Add(new TextBlock { Text = _catalog.Get("fleet.instructorEmpty"), Foreground = FindResource("Brush.Muted") as System.Windows.Media.Brush, TextWrapping = TextWrapping.Wrap });
            }

            foreach (var row in rows)
            {
                var button = new Button
                {
                    Style = RowStyle,
                    Content = new TextBlock
                    {
                        Text = row.FamilyName + " " + row.GivenName + "\n" + _catalog.Get("fleet.employment." + row.EmploymentStatus),
                        TextWrapping = TextWrapping.Wrap
                    },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = row.Id
                };
                button.Click += OpenInstructor_Click;
                InstructorResults.Children.Add(button);
            }

            MarkButtons(InstructorResults, _openInstructorId);
        }

        private void RefreshVehicles()
        {
            VehicleResults.Children.Clear();
            var rows = _fleet.Vehicles();
            if (rows.Count == 0)
            {
                VehicleResults.Children.Add(new TextBlock { Text = _catalog.Get("fleet.vehicleEmpty"), Foreground = FindResource("Brush.Muted") as System.Windows.Media.Brush, TextWrapping = TextWrapping.Wrap });
            }

            foreach (var row in rows)
            {
                var warnings = new List<string>();
                if (row.InsuranceWarning)
                {
                    warnings.Add(_catalog.Get("fleet.insuranceWarning"));
                }

                if (row.InspectionWarning)
                {
                    warnings.Add(_catalog.Get("fleet.inspectionWarning"));
                }

                var suffix = warnings.Count == 0 ? "" : "\n" + string.Join(" · ", warnings);
                var button = new Button
                {
                    Style = RowStyle,
                    Content = new TextBlock
                    {
                        Text = row.RegistrationNumber + "   " + row.Brand + " " + row.Model
                            + "\n" + _catalog.Get("fleet.vehicle." + row.Status) + suffix,
                        TextWrapping = TextWrapping.Wrap
                    },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = row.Id
                };
                button.Click += OpenVehicle_Click;
                VehicleResults.Children.Add(button);
            }

            MarkButtons(VehicleResults, _openVehicleId);
        }

        private void OpenInstructor_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string id)
            {
                var record = _fleet.OpenInstructor(id);
                _openInstructorId = record.Id;
                InstructorForm.Visibility = Visibility.Visible;
                InstructorFamilyBox.Text = record.FamilyName;
                InstructorGivenBox.Text = record.GivenName;
                InstructorPhoneBox.Text = record.Phone;
                InstructorAddressBox.Text = record.AddressLine;
                InstructorQualificationsBox.Text = record.Qualifications;
                InstructorNotesBox.Text = record.Notes;
                FillTagged(InstructorStatusList, new[] { "active", "inactive" }, "fleet.employment.", record.EmploymentStatus);
                FillCategories(InstructorCategoryList, record.CategoryIds);
                _windows.Clear();
                _windows.AddRange(record.Availability);
                DrawWindows();
                InstructorError.Text = "";
                MarkButtons(InstructorResults, _openInstructorId);
            }
        }

        private void OpenVehicle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string id)
            {
                var record = _fleet.OpenVehicle(id);
                _openVehicleId = record.Id;
                VehicleForm.Visibility = Visibility.Visible;
                RegistrationBox.Text = record.RegistrationNumber;
                BrandBox.Text = record.Brand;
                ModelBox.Text = record.Model;
                VehicleTypeBox.Text = record.VehicleType;
                InsuranceBox.Text = FleetRules.ToDisplayDate(record.InsuranceExpiresOn);
                InspectionBox.Text = FleetRules.ToDisplayDate(record.InspectionExpiresOn);
                VehicleNotesBox.Text = record.Notes;
                FillTagged(TransmissionList, new[] { "manual", "automatic" }, "fleet.gear.", record.Transmission);
                FillTagged(VehicleStatusList, new[] { "available", "in_use", "under_maintenance", "unavailable" }, "fleet.vehicle.", record.Status);
                FillCategories(VehicleCategoryList, record.CategoryIds);
                VehicleError.Text = "";
                MarkButtons(VehicleResults, _openVehicleId);
            }
        }

        private void InstructorNewButton_Click(object sender, RoutedEventArgs e)
        {
            BeginInstructor();
        }

        private void VehicleNewButton_Click(object sender, RoutedEventArgs e)
        {
            BeginVehicle();
        }

        private void BeginInstructor()
        {
            _openInstructorId = "";
            InstructorForm.Visibility = Visibility.Visible;
            InstructorFamilyBox.Text = "";
            InstructorGivenBox.Text = "";
            InstructorPhoneBox.Text = "";
            InstructorAddressBox.Text = "";
            InstructorQualificationsBox.Text = "";
            InstructorNotesBox.Text = "";
            AvailabilityStartBox.Text = "08:00";
            AvailabilityEndBox.Text = "12:00";
            FillTagged(InstructorStatusList, new[] { "active", "inactive" }, "fleet.employment.", "active");
            FillCategories(InstructorCategoryList, new List<string>());
            _windows.Clear();
            DrawWindows();
            InstructorError.Text = "";
            MarkButtons(InstructorResults, _openInstructorId);
        }

        private void BeginVehicle()
        {
            _openVehicleId = "";
            VehicleForm.Visibility = Visibility.Visible;
            RegistrationBox.Text = "";
            BrandBox.Text = "";
            ModelBox.Text = "";
            VehicleTypeBox.Text = "";
            InsuranceBox.Text = "";
            InspectionBox.Text = "";
            VehicleNotesBox.Text = "";
            FillTagged(TransmissionList, new[] { "manual", "automatic" }, "fleet.gear.", "manual");
            FillTagged(VehicleStatusList, new[] { "available", "in_use", "under_maintenance", "unavailable" }, "fleet.vehicle.", "available");
            FillCategories(VehicleCategoryList, new List<string>());
            VehicleError.Text = "";
            MarkButtons(VehicleResults, _openVehicleId);
        }

        private void AddAvailabilityButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new AvailabilityWindow
            {
                Weekday = int.Parse(SelectedTag(AvailabilityWeekdayList)),
                StartsAt = AvailabilityStartBox.Text.Trim(),
                EndsAt = AvailabilityEndBox.Text.Trim()
            };
            if (!FleetRules.TimeFits(window.StartsAt, window.EndsAt))
            {
                InstructorError.Text = _catalog.Get("fleet.availability");
                return;
            }

            _windows.Add(window);
            DrawWindows();
            InstructorError.Text = "";
        }

        private void DrawWindows()
        {
            AvailabilityLines.Children.Clear();
            for (var index = 0; index < _windows.Count; index++)
            {
                var window = _windows[index];
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var remove = new Button
                {
                    Content = _catalog.Get("fleet.removeWindow"),
                    Tag = index,
                    Margin = new Thickness(8, 0, 0, 0)
                };
                DockPanel.SetDock(remove, Dock.Right);
                remove.Click += RemoveWindow_Click;
                row.Children.Add(remove);
                row.Children.Add(new TextBlock
                {
                    Text = _catalog.Get("fleet.weekday." + window.Weekday) + "   " + window.StartsAt + " – " + window.EndsAt,
                    VerticalAlignment = VerticalAlignment.Center
                });
                AvailabilityLines.Children.Add(row);
            }
        }

        private void RemoveWindow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is int index && index >= 0 && index < _windows.Count)
            {
                _windows.RemoveAt(index);
                DrawWindows();
            }
        }

        private void InstructorSaveButton_Click(object sender, RoutedEventArgs e)
        {
            var draft = new InstructorDraft
            {
                FamilyName = InstructorFamilyBox.Text.Trim(),
                GivenName = InstructorGivenBox.Text.Trim(),
                Phone = InstructorPhoneBox.Text.Trim(),
                AddressLine = InstructorAddressBox.Text.Trim(),
                Qualifications = InstructorQualificationsBox.Text.Trim(),
                EmploymentStatus = SelectedTag(InstructorStatusList),
                Notes = InstructorNotesBox.Text.Trim(),
                CategoryIds = CheckedCategories(InstructorCategoryList),
                Availability = _windows.ToList()
            };
            var errors = _fleet.SaveInstructor(_openInstructorId, draft, out var savedId);
            if (errors.Count > 0)
            {
                InstructorError.Text = string.Join("\n", errors.Select(key => _catalog.Get(key)));
                return;
            }

            _openInstructorId = savedId;
            InstructorError.Text = "";
            RefreshInstructors();
            ShowToast("shell.saved");
        }

        private void VehicleSaveButton_Click(object sender, RoutedEventArgs e)
        {
            var draft = new VehicleDraft
            {
                RegistrationNumber = RegistrationBox.Text.Trim(),
                Brand = BrandBox.Text.Trim(),
                Model = ModelBox.Text.Trim(),
                VehicleType = VehicleTypeBox.Text.Trim(),
                Transmission = SelectedTag(TransmissionList),
                InsuranceExpiresOn = InsuranceBox.Text.Trim(),
                InspectionExpiresOn = InspectionBox.Text.Trim(),
                Status = SelectedTag(VehicleStatusList),
                Notes = VehicleNotesBox.Text.Trim(),
                CategoryIds = CheckedCategories(VehicleCategoryList)
            };
            var errors = _fleet.SaveVehicle(_openVehicleId, draft, out var savedId);
            if (errors.Count > 0)
            {
                VehicleError.Text = string.Join("\n", errors.Select(key => _catalog.Get(key)));
                return;
            }

            _openVehicleId = savedId;
            VehicleError.Text = "";
            RefreshVehicles();
            ShowToast("shell.saved");
        }

        private void FillCategories(StackPanel list, IReadOnlyList<string> selected)
        {
            list.Children.Clear();
            foreach (var programme in _programmes.CurrentProgrammes())
            {
                list.Children.Add(new CheckBox
                {
                    Content = _catalog.Language == "ar" ? programme.CategoryNameAr : programme.CategoryNameFr,
                    Tag = programme.CategoryId,
                    IsChecked = selected.Contains(programme.CategoryId),
                    Margin = new Thickness(0, 0, 0, 6)
                });
            }
        }

        private static List<string> CheckedCategories(StackPanel list)
        {
            var ids = new List<string>();
            foreach (var child in list.Children)
            {
                if (child is CheckBox box && box.IsChecked == true && box.Tag is string id)
                {
                    ids.Add(id);
                }
            }

            return ids;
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
    }
}
