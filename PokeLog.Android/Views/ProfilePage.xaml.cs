using PokeLog.Android.Controls;
using PokeLog.Android.Services;
using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class ProfilePage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly TabBarVisibilityService _tabBarVisibility;
    private readonly CompletionRingDrawable _ringDrawable = new();
    private readonly SecondScreenClaim _screenClaim;
    private double _lastScrollY;

    public ProfilePage(MainViewModel mainViewModel, TabBarVisibilityService tabBarVisibility)
    {
        _mainViewModel = mainViewModel;
        _tabBarVisibility = tabBarVisibility;
        _screenClaim = mainViewModel.DualScreen.Routes.CreateClaim(SecondScreenOwner.Profile);
        BindingContext = mainViewModel;
        InitializeComponent();

        GlobalRingView.Drawable = _ringDrawable;
        UpdateRing();

        mainViewModel.Profile.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProfileViewModel.GlobalCompletionPercent))
                MainThread.BeginInvokeOnMainThread(UpdateRing);
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _screenClaim.Activate();
        _tabBarVisibility.Show();
    }

    protected override void OnDisappearing()
    {
        _screenClaim.Release();
        base.OnDisappearing();
    }

    private void PageScrollView_Scrolled(object? sender, ScrolledEventArgs e)
    {
        _tabBarVisibility.ReportScrollOffset(e.ScrollY, ref _lastScrollY);
    }

    private void UpdateRing()
    {
        _ringDrawable.Percent = _mainViewModel.Profile.GlobalCompletionPercent;
        GlobalRingView.Invalidate();
    }
}
