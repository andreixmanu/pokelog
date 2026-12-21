using PokeLog.Android.Services;
using PathShape = Microsoft.Maui.Controls.Shapes.Path;

namespace PokeLog.Android.Controls;

public partial class FloatingTabBar : ContentView
{
    private const double HiddenOffsetY = 96;
    private const uint HideDurationMs = 180;
    private const uint ShowDurationMs = 200;

    private static readonly Color ActiveBgColor = Color.FromArgb("#29F5B041");
    private static readonly Color ActiveIconColor = Color.FromArgb("#F5B041");
    private static readonly Color InactiveIconColor = Color.FromArgb("#667387");

    private TabBarVisibilityService? _service;
    private bool _isSubscribed;
    private bool _lastVisibleState = true;

    public FloatingTabBar()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, EventArgs e)
    {
        _service ??= IPlatformApplication.Current?.Services.GetService<TabBarVisibilityService>();
        if (_service is not null && !_isSubscribed)
        {
            _service.StateChanged += OnServiceStateChanged;
            _isSubscribed = true;
        }

        ApplyState(animate: false);
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        if (_service is not null && _isSubscribed)
        {
            _service.StateChanged -= OnServiceStateChanged;
            _isSubscribed = false;
        }
    }

    private void OnServiceStateChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() => ApplyState(animate: true));
    }

    private void ApplyState(bool animate)
    {
        string route = _service?.CurrentRoute ?? "profile";
        bool visible = _service?.IsBarVisible ?? true;

        ApplyTabStyle(ProfileTab, ProfileIcon, route == "profile");
        ApplyTabStyle(LivingDexTab, LivingDexIcon, route == "livingdex");
        ApplyTabStyle(OverviewTab, OverviewIcon, route == "overview");
        ApplyTabStyle(PokedexTab, PokedexIcon, route == "pokedex");
        ApplyTabStyle(MilestonesTab, MilestonesIcon, route == "milestones");

        if (!animate || _lastVisibleState == visible)
        {
            _lastVisibleState = visible;
            this.CancelAnimations();
            TranslationY = visible ? 0 : HiddenOffsetY;
            Opacity = visible ? 1 : 0;
            InputTransparent = !visible;
            return;
        }

        _lastVisibleState = visible;
        this.CancelAnimations();

        if (visible)
        {
            InputTransparent = false;
            _ = Task.WhenAll(
                this.TranslateToAsync(0, 0, ShowDurationMs, Easing.CubicOut),
                this.FadeToAsync(1, ShowDurationMs, Easing.CubicOut));
        }
        else
        {
            InputTransparent = true;
            _ = Task.WhenAll(
                this.TranslateToAsync(0, HiddenOffsetY, HideDurationMs, Easing.CubicIn),
                this.FadeToAsync(0, HideDurationMs, Easing.CubicIn));
        }
    }

    private static void ApplyTabStyle(Border tab, PathShape icon, bool isActive)
    {
        tab.BackgroundColor = isActive ? ActiveBgColor : Colors.Transparent;
        icon.Fill = new SolidColorBrush(isActive ? ActiveIconColor : InactiveIconColor);
    }

    private void ProfileTab_Tapped(object? sender, TappedEventArgs e) => NavigateTo("profile");
    private void LivingDexTab_Tapped(object? sender, TappedEventArgs e) => NavigateTo("livingdex");
    private void OverviewTab_Tapped(object? sender, TappedEventArgs e) => NavigateTo("overview");
    private void PokedexTab_Tapped(object? sender, TappedEventArgs e) => NavigateTo("pokedex");
    private void MilestonesTab_Tapped(object? sender, TappedEventArgs e) => NavigateTo("milestones");

    private async void NavigateTo(string route)
    {
        _service?.SetActiveRoute(route);
        try
        {
            if (Shell.Current is not null)
                await Shell.Current.GoToAsync($"//{route}");
        }
        catch
        {
            // Ignore navigation race during startup
        }
    }
}
