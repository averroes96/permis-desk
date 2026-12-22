using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>
    /// A candidate's practice series. Keys: A, B, C (or 1, 2, 3) choose an answer, Enter validates then goes on. Closing in
    /// the middle of a series asks first, since the answers are only saved at the end.
    /// </summary>
    public partial class CodePracticeWindow : Window
    {
        private readonly CodePracticeViewModel _model;
        private readonly string _confirmText;

        public CodePracticeWindow(CodePracticeViewModel model, string confirmText)
        {
            _model = model;
            _confirmText = confirmText;
            DataContext = model;
            InitializeComponent();
            model.CloseRequested += (sender, args) => Close();
            Loaded += (sender, args) =>
            {
                if (model.IsPicking)
                {
                    SearchBox.Focus();
                }
            };
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (_model.IsAsking && !_model.IsChecked)
            {
                var index = AnswerIndex(e.Key);
                if (index >= 0 && index < _model.Answers.Count)
                {
                    _model.ChooseCommand.Execute(_model.Answers[index]);
                    e.Handled = true;
                    return;
                }
            }

            if (_model.IsAsking && e.Key == Key.Enter)
            {
                if (_model.IsChecked)
                {
                    _model.NextCommand.Execute(null);
                }
                else if (_model.ValidateCommand.CanExecute(null))
                {
                    _model.ValidateCommand.Execute(null);
                }

                e.Handled = true;
                return;
            }

            base.OnPreviewKeyDown(e);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (_model.IsInProgress
                && MessageBox.Show(this, _confirmText, Title, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
            {
                e.Cancel = true;
            }

            base.OnClosing(e);
        }

        private static int AnswerIndex(Key key)
        {
            switch (key)
            {
                case Key.A:
                case Key.D1:
                case Key.NumPad1:
                    return 0;
                case Key.B:
                case Key.D2:
                case Key.NumPad2:
                    return 1;
                case Key.C:
                case Key.D3:
                case Key.NumPad3:
                    return 2;
                case Key.D:
                case Key.D4:
                case Key.NumPad4:
                    return 3;
                default:
                    return -1;
            }
        }
    }
}
