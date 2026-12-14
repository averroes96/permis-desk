using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    public partial class ShellWindow
    {
        private DateTime _lessonAnchor = DateTime.Today;
        private bool _lessonWeek;
        private string _openLessonId = "";
        private bool _loadingLesson;

        private void OpenLessonsButton_Click(object sender, RoutedEventArgs e)
        {
            ShowLessons();
        }

        private void ShowLessons()
        {
            HideWorkPanels();
            LessonPanel.Visibility = Visibility.Visible;
            SetDesk(true, "lessons");
            _lessonAnchor = DateTime.Today;
            _lessonWeek = false;
            LessonDateBox.Text = _lessonAnchor.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            LessonError.Text = "";
            LessonWarning.Text = "";
            _timer.Start();
            Apply();
            FillLessonChoices();
            BeginLesson();
            RefreshLessons();
        }

        private void LessonBackButton_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void LessonPrevButton_Click(object sender, RoutedEventArgs e)
        {
            MoveLesson(-1);
        }

        private void LessonNextButton_Click(object sender, RoutedEventArgs e)
        {
            MoveLesson(1);
        }

        private void LessonShowButton_Click(object sender, RoutedEventArgs e)
        {
            if (ReadLessonDate())
            {
                RefreshLessons();
            }
        }

        private void LessonDateBox_Picked(object sender, EventArgs e)
        {
            if (ReadLessonDate())
            {
                RefreshLessons();
            }
        }

        private void LessonDayButton_Click(object sender, RoutedEventArgs e)
        {
            _lessonWeek = false;
            if (ReadLessonDate())
            {
                RefreshLessons();
            }
        }

        private void LessonWeekButton_Click(object sender, RoutedEventArgs e)
        {
            _lessonWeek = true;
            if (ReadLessonDate())
            {
                RefreshLessons();
            }
        }

        private void MoveLesson(int direction)
        {
            if (!ReadLessonDate())
            {
                return;
            }

            _lessonAnchor = _lessonAnchor.AddDays((_lessonWeek ? 7 : 1) * direction);
            LessonDateBox.Text = _lessonAnchor.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            RefreshLessons();
        }

        private bool ReadLessonDate()
        {
            if (!DateTime.TryParseExact(LessonDateBox.Text.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                LessonError.Text = _catalog.Get("lesson.date");
                return false;
            }

            _lessonAnchor = date;
            LessonError.Text = "";
            return true;
        }

        private void RefreshLessons()
        {
            var start = _lessonWeek ? _lessonAnchor.Date.AddDays(-LessonRules.Weekday(_lessonAnchor)) : _lessonAnchor.Date;
            var end = _lessonWeek ? start.AddDays(6) : start;
            LessonTitle.Text = _catalog.Get("lesson.open") + "  ·  " + start.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                + (_lessonWeek ? " – " + end.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "");
            LessonResults.Children.Clear();
            var rows = _lessons.Lessons(_lessonAnchor, _lessonWeek);
            if (rows.Count == 0)
            {
                LessonResults.Children.Add(new TextBlock { Text = _catalog.Get("lesson.empty"), Foreground = FindResource("Brush.Muted") as System.Windows.Media.Brush });
            }

            foreach (var row in rows)
            {
                var layout = new Grid();
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var time = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                time.Children.Add(new TextBlock { Text = LessonRules.Clock(row.StartsAt), FontWeight = FontWeights.SemiBold });
                time.Children.Add(new TextBlock { Text = LessonRules.Clock(row.EndsAt), FontSize = 12, Foreground = Themed("Brush.Muted") });
                layout.Children.Add(time);

                var detail = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                detail.Children.Add(new TextBlock { Text = row.FamilyName + " " + row.GivenName, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                detail.Children.Add(new TextBlock
                {
                    Text = _catalog.Get("lesson.type." + row.LessonType)
                        + "  ·  " + row.InstructorFamilyName
                        + (string.IsNullOrEmpty(row.RegistrationNumber) ? "" : "  ·  " + row.RegistrationNumber)
                        + (_lessonWeek ? "  ·  " + LessonRules.DisplayDate(row.StartsAt) : ""),
                    FontSize = 12,
                    Foreground = Themed("Brush.Muted"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                Grid.SetColumn(detail, 1);
                layout.Children.Add(detail);

                var badge = Badge(_catalog.Get("lesson.status." + row.Status), LessonStatusKind(row.Status));
                Grid.SetColumn(badge, 2);
                layout.Children.Add(badge);

                var button = new Button
                {
                    Style = RowStyle,
                    Content = layout,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = row.Id
                };
                button.Click += OpenLesson_Click;
                LessonResults.Children.Add(button);
            }

            var idle = (Style)FindResource(typeof(Button));
            var primary = (Style)FindResource("PrimaryButton");
            LessonDayButton.Style = _lessonWeek ? idle : primary;
            LessonWeekButton.Style = _lessonWeek ? primary : idle;
            HighlightOpenLesson();
        }

        private void HighlightOpenLesson()
        {
            foreach (var child in LessonResults.Children)
            {
                if (child is Button button)
                {
                    SetRowSelected(button, button.Tag is string id && id == _openLessonId);
                }
            }
        }

        private void OpenLesson_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string id)
            {
                ShowLesson(_lessons.Open(id));
            }
        }

        private void LessonNewButton_Click(object sender, RoutedEventArgs e)
        {
            BeginLesson();
        }

        private void BeginLesson()
        {
            _loadingLesson = true;
            _openLessonId = "";
            LessonForm.Visibility = Visibility.Visible;
            LessonCommentsBox.Text = "";
            LessonStartBox.Text = "08:00";
            LessonEndBox.Text = "09:00";
            FillLessonChoices();
            SelectFirst(LessonEnrolmentList);
            SelectFirst(LessonTypeList);
            SelectFirst(LessonStatusList);
            _loadingLesson = false;
            BindLessonPeople("");
            ShowLessonProgress();
            LessonError.Text = "";
            LessonWarning.Text = "";
            HighlightOpenLesson();
        }

        private void ShowLesson(LessonRecord record)
        {
            _loadingLesson = true;
            _openLessonId = record.Id;
            LessonForm.Visibility = Visibility.Visible;
            FillLessonChoices();
            SelectTag(LessonEnrolmentList, record.EnrolmentId);
            SelectTag(LessonTypeList, record.LessonType);
            SelectTag(LessonStatusList, record.Status);
            LessonStartBox.Text = LessonRules.Clock(record.StartsAt);
            LessonEndBox.Text = LessonRules.Clock(record.EndsAt);
            LessonCommentsBox.Text = record.Comments;
            _loadingLesson = false;
            BindLessonPeople(record.VehicleId);
            SelectTag(LessonInstructorList, record.InstructorId);
            SelectTag(LessonVehicleList, record.VehicleId);
            ShowLessonProgress();
            LessonError.Text = "";
            LessonWarning.Text = "";
            HighlightOpenLesson();
        }

        private void LessonEnrolmentList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingLesson)
            {
                return;
            }

            if (string.IsNullOrEmpty(_openLessonId))
            {
                var option = SelectedEnrolment();
                if (option != null && FleetRules.Minutes(LessonStartBox.Text) is int start)
                {
                    LessonEndBox.Text = ClockFromMinutes(start + Math.Max(option.LessonMinutes, 1));
                }
            }

            BindLessonPeople(SelectedTag(LessonVehicleList));
            ShowLessonProgress();
        }

        private void LessonTypeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingLesson)
            {
                return;
            }

            BindLessonPeople(SelectedTag(LessonVehicleList));
        }

        private void BindLessonPeople(string vehicleId)
        {
            var option = SelectedEnrolment();
            var categoryId = option == null ? "" : option.CategoryId;
            var practical = SelectedTag(LessonTypeList) != LessonTypes.Theory;
            LessonVehicleLabel.Visibility = practical ? Visibility.Visible : Visibility.Collapsed;
            LessonVehicleList.Visibility = practical ? Visibility.Visible : Visibility.Collapsed;
            var instructorId = SelectedTag(LessonInstructorList);
            LessonInstructorList.Items.Clear();
            foreach (var instructor in _fleet.Instructors().Where(person => person.CategoryIds.Contains(categoryId)))
            {
                AddChoice(LessonInstructorList, instructor.FamilyName + " " + instructor.GivenName, instructor.Id, instructor.Id == instructorId);
            }

            SelectFirst(LessonInstructorList);
            LessonVehicleList.Items.Clear();
            foreach (var vehicle in _fleet.Vehicles().Where(item => item.CategoryIds.Contains(categoryId) && (item.Id == vehicleId || (item.Status != "under_maintenance" && item.Status != "unavailable"))))
            {
                AddChoice(LessonVehicleList, vehicle.RegistrationNumber + "  " + vehicle.Brand + " " + vehicle.Model, vehicle.Id, vehicle.Id == vehicleId);
            }

            SelectFirst(LessonVehicleList);
        }

        private void ShowLessonProgress()
        {
            var option = SelectedEnrolment();
            if (option == null)
            {
                LessonProgress.Text = _catalog.Get("lesson.enrolmentEmpty");
                return;
            }

            var progress = _lessons.Progress(option.Id);
            LessonProgress.Text = _catalog.Get("lesson.type.theory") + " " + Amount(progress.TheoryMinutes) + " / " + Amount(progress.TheoryRequired)
                + "    ·    " + _catalog.Get("lesson.type.practical") + " " + Amount(progress.PracticalMinutes) + " / " + Amount(progress.PracticalRequired);
        }

        private string Amount(int minutes)
        {
            return minutes % 60 == 0
                ? (minutes / 60).ToString(CultureInfo.InvariantCulture) + " " + _catalog.Get("lesson.hours")
                : minutes.ToString(CultureInfo.InvariantCulture) + " " + _catalog.Get("lesson.minutes");
        }

        private void LessonSaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (!ReadLessonDate())
            {
                return;
            }

            var draft = new LessonDraft
            {
                EnrolmentId = SelectedTag(LessonEnrolmentList),
                InstructorId = SelectedTag(LessonInstructorList),
                VehicleId = SelectedTag(LessonTypeList) == LessonTypes.Practical ? SelectedTag(LessonVehicleList) : "",
                LessonType = SelectedTag(LessonTypeList),
                Status = SelectedTag(LessonStatusList),
                LessonDate = LessonDateBox.Text.Trim(),
                StartsAt = LessonStartBox.Text.Trim(),
                EndsAt = LessonEndBox.Text.Trim(),
                Comments = LessonCommentsBox.Text.Trim()
            };
            var result = _lessons.Save(_openLessonId, draft, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            LessonWarning.Text = string.Join("\n", result.Warnings.Select(key => _catalog.Get(key)));
            if (result.Errors.Count > 0)
            {
                LessonError.Text = string.Join("\n", result.Errors.Select(key => _catalog.Get(key)));
                return;
            }

            _openLessonId = result.Id;
            LessonError.Text = "";
            ShowLessonProgress();
            RefreshLessons();
            ShowToast("shell.saved");
        }

        private void FillLessonChoices()
        {
            var enrolmentId = SelectedTag(LessonEnrolmentList);
            var type = SelectedTag(LessonTypeList);
            var status = SelectedTag(LessonStatusList);
            LessonEnrolmentList.Items.Clear();
            foreach (var option in _lessons.OpenEnrolments())
            {
                var arabic = _catalog.Language == "ar" && !string.IsNullOrWhiteSpace(option.ArabicFamilyName)
                    ? option.ArabicGivenName + " " + option.ArabicFamilyName
                    : option.FamilyName + " " + option.GivenName;
                var category = _catalog.Language == "ar" ? option.CategoryNameAr : option.CategoryNameFr;
                AddChoice(LessonEnrolmentList, option.PublicCode + "   " + arabic + "   " + category, option.Id, option.Id == enrolmentId);
            }

            FillFixed(LessonTypeList, new[] { LessonTypes.Theory, LessonTypes.Practical }, "lesson.type.", string.IsNullOrEmpty(type) ? LessonTypes.Practical : type);
            FillFixed(LessonStatusList, new[] { LessonStatuses.Scheduled, LessonStatuses.Completed, LessonStatuses.Cancelled, LessonStatuses.CandidateAbsent, LessonStatuses.InstructorAbsent }, "lesson.status.", string.IsNullOrEmpty(status) ? LessonStatuses.Scheduled : status);
        }

        private EnrolmentOption? SelectedEnrolment()
        {
            var id = SelectedTag(LessonEnrolmentList);
            foreach (var option in _lessons.OpenEnrolments())
            {
                if (option.Id == id)
                {
                    return option;
                }
            }

            return null;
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

        private static string ClockFromMinutes(int minutes)
        {
            var bounded = Math.Min(Math.Max(minutes, 0), (24 * 60) - 1);
            return (bounded / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (bounded % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
