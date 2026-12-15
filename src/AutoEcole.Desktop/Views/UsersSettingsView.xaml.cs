using System;
using System.Windows;
using System.Windows.Controls;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>
    /// Paramètres › Utilisateurs. Behaviour lives in <see cref="UsersSettingsViewModel"/>; the code here only passes the
    /// password boxes to it (they cannot be bound) and empties them when it asks.
    /// </summary>
    public partial class UsersSettingsView : UserControl
    {
        private UsersSettingsViewModel? _model;

        public UsersSettingsView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_model != null)
            {
                _model.PasswordsCleared -= Clear;
            }

            _model = DataContext as UsersSettingsViewModel;
            if (_model != null)
            {
                _model.PasswordsCleared += Clear;
            }
        }

        private void Clear(object? sender, EventArgs e)
        {
            PasswordBox.Password = "";
            ConfirmBox.Password = "";
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_model != null)
            {
                _model.Password = PasswordBox.Password;
            }
        }

        private void ConfirmBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_model != null)
            {
                _model.ConfirmPassword = ConfirmBox.Password;
            }
        }
    }
}
