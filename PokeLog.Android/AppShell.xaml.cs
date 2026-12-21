using PokeLog.Android.Services;
using PokeLog.ViewModels;

namespace PokeLog.Android;

public partial class AppShell : Shell
{
    private readonly TabBarVisibilityService _tabBarVisibility;

    public AppShell(MainViewModel viewModel, TabBarVisibilityService tabBarVisibility)
    {
        _tabBarVisibility = tabBarVisibility;
        InitializeComponent();

        Navigated += OnShellNavigated;

        viewModel.SaveLoaded += (_, _) => NavigateToRoute("//overview");
        viewModel.NavigationRequested += (_, target) =>
        {
            string route = target switch
            {
                MainNavTarget.Profile => "//profile",
                MainNavTarget.LivingDex => "//livingdex",
                MainNavTarget.Overview => "//overview",
                MainNavTarget.Pokedex => "//pokedex",
                MainNavTarget.Milestones => "//milestones",
                _ => "//profile",
            };
            NavigateToRoute(route);
        };
    }

    private void OnShellNavigated(object? sender, ShellNavigatedEventArgs e)
    {
        _tabBarVisibility.SetActiveRoute(e.Current?.Location?.OriginalString);
    }

    private void NavigateToRoute(string route)
    {
        _tabBarVisibility.SetActiveRoute(route);
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                await GoToAsync(route);
            }
            catch
            {
                // Ignore navigation race during startup
            }
        });
    }
}
