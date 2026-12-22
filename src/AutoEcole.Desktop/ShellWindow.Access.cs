using System;
using System.Linq;
using System.Windows;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// The signed-in role: which sidebar entries it sees, the screens it may open, and the password it chooses at its first
    /// sign-in. Buttons inside screens are gated in XAML with <see cref="Gate"/>.
    /// </summary>
    public partial class ShellWindow
    {
        /// <summary>True, with a message, when the role may not open <paramref name="screen"/>.</summary>
        private bool Refused(string screen)
        {
            if (Screens.CanOpen(Gate.Allows, screen))
            {
                return false;
            }

            ShowToastText(_catalog.Get("access.denied"));
            return true;
        }

        /// <summary>The sidebar shows only the screens of the role.</summary>
        private void ApplyRole()
        {
            NavCandidates.Visibility = Shown(Screens.Candidates);
            NavExams.Visibility = Shown(Screens.Exams);
            NavCode.Visibility = Shown(Screens.Code);
            NavLessons.Visibility = Shown(Screens.Planning);
            NavLedger.Visibility = Shown(Screens.Ledger);
            NavDocuments.Visibility = Shown(Screens.Documents);
            UpdateSettingsBadge();
        }

        private static Visibility Shown(string screen)
        {
            return Screens.CanOpen(Gate.Allows, screen) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowChoosePassword()
        {
            LoginForm.Visibility = Visibility.Collapsed;
            ChoosePasswordForm.Visibility = Visibility.Visible;
            ChoosePasswordBox.Password = "";
            ChooseConfirmBox.Password = "";
            SetChooseError("");
            FillChooseIdentity();
            UpdateChooseRules();
            ChoosePasswordBox.Focus();
        }

        private void ChoosePasswordButton_Click(object sender, RoutedEventArgs e)
        {
            if (_session == null)
            {
                ShowLogin();
                return;
            }

            var errors = _signIn.ChooseOwnPassword(_session, LoginPassword, ChoosePasswordBox.Password, ChooseConfirmBox.Password,
                DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"));
            if (errors.Count > 0)
            {
                SetChooseError(string.Join(" ", errors.Distinct().Select(key => _catalog.Get(key))));
                return;
            }

            SetPasswordShown(false);
            LoginPasswordBox.Password = "";
            ChoosePasswordBox.Password = "";
            ChooseConfirmBox.Password = "";
            LoginForm.Visibility = Visibility.Visible;
            ChoosePasswordForm.Visibility = Visibility.Collapsed;
            EnterApplication();
        }
    }
}
