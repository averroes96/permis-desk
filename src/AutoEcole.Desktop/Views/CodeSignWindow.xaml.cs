using System.Windows;
using System.Windows.Input;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>
    /// One sign full screen, for the classroom's projector. Keys and presenter remotes: → / Page Down next, ← / Page Up
    /// previous, Esc closes. It moves the catalogue's own selection, so closing leaves the screen on the last sign shown.
    /// </summary>
    public partial class CodeSignWindow : Window
    {
        private readonly CodeSignsViewModel _model;

        public CodeSignWindow(CodeSignsViewModel model)
        {
            _model = model;
            DataContext = model;
            InitializeComponent();
            Loaded += (sender, args) => Focus();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Right:
                case Key.Down:
                case Key.PageDown:
                case Key.Space:
                case Key.Enter:
                    _model.Step(1);
                    break;
                case Key.Left:
                case Key.Up:
                case Key.PageUp:
                case Key.Back:
                    _model.Step(-1);
                    break;
                case Key.Escape:
                    Close();
                    break;
                default:
                    base.OnPreviewKeyDown(e);
                    return;
            }

            e.Handled = true;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
