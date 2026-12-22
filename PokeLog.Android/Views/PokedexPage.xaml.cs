using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class PokedexPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly PokedexViewModel _viewModel;
    private readonly DualScreenViewModel _dualScreen;
    private readonly SecondScreenClaim _screenClaim;

    public PokedexPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _viewModel = mainViewModel.Pokedex;
        _dualScreen = mainViewModel.DualScreen;
        _screenClaim = _dualScreen.Routes.CreateClaim(SecondScreenOwner.Pokedex);

        BindingContext = _viewModel;
        InitializeComponent();

        _dualScreen.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(DualScreenViewModel.IsDualScreenActive)
                or nameof(DualScreenViewModel.Metrics)
                or nameof(DualScreenViewModel.PrimaryDexColumns))
            {
                MainThread.BeginInvokeOnMainThread(() => UpdateGridSpan(Width, Height));
            }
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _screenClaim.Activate();
        TabBar.Show();
        UpdateGridSpan(Width, Height);

        if (_dualScreen.SelectedDexEntry is null && _viewModel.FlatItems.Count > 0)
            _dualScreen.SelectDexEntryCommand.Execute(_viewModel.FlatItems[0].Entry);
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

    private void UpdateGridSpan(double width, double height)
    {
        int span = _dualScreen.IsDualScreenActive
            ? _dualScreen.PrimaryDexColumns
            : (width > height && width > 500 ? Math.Clamp((int)(width / 120), 4, 6) : 3);

        if (PokedexGridLayout.Span != span)
            PokedexGridLayout.Span = span;
    }

    private void ToggleSpriteMode_Clicked(object? sender, EventArgs e)
    {
        _viewModel.UseBattleSprites = !_viewModel.UseBattleSprites;
    }

    private async void DexTile_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: DexTileItem tile })
        {
            _dualScreen.SelectDexEntryCommand.Execute(tile.Entry);
            await PokemonDetailModalPage.ShowAsync(this, _mainViewModel, tile.Entry.SpeciesId);
        }
    }
}
