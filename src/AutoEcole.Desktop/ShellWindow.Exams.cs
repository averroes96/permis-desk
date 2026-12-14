using System;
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
        private string _openExamId = "";
        private bool _loadingExam;

        private void OpenExamsButton_Click(object sender, RoutedEventArgs e)
        {
            // The sidebar and the home KPI open exam sessions; the sessions screen links to single exams.
            ShowExamSessions();
        }

        private void ShowExams()
        {
            HideWorkPanels();
            ExamPanel.Visibility = Visibility.Visible;
            SetDesk(true, "exams");
            ExamError.Text = "";
            _timer.Start();
            Apply();
            _loadingExam = true;
            FillExamEnrolments("");
            FillExamChoices(ExamTypes.Code, ExamResults.Pending);
            _loadingExam = false;
            BeginExam();
            RefreshExams();
        }

        private void ExamBackButton_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void ExamNewButton_Click(object sender, RoutedEventArgs e)
        {
            BeginExam();
        }

        private void BeginExam()
        {
            _openExamId = "";
            ExamForm.Visibility = Visibility.Visible;
            ExamAttemptText.Text = _catalog.Get("exam.attemptNew");
            ExamDateBox.Text = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            ExamCentreBox.Text = "";
            ExamCommentsBox.Text = "";
            _loadingExam = true;
            FillExamChoices(ExamTypes.Code, ExamResults.Pending);
            _loadingExam = false;
            ExamError.Text = "";
            ShowEligibility();
            HighlightOpenExam();
        }

        private void ExamEnrolmentList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingExam)
            {
                return;
            }

            _openExamId = "";
            RefreshExams();
            ShowEligibility();
        }

        private void RefreshExams()
        {
            ExamResultsList.Children.Clear();
            var enrolmentId = SelectedTag(ExamEnrolmentList);
            var rows = enrolmentId.Length == 0 ? Array.Empty<ExamRecord>() : _exams.Attempts(enrolmentId).ToArray();
            if (rows.Length == 0)
            {
                ExamResultsList.Children.Add(new TextBlock { Text = _catalog.Get("exam.empty"), Foreground = FindResource("Brush.Muted") as Brush, TextWrapping = TextWrapping.Wrap });
                HighlightExamPerson(enrolmentId);
                return;
            }

            foreach (var row in rows)
            {
                var button = new Button
                {
                    Style = RowStyle,
                    Content = ExamRowContent(row),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = row.Id
                };
                button.Click += OpenExam_Click;
                ExamResultsList.Children.Add(button);
            }

            HighlightOpenExam();
            HighlightExamPerson(enrolmentId);
        }

        private void HighlightOpenExam()
        {
            MarkButtons(ExamResultsList, _openExamId);
        }

        private void HighlightExamPerson(string enrolmentId)
        {
            MarkButtons(ExamPeople, enrolmentId);
        }

        private Grid ExamRowContent(ExamRecord row)
        {
            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var described = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            described.Children.Add(new TextBlock
            {
                Text = _catalog.Get("exam.type." + row.ExamType) + "  #" + row.AttemptNumber.ToString(CultureInfo.InvariantCulture),
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            described.Children.Add(new TextBlock
            {
                Text = FleetRules.ToDisplayDate(row.ExamOn) + "  \u00B7  " + row.CentreName,
                FontSize = 12,
                Foreground = Themed("Brush.Muted"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
            layout.Children.Add(described);
            var badge = Badge(_catalog.Get("exam.result." + row.Result), ExamResultKind(row.Result));
            Grid.SetColumn(badge, 1);
            layout.Children.Add(badge);
            return layout;
        }

        private void MarkButtons(Panel panel, string selectedId)
        {
            foreach (var child in panel.Children)
            {
                if (child is Button button)
                {
                    SetRowSelected(button, button.Tag is string id && id == selectedId);
                }
            }
        }

        private void OpenExam_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string id)
            {
                var record = _exams.Attempts(SelectedTag(ExamEnrolmentList)).Single(attempt => attempt.Id == id);
                _openExamId = record.Id;
                ExamForm.Visibility = Visibility.Visible;
                ExamAttemptText.Text = record.AttemptNumber.ToString(CultureInfo.InvariantCulture);
                ExamDateBox.Text = FleetRules.ToDisplayDate(record.ExamOn);
                ExamCentreBox.Text = record.CentreName;
                ExamCommentsBox.Text = record.Comments;
                _loadingExam = true;
                FillExamChoices(record.ExamType, record.Result);
                _loadingExam = false;
                ExamError.Text = "";
                HighlightOpenExam();
            }
        }

        private void ExamSaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null)
            {
                return;
            }

            var draft = new ExamDraft
            {
                EnrolmentId = SelectedTag(ExamEnrolmentList),
                ExamType = SelectedTag(ExamTypeList),
                Result = SelectedTag(ExamResultList),
                ExamDate = ExamDateBox.Text.Trim(),
                CentreName = ExamCentreBox.Text.Trim(),
                Comments = ExamCommentsBox.Text.Trim()
            };
            var saved = _exams.Save(_openExamId, draft, _session.UserId, DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            if (saved.Errors.Count > 0)
            {
                ExamError.Text = string.Join("\n", saved.Errors.Select(key => _catalog.Get(key)));
                return;
            }

            _openExamId = saved.Id;
            ExamError.Text = "";
            var attempt = _exams.Attempts(draft.EnrolmentId).Single(row => row.Id == saved.Id);
            ExamAttemptText.Text = attempt.AttemptNumber.ToString(CultureInfo.InvariantCulture);
            RefreshExams();
            ShowEligibility();
            ShowToast("shell.saved");
        }

        private void ShowEligibility()
        {
            var today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            ExamEligibility.Text = string.Join("\n", ExamTypes.All.Select(examType => Describe(examType, today)));
        }

        private string Describe(string examType, string today)
        {
            var enrolmentId = SelectedTag(ExamEnrolmentList);
            var title = _catalog.Get("exam.type." + examType);
            if (enrolmentId.Length == 0)
            {
                return title + " — " + _catalog.Get("lesson.enrolmentEmpty");
            }

            var decision = _exams.Evaluate(enrolmentId, examType, today);
            if (decision.Accepted)
            {
                return title + " — " + _catalog.Get("exam.eligible");
            }

            var reasons = decision.Reasons.Select(key => _catalog.Get(key)).ToList();
            if (decision.Documents.Count > 0)
            {
                reasons.Add(string.Join(", ", decision.Documents.Select(document => _catalog.Language == "ar" ? document.LabelAr : document.LabelFr)));
            }

            return title + " — " + _catalog.Get("exam.blocked") + " — " + string.Join(" ", reasons);
        }

        private void FillExamEnrolments(string selectedId)
        {
            ExamEnrolmentList.Items.Clear();
            ExamPeople.Children.Clear();
            foreach (var option in _exams.OpenEnrolments())
            {
                var name = _catalog.Language == "ar" && !string.IsNullOrWhiteSpace(option.ArabicFamilyName)
                    ? option.ArabicGivenName + " " + option.ArabicFamilyName
                    : option.FamilyName + " " + option.GivenName;
                var category = _catalog.Language == "ar" ? option.CategoryNameAr : option.CategoryNameFr;
                AddChoice(ExamEnrolmentList, option.PublicCode + "   " + name + "   " + category, option.Id, option.Id == selectedId);
                var button = new Button
                {
                    Style = RowStyle,
                    Content = new TextBlock
                    {
                        Text = name + "\n" + option.PublicCode + "   " + category,
                        TextWrapping = TextWrapping.Wrap
                    },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = option.Id
                };
                button.Click += OpenExamPerson_Click;
                ExamPeople.Children.Add(button);
            }

            if (ExamPeople.Children.Count == 0)
            {
                ExamPeople.Children.Add(new TextBlock { Text = _catalog.Get("lesson.enrolmentEmpty"), Foreground = FindResource("Brush.Muted") as Brush, TextWrapping = TextWrapping.Wrap });
            }

            SelectFirst(ExamEnrolmentList);
            HighlightExamPerson(SelectedTag(ExamEnrolmentList));
        }

        private void OpenExamPerson_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string id)
            {
                SelectTag(ExamEnrolmentList, id);
            }
        }

        private void FillExamChoices(string examType, string result)
        {
            FillFixed(ExamTypeList, new[] { ExamTypes.Code, ExamTypes.Manoeuvres, ExamTypes.Circulation }, "exam.type.", examType);
            FillFixed(ExamResultList, new[] { ExamResults.Pending, ExamResults.Passed, ExamResults.Failed, ExamResults.Absent, ExamResults.Cancelled }, "exam.result.", result);
        }
    }
}
