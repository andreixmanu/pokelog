using PokeLog.Android.Services;
using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class LivingDexPage : ContentPage
{
    private readonly LivingDexViewModel _viewModel;
    private readonly DualScreenViewModel _dualScreen;
    private readonly TabBarVisibilityService _tabBarVisibility;
    private readonly SecondScreenClaim _screenClaim;
    private double _lastScrollY;

    public LivingDexPage(MainViewModel mainViewModel, TabBarVisibilityService tabBarVisibility)
    {
        _viewModel = mainViewModel.LivingDex;
        _dualScreen = mainViewModel.DualScreen;
        _tabBarVisibility = tabBarVisibility;
        _screenClaim = _dualScreen.Routes.CreateClaim(SecondScreenOwner.LivingDex);

        BindingContext = _viewModel;
        InitializeComponent();

        SyncLayout();
        _dualScreen.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(DualScreenViewModel.IsDualScreenActive)
                or nameof(DualScreenViewModel.Metrics)
                or nameof(DualScreenViewModel.PrimaryDexColumns))
            {
                MainThread.BeginInvokeOnMainThread(SyncLayout);
            }
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _screenClaim.Activate();
        _tabBarVisibility.Show();
        SyncLayout();
    }

    protected override void OnDisappearing()
    {
        _screenClaim.Release();
        base.OnDisappearing();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateGridSpan(width, height);
    }

    private void DexCollection_Scrolled(object? sender, ItemsViewScrolledEventArgs e)
    {
        _tabBarVisibility.ReportScrollOffset(e.VerticalOffset, ref _lastScrollY);
    }

    private void SyncLayout()
    {
        InlineDetailsContainer.IsVisible = _dualScreen.ShowInlineCompanionSections;
        UpdateGridSpan(Width, Height);
    }

    private void UpdateGridSpan(double width, double height)
    {
        int span = _dualScreen.IsDualScreenActive
            ? _dualScreen.PrimaryDexColumns
            : (width > height && width > 500 ? Math.Clamp((int)(width / 120), 4, 6) : 3);

        if (LivingDexGridLayout.Span != span)
            LivingDexGridLayout.Span = span;
    }

    private void ToggleSpriteMode_Clicked(object? sender, EventArgs e)
    {
        _viewModel.UseBattleSprites = !_viewModel.UseBattleSprites;
    }
}
