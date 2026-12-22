using PokeLog.ViewModels;

namespace PokeLog.Android;

public partial class AppShell : Shell
{
    public AppShell(MainViewModel viewModel)
    {
        InitializeComponent();

        viewModel.SaveLoaded += (_, _) => NavigateToRoute("//overview");
        viewModel.NavigationRequested += (_, target) =>
        {
            string route = target switch
            {
                MainNavTarget.Profile => "//profile",
                MainNavTarget.LivingDex => "//livingdex",
                MainNavTarget.BoxViewer => "//boxes",
                MainNavTarget.Overview => "//overview",
                MainNavTarget.Pokedex => "//pokedex",
                MainNavTarget.Milestones => "//milestones",
                _ => "//profile",
            };
            NavigateToRoute(route);
        };
    }

    private void NavigateToRoute(string route)
    {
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
