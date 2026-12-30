using Microsoft.Maui.Controls.Shapes;
using PathShape = Microsoft.Maui.Controls.Shapes.Path;

namespace PokeLog.Android.Controls;

/// <summary>
/// Docked edge-to-edge 56dp bottom navigation bar with 2px top active indicator and Lucide icons.
/// </summary>
public partial class FloatingTabBar : ContentView
{
    private static readonly (string Route, string Label, string Description, string PathData)[] Tabs =
    [
        ("overview", "Overview", "Overview", "M15,21 L15,13 C15,12.45 14.55,12 14,12 L10,12 C9.45,12 9,12.45 9,13 L9,21 M3,10 C3,9.41 3.26,8.86 3.71,8.48 L10.71,2.48 C11.45,1.84 12.55,1.84 13.29,2.48 L20.29,8.48 C20.74,8.86 21,9.41 21,10 L21,19 C21,20.1 20.1,21 19,21 L5,21 C3.9,21 3,20.1 3,19 Z"),
        ("pokedex", "Dex", "Pokédex", "M12,7 L12,21 M3,18 C2.45,18 2,17.55 2,17 L2,4 C2,3.45 2.45,3 3,3 L8,3 C10.21,3 12,4.79 12,7 C12,4.79 13.79,3 16,3 L21,3 C21.55,3 22,3.45 22,4 L22,17 C22,17.55 21.55,18 21,18 L15,18 C13.34,18 12,19.34 12,21 C12,19.34 10.66,18 9,18 Z"),
        ("livingdex", "Living", "Living Dex", "M12,2 C17.52,2 22,6.48 22,12 C22,17.52 17.52,22 12,22 C6.48,22 2,17.52 2,12 C2,6.48 6.48,2 12,2 Z M2,12 L22,12 M12,2 C14.5,4.74 16,8.29 16,12 C16,15.71 14.5,19.26 12,22 C9.5,19.26 8,15.71 8,12 C8,8.29 9.5,4.74 12,2 Z"),
        ("boxes", "Boxes", "PC Boxes", "M21,8 C21,7.3 20.62,6.65 20,6.3 L13,2.3 C12.38,1.94 11.62,1.94 11,2.3 L4,6.3 C3.38,6.65 3,7.3 3,8 L3,16 C3,16.7 3.38,17.35 4,17.7 L11,21.7 C11.62,22.06 12.38,22.06 13,21.7 L20,17.7 C20.62,17.35 21,16.7 21,16 Z M3.3,7 L12,12 L20.7,7 M12,22 L12,12"),
        ("milestones", "Goals", "Milestones", "M6,9 L4.5,9 C3.12,9 2,7.88 2,6.5 C2,5.12 3.12,4 4.5,4 L6,4 M18,9 L19.5,9 C20.88,9 22,7.88 22,6.5 C22,5.12 20.88,4 19.5,4 L18,4 M6,2 L18,2 L18,9 C18,12.31 15.31,15 12,15 C8.69,15 6,12.31 6,9 Z M10,14.66 L10,17 C10,17.55 9.53,17.98 9.02,18.21 C7.85,18.74 7,20.24 7,22 M14,14.66 L14,17 C14,17.55 14.47,17.98 14.98,18.21 C16.15,18.74 17,20.24 17,22 M4,22 L20,22"),
        ("profile", "Saves", "Profile & Saves", "M12,3 C14.21,3 16,4.79 16,7 C16,9.21 14.21,11 12,11 C9.79,11 8,9.21 8,7 C8,4.79 9.79,3 12,3 Z M19,21 L19,19 C19,16.79 17.21,15 15,15 L9,15 C6.79,15 5,16.79 5,19 L5,21"),
        ("options", "Options", "Options", "M12,15 A3,3 0 1,0 12,9 A3,3 0 1,0 12,15 Z M19.4,15 A1.65,1.65 0 0,0 19.73,16.82 L19.79,16.88 A2,2 0 0,1 16.96,19.71 L16.9,19.65 A1.65,1.65 0 0,0 15.08,19.32 A1.65,1.65 0 0,0 14,20.91 L14,21 A2,2 0 0,1 10,21 L10,20.91 A1.65,1.65 0 0,0 8.92,19.32 A1.65,1.65 0 0,0 7.1,19.65 L7.04,19.71 A2,2 0 0,1 4.21,16.88 L4.27,16.82 A1.65,1.65 0 0,0 4.6,15 A1.65,1.65 0 0,0 3,14 L2.91,14 A2,2 0 0,1 2.91,10 L3,10 A1.65,1.65 0 0,0 4.6,8.92 A1.65,1.65 0 0,0 4.27,7.1 L4.21,7.04 A2,2 0 0,1 7.04,4.21 L7.1,4.27 A1.65,1.65 0 0,0 8.92,4.6 L9,4.6 A1.65,1.65 0 0,0 10,3.09 L10,3 A2,2 0 0,1 14,3 L14,3.09 A1.65,1.65 0 0,0 15.08,4.6 A1.65,1.65 0 0,0 16.9,4.27 L16.96,4.21 A2,2 0 0,1 19.79,7.04 L19.73,7.1 A1.65,1.65 0 0,0 19.4,8.92 A1.65,1.65 0 0,0 20.91,10 L21,10 A2,2 0 0,1 21,14 L20.91,14 A1.65,1.65 0 0,0 19.4,15 Z"),
    ];

    private readonly List<(string Route, Grid Host, BoxView Indicator, PathShape Icon, Label Text)> _items = [];
    private string _activeRoute = "profile";

    public string ActiveRoute
    {
        get => _activeRoute;
        set
        {
            _activeRoute = value;
            UpdateSelection();
        }
    }

    public void RefreshTheme() => UpdateSelection();

    public event EventHandler<string>? RouteSelected;

    public FloatingTabBar()
    {
        InitializeComponent();
        BuildTabs();
        UpdateSelection();
    }

    private void BuildTabs()
    {
        var converter = new PathGeometryConverter();
        for (int i = 0; i < Tabs.Length; i++)
        {
            var (route, labelText, description, pathData) = Tabs[i];

            var indicator = new BoxView
            {
                HeightRequest = 2,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Start,
                Color = Colors.Transparent,
            };

            var icon = new PathShape
            {
                WidthRequest = 24,
                HeightRequest = 24,
                Scale = 0.84,
                Aspect = Stretch.None,
                Fill = Brush.Transparent,
                StrokeThickness = 2,
                StrokeLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Data = (Geometry)converter.ConvertFromInvariantString(pathData)!,
            };

            var label = new Label
            {
                Text = labelText,
                FontSize = 9.5,
                HorizontalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.NoWrap,
            };

            var stack = new VerticalStackLayout
            {
                Spacing = 0,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Children = { icon, label },
            };

            var host = new Grid
            {
                Children = { indicator, stack },
            };
            SemanticProperties.SetDescription(host, description);

            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) =>
            {
                if (string.Equals(route, _activeRoute, StringComparison.OrdinalIgnoreCase))
                    return;

                ActiveRoute = route;
                RouteSelected?.Invoke(this, route);
            };
            host.GestureRecognizers.Add(tap);

            Grid.SetColumn(host, i);
            TabsHost.Children.Add(host);
            _items.Add((route, host, indicator, icon, label));
        }
    }

    private void UpdateSelection()
    {
        Color activeAccent = GetThemeColor("HeartGoldAccentColor", "#E5B552");
        Color inactiveFg = GetThemeColor("TextMutedColor", "#646D7A");

        foreach (var (route, host, indicator, icon, label) in _items)
        {
            bool active = string.Equals(route, _activeRoute, StringComparison.OrdinalIgnoreCase);
            host.BackgroundColor = Colors.Transparent;
            indicator.Color = active ? activeAccent : Colors.Transparent;
            icon.Stroke = new SolidColorBrush(active ? activeAccent : inactiveFg);
            label.TextColor = active ? activeAccent : inactiveFg;
            label.FontAttributes = active ? FontAttributes.Bold : FontAttributes.None;
        }
    }

    private static Color GetThemeColor(string key, string fallbackHex) =>
        Application.Current?.Resources.TryGetValue(key, out object? value) == true && value is Color color
            ? color
            : Color.FromArgb(fallbackHex);
}
