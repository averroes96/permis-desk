using System;
using System.Windows;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    /// <summary>The Caisse. The screen is <see cref="ViewModels.CaisseViewModel"/>; the shell opens it and prints for it.</summary>
    public partial class ShellWindow
    {
        private void OpenLedgerButton_Click(object sender, RoutedEventArgs e)
        {
            ShowLedger();
        }

        private void ShowLedger()
        {
            if (Refused(Screens.Ledger))
            {
                return;
            }

            HideWorkPanels();
            LedgerPanel.Visibility = Visibility.Visible;
            SetDesk(true, "ledger");
            _timer.Start();
            Apply();
            _caisse.Show();
        }

        /// <summary>The journal of the period shown, as a PDF opened for printing.</summary>
        private void PrintCashJournal(ViewModels.JournalRequest request)
        {
            try
            {
                var document = _office.CashJournal(_ledger.Journal(request.From, request.To), request.From, request.To, _catalog.Language);
                OpenSchoolDocument(document);
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("doc.", StringComparison.Ordinal))
            {
                ShowToastText(_catalog.Get(exception.Message));
            }
        }
    }
}
