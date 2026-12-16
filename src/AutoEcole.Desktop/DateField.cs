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
        private readonly UniformGrid _picker = new UniformGrid { Columns = 4 };
        private readonly Button _titleButton = new Button();
        private readonly Button _todayButton = new Button();
        private DateTime _month = DateTime.Today;
        private View _view = View.Days;

        /// <summary>
        /// What the calendar shows. Clicking the title goes up (days, then the months of the year, then a decade), so an
        /// old date such as a birth date is a few clicks away; picking a year or a month comes back down.
        /// </summary>
        private enum View
        {
            Days,
            Months,
            Years
        }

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
            _view = View.Days;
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
                // A month, a year or ten years, depending on what is shown.
                _month = _view == View.Days ? _month.AddMonths(delta)
                    : _view == View.Months ? _month.AddYears(delta)
                    : _month.AddYears(10 * delta);
                if (_month.Year < 1900)
                {
                    _month = new DateTime(1900, _month.Month, 1);
                }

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
            _titleButton.Style = Resource("DayButton") as Style;
            _titleButton.Width = double.NaN;
            _titleButton.Padding = new Thickness(10, 0, 10, 0);
            _titleButton.HorizontalAlignment = HorizontalAlignment.Center;
            _titleButton.Content = _title;
            _titleButton.Click += (sender, args) =>
            {
                if (_view != View.Years)
                {
                    _view = _view == View.Days ? View.Months : View.Years;
                    Rebuild();
                }
            };
            Grid.SetColumn(_titleButton, 1);
            header.Children.Add(previous);
            header.Children.Add(_titleButton);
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
            body.Children.Add(_picker);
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
            _todayButton.Content = TodayLabel;
            _weekdays.Visibility = _view == View.Days ? Visibility.Visible : Visibility.Collapsed;
            _days.Visibility = _view == View.Days ? Visibility.Visible : Visibility.Collapsed;
            _picker.Visibility = _view == View.Days ? Visibility.Collapsed : Visibility.Visible;
            if (_view == View.Months)
            {
                BuildMonths(culture);
                return;
            }

            if (_view == View.Years)
            {
                BuildYears();
                return;
            }

            _title.Text = culture.TextInfo.ToTitleCase(_month.ToString("MMMM yyyy", culture));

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

        /// <summary>The twelve months of the year shown; a month opens its days.</summary>
        private void BuildMonths(CultureInfo culture)
        {
            _title.Text = _month.Year.ToString(CultureInfo.InvariantCulture);
            _picker.Children.Clear();
            var selected = Parse();
            for (var month = 1; month <= 12; month++)
            {
                var first = new DateTime(_month.Year, month, 1);
                var button = Cell(culture.TextInfo.ToTitleCase(culture.DateTimeFormat.GetAbbreviatedMonthName(month)),
                    selected.HasValue && selected.Value.Year == first.Year && selected.Value.Month == month,
                    DateTime.Today.Year == first.Year && DateTime.Today.Month == month,
                    false);
                button.Click += (sender, args) =>
                {
                    _month = first;
                    _view = View.Days;
                    Rebuild();
                };
                _picker.Children.Add(button);
            }
        }

        /// <summary>A decade, with the year before and after greyed; a year opens its months.</summary>
        private void BuildYears()
        {
            var start = _month.Year - _month.Year % 10;
            _title.Text = start.ToString(CultureInfo.InvariantCulture) + " – " + (start + 9).ToString(CultureInfo.InvariantCulture);
            _picker.Children.Clear();
            var selected = Parse();
            for (var year = start - 1; year <= start + 10; year++)
            {
                var chosen = year;
                var button = Cell(year.ToString(CultureInfo.InvariantCulture),
                    selected.HasValue && selected.Value.Year == year,
                    DateTime.Today.Year == year,
                    year < start || year > start + 9);
                button.Click += (sender, args) =>
                {
                    _month = new DateTime(Math.Max(1900, chosen), _month.Month, 1);
                    _view = View.Months;
                    Rebuild();
                };
                _picker.Children.Add(button);
            }
        }

        private static Button Cell(string text, bool isSelected, bool isCurrent, bool isOutside)
        {
            var button = new Button
            {
                Style = Resource("DayButton") as Style,
                Content = text,
                Width = double.NaN,
                Height = 44,
                Margin = new Thickness(2)
            };
            if (isSelected)
            {
                button.Background = Paint("Brush.Primary");
                button.Foreground = Brushes.White;
            }
            else if (isOutside)
            {
                button.Foreground = Paint("Brush.SidebarMuted");
            }

            if (isCurrent && !isSelected)
            {
                button.BorderBrush = Paint("Brush.Primary");
            }

            return button;
        }
    }
}
