using System.Windows;
using System.Windows.Controls;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// Gives a Grid a bound number of equal columns, so a time grid (Planning) can place blocks with Grid.Column and
    /// Grid.ColumnSpan when the number of quarter-hours shown depends on the day.
    /// </summary>
    public static class GridColumns
    {
        public static readonly DependencyProperty CountProperty = DependencyProperty.RegisterAttached(
            "Count", typeof(int), typeof(GridColumns), new PropertyMetadata(0, OnCountChanged));

        public static int GetCount(DependencyObject element)
        {
            return (int)element.GetValue(CountProperty);
        }

        public static void SetCount(DependencyObject element, int value)
        {
            element.SetValue(CountProperty, value);
        }

        private static void OnCountChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
        {
            if (!(element is Grid grid))
            {
                return;
            }

            grid.ColumnDefinitions.Clear();
            for (var index = 0; index < (int)args.NewValue; index++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
        }
    }
}
