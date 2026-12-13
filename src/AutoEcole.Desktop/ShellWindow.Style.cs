using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AutoEcole.Desktop
{
    /// <summary>Small helpers that keep list rows and badges consistent with Themes/AppTheme.xaml.</summary>
    public partial class ShellWindow
    {
        private Style RowStyle
        {
            get { return (Style)FindResource("RowButton"); }
        }

        private Brush Themed(string key)
        {
            return (Brush)FindResource(key);
        }

        private void SetRowSelected(Button button, bool selected)
        {
            button.Background = Themed(selected ? "Brush.PrimarySoft" : "Brush.Card");
            button.BorderBrush = Themed(selected ? "Brush.Primary" : "Brush.Line");
            button.Foreground = Themed("Brush.Ink");
        }

        /// <summary>A small rounded status pill. kind is one of Info, Success, Warning, Danger, Neutral.</summary>
        private Border Badge(string text, string kind)
        {
            return new Border
            {
                Background = Themed("Brush." + kind + "Soft"),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 3, 10, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Themed("Brush." + kind)
                }
            };
        }

        private static string LessonStatusKind(string status)
        {
            switch (status)
            {
                case "completed":
                    return "Success";
                case "scheduled":
                    return "Info";
                case "cancelled":
                    return "Neutral";
                default:
                    return "Warning";
            }
        }
    }
}
