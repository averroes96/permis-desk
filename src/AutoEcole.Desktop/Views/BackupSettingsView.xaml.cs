using System.Windows;
using System.Windows.Controls;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>
    /// Paramètres › Sauvegarde. Behaviour lives in <see cref="BackupSettingsViewModel"/>; the code here only passes the
    /// archive password box to it (a password box cannot be bound).
    /// </summary>
    public partial class BackupSettingsView : UserControl
    {
        public BackupSettingsView()
        {
            InitializeComponent();
        }

        private void ArchivePassword_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is BackupSettingsViewModel model)
            {
                model.Password = ArchivePassword.Password;
            }
        }
    }
}
