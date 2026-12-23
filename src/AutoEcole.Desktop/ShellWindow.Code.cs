using System.Windows;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    /// <summary>Code de la route: the hub in the desk, the classroom full screen, a candidate's practice in its own window.</summary>
    public partial class ShellWindow
    {
        private void NavCode_Click(object sender, RoutedEventArgs e)
        {
            ShowCode();
        }

        private void ShowCode()
        {
            if (Refused(Screens.Code))
            {
                return;
            }

            HideWorkPanels();
            SetDesk(true, "code");
            _timer.Start();
            _code.ShowHub();
            Apply();
            _code.Refresh();
        }

        /// <summary>
        /// Full screen on the monitor the shell is on: with a projector as an extended screen, move the shell there first;
        /// a duplicated screen shows it as it is.
        /// </summary>
        private void OpenClassroom(ViewModels.CodeClassroomViewModel classroom)
        {
            ShowOwned(new Views.CodeClassroomWindow(classroom));
        }

        /// <summary>The chosen sign full screen; the arrows move through the catalogue behind it.</summary>
        private void OpenSign(ViewModels.CodeSignsViewModel signs)
        {
            signs.IsProjecting = true;
            try
            {
                ShowOwned(new Views.CodeSignWindow(signs));
            }
            finally
            {
                signs.IsProjecting = false;
            }
        }

        private void OpenPractice(ViewModels.CodePracticeViewModel practice)
        {
            practice.Recorded += (sender, args) => _code.Refresh();
            ShowOwned(new Views.CodePracticeWindow(practice, _catalog.Get("code.quit.confirm")));
            _code.Refresh();
        }

        /// <summary>Shows a Code window over the shell. Its keys and clicks count as activity, so the idle lock waits.</summary>
        private void ShowOwned(Window window)
        {
            window.Owner = this;
            window.FlowDirection = FlowDirection;
            window.FontFamily = FontFamily;
            window.PreviewKeyDown += (sender, args) => _idle.RecordActivity();
            window.PreviewMouseDown += (sender, args) => _idle.RecordActivity();
            window.ShowDialog();
        }
    }
}
