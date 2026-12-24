using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class PokedexPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly PokedexViewModel _viewModel;
    private readonly DualScreenViewModel _dualScreen;
    private readonly SecondScreenClaim _screenClaim;
    private readonly View _rootView;

    public PokedexPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _viewModel = mainViewModel.Pokedex;
        _dualScreen = mainViewModel.DualScreen;
        _screenClaim = _dualScreen.Routes.CreateClaim(SecondScreenOwner.Pokedex);

        BindingContext = _viewModel;
        InitializeComponent();

        _rootView = Content;
        _rootView.SizeChanged += (_, _) => UpdateGridSpan(_rootView.Width, _rootView.Height);
        _dualScreen.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(DualScreenViewModel.IsDualScreenActive)
                or nameof(DualScreenViewModel.Metrics)
                or nameof(DualScreenViewModel.PrimaryDexColumns))
            {
                MainThread.BeginInvokeOnMainThread(() => UpdateGridSpan(_rootView.Width, _rootView.Height));
            }
        };
    }

    internal void ActivateTab()
    {
        _screenClaim.Activate();
        UpdateGridSpan(_rootView.Width, _rootView.Height);

        if (_dualScreen.SelectedDexEntry is null && _viewModel.FlatItems.Count > 0)
            _dualScreen.SelectDexEntryCommand.Execute(_viewModel.FlatItems[0].Entry);
    }

    internal void DeactivateTab() => _screenClaim.Release();

    private void UpdateGridSpan(double width, double height)
    {
        if (width <= 0 || height <= 0)
            return;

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
