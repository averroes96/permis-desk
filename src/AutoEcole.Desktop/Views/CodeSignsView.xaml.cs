using System.Windows.Controls;
using System.Windows.Input;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>The sign catalogue. ← → move through the signs shown, unless the search box has the keyboard.</summary>
    public partial class CodeSignsView : UserControl
    {
        public CodeSignsView()
        {
            InitializeComponent();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (DataContext is CodeSignsViewModel model && !(e.OriginalSource is TextBox))
            {
                switch (e.Key)
                {
                    case Key.Left:
                    case Key.Up:
                        model.Step(-1);
                        e.Handled = true;
                        return;
                    case Key.Right:
                    case Key.Down:
                        model.Step(1);
                        e.Handled = true;
                        return;
                }
            }

            base.OnPreviewKeyDown(e);
        }
    }
}
