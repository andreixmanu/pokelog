using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class LivingDexPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly LivingDexViewModel _viewModel;
    private readonly DualScreenViewModel _dualScreen;
    private readonly SecondScreenClaim _screenClaim;
    private readonly View _rootView;

    public LivingDexPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _viewModel = mainViewModel.LivingDex;
        _dualScreen = mainViewModel.DualScreen;
        _screenClaim = _dualScreen.Routes.CreateClaim(SecondScreenOwner.LivingDex);

        BindingContext = _viewModel;
        InitializeComponent();

        _rootView = Content;
        _rootView.SizeChanged += (_, _) => UpdateGridSpan(_rootView.Width, _rootView.Height);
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

    internal void ActivateTab()
    {
        _screenClaim.Activate();
        SyncLayout();
    }

    internal void DeactivateTab() => _screenClaim.Release();

    private void SyncLayout()
    {
        InlineDetailsContainer.IsVisible = false;
        UpdateGridSpan(_rootView.Width, _rootView.Height);
    }

    private void UpdateGridSpan(double width, double height)
    {
        if (width <= 0 || height <= 0)
            return;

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
