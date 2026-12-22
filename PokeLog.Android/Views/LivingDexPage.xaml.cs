using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class LivingDexPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly LivingDexViewModel _viewModel;
    private readonly DualScreenViewModel _dualScreen;
    private readonly SecondScreenClaim _screenClaim;

    public LivingDexPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _viewModel = mainViewModel.LivingDex;
        _dualScreen = mainViewModel.DualScreen;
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
        TabBar.Show();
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

    private void DexCollection_Scrolled(object? sender, ItemsViewScrolledEventArgs e) =>
        TabBar.ReportScroll(e.VerticalOffset);

    private void DetailsScrollView_Scrolled(object? sender, ScrolledEventArgs e) =>
        TabBar.ReportScroll(e.ScrollY);

    private void SyncLayout()
    {
        InlineDetailsContainer.IsVisible = false;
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

    private async void DexTile_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: LivingDexTileItem tile })
        {
            if (_dualScreen.IsDualScreenActive)
                _viewModel.SelectEntryCommand.Execute(tile.Entry);
            await PokemonDetailModalPage.ShowAsync(this, _mainViewModel, tile.Entry.SpeciesId);
        }
    }
}
