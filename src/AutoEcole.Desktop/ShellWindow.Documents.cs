using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoEcole.Application;
using AutoEcole.Data.Sqlite;
using AutoEcole.Documents;

namespace AutoEcole.Desktop
{
    public partial class ShellWindow
    {
        private bool _loadingDocument;

        private void OpenDocumentsButton_Click(object sender, RoutedEventArgs e)
        {
            ShowDocuments();
        }

        private void ShowDocuments()
        {
            HideWorkPanels();
            DocumentPanel.Visibility = Visibility.Visible;
            SetDesk(true, "documents");
            DocumentError.Text = "";
            _timer.Start();
            Apply();
            _loadingDocument = true;
            FillDocumentTypes(DocumentKinds.Receipt);
            FillDocumentEnrolments();
            DocumentDateBox.Text = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            _loadingDocument = false;
            ApplyDocumentType();
        }

        private void DocumentBackButton_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void DocumentTypeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingDocument)
            {
                return;
            }

            ApplyDocumentType();
        }

        private void DocumentEnrolmentList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingDocument)
            {
                return;
            }

            FillDocumentPayments();
        }

        private void ApplyDocumentType()
        {
            var kind = SelectedTag(DocumentTypeList);
            var needsEnrolment = kind == DocumentKinds.Receipt || kind == DocumentKinds.Statement || kind == DocumentKinds.Registration || kind == DocumentKinds.Information || kind == DocumentKinds.Progress;
            var needsDate = kind == DocumentKinds.Attendance || kind == DocumentKinds.InstructorSchedule || kind == DocumentKinds.VehicleSchedule;
            var needsPayment = kind == DocumentKinds.Receipt;
            DocumentEnrolmentLabel.Visibility = needsEnrolment ? Visibility.Visible : Visibility.Collapsed;
            DocumentPeople.Visibility = needsEnrolment ? Visibility.Visible : Visibility.Collapsed;
            DocumentDateLabel.Visibility = needsDate ? Visibility.Visible : Visibility.Collapsed;
            DocumentDateBox.Visibility = needsDate ? Visibility.Visible : Visibility.Collapsed;
            DocumentPaymentLabel.Visibility = needsPayment ? Visibility.Visible : Visibility.Collapsed;
            DocumentPayments.Visibility = needsPayment ? Visibility.Visible : Visibility.Collapsed;
            MarkButtons(DocumentTypeButtons, kind);
            if (needsEnrolment)
            {
                MarkButtons(DocumentPeople, SelectedTag(DocumentEnrolmentList));
            }

            if (needsPayment)
            {
                FillDocumentPayments();
            }
        }

        private void DocumentPreviewButton_Click(object sender, RoutedEventArgs e)
        {
            var document = BuildSelectedDocument(false);
            if (document != null)
            {
                new PrintPreviewWindow(document, _catalog.Get) { Owner = this }.Show();
            }
        }

        private void DocumentPdfButton_Click(object sender, RoutedEventArgs e)
        {
            var document = BuildSelectedDocument(true);
            if (document == null)
            {
                return;
            }

            WritePdf(document);
            new PrintPreviewWindow(document, _catalog.Get) { Owner = this }.Show();
        }

        private PrintableDocument? BuildSelectedDocument(bool allocateReceipt)
        {
            try
            {
                var kind = SelectedTag(DocumentTypeList);
                var enrolmentId = SelectedTag(DocumentEnrolmentList);
                var language = _catalog.Language;
                if (kind == DocumentKinds.Receipt)
                {
                    var paymentId = SelectedTag(DocumentPaymentList);
                    if (paymentId.Length == 0 || _session == null)
                    {
                        DocumentError.Text = _catalog.Get("doc.notReceipt");
                        return null;
                    }

                    if (!allocateReceipt)
                    {
                        var facts = new SqliteOfficeStore(_paths.DatabaseFile).Receipt(paymentId);
                        if (facts.Kind != LedgerKinds.Payment && facts.Kind != LedgerKinds.Refund)
                        {
                            DocumentError.Text = _catalog.Get("doc.notReceipt");
                            return null;
                        }

                        var preview = _office.IssueReceipt(paymentId, language, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
                        DocumentError.Text = "";
                        return preview;
                    }

                    var issued = _office.IssueReceipt(paymentId, language, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
                    DocumentError.Text = "";
                    return issued;
                }

                PrintableDocument document;
                if (kind == DocumentKinds.Statement)
                {
                    document = _office.Statement(enrolmentId, language);
                }
                else if (kind == DocumentKinds.Registration)
                {
                    document = _office.Registration(enrolmentId, language);
                }
                else if (kind == DocumentKinds.Information)
                {
                    document = _office.Information(enrolmentId, language);
                }
                else if (kind == DocumentKinds.Progress)
                {
                    document = _office.Progress(enrolmentId, language);
                }
                else if (kind == DocumentKinds.ExamPreparation)
                {
                    document = _office.ExamPreparation(DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), language);
                }
                else
                {
                    if (!DateTime.TryParseExact(DocumentDateBox.Text.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    {
                        DocumentError.Text = _catalog.Get("lesson.date");
                        return null;
                    }

                    var day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    document = kind == DocumentKinds.Attendance ? _office.Attendance(day, language)
                        : kind == DocumentKinds.InstructorSchedule ? _office.InstructorSchedule(day, language)
                        : _office.VehicleSchedule(day, language);
                }

                DocumentError.Text = "";
                return document;
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("doc.", StringComparison.Ordinal))
            {
                DocumentError.Text = _catalog.Get(exception.Message);
                return null;
            }
        }

        private void WritePdf(PrintableDocument document)
        {
            var logo = document.School.LogoPath ?? "";
            if (logo.Length > 0 && !Path.IsPathRooted(logo))
            {
                logo = Path.Combine(_paths.Root, logo.Replace('/', Path.DirectorySeparatorChar));
            }

            document.School.LogoPath = File.Exists(logo) ? logo : "";
            var relative = string.IsNullOrEmpty(document.RelativePath)
                ? Path.Combine("Documents", "Generated", document.Kind + "-" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".pdf")
                : document.RelativePath;
            var full = Path.IsPathRooted(relative) ? relative : Path.Combine(_paths.Root, relative.Replace('/', Path.DirectorySeparatorChar));
            QuestPdfDocuments.Write(document, _catalog.Get, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts", "NotoNaskhArabic-Regular.ttf"), full);
        }

        private void RefreshDashboard()
        {
            var counts = _office.Dashboard(DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            DeskLessonsValue.Text = counts.TodaysLessons.ToString(CultureInfo.InvariantCulture);
            DeskDocumentsValue.Text = counts.IncompleteDocuments.ToString(CultureInfo.InvariantCulture);
            DeskExamsValue.Text = counts.UpcomingExams.ToString(CultureInfo.InvariantCulture);
            DeskOutstandingValue.Text = LedgerRules.FormatDinars(counts.OutstandingMinor) + " " + _catalog.Get("ledger.currency");
            DashboardTiles.Children.Clear();
            AddTile("dash.total", counts.TotalCandidates.ToString(CultureInfo.InvariantCulture));
            AddTile("dash.active", counts.ActiveCandidates.ToString(CultureInfo.InvariantCulture));
            AddTile("dash.training", counts.TrainingComplete.ToString(CultureInfo.InvariantCulture));
            AddTile("dash.payments", LedgerRules.FormatDinars(counts.MonthPaymentsMinor) + " " + _catalog.Get("ledger.currency"));
            AddTile("dash.reminders", counts.Reminders.ToString(CultureInfo.InvariantCulture));
        }

        private void AddTile(string key, string value)
        {
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = _catalog.Get(key), Style = (Style)FindResource("KpiCaption") });
            body.Children.Add(new TextBlock { Text = value, Style = (Style)FindResource("KpiValue"), FontSize = 22 });
            DashboardTiles.Children.Add(new Border
            {
                Style = (Style)FindResource("InsetCard"),
                Width = 190,
                Margin = new Thickness(0, 0, 14, 14),
                Child = body
            });
        }

        private void FillDocumentTypes(string selected)
        {
            var kinds = new[]
            {
                DocumentKinds.Receipt, DocumentKinds.Statement, DocumentKinds.Registration, DocumentKinds.Information,
                DocumentKinds.Progress, DocumentKinds.Attendance, DocumentKinds.InstructorSchedule, DocumentKinds.VehicleSchedule,
                DocumentKinds.ExamPreparation
            };
            FillFixed(DocumentTypeList, kinds, "doc.", selected);
            DocumentTypeButtons.Children.Clear();
            foreach (var kind in kinds)
            {
                var button = new Button
                {
                    Style = RowStyle,
                    Content = new TextBlock { Text = _catalog.Get("doc." + kind), TextWrapping = TextWrapping.Wrap },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = kind
                };
                button.Click += OpenDocumentKind_Click;
                DocumentTypeButtons.Children.Add(button);
            }

            MarkButtons(DocumentTypeButtons, SelectedTag(DocumentTypeList));
        }

        private void OpenDocumentKind_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string kind)
            {
                SelectTag(DocumentTypeList, kind);
                ApplyDocumentType();
            }
        }

        private void FillDocumentEnrolments()
        {
            var selected = SelectedTag(DocumentEnrolmentList);
            DocumentEnrolmentList.Items.Clear();
            DocumentPeople.Children.Clear();
            foreach (var option in _ledger.OpenEnrolments())
            {
                var name = _catalog.Language == "ar" && !string.IsNullOrWhiteSpace(option.ArabicFamilyName)
                    ? option.ArabicGivenName + " " + option.ArabicFamilyName
                    : option.FamilyName + " " + option.GivenName;
                var category = _catalog.Language == "ar" ? option.CategoryNameAr : option.CategoryNameFr;
                AddChoice(DocumentEnrolmentList, option.PublicCode + "   " + name, option.Id, option.Id == selected);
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
                button.Click += OpenDocumentPerson_Click;
                DocumentPeople.Children.Add(button);
            }

            if (DocumentPeople.Children.Count == 0)
            {
                DocumentPeople.Children.Add(new TextBlock { Text = _catalog.Get("lesson.enrolmentEmpty"), Foreground = FindResource("Brush.Muted") as Brush, TextWrapping = TextWrapping.Wrap });
            }

            SelectFirst(DocumentEnrolmentList);
            MarkButtons(DocumentPeople, SelectedTag(DocumentEnrolmentList));
        }

        private void OpenDocumentPerson_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string id)
            {
                SelectTag(DocumentEnrolmentList, id);
                MarkButtons(DocumentPeople, id);
            }
        }

        private void FillDocumentPayments()
        {
            var selected = SelectedTag(DocumentPaymentList);
            DocumentPaymentList.Items.Clear();
            DocumentPayments.Children.Clear();
            var enrolmentId = SelectedTag(DocumentEnrolmentList);
            if (enrolmentId.Length == 0)
            {
                return;
            }

            foreach (var row in new SqliteOfficeStore(_paths.DatabaseFile).ReceiptChoices(enrolmentId))
            {
                var label = row.PublicCode + "   " + LedgerRules.FormatDinars(row.AmountMinor);
                AddChoice(DocumentPaymentList, label, row.Id, row.Id == selected);
                var button = new Button
                {
                    Style = RowStyle,
                    Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = row.Id
                };
                button.Click += OpenDocumentPayment_Click;
                DocumentPayments.Children.Add(button);
            }

            SelectFirst(DocumentPaymentList);
            MarkButtons(DocumentPayments, SelectedTag(DocumentPaymentList));
        }

        private void OpenDocumentPayment_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string id)
            {
                SelectTag(DocumentPaymentList, id);
                MarkButtons(DocumentPayments, id);
            }
        }
    }
}
