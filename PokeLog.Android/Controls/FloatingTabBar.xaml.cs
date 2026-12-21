using Microsoft.Maui.Controls.Shapes;
using PathShape = Microsoft.Maui.Controls.Shapes.Path;

namespace PokeLog.Android.Controls;

/// <summary>
/// Floating, pill-style, icons-only bottom navigation bar with scroll-driven auto-hide.
/// </summary>
public partial class FloatingTabBar : ContentView
{
    private const double HiddenOffsetY = 96;
    private const double TopRevealThreshold = 24;
    private const double ScrollDeltaThreshold = 8;
    private const uint HideDurationMs = 180;
    private const uint ShowDurationMs = 200;

    private static readonly (string Route, string Description, string PathData)[] Tabs =
    [
        ("profile", "Profile", "M12,12 C14.21,12 16,10.21 16,8 C16,5.79 14.21,4 12,4 C9.79,4 8,5.79 8,8 C8,10.21 9.79,12 12,12 Z M12,14 C9.33,14 4,15.34 4,18 L4,20 L20,20 L20,18 C20,15.34 14.67,14 12,14 Z"),
        ("livingdex", "Living Dex", "M12,2 C6.48,2 2,6.48 2,12 C2,17.52 6.48,22 12,22 C17.52,22 22,17.52 22,12 C22,6.48 17.52,2 12,2 Z M11,19.93 C7.05,19.44 4,16.08 4,12 C4,11.38 4.08,10.79 4.21,10.21 L9,15 L9,16 C9,17.1 9.9,18 11,18 L11,19.93 Z M17.9,17.39 C17.64,16.58 16.9,16 16,16 L15,16 L15,13 C15,12.45 14.55,12 14,12 L8,12 L8,10 L10,10 C10.55,10 11,9.55 11,9 L11,7 L13,7 C14.1,7 15,6.1 15,5 L15,4.59 C17.93,5.78 20,8.65 20,12 C20,14.08 19.2,15.97 17.9,17.39 Z"),
        ("overview", "Overview", "M10,20 L10,14 L14,14 L14,20 L19,20 L19,12 L22,12 L12,3 L2,12 L5,12 L5,20 Z"),
        ("pokedex", "Pokédex", "M21,5 C19.89,4.65 18.67,4.5 17.5,4.5 C15.55,4.5 13.45,4.9 12,6 C10.55,4.9 8.45,4.5 6.5,4.5 C4.55,4.5 2.45,4.9 1,6 L1,20.65 C1,20.9 1.25,21.15 1.5,21.15 C1.6,21.15 1.65,21.1 1.75,21.1 C3.1,20.45 5.05,20 6.5,20 C8.45,20 10.55,20.4 12,21.5 C13.35,20.65 15.8,20 17.5,20 C19.15,20 20.85,20.3 22.25,21.05 C22.35,21.1 22.4,21.1 22.5,21.1 C22.75,21.1 23,20.85 23,20.6 L23,6 C22.4,5.55 21.75,5.25 21,5 Z M21,18.5 C19.9,18.15 18.7,18 17.5,18 C15.8,18 13.35,18.65 12,19.5 L12,8 C13.35,7.15 15.8,6.5 17.5,6.5 C18.7,6.5 19.9,6.65 21,7 L21,18.5 Z"),
        ("milestones", "Milestones", "M19,5 L17,5 L17,3 L7,3 L7,5 L5,5 C3.9,5 3,5.9 3,7 L3,8 C3,10.55 4.92,12.63 7.39,12.94 C8.02,14.44 9.37,15.57 11,15.9 L11,19 L7,19 L7,21 L17,21 L17,19 L13,19 L13,15.9 C14.63,15.57 15.98,14.44 16.61,12.94 C19.08,12.63 21,10.55 21,8 L21,7 C21,5.9 20.1,5 19,5 Z M5,8 L5,7 L7,7 L7,10.82 C5.84,10.4 5,9.3 5,8 Z M19,8 C19,9.3 18.16,10.4 17,10.82 L17,7 L19,7 Z"),
    ];

    private readonly List<(string Route, Border Button, PathShape Icon)> _items = [];
    private string _activeRoute = "profile";
    private bool _isBarVisible = true;
    private double _lastScrollY;

    public string ActiveRoute
    {
        get => _activeRoute;
        set
        {
            _activeRoute = value;
            UpdateSelection();
        }
    }

    public FloatingTabBar()
    {
        InitializeComponent();
        BuildTabs();
        UpdateSelection();
    }

    public void Show()
    {
        _lastScrollY = 0;
        SetBarVisible(true);
    }

    public void ReportScroll(double currentOffset)
    {
        if (currentOffset <= TopRevealThreshold)
        {
            _lastScrollY = Math.Max(0, currentOffset);
            SetBarVisible(true);
            return;
        }

        double delta = currentOffset - _lastScrollY;
        if (Math.Abs(delta) < ScrollDeltaThreshold)
            return;

        _lastScrollY = currentOffset;
        SetBarVisible(delta < 0);
    }

    private void BuildTabs()
    {
        var converter = new PathGeometryConverter();
        foreach (var (route, description, pathData) in Tabs)
        {
            var icon = new PathShape
            {
                WidthRequest = 22,
                HeightRequest = 22,
                Aspect = Stretch.Uniform,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Data = (Geometry)converter.ConvertFromInvariantString(pathData)!,
            };

            var tab = new Border
            {
                WidthRequest = 46,
                HeightRequest = 44,
                BackgroundColor = Colors.Transparent,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 22 },
                Content = icon,
            };
            SemanticProperties.SetDescription(tab, description);

            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) =>
            {
                try
                {
                    if (Shell.Current is not null)
                        await Shell.Current.GoToAsync($"//{route}");
                }
                catch
                {
                    // Ignore navigation race during startup
                }
            };
            tab.GestureRecognizers.Add(tap);

            TabsHost.Children.Add(tab);
            _items.Add((route, tab, icon));
        }
    }

    private void UpdateSelection()
    {
        Color activeBg = GetThemeColor("HeartGoldMutedColor", "#29F5B041");
        Color activeFg = GetThemeColor("HeartGoldAccentColor", "#F5B041");
        Color inactiveFg = GetThemeColor("TextMutedColor", "#667387");

        foreach (var (route, button, icon) in _items)
        {
            bool active = string.Equals(route, _activeRoute, StringComparison.OrdinalIgnoreCase);
            button.BackgroundColor = active ? activeBg : Colors.Transparent;
            icon.Fill = new SolidColorBrush(active ? activeFg : inactiveFg);
        }
    }

    private void SetBarVisible(bool visible)
    {
        if (_isBarVisible == visible)
            return;

        _isBarVisible = visible;
        this.CancelAnimations();
        InputTransparent = !visible;

        uint duration = visible ? ShowDurationMs : HideDurationMs;
        Easing easing = visible ? Easing.CubicOut : Easing.CubicIn;
        _ = Task.WhenAll(
            this.TranslateToAsync(0, visible ? 0 : HiddenOffsetY, duration, easing),
            this.FadeToAsync(visible ? 1 : 0, duration, easing));
    }

    private static Color GetThemeColor(string key, string fallbackHex) =>
        Application.Current?.Resources.TryGetValue(key, out object? value) == true && value is Color color
            ? color
            : Color.FromArgb(fallbackHex);
}
