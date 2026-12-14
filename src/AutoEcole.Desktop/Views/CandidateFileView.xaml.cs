using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace AutoEcole.Desktop.Views
{
    /// <summary>Candidate file header and tabs. All behaviour lives in <see cref="ViewModels.CandidateFileViewModel"/>.</summary>
    public partial class CandidateFileView : UserControl
    {
        public CandidateFileView()
        {
            InitializeComponent();
        }

        /// <summary>"Imprimer ▾" opens its menu under the button on a left click.</summary>
        private void PrintButton_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            if (button.ContextMenu == null)
            {
                return;
            }

            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.Placement = PlacementMode.Bottom;
            button.ContextMenu.IsOpen = true;
        }
    }
}
