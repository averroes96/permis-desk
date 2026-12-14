using System.ComponentModel;
using System.Windows;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>
    /// "Encaisser" dialog of the candidate file. Bound to <see cref="CandidateFileViewModel"/>; it closes itself when
    /// the view model closes the dialog (saved or cancelled), and closing the window cancels.
    /// </summary>
    public partial class PaymentWindow : Window
    {
        private readonly CandidateFileViewModel _model;

        public PaymentWindow(CandidateFileViewModel model)
        {
            _model = model;
            DataContext = model;
            InitializeComponent();
            model.PropertyChanged += Model_PropertyChanged;
            Loaded += (sender, args) => AmountBox.Focus();
            Closed += (sender, args) =>
            {
                model.PropertyChanged -= Model_PropertyChanged;
                model.IsPayOpen = false;
            };
        }

        private void Model_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(CandidateFileViewModel.IsPayOpen) && !_model.IsPayOpen && IsVisible)
            {
                Close();
            }
        }
    }
}
