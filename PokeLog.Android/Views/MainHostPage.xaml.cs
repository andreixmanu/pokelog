using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

/// <summary>
/// Single persistent host page keeping all tab views mounted and one docked tab bar fixed in place.
/// Switching tabs only toggles visibility — zero Shell navigation transitions or Fragment shake.
/// </summary>
public partial class MainHostPage : ContentPage
{
    private readonly List<ContentPage> _pages = [];
    private readonly Dictionary<string, (View Root, Action Activate, Action Deactivate)> _tabs =
        new(StringComparer.OrdinalIgnoreCase);

    private string _activeRoute = string.Empty;

    public MainHostPage(
        MainViewModel mainViewModel,
        ProfilePage profilePage,
        LivingDexPage livingDexPage,
        BoxViewerPage boxViewerPage,
        OverviewPage overviewPage,
        PokedexPage pokedexPage,
        MilestonesPage milestonesPage,
        OptionsPage optionsPage)
    {
        BindingContext = mainViewModel;
        InitializeComponent();

        Mount("profile", profilePage, profilePage.ActivateTab, profilePage.DeactivateTab);
        Mount("livingdex", livingDexPage, livingDexPage.ActivateTab, livingDexPage.DeactivateTab);
        Mount("boxes", boxViewerPage, boxViewerPage.ActivateTab, boxViewerPage.DeactivateTab);
        Mount("overview", overviewPage, overviewPage.ActivateTab, overviewPage.DeactivateTab);
        Mount("pokedex", pokedexPage, pokedexPage.ActivateTab, pokedexPage.DeactivateTab);
        Mount("milestones", milestonesPage, milestonesPage.ActivateTab, milestonesPage.DeactivateTab);
        Mount("options", optionsPage, optionsPage.ActivateTab, optionsPage.DeactivateTab);

        TabBar.RouteSelected += (_, route) => SelectRoute(route);

        ApplyAccentTheme(mainViewModel.ActiveAccentHex);
        mainViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.ActiveAccentHex))
                MainThread.BeginInvokeOnMainThread(() => ApplyAccentTheme(mainViewModel.ActiveAccentHex));
        };

        mainViewModel.SaveLoaded += (_, _) => MainThread.BeginInvokeOnMainThread(() => SelectRoute("overview"));
        mainViewModel.NavigationRequested += (_, target) =>
        {
            string route = target switch
            {
                MainNavTarget.Profile => "profile",
                MainNavTarget.LivingDex => "livingdex",
                MainNavTarget.BoxViewer => "boxes",
                MainNavTarget.Overview => "overview",
                MainNavTarget.Pokedex => "pokedex",
                MainNavTarget.Milestones => "milestones",
                MainNavTarget.Options => "options",
                _ => "profile",
            };
            MainThread.BeginInvokeOnMainThread(() => SelectRoute(route));
        };

        SelectRoute("profile");
    }

    private void ApplyAccentTheme(string hex)
    {
        if (Application.Current is null)
            return;

        Color color;
        try
        {
            color = Color.FromArgb(hex);
        }
        catch
        {
            color = Color.FromArgb("#E5B552");
        }

        Application.Current.Resources["HeartGoldAccentColor"] = color;
        TabBar.RefreshTheme();
    }

    public void SelectRoute(string route)
    {
        string key = route.Trim().Trim('/').ToLowerInvariant();
        if (!_tabs.TryGetValue(key, out var next))
            return;

        string prevKey = _activeRoute;
        _activeRoute = key;
        next.Root.IsVisible = true;
        TabBar.ActiveRoute = key;
        next.Activate();

        if (!string.IsNullOrEmpty(prevKey) && prevKey != key && _tabs.TryGetValue(prevKey, out var prev))
        {
            prev.Root.IsVisible = false;
            prev.Deactivate();
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_tabs.TryGetValue(_activeRoute, out var active))
            active.Activate();
    }

    protected override void OnDisappearing()
    {
        if (Navigation.ModalStack.Count == 0 && _tabs.TryGetValue(_activeRoute, out var active))
            active.Deactivate();
        base.OnDisappearing();
    }

    private void Mount(string route, ContentPage page, Action activate, Action deactivate)
    {
        _pages.Add(page);
        var view = page.Content;
        view.BindingContext = page.BindingContext;
        view.IsVisible = false;
        page.Content = null;

        PageHost.Children.Add(view);
        _tabs[route] = (view, activate, deactivate);
    }
}
