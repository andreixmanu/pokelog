using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class PokedexPage : ContentPage
{
    private readonly PokedexViewModel _viewModel;

    public PokedexPage(MainViewModel mainViewModel)
    {
        _viewModel = mainViewModel.Pokedex;
        BindingContext = _viewModel;
        InitializeComponent();
    }

    private void ToggleSpriteMode_Clicked(object? sender, EventArgs e)
    {
        _viewModel.UseBattleSprites = !_viewModel.UseBattleSprites;
    }
}
