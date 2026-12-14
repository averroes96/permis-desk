using System.Windows;
using System.Windows.Controls;

namespace AutoEcole.Desktop
{
    public partial class ShellWindow
    {
        /// <summary>The sidebar's Examens entry and the home exams figure: the exam sessions screen.</summary>
        private void OpenExamsButton_Click(object sender, RoutedEventArgs e)
        {
            ShowExamSessions();
        }

        /// <summary>Marks the row button whose Tag is <paramref name="selectedId"/> as selected in a code-built list.</summary>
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
    }
}
