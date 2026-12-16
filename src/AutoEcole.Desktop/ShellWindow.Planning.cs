using System.Windows;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    /// <summary>Planning. The screen is <see cref="ViewModels.PlanningViewModel"/>; the shell only opens it.</summary>
    public partial class ShellWindow
    {
        private void OpenLessonsButton_Click(object sender, RoutedEventArgs e)
        {
            ShowLessons();
        }

        private void ShowLessons()
        {
            if (Refused(Screens.Planning))
            {
                return;
            }

            HideWorkPanels();
            SetDesk(true, "lessons");
            _timer.Start();
            Apply();
            _planning.Show();
        }
    }
}
