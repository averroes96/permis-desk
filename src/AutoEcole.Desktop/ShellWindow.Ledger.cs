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
        private bool _loadingLedger;

        private void OpenLedgerButton_Click(object sender, RoutedEventArgs e)
        {
            ShowLedger();
        }

        private void ShowLedger()
        {
            HideWorkPanels();
            LedgerPanel.Visibility = Visibility.Visible;
            SetDesk(true, "ledger");
            LedgerError.Text = "";
            _timer.Start();
            Apply();
            _loadingLedger = true;
            FillLedgerEnrolments();
            FillLedgerChoices();
            LedgerDateBox.Text = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            LedgerAmountBox.Text = "";
            LedgerReferenceBox.Text = "";
            LedgerNotesBox.Text = "";
            _loadingLedger = false;
            ApplyLedgerKind();
            RefreshLedger();
        }

        private void LedgerBackButton_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private void LedgerEnrolmentList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingLedger)
            {
                return;
            }

            RefreshLedger();
        }

        private void LedgerKindList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingLedger)
            {
                return;
            }

            ApplyLedgerKind();
        }

        private void ApplyLedgerKind()
        {
            var kind = SelectedTag(LedgerKindList);
            var charge = kind == LedgerKinds.Charge;
            var method = kind == LedgerKinds.Payment || kind == LedgerKinds.Refund;
            LedgerChargeLabel.Visibility = charge ? Visibility.Visible : Visibility.Collapsed;
            LedgerChargeList.Visibility = charge ? Visibility.Visible : Visibility.Collapsed;
            LedgerMethodLabel.Visibility = method ? Visibility.Visible : Visibility.Collapsed;
            LedgerMethodList.Visibility = method ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RefreshLedger()
        {
            var enrolmentId = SelectedTag(LedgerEnrolmentList);
            if (enrolmentId.Length == 0)
            {
                LedgerBalance.Text = _catalog.Get("lesson.enrolmentEmpty");
                LedgerRows.Children.Clear();
                return;
            }

            var statement = _ledger.Statement(enrolmentId);
            LedgerBalance.Text = _catalog.Get("ledger.balance") + "  " + LedgerRules.FormatDinars(statement.BalanceMinor) + " " + _catalog.Get("ledger.currency");
            HighlightLedgerPerson(enrolmentId);
            LedgerRows.Children.Clear();
            var rows = _ledger.Entries(enrolmentId);
            if (rows.Count == 0)
            {
                LedgerRows.Children.Add(new TextBlock { Text = _catalog.Get("ledger.empty"), Foreground = FindResource("Brush.Muted") as System.Windows.Media.Brush });
                return;
            }

            foreach (var row in rows)
            {
                var line = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                if (row.Kind == LedgerKinds.Payment || row.Kind == LedgerKinds.Refund)
                {
                    var receipt = new Button
                    {
                        Content = _catalog.Get("doc.receipt"),
                        Tag = row.Id,
                        Margin = new Thickness(8, 0, 0, 0)
                    };
                    DockPanel.SetDock(receipt, Dock.Right);
                    receipt.Click += ReceiptLedger_Click;
                    line.Children.Add(receipt);
                }

                if (!row.Reversed)
                {
                    var reverse = new Button
                    {
                        Content = _catalog.Get("ledger.reverse"),
                        Tag = row.Id,
                        Margin = new Thickness(8, 0, 0, 0)
                    };
                    DockPanel.SetDock(reverse, Dock.Right);
                    reverse.Click += ReverseLedger_Click;
                    line.Children.Add(reverse);
                }

                var detail = row.Kind == LedgerKinds.Charge ? _catalog.Get("ledger.charge." + row.ChargeCode) : _catalog.Get("ledger.kind." + row.Kind);
                var method = _catalog.Language == "ar" ? row.MethodLabelAr : row.MethodLabelFr;
                line.Children.Add(new TextBlock
                {
                    Text = row.PublicCode + "   " + FleetRules.ToDisplayDate(row.OccurredOn) + "   " + detail
                        + "   " + LedgerRules.FormatDinars(row.AmountMinor) + " " + _catalog.Get("ledger.currency")
                        + (string.IsNullOrEmpty(method) ? "" : "   " + method)
                        + (row.Reversed ? "   ·   " + _catalog.Get("ledger.reversed") : ""),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                });
                LedgerRows.Children.Add(line);
            }
        }

        private void ReceiptLedger_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null || !(sender is Button button) || !(button.Tag is string id))
            {
                return;
            }

            try
            {
                var document = _office.IssueReceipt(id, _catalog.Language, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
                WritePdf(document);
                new PrintPreviewWindow(document, _catalog.Get) { Owner = this }.Show();
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("doc.", StringComparison.Ordinal))
            {
                LedgerError.Text = _catalog.Get(exception.Message);
            }
        }

        private void ReverseLedger_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null || !(sender is Button button) || !(button.Tag is string id))
            {
                return;
            }

            var saved = _ledger.Reverse(id, DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), "", _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            if (saved.Errors.Count > 0)
            {
                LedgerError.Text = string.Join("\n", saved.Errors.Select(key => _catalog.Get(key)));
                return;
            }

            LedgerError.Text = "";
            RefreshLedger();
        }

        private void LedgerSaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null)
            {
                return;
            }

            var amount = LedgerRules.ParseDinars(LedgerAmountBox.Text);
            if (amount == null)
            {
                LedgerError.Text = _catalog.Get("ledger.amountInvalid");
                return;
            }

            var kind = SelectedTag(LedgerKindList);
            var saved = _ledger.Post(new LedgerDraft
            {
                EnrolmentId = SelectedTag(LedgerEnrolmentList),
                Kind = kind,
                ChargeCode = kind == LedgerKinds.Charge ? SelectedTag(LedgerChargeList) : "",
                AmountMinor = amount.Value,
                OccurredOn = LedgerDateBox.Text.Trim(),
                PaymentMethodId = kind == LedgerKinds.Payment || kind == LedgerKinds.Refund ? SelectedTag(LedgerMethodList) : "",
                ExternalReference = LedgerReferenceBox.Text.Trim(),
                Notes = LedgerNotesBox.Text.Trim()
            }, _session.UserId, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            if (saved.Errors.Count > 0)
            {
                LedgerError.Text = string.Join("\n", saved.Errors.Select(key => _catalog.Get(key)));
                return;
            }

            LedgerAmountBox.Text = "";
            LedgerReferenceBox.Text = "";
            LedgerNotesBox.Text = "";
            LedgerError.Text = "";
            RefreshLedger();
        }

        private void FillLedgerEnrolments()
        {
            var selected = SelectedTag(LedgerEnrolmentList);
            LedgerEnrolmentList.Items.Clear();
            LedgerPeople.Children.Clear();
            foreach (var option in _ledger.OpenEnrolments())
            {
                var name = _catalog.Language == "ar" && !string.IsNullOrWhiteSpace(option.ArabicFamilyName)
                    ? option.ArabicGivenName + " " + option.ArabicFamilyName
                    : option.FamilyName + " " + option.GivenName;
                var category = _catalog.Language == "ar" ? option.CategoryNameAr : option.CategoryNameFr;
                var balance = _ledger.Statement(option.Id).BalanceMinor;
                AddChoice(LedgerEnrolmentList, option.PublicCode + "   " + name + "   " + category, option.Id, option.Id == selected);
                var button = new Button
                {
                    Content = new TextBlock
                    {
                        Text = name + "\n" + option.PublicCode + "   " + category
                            + "\n" + LedgerRules.FormatDinars(balance) + " " + _catalog.Get("ledger.currency"),
                        TextWrapping = TextWrapping.Wrap
                    },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = option.Id
                };
                button.Click += OpenLedgerPerson_Click;
                LedgerPeople.Children.Add(button);
            }

            if (LedgerPeople.Children.Count == 0)
            {
                LedgerPeople.Children.Add(new TextBlock { Text = _catalog.Get("lesson.enrolmentEmpty"), Foreground = FindResource("Brush.Muted") as Brush, TextWrapping = TextWrapping.Wrap });
            }

            SelectFirst(LedgerEnrolmentList);
            HighlightLedgerPerson(SelectedTag(LedgerEnrolmentList));
        }

        private void OpenLedgerPerson_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string id)
            {
                SelectTag(LedgerEnrolmentList, id);
            }
        }

        private void HighlightLedgerPerson(string enrolmentId)
        {
            var ink = FindResource("Brush.Ink") as Brush;
            var selectedFill = FindResource("Brush.Primary") as Brush;
            foreach (var child in LedgerPeople.Children)
            {
                if (child is Button button)
                {
                    var selected = button.Tag is string id && id == enrolmentId;
                    button.Background = selected ? selectedFill : Brushes.Transparent;
                    button.Foreground = selected ? Brushes.White : ink;
                }
            }
        }

        private void FillLedgerChoices()
        {
            FillFixed(LedgerKindList, new[] { LedgerKinds.Charge, LedgerKinds.Discount, LedgerKinds.Payment, LedgerKinds.Refund }, "ledger.kind.", LedgerKinds.Charge);
            FillFixed(LedgerChargeList, new[] { "registration_fee", "training_package", "extra_lesson", "other" }, "ledger.charge.", "registration_fee");
            var methodId = SelectedTag(LedgerMethodList);
            LedgerMethodList.Items.Clear();
            foreach (var method in _ledger.Methods())
            {
                AddChoice(LedgerMethodList, _catalog.Language == "ar" ? method.LabelAr : method.LabelFr, method.Id, method.Id == methodId);
            }

            SelectFirst(LedgerMethodList);
        }
    }
}
