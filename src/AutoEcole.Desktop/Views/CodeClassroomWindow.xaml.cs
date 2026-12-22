using System.Windows;
using System.Windows.Input;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>
    /// A classroom session, full screen on the room's screen or projector. Presenter remotes send Page Down / Page Up (some
    /// arrows or B for a black screen); all move the session: forward shows the answer, then the next question.
    /// </summary>
    public partial class CodeClassroomWindow : Window
    {
        private readonly CodeClassroomViewModel _model;

        public CodeClassroomWindow(CodeClassroomViewModel model)
        {
            _model = model;
            DataContext = model;
            InitializeComponent();
            model.CloseRequested += (sender, args) => Close();
            Loaded += (sender, args) => Focus();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Right:
                case Key.Down:
                case Key.PageDown:
                case Key.Enter:
                    _model.Forward();
                    break;
                case Key.Left:
                case Key.Up:
                case Key.PageUp:
                case Key.Back:
                    _model.Back();
                    break;
                case Key.Space:
                    _model.IsRevealed = !_model.IsRevealed;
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
    }
}
