using System.ComponentModel;
using System.Windows;
using AutoEcole.Desktop.ViewModels;

namespace AutoEcole.Desktop.Views
{
    /// <summary>
    /// The window that changes the price of a candidate's course. Bound to <see cref="CandidateFileViewModel"/>; it closes itself
    /// once the price is saved, and closing the window leaves the price as it was.
    /// </summary>
    public partial class PriceWindow : Window
    {
        private readonly CandidateFileViewModel _model;

        public PriceWindow(CandidateFileViewModel model)
        {
            _model = model;
            DataContext = model;
            InitializeComponent();
            model.PropertyChanged += Model_PropertyChanged;
            Loaded += (sender, args) =>
            {
                PriceBox.Focus();
                PriceBox.SelectAll();
            };
            Closed += (sender, args) =>
            {
                model.PropertyChanged -= Model_PropertyChanged;
                model.IsPriceOpen = false;
            };
        }

        private void Model_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(CandidateFileViewModel.IsPriceOpen) && !_model.IsPriceOpen && IsVisible)
            {
                Close();
            }
        }
    }
}
