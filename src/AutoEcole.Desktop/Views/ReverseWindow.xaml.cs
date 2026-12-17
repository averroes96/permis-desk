using System.ComponentModel;
using System.Windows;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>
    /// The confirmation of a cancellation from the candidate file. Bound to <see cref="CandidateFileViewModel"/>; it closes
    /// itself once the line is cancelled or kept, and closing the window keeps the line.
    /// </summary>
    public partial class ReverseWindow : Window
    {
        private readonly CandidateFileViewModel _model;

        public ReverseWindow(CandidateFileViewModel model)
        {
            _model = model;
            DataContext = model;
            InitializeComponent();
            model.PropertyChanged += Model_PropertyChanged;
            Loaded += (sender, args) => ReasonBox.Focus();
            Closed += (sender, args) =>
            {
                model.PropertyChanged -= Model_PropertyChanged;
                model.IsReverseOpen = false;
            };
        }

        private void Model_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(CandidateFileViewModel.IsReverseOpen) && !_model.IsReverseOpen && IsVisible)
            {
                Close();
            }
        }
    }
}
