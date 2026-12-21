using PokeLog.Android.Controls;
using PokeLog.Android.Services;
using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class OverviewPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly TabBarVisibilityService _tabBarVisibility;
    private readonly CompletionRingDrawable _ringDrawable = new();
    private readonly SecondScreenClaim _screenClaim;
    private double _lastScrollY;

    public OverviewPage(MainViewModel mainViewModel, TabBarVisibilityService tabBarVisibility)
    {
        _mainViewModel = mainViewModel;
        _tabBarVisibility = tabBarVisibility;
        _screenClaim = mainViewModel.DualScreen.Routes.CreateClaim(SecondScreenOwner.Overview);
        BindingContext = mainViewModel;
        InitializeComponent();

        OverviewRingView.Drawable = _ringDrawable;
        UpdateRing();

        mainViewModel.Overview.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OverviewViewModel.CompletionPercent))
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
        _ringDrawable.Percent = _mainViewModel.Overview.CompletionPercent;
        OverviewRingView.Invalidate();
    }
}
