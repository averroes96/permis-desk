using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// A dd/MM/yyyy text box with a calendar drop-down. Typing still works; the calendar only fills the box.
    /// It formats and parses dates itself, so the PC's regional settings cannot change the format the
    /// code-behind expects. Built in code so it needs no XAML of its own; colours come from AppTheme.xaml.
    /// </summary>
    public sealed class DateField : Grid
    {
        private const string Format = "dd/MM/yyyy";

        private readonly TextBox _box = new TextBox();
        private readonly Popup _popup = new Popup();
        private readonly TextBlock _title = new TextBlock();
        private readonly UniformGrid _weekdays = new UniformGrid { Columns = 7 };
        private readonly UniformGrid _days = new UniformGrid { Columns = 7 };
        private readonly Button _todayButton = new Button();
        private DateTime _month = DateTime.Today;

        /// <summary>The typed text (dd/MM/yyyy), bindable two-way for view models; same value as <see cref="Text"/>.</summary>
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(string), typeof(DateField),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public DateField()
        {
            _box.TextChanged += (sender, args) =>
            {
                if (!string.Equals(Value, _box.Text, StringComparison.Ordinal))
                {
                    SetCurrentValue(ValueProperty, _box.Text);
                }
            };
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Children.Add(_box);

            var open = new Button
            {
                Style = Resource("IconButton") as Style,
                Tag = Resource("Icon.Calendar"),
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(open, 1);
            open.Click += (sender, args) => Toggle();
            Children.Add(open);

            _popup.PlacementTarget = this;
            _popup.Placement = PlacementMode.Bottom;
            _popup.StaysOpen = false;
            _popup.AllowsTransparency = true;
            _popup.PopupAnimation = PopupAnimation.Fade;
            _popup.Child = BuildCalendar();
            Children.Add(_popup);
        }

        /// <summary>"fr" or "ar"; set by the shell whenever the interface language changes.</summary>
        public static string UiLanguage { get; set; } = "fr";

        /// <summary>Caption of the "today" shortcut; set by the shell from the text catalog.</summary>
        public static string TodayLabel { get; set; } = "";

        /// <summary>Raised after the user picks a day in the calendar (not when typing).</summary>
        public event EventHandler? DatePicked;

        public string Text
        {
            get { return _box.Text; }
            set { _box.Text = value ?? ""; }
        }

        public string Value
        {
            get { return (string)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }

        private static void OnValueChanged(DependencyObject owner, DependencyPropertyChangedEventArgs args)
        {
            var field = (DateField)owner;
            var text = args.NewValue as string ?? "";
            if (!string.Equals(field._box.Text, text, StringComparison.Ordinal))
            {
                field._box.Text = text;
            }
        }

        private static object? Resource(string key)
        {
            return System.Windows.Application.Current == null ? null : System.Windows.Application.Current.TryFindResource(key);
        }

        private static Brush Paint(string key)
        {
            return Resource(key) as Brush ?? Brushes.Black;
        }

        private static CultureInfo Culture()
        {
            try
            {
                return CultureInfo.GetCultureInfo(UiLanguage == "ar" ? "ar-DZ" : "fr-FR");
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.InvariantCulture;
            }
        }

        private DateTime? Parse()
        {
            DateTime value;
            return DateTime.TryParseExact((_box.Text ?? "").Trim(), Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out value)
                ? value
                : (DateTime?)null;
        }

        private void Toggle()
        {
            if (_popup.IsOpen)
            {
                _popup.IsOpen = false;
                return;
            }

            var anchor = Parse() ?? DateTime.Today;
            _month = new DateTime(anchor.Year, anchor.Month, 1);
            Rebuild();
            _popup.IsOpen = true;
        }

        private void Pick(DateTime date)
        {
            _box.Text = date.ToString(Format, CultureInfo.InvariantCulture);
            _popup.IsOpen = false;
            var handler = DatePicked;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private Button MonthButton(string icon, int delta)
        {
            var button = new Button
            {
                Style = Resource("IconButton") as Style,
                Tag = Resource(icon),
                Width = 32,
                Height = 32
            };
            button.Click += (sender, args) =>
            {
                _month = _month.AddMonths(delta);
                Rebuild();
            };
            return button;
        }

        private Border BuildCalendar()
        {
            var header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var previous = MonthButton("Icon.ChevronLeft", -1);
            var next = MonthButton("Icon.ChevronRight", 1);
            Grid.SetColumn(next, 2);
            _title.FontWeight = FontWeights.SemiBold;
            _title.HorizontalAlignment = HorizontalAlignment.Center;
            _title.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_title, 1);
            header.Children.Add(previous);
            header.Children.Add(_title);
            header.Children.Add(next);

            _todayButton.Margin = new Thickness(0, 8, 0, 0);
            _todayButton.MinHeight = 32;
            _todayButton.Padding = new Thickness(8, 4, 8, 4);
            _todayButton.FontSize = 13;
            _todayButton.Click += (sender, args) => Pick(DateTime.Today);

            var body = new StackPanel { Width = 7 * 38 };
            body.Children.Add(header);
            body.Children.Add(_weekdays);
            body.Children.Add(_days);
            body.Children.Add(_todayButton);

            return new Border
            {
                Background = Paint("Brush.Card"),
                BorderBrush = Paint("Brush.Line"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 6, 0, 0),
                Child = body
            };
        }

        private void Rebuild()
        {
            var culture = Culture();
            _title.Text = culture.TextInfo.ToTitleCase(_month.ToString("MMMM yyyy", culture));
            _todayButton.Content = TodayLabel;

            _weekdays.Children.Clear();
            for (var index = 0; index < 7; index++)
            {
                var weekday = (DayOfWeek)((index + 1) % 7);
                _weekdays.Children.Add(new TextBlock
                {
                    Text = culture.DateTimeFormat.GetShortestDayName(weekday),
                    FontSize = 12,
                    Foreground = Paint("Brush.Muted"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4)
                });
            }

            _days.Children.Clear();
            var first = new DateTime(_month.Year, _month.Month, 1);
            var start = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
            var selected = Parse();
            var dayStyle = Resource("DayButton") as Style;
            for (var index = 0; index < 42; index++)
            {
                var date = start.AddDays(index);
                var button = new Button
                {
                    Style = dayStyle,
                    Content = date.Day.ToString(CultureInfo.InvariantCulture)
                };
                var isSelected = selected.HasValue && selected.Value.Date == date;
                if (isSelected)
                {
                    button.Background = Paint("Brush.Primary");
                    button.Foreground = Brushes.White;
                }
                else if (date.Month != _month.Month)
                {
                    button.Foreground = Paint("Brush.SidebarMuted");
                }

                if (date == DateTime.Today && !isSelected)
                {
                    button.BorderBrush = Paint("Brush.Primary");
                }

                button.Click += (sender, args) => Pick(date);
                _days.Children.Add(button);
            }
        }
    }
}
