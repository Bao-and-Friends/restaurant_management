using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RestaurantModern.Models;

namespace RestaurantModern.Styles;

public partial class SearchBox : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(SearchBox),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((SearchBox)d).OnTextChanged()));
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(SearchBox), new PropertyMetadata(""));
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(SearchBox));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string Placeholder { get => (string)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public event EventHandler? TextChanged;
    private Window? _owner;

    public SearchBox()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _owner = Window.GetWindow(this);
            if (_owner == null) return;
            _owner.Deactivated += CloseSuggestions;
            _owner.LocationChanged += CloseSuggestions;
            _owner.SizeChanged += CloseSuggestions;
            _owner.PreviewMouseDown += CheckOutsideClick;
        };
        Unloaded += (_, _) =>
        {
            Dropdown.IsOpen = false;
            if (_owner == null) return;
            _owner.Deactivated -= CloseSuggestions;
            _owner.LocationChanged -= CloseSuggestions;
            _owner.SizeChanged -= CloseSuggestions;
            _owner.PreviewMouseDown -= CheckOutsideClick;
            _owner = null;
        };
    }

    private void CheckOutsideClick(object sender, MouseButtonEventArgs e)
    {
        if (!IsMouseOver && !Results.IsMouseOver) Dropdown.IsOpen = false;
    }

    private void OnTextChanged()
    {
        TextChanged?.Invoke(this, EventArgs.Empty);
        if (IsLoaded && Input.IsKeyboardFocused) ShowResults();
    }

    private void OpenSuggestions(object sender, RoutedEventArgs e) => ShowResults();
    private void CloseSuggestions(object? sender, EventArgs e) => Dropdown.IsOpen = false;

    private void ShowResults()
    {
        Results.SelectedIndex = -1;
        Dropdown.IsOpen = true;
        if (Results.Items.Count > 0) Results.ScrollIntoView(Results.Items[0]);
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        Input.Clear();
        Input.Focus();
        ShowResults();
    }

    private void ChooseResult(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(Results, source) is ListBoxItem { Content: ISearchSuggestion item })
        {
            e.Handled = true;
            SelectResult(item);
        }
    }

    private void SelectResult(ISearchSuggestion item)
    {
        SetCurrentValue(TextProperty, item.SearchTitle);
        Input.CaretIndex = Input.Text.Length;
        Dropdown.IsOpen = false;
    }

    private void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Down or Key.Up)
        {
            e.Handled = true;
            Dropdown.IsOpen = true;
            int count = Results.Items.Count;
            if (count == 0) return;
            int index = Results.SelectedIndex;
            Results.SelectedIndex = e.Key == Key.Down ? (index + 1) % count : index <= 0 ? count - 1 : index - 1;
            Results.ScrollIntoView(Results.SelectedItem);
        }
        else if (Dropdown.IsOpen && e.Key is Key.Enter or Key.Escape)
        {
            e.Handled = true;
            if (e.Key == Key.Enter && Results.Items.Count > 0 &&
                (Results.SelectedItem ?? Results.Items[0]) is ISearchSuggestion item) SelectResult(item);
            else Dropdown.IsOpen = false;
        }
    }
}
